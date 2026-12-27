using System;
using System.IO;
using System.Media;
using System.Threading.Tasks;

namespace Rorno.Services
{
    public enum UiSoundKind
    {
        Like,
        Unlike,
        Download,
        Delete,
        Tab,
        Achievement,
        Random,
        OpenViewer,
        CloseViewer,
        Preset,
        Toggle,
        Error,
        Star1,
        Star2,
        Star3,
        Star4,
        Star5
    }

    public static class SoundEffectService
    {
        public static bool IsEnabled { get; set; }

        public static void PlayStar(int stars)
        {
            switch (stars)
            {
                case 1:
                    Play(UiSoundKind.Star1);
                    break;
                case 2:
                    Play(UiSoundKind.Star2);
                    break;
                case 3:
                    Play(UiSoundKind.Star3);
                    break;
                case 4:
                    Play(UiSoundKind.Star4);
                    break;
                case 5:
                    Play(UiSoundKind.Star5);
                    break;
                default:
                    Play(UiSoundKind.Toggle);
                    break;
            }
        }

        public static void Play(UiSoundKind kind)
        {
            if (!IsEnabled)
            {
                return;
            }
            Task.Run(() =>
            {
                try
                {
                    byte[] wav = Synthesize(kind);
                    if (wav == null || wav.Length == 0)
                    {
                        return;
                    }
                    using (MemoryStream ms = new MemoryStream(wav))
                    using (SoundPlayer player = new SoundPlayer(ms))
                    {
                        player.PlaySync();
                    }
                }
                catch (Exception)
                {
                }
            });
        }

        private sealed class SynthNote
        {
            public double StartMs;
            public double DurationMs;
            public double StartHz;
            public double EndHz;
            public double Volume;
            public double Harmonic2;
        }

        private static byte[] Synthesize(UiSoundKind kind)
        {
            switch (kind)
            {
                case UiSoundKind.Like:
                    // Joyful rising sparkle chime (E5 -> B5)
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 110, StartHz = 659.25, EndHz = 659.25, Volume = 0.14, Harmonic2 = 0.25 },
                        new SynthNote { StartMs = 58, DurationMs = 180, StartHz = 987.77, EndHz = 1046.5, Volume = 0.16, Harmonic2 = 0.30 }
                    });

