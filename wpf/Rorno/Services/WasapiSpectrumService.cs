using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Rorno.Services
{
    /// <summary>
    /// Pure C# 7.3 WASAPI loopback audio capture + 1024-sample Hann-windowed FFT analyzer
    /// for 12 logarithmic frequency bands (45 Hz – 14 kHz). Zero external NuGet dependencies.
    /// </summary>
    public sealed class WasapiSpectrumService : IDisposable
    {
        public const int BandCount = 12;
        private const int FftSize = 1024;
        private const int AudclntShareModeShared = 0;
        private const int AudclntStreamFlagsLoopback = 0x00020000;
        private const uint AudclntBufferFlagsSilent = 0x2;
        private const int ClsctxAll = 0x17;
        private const int ERender = 0;
        private const int EConsole = 0;

        private static readonly Guid ClsidMmDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IidAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
        private static readonly Guid IidAudioCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
        private static readonly Guid SubFormatIeeeFloat = new Guid("00000003-0000-0010-8000-00aa00389b71");
        private static readonly Guid SubFormatPcm = new Guid("00000001-0000-0010-8000-00aa00389b71");

        private readonly object _sync = new object();
        private readonly float[] _ringBuffer = new float[FftSize];
        private readonly double[] _window = new double[FftSize];
        private readonly double[] _fftReal = new double[FftSize];
        private readonly double[] _fftImag = new double[FftSize];
        private readonly double[] _bands = new double[BandCount];
        private readonly double[] _bandFreqEdges = new double[BandCount + 1];

        private int _ringWritePos;
        private int _samplesCollected;
        private int _sampleRate = 48000;
        private long _lastPacketUtcTicks;
        private volatile bool _running;
        private volatile bool _isCapturing;
        private volatile bool _disposed;
        private Thread _captureThread;

        public bool IsCapturing
        {
            get { return _isCapturing; }
        }

        public WasapiSpectrumService()
        {
            for (int i = 0; i < FftSize; i++)
            {
                _window[i] = 0.5 * (1.0 - Math.Cos((2.0 * Math.PI * i) / (FftSize - 1)));
            }

            // Logarithmic band edges from 45 Hz to 14 kHz
            const double minFreq = 45.0;
            const double maxFreq = 14000.0;
            double logMin = Math.Log10(minFreq);
            double logMax = Math.Log10(maxFreq);
            for (int i = 0; i <= BandCount; i++)
            {
                double t = i / (double)BandCount;
                _bandFreqEdges[i] = Math.Pow(10.0, logMin + (logMax - logMin) * t);
            }
        }

        public void Start()
        {
            if (_disposed)
            {
                return;
            }
            lock (_sync)
            {
                if (_running)
                {
                    return;
                }
                _running = true;
                _isCapturing = false;
                _captureThread = new Thread(CaptureLoop)
                {
                    IsBackground = true,
                    Name = "RornoWasapiSpectrum",
                    Priority = ThreadPriority.BelowNormal
                };
                _captureThread.SetApartmentState(ApartmentState.MTA);
                _captureThread.Start();
            }
        }

        public void Stop()
        {
            Thread toJoin = null;
            lock (_sync)
            {
                _running = false;
                _isCapturing = false;
                toJoin = _captureThread;
                _captureThread = null;
            }
            if (toJoin != null && toJoin.IsAlive && toJoin != Thread.CurrentThread)
            {
                try
                {
                    toJoin.Join(180);
                }
                catch (Exception)
                {
                }
            }
        }

        /// <summary>
        /// Copies the latest normalized [0..1] FFT band amplitudes into dest.
        /// Returns false if WASAPI loopback is unavailable or stalled so caller can fall back smoothly.
        /// </summary>
        public bool TryCopyBands(double[] dest)
        {
            if (!_isCapturing || dest == null || dest.Length < BandCount)
            {
                return false;
            }
            long lastTicks = Interlocked.Read(ref _lastPacketUtcTicks);
            if (lastTicks == 0L || (DateTime.UtcNow.Ticks - lastTicks) > TimeSpan.TicksPerMillisecond * 600)
            {
                return false;
            }
            lock (_sync)
            {
                for (int i = 0; i < BandCount; i++)
                {
                    dest[i] = _bands[i];
                }
            }
            return true;
        }

        private void CaptureLoop()
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioClient audioClient = null;
            IAudioCaptureClient captureClient = null;
            IntPtr formatPtr = IntPtr.Zero;
            bool audioStarted = false;

            try
            {
                Type enumType = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator, false);
                if (enumType == null)
                {
                    return;
                }
                enumerator = Activator.CreateInstance(enumType) as IMMDeviceEnumerator;
                if (enumerator == null)
                {
                    return;
                }

                if (enumerator.GetDefaultAudioEndpoint(ERender, EConsole, out device) != 0 || device == null)
                {
                    return;
                }

                Guid audioClientGuid = IidAudioClient;
                object clientObj;
                if (device.Activate(ref audioClientGuid, ClsctxAll, IntPtr.Zero, out clientObj) != 0)
                {
                    return;
                }
                audioClient = clientObj as IAudioClient;
                if (audioClient == null)
                {
                    return;
                }

                if (audioClient.GetMixFormat(out formatPtr) != 0 || formatPtr == IntPtr.Zero)
                {
                    return;
                }

                WaveFormatInfo fmt = ParseWaveFormat(formatPtr);
                if (!fmt.IsValid)
                {
                    return;
                }
                _sampleRate = fmt.SampleRate > 8000 ? fmt.SampleRate : 48000;

                // 100 ms shared loopback buffer
                const long hnsRequestedDuration = 1000000L;
                int hrInit = audioClient.Initialize(
                    AudclntShareModeShared,
                    AudclntStreamFlagsLoopback,
                    hnsRequestedDuration,
                    0L,
                    formatPtr,
                    IntPtr.Zero);
                if (hrInit != 0)
                {
                    return;
                }

                Guid captureGuid = IidAudioCaptureClient;
                object captureObj;
                if (audioClient.GetService(ref captureGuid, out captureObj) != 0)
                {
                    return;
                }
                captureClient = captureObj as IAudioCaptureClient;
                if (captureClient == null)
                {
                    return;
                }

                if (audioClient.Start() != 0)
                {
                    return;
                }
                audioStarted = true;
                _isCapturing = true;
                Interlocked.Exchange(ref _lastPacketUtcTicks, DateTime.UtcNow.Ticks);

                byte[] rawBuffer = new byte[16384];
                DateTime lastFftTime = DateTime.UtcNow;

                while (_running && !_disposed)
                {
                    uint packetFrames = 0;
                    int hrNext = captureClient.GetNextPacketSize(out packetFrames);
                    if (hrNext != 0)
                    {
                        break;
                    }

                    bool gotData = false;
                    while (packetFrames > 0 && _running && !_disposed)
                    {
                        IntPtr dataPtr;
                        uint numFrames;
                        uint flags;
                        ulong devPos;
                        ulong qpcPos;

                        int hrGet = captureClient.GetBuffer(out dataPtr, out numFrames, out flags, out devPos, out qpcPos);
                        if (hrGet != 0)
                        {
                            packetFrames = 0;
                            break;
                        }

                        try
                        {
                            gotData = true;
                            if ((flags & AudclntBufferFlagsSilent) != 0 || dataPtr == IntPtr.Zero || numFrames == 0)
                            {
                                PushSilentFrames((int)numFrames);
                            }
                            else
                            {
                                int byteCount = (int)numFrames * fmt.BlockAlign;
                                if (byteCount > rawBuffer.Length)
                                {
                                    rawBuffer = new byte[byteCount];
                                }
                                Marshal.Copy(dataPtr, rawBuffer, 0, byteCount);
                                PushAudioFrames(rawBuffer, (int)numFrames, fmt);
                            }
                        }
                        finally
                        {
                            captureClient.ReleaseBuffer(numFrames);
                        }

                        if (captureClient.GetNextPacketSize(out packetFrames) != 0)
                        {
                            packetFrames = 0;
                        }
                    }

                    if (gotData)
                    {
                        Interlocked.Exchange(ref _lastPacketUtcTicks, DateTime.UtcNow.Ticks);
                    }

                    DateTime now = DateTime.UtcNow;
                    if ((now - lastFftTime).TotalMilliseconds >= 16.0)
                    {
                        lastFftTime = now;
                        if (_samplesCollected >= FftSize / 2)
                        {
                            ComputeFftBands();
                        }
                    }

                    Thread.Sleep(gotData ? 6 : 12);
                }
            }
            catch (Exception)
            {
                // Loopback unavailable (e.g., audio service off or restricted endpoint) — fallback handles UI
            }
            finally
            {
                _isCapturing = false;
                if (formatPtr != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(formatPtr);
                }
                if (audioStarted && audioClient != null)
                {
                    try
                    {
                        audioClient.Stop();
                    }
                    catch (Exception)
                    {
                    }
                }
                ReleaseCom(captureClient);
                ReleaseCom(audioClient);
                ReleaseCom(device);
                ReleaseCom(enumerator);
            }
        }

        private void PushSilentFrames(int frames)
        {
            int count = Math.Min(frames, FftSize);
            lock (_sync)
            {
                for (int i = 0; i < count; i++)
                {
                    _ringBuffer[_ringWritePos] = 0.0f;
                    _ringWritePos = (_ringWritePos + 1) & (FftSize - 1);
                }
                _samplesCollected = Math.Min(FftSize, _samplesCollected + count);
            }
        }

        private void PushAudioFrames(byte[] data, int frames, WaveFormatInfo fmt)
        {
            int channels = fmt.Channels;
            int blockAlign = fmt.BlockAlign;
            int bytesPerSample = fmt.BitsPerSample / 8;

            lock (_sync)
            {
                for (int f = 0; f < frames; f++)
                {
                    int frameOffset = f * blockAlign;
                    float mono = 0.0f;

                    for (int ch = 0; ch < channels; ch++)
                    {
                        int sampleOffset = frameOffset + (ch * bytesPerSample);
                        if (sampleOffset + bytesPerSample > data.Length)
                        {
                            break;
                        }
                        if (fmt.IsFloat && fmt.BitsPerSample == 32)
                        {
                            mono += BitConverter.ToSingle(data, sampleOffset);
                        }
                        else if (!fmt.IsFloat && fmt.BitsPerSample == 16)
                        {
                            mono += BitConverter.ToInt16(data, sampleOffset) / 32768.0f;
                        }
                        else if (!fmt.IsFloat && fmt.BitsPerSample == 24)
                        {
                            int val = data[sampleOffset] | (data[sampleOffset + 1] << 8) | ((sbyte)data[sampleOffset + 2] << 16);
                            mono += val / 8388608.0f;
                        }
                        else if (!fmt.IsFloat && fmt.BitsPerSample == 32)
                        {
                            mono += BitConverter.ToInt32(data, sampleOffset) / 2147483648.0f;
                        }
                    }

                    if (channels > 0)
                    {
                        mono /= channels;
                    }
                    if (float.IsNaN(mono) || float.IsInfinity(mono))
                    {
                        mono = 0.0f;
                    }

                    _ringBuffer[_ringWritePos] = mono;
                    _ringWritePos = (_ringWritePos + 1) & (FftSize - 1);
                }
                _samplesCollected = Math.Min(FftSize, _samplesCollected + frames);
            }
        }

        private void ComputeFftBands()
        {
            lock (_sync)
            {
                int start = _ringWritePos;
                for (int i = 0; i < FftSize; i++)
                {
                    int idx = (start + i) & (FftSize - 1);
                    _fftReal[i] = _ringBuffer[idx] * _window[i];
                    _fftImag[i] = 0.0;
                }
            }

            RunCooleyTukeyFft(_fftReal, _fftImag);

            int half = FftSize / 2;
            double hzPerBin = _sampleRate / (double)FftSize;
            double[] nextBands = new double[BandCount];

            for (int b = 0; b < BandCount; b++)
            {
                int binStart = Math.Max(1, (int)Math.Floor(_bandFreqEdges[b] / hzPerBin));
                int binEnd = Math.Min(half - 1, Math.Max(binStart, (int)Math.Ceiling(_bandFreqEdges[b + 1] / hzPerBin)));

                double sumSq = 0.0;
                int count = 0;
                for (int k = binStart; k <= binEnd; k++)
                {
                    double re = _fftReal[k];
                    double im = _fftImag[k];
                    double mag = Math.Sqrt(re * re + im * im) / (FftSize * 0.25);
                    sumSq += mag * mag;
                    count++;
                }

                double rms = count > 0 ? Math.Sqrt(sumSq / count) : 0.0;
                // Gentle perceptual tilt so highs remain lively alongside bass
                double tilt = 1.0 + (b * 0.14);
                double db = 20.0 * Math.Log10(Math.Max(1e-5, rms * tilt));
                // Map [-52 dB .. -6 dB] -> [0.06 .. 1.0]
                double norm = (db + 52.0) / 46.0;
                nextBands[b] = Math.Max(0.06, Math.Min(1.0, norm));
            }

            lock (_sync)
            {
                for (int b = 0; b < BandCount; b++)
                {
                    _bands[b] = nextBands[b];
                }
            }
        }

        private static void RunCooleyTukeyFft(double[] real, double[] imag)
        {
            int n = real.Length;
            int j = 0;
            for (int i = 0; i < n; i++)
            {
                if (i < j)
                {
                    double tr = real[i];
                    real[i] = real[j];
                    real[j] = tr;
                    double ti = imag[i];
                    imag[i] = imag[j];
                    imag[j] = ti;
                }
                int m = n >> 1;
                while (m >= 1 && j >= m)
                {
                    j -= m;
                    m >>= 1;
                }
                j += m;
            }

            for (int size = 2; size <= n; size <<= 1)
            {
                int halfSize = size >> 1;
                double angleStep = -2.0 * Math.PI / size;
                double wMulReal = Math.Cos(angleStep);
                double wMulImag = Math.Sin(angleStep);

                for (int start = 0; start < n; start += size)
                {
                    double wReal = 1.0;
                    double wImag = 0.0;
                    for (int k = 0; k < halfSize; k++)
                    {
                        int even = start + k;
                        int odd = even + halfSize;
                        double oddR = (real[odd] * wReal) - (imag[odd] * wImag);
                        double oddI = (real[odd] * wImag) + (imag[odd] * wReal);

                        real[odd] = real[even] - oddR;
                        imag[odd] = imag[even] - oddI;
                        real[even] += oddR;
                        imag[even] += oddI;

                        double nextWR = (wReal * wMulReal) - (wImag * wMulImag);
                        wImag = (wReal * wMulImag) + (wImag * wMulReal);
                        wReal = nextWR;
                    }
                }
            }
        }

        private struct WaveFormatInfo
        {
            public bool IsValid;
            public bool IsFloat;
            public int Channels;
            public int SampleRate;
            public int BlockAlign;
            public int BitsPerSample;
        }

        private static WaveFormatInfo ParseWaveFormat(IntPtr ptr)
        {
            WaveFormatInfo info = new WaveFormatInfo();
            try
            {
                short wFormatTag = Marshal.ReadInt16(ptr, 0);
                short nChannels = Marshal.ReadInt16(ptr, 2);
                int nSamplesPerSec = Marshal.ReadInt32(ptr, 4);
                short nBlockAlign = Marshal.ReadInt16(ptr, 12);
                short wBitsPerSample = Marshal.ReadInt16(ptr, 14);
                short cbSize = Marshal.ReadInt16(ptr, 16);

                bool isFloat = false;
                bool supported = false;

                if (wFormatTag == 3 && wBitsPerSample == 32)
                {
                    isFloat = true;
                    supported = true;
                }
                else if (wFormatTag == 1 && (wBitsPerSample == 16 || wBitsPerSample == 24 || wBitsPerSample == 32))
                {
                    isFloat = false;
                    supported = true;
                }
                else if (wFormatTag == -2 && cbSize >= 22) // WAVE_FORMAT_EXTENSIBLE (0xFFFE)
                {
                    byte[] guidBytes = new byte[16];
                    Marshal.Copy(IntPtr.Add(ptr, 24), guidBytes, 0, 16);
                    Guid subFormat = new Guid(guidBytes);
                    if (subFormat == SubFormatIeeeFloat && wBitsPerSample == 32)
                    {
                        isFloat = true;
                        supported = true;
                    }
                    else if (subFormat == SubFormatPcm && (wBitsPerSample == 16 || wBitsPerSample == 24 || wBitsPerSample == 32))
                    {
                        isFloat = false;
                        supported = true;
                    }
                }

                if (supported && nChannels > 0 && nBlockAlign > 0 && nSamplesPerSec > 0)
                {
                    info.IsValid = true;
                    info.IsFloat = isFloat;
                    info.Channels = nChannels;
                    info.SampleRate = nSamplesPerSec;
                    info.BlockAlign = nBlockAlign;
                    info.BitsPerSample = wBitsPerSample;
                }
            }
            catch (Exception)
            {
            }
            return info;
        }

        private static void ReleaseCom(object comObj)
        {
            if (comObj != null && Marshal.IsComObject(comObj))
            {
                try
                {
                    Marshal.ReleaseComObject(comObj);
                }
                catch (Exception)
                {
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            Stop();
        }

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig]
            int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);

            [PreserveSig]
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig]
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [ComImport]
        [Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioClient
        {
            [PreserveSig]
            int Initialize(int shareMode, int streamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, IntPtr audioSessionGuid);

            [PreserveSig]
            int GetBufferSize(out uint pNumBufferFrames);

            [PreserveSig]
            int GetStreamLatency(out long phnsLatency);

            [PreserveSig]
            int GetCurrentPadding(out uint pNumPaddingFrames);

            [PreserveSig]
            int IsFormatSupported(int shareMode, IntPtr pFormat, out IntPtr ppClosestMatch);

            [PreserveSig]
            int GetMixFormat(out IntPtr ppDeviceFormat);

            [PreserveSig]
            int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);

            [PreserveSig]
            int Start();

            [PreserveSig]
            int Stop();

            [PreserveSig]
            int Reset();

            [PreserveSig]
            int SetEventHandle(IntPtr eventHandle);

            [PreserveSig]
            int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        }

        [ComImport]
        [Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioCaptureClient
        {
            [PreserveSig]
            int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QpcPosition);

            [PreserveSig]
            int ReleaseBuffer(uint numFramesRead);

            [PreserveSig]
            int GetNextPacketSize(out uint pNumFramesInNextPacket);
        }
    }
}