                case UiSoundKind.Unlike:
                    // Soft muted descending pop
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 95, StartHz = 520.0, EndHz = 330.0, Volume = 0.10, Harmonic2 = 0.1 }
                    });

                case UiSoundKind.Download:
                    // Crisp major completion arpeggio (C5 -> E5 -> G5)
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 105, StartHz = 523.25, EndHz = 523.25, Volume = 0.12, Harmonic2 = 0.22 },
                        new SynthNote { StartMs = 62, DurationMs = 115, StartHz = 659.25, EndHz = 659.25, Volume = 0.13, Harmonic2 = 0.22 },
                        new SynthNote { StartMs = 124, DurationMs = 230, StartHz = 783.99, EndHz = 783.99, Volume = 0.15, Harmonic2 = 0.32 }
                    });

                case UiSoundKind.Delete:
                    // Clean soft low whoosh-thud
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 120, StartHz = 260.0, EndHz = 115.0, Volume = 0.17, Harmonic2 = 0.18 },
                        new SynthNote { StartMs = 45, DurationMs = 95, StartHz = 175.0, EndHz = 92.0, Volume = 0.11, Harmonic2 = 0.08 }
                    });

                case UiSoundKind.Achievement:
                    // Iconic sparkling 4-note fanfare chord (C5 -> E5 -> G5 -> C6 + warm shimmer)
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 190, StartHz = 523.25, EndHz = 523.25, Volume = 0.15, Harmonic2 = 0.28 },
                        new SynthNote { StartMs = 85, DurationMs = 220, StartHz = 659.25, EndHz = 659.25, Volume = 0.15, Harmonic2 = 0.28 },
                        new SynthNote { StartMs = 170, DurationMs = 260, StartHz = 783.99, EndHz = 783.99, Volume = 0.16, Harmonic2 = 0.30 },
                        new SynthNote { StartMs = 255, DurationMs = 460, StartHz = 1046.50, EndHz = 1046.50, Volume = 0.19, Harmonic2 = 0.38 },
                        new SynthNote { StartMs = 255, DurationMs = 440, StartHz = 1567.98, EndHz = 1567.98, Volume = 0.07, Harmonic2 = 0.15 }
                    });

                case UiSoundKind.Random:
                    // Playful roulette ticks ending in a bright ping
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 42, StartHz = 440.0, EndHz = 460.0, Volume = 0.09, Harmonic2 = 0.1 },
                        new SynthNote { StartMs = 48, DurationMs = 42, StartHz = 554.37, EndHz = 570.0, Volume = 0.10, Harmonic2 = 0.1 },
                        new SynthNote { StartMs = 96, DurationMs = 42, StartHz = 659.25, EndHz = 675.0, Volume = 0.11, Harmonic2 = 0.12 },
                        new SynthNote { StartMs = 148, DurationMs = 190, StartHz = 880.0, EndHz = 932.33, Volume = 0.15, Harmonic2 = 0.28 }
                    });

                case UiSoundKind.OpenViewer:
                    // Airy soft zoom-in pop
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 110, StartHz = 290.0, EndHz = 540.0, Volume = 0.11, Harmonic2 = 0.20 }
                    });

                case UiSoundKind.CloseViewer:
                    // Soft pop-out
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 95, StartHz = 460.0, EndHz = 240.0, Volume = 0.10, Harmonic2 = 0.14 }
                    });

                case UiSoundKind.Preset:
                    // Warm double bell chime
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 110, StartHz = 587.33, EndHz = 587.33, Volume = 0.11, Harmonic2 = 0.26 },
                        new SynthNote { StartMs = 70, DurationMs = 175, StartHz = 880.0, EndHz = 880.0, Volume = 0.13, Harmonic2 = 0.28 }
                    });

                case UiSoundKind.Toggle:
                    // Crisp subtle switch tick
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 48, StartHz = 520.0, EndHz = 620.0, Volume = 0.08, Harmonic2 = 0.16 }
                    });

                case UiSoundKind.Error:
                    // Soft dull double-bump
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 90, StartHz = 220.0, EndHz = 185.0, Volume = 0.13, Harmonic2 = 0.18 },
                        new SynthNote { StartMs = 105, DurationMs = 110, StartHz = 175.0, EndHz = 140.0, Volume = 0.13, Harmonic2 = 0.18 }
                    });

                case UiSoundKind.Star1:
                    return RenderNotes(new[] { new SynthNote { StartMs = 0, DurationMs = 130, StartHz = 523.25, EndHz = 523.25, Volume = 0.12, Harmonic2 = 0.28 } });
                case UiSoundKind.Star2:
                    return RenderNotes(new[] { new SynthNote { StartMs = 0, DurationMs = 140, StartHz = 587.33, EndHz = 587.33, Volume = 0.12, Harmonic2 = 0.28 } });
                case UiSoundKind.Star3:
                    return RenderNotes(new[] { new SynthNote { StartMs = 0, DurationMs = 155, StartHz = 659.25, EndHz = 659.25, Volume = 0.13, Harmonic2 = 0.30 } });
                case UiSoundKind.Star4:
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 110, StartHz = 783.99, EndHz = 783.99, Volume = 0.12, Harmonic2 = 0.26 },
                        new SynthNote { StartMs = 55, DurationMs = 170, StartHz = 987.77, EndHz = 987.77, Volume = 0.13, Harmonic2 = 0.32 }
                    });
                case UiSoundKind.Star5:
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 120, StartHz = 783.99, EndHz = 783.99, Volume = 0.12, Harmonic2 = 0.28 },
                        new SynthNote { StartMs = 55, DurationMs = 140, StartHz = 987.77, EndHz = 987.77, Volume = 0.13, Harmonic2 = 0.30 },
                        new SynthNote { StartMs = 110, DurationMs = 280, StartHz = 1318.51, EndHz = 1318.51, Volume = 0.16, Harmonic2 = 0.38 }
                    });

                case UiSoundKind.Tab:
                default:
                    // Soft silky tactile click-whoosh
                    return RenderNotes(new[]
                    {
                        new SynthNote { StartMs = 0, DurationMs = 52, StartHz = 360.0, EndHz = 510.0, Volume = 0.085, Harmonic2 = 0.18 }
                    });
            }
        }

        private static byte[] RenderNotes(SynthNote[] notes)
        {
            const int sampleRate = 22050;
            double maxEndMs = 20.0;
            for (int n = 0; n < notes.Length; n++)
            {
                double end = notes[n].StartMs + notes[n].DurationMs;
                if (end > maxEndMs)
                {
                    maxEndMs = end;
                }
            }

            int totalSamples = Math.Max(1, (int)((sampleRate * maxEndMs) / 1000.0));
            double[] mix = new double[totalSamples];

            for (int n = 0; n < notes.Length; n++)
            {
                SynthNote note = notes[n];
                int startIdx = Math.Max(0, (int)((sampleRate * note.StartMs) / 1000.0));
                int len = Math.Max(1, (int)((sampleRate * note.DurationMs) / 1000.0));
                double phase = 0.0;

                for (int i = 0; i < len; i++)
                {
                    int idx = startIdx + i;
                    if (idx >= totalSamples)
                    {
                        break;
                    }
                    double t = i / (double)len;
                    double freq = note.StartHz + ((note.EndHz - note.StartHz) * t);
                    phase += (2.0 * Math.PI * freq) / sampleRate;

                    // Fast silky attack (first 8%) + exponential warm decay
                    double attack = t < 0.08 ? (t / 0.08) : 1.0;
                    double decay = Math.Pow(1.0 - t, 1.45);
                    double env = attack * decay;

                    double wave = Math.Sin(phase) + (note.Harmonic2 * Math.Sin(phase * 2.0));
                    mix[idx] += wave * env * note.Volume;
                }
            }

            int dataSize = totalSamples * 2;
            byte[] buffer = new byte[44 + dataSize];
            using (MemoryStream ms = new MemoryStream(buffer))
            using (BinaryWriter writer = new BinaryWriter(ms))
            {
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + dataSize);
                writer.Write(new[] { 'W', 'A', 'V', 'E' });
                writer.Write(new[] { 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write((short)1); // Mono
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(dataSize);

                for (int i = 0; i < totalSamples; i++)
                {
                    double clamped = Math.Max(-0.98, Math.Min(0.98, mix[i]));
                    writer.Write((short)(clamped * 32767.0));
                }
            }
            return buffer;
        }
    }
}
