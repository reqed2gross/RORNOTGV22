import { useEffect, useState } from 'react';
import {
  ChevronLeft,
  ChevronRight,
  Download,
  Heart,
  Image as ImageIcon,
  Info,
  ListPlus,
  Maximize2,
  Minimize2,
  Pause,
  PictureInPicture2,
  Play,
  Repeat,
  RotateCw,
  SkipBack,
  SkipForward,
  Volume2,
  VolumeX,
  X,
  ZoomIn,
  ZoomOut,
} from 'lucide-react';
import type { MediaColorLabel, MediaPost } from '../types/rorno';
import { MediaInfoDrawer } from './MediaInfoDrawer';

interface MediaViewerModalProps {
  posts: MediaPost[];
  activeIndex: number;
  initialShowInfo?: boolean;
  queueIds: number[];
  onIndexChange: (nextIndex: number) => void;
  onClose: () => void;
  onToggleLike: (id: number) => void;
  onDownload: (id: number) => void;
  onToggleQueue: (id: number) => void;
  onSetRating: (id: number, rating: number) => void;
  onSetColorLabel: (id: number, label: MediaColorLabel) => void;
  onSetNote: (id: number, note: string) => void;
  onTogglePinCache: (id: number) => void;
  onTagClick: (tag: string) => void;
  onOpenPip: (post: MediaPost) => void;
}

const SPEED_OPTIONS = [0.5, 1, 1.5, 2] as const;

export function MediaViewerModal({
  posts,
  activeIndex,
  initialShowInfo = false,
  queueIds,
  onIndexChange,
  onClose,
  onToggleLike,
  onDownload,
  onToggleQueue,
  onSetRating,
  onSetColorLabel,
  onSetNote,
  onTogglePinCache,
  onTagClick,
  onOpenPip,
}: MediaViewerModalProps) {
  const post = posts[activeIndex] ?? null;
  const [zoomed, setZoomed] = useState(false);
  const [rotation, setRotation] = useState(0);
  const [isPlaying, setIsPlaying] = useState(true);
  const [isMuted, setIsMuted] = useState(false);
  const [loopEnabled, setLoopEnabled] = useState(true);
  const [speed, setSpeed] = useState<number>(1);
  const [progress, setProgress] = useState(0);
  const [imgFailed, setImgFailed] = useState(false);
  const [browserFullscreen, setBrowserFullscreen] = useState(false);
  const [showInfo, setShowInfo] = useState(initialShowInfo);
  const [brightness, setBrightness] = useState(100);

  useEffect(() => {
    setZoomed(false);
    setRotation(0);
    setBrightness(100);
    setImgFailed(false);
    setProgress(0);
    setIsPlaying(true);
  }, [post?.id]);

  useEffect(() => {
    if (!post?.isVideo || !isPlaying) return;
    const id = window.setInterval(() => {
      setProgress((prev) => {
        const next = prev + 1.25 * speed;
        if (next >= 100) {
          if (loopEnabled) return 0;
          setIsPlaying(false);
          return 100;
        }
        return next;
      });
    }, 150);
    return () => window.clearInterval(id);
  }, [post?.isVideo, isPlaying, speed, loopEnabled]);

  useEffect(() => {
    const onFullscreenChange = () => setBrowserFullscreen(Boolean(document.fullscreenElement));
    document.addEventListener('fullscreenchange', onFullscreenChange);
    return () => document.removeEventListener('fullscreenchange', onFullscreenChange);
  }, []);

  useEffect(() => {
    const prevOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    return () => {
      document.body.style.overflow = prevOverflow;
    };
  }, []);

  if (!post) return null;

  const isInQueue = queueIds.includes(post.id);
  const canNavigate = posts.length > 1;
  const goPrev = () => {
    if (!canNavigate) return;
    onIndexChange((activeIndex - 1 + posts.length) % posts.length);
  };
  const goNext = () => {
    if (!canNavigate) return;
    onIndexChange((activeIndex + 1) % posts.length);
  };

  const stepFrame = (deltaPercent: number) => {
    setIsPlaying(false);
    setProgress((p) => Math.max(0, Math.min(100, p + deltaPercent)));
  };

  const toggleBrowserFullscreen = async () => {
    try {
      if (!document.fullscreenElement) await document.documentElement.requestFullscreen();
      else await document.exitFullscreen();
    } catch {
      // Ignore fullscreen restrictions
    }
  };

  const formatTime = (percent: number) => {
    const totalSec = 12;
    const current = Math.round((percent / 100) * totalSec);
    return `0:${String(current).padStart(2, '0')} / 0:${String(totalSec).padStart(2, '0')}`;
  };

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label={`Просмотр #${post.id} ${post.title}`}
      data-testid="media-viewer-modal"
      className="fixed inset-0 z-[70] flex bg-black/94 text-[#F4F4F6] backdrop-blur-sm"
      onClick={onClose}
    >
      <div className="flex min-w-0 flex-1 flex-col">
        {/* Top HUD */}
        <div
          className="flex shrink-0 items-center justify-between gap-3 border-b border-white/10 bg-black/65 px-4 py-2.5 md:px-6"
          onClick={(e) => e.stopPropagation()}
        >
          <div className="flex min-w-0 items-center gap-2.5">
            <span className="inline-flex shrink-0 items-center gap-1 rounded border border-white/20 bg-white/10 px-2 py-0.5 text-[10.5px] font-bold tracking-wide">
              {post.isVideo && <Play className="h-2.5 w-2.5 fill-current" />}
              {post.isVideo ? 'VIDEO' : 'PHOTO'}
            </span>
            <span className="font-mono-tabular shrink-0 text-sm font-semibold">#{post.id}</span>
            <span className="truncate text-xs text-white/70">
              {post.owner} · {post.width}×{post.height}
            </span>
            <span className="font-mono-tabular shrink-0 text-xs text-white/50">
              {activeIndex + 1} / {posts.length}
            </span>
          </div>

          <div className="flex shrink-0 items-center gap-1.5">
            <button
              type="button"
              onClick={() => setRotation((r) => (r + 90) % 360)}
              title="Повернуть на 90°"
              className="flex h-9 w-9 cursor-pointer items-center justify-center rounded-md border border-white/15 bg-white/5 text-white/90 hover:bg-white/15"
            >
              <RotateCw className="h-4 w-4" />
            </button>
            {!post.isVideo && (
              <button
                type="button"
                onClick={() => setZoomed((z) => !z)}
                title={zoomed ? 'Вписать' : 'Увеличить'}
                className="flex h-9 w-9 cursor-pointer items-center justify-center rounded-md border border-white/15 bg-white/5 text-white/90 hover:bg-white/15"
              >
                {zoomed ? <ZoomOut className="h-4 w-4" /> : <ZoomIn className="h-4 w-4" />}
              </button>
            )}
            <button
              type="button"
              onClick={() => onOpenPip(post)}
              title="Открыть в Smart PiP"
              className="hidden h-9 w-9 cursor-pointer items-center justify-center rounded-md border border-white/15 bg-white/5 text-white/90 hover:bg-white/15 sm:flex"
            >
              <PictureInPicture2 className="h-4 w-4" />
            </button>
            <button
              type="button"
              onClick={() => setShowInfo((s) => !s)}
              title="Инспектор метаданных (I)"
              className={`flex h-9 cursor-pointer items-center gap-1.5 rounded-md border px-2.5 text-xs font-medium transition-colors ${
                showInfo
                  ? 'border-[#FF6B00] bg-[#FF6B00]/20 text-white'
                  : 'border-white/15 bg-white/5 text-white/90 hover:bg-white/15'
              }`}
            >
              <Info className="h-4 w-4" />
              <span className="hidden md:inline">Инфо</span>
            </button>
            <button
              type="button"
              onClick={() => onToggleQueue(post.id)}
              title={isInQueue ? 'Убрать из очереди (Q)' : 'Добавить в очередь (Q)'}
              className={`flex h-9 w-9 cursor-pointer items-center justify-center rounded-md border transition-colors ${
                isInQueue
                  ? 'border-[#38BDF8] bg-[#38BDF8]/20 text-[#38BDF8]'
                  : 'border-white/15 bg-white/5 text-white/90 hover:bg-white/15'
              }`}
            >
              <ListPlus className="h-4 w-4" />
            </button>
            <button
              type="button"
              onClick={toggleBrowserFullscreen}
              title={browserFullscreen ? 'Свернуть из полноэкранного' : 'На весь монитор'}
              className="hidden h-9 w-9 cursor-pointer items-center justify-center rounded-md border border-white/15 bg-white/5 text-white/90 hover:bg-white/15 sm:flex"
            >
              {browserFullscreen ? <Minimize2 className="h-4 w-4" /> : <Maximize2 className="h-4 w-4" />}
            </button>
            <button
              type="button"
              onClick={() => onToggleLike(post.id)}
              className="flex h-9 cursor-pointer items-center gap-1.5 rounded-md border border-white/15 bg-white/5 px-2.5 text-xs font-medium text-white/90 hover:bg-white/15"
            >
              <Heart className="h-4 w-4" fill={post.isLiked ? '#E11D48' : 'none'} stroke={post.isLiked ? '#E11D48' : '#F4F4F6'} />
            </button>
            <button
              type="button"
              onClick={() => onDownload(post.id)}
              className="flex h-9 cursor-pointer items-center gap-1.5 rounded-md border border-white/15 bg-white/5 px-2.5 text-xs font-medium text-white/90 hover:bg-white/15"
            >
              <Download className="h-4 w-4" />
            </button>
            <button
              type="button"
              onClick={onClose}
              aria-label="Закрыть просмотр"
              className="ml-1 flex h-9 w-9 cursor-pointer items-center justify-center rounded-md border border-white/15 bg-white/10 text-white hover:border-[#E11D48] hover:bg-[#E11D48]"
            >
              <X className="h-4 w-4" />
            </button>
          </div>
        </div>

        {/* Main Viewport */}
        <div className="relative flex min-h-0 flex-1 items-center justify-center overflow-auto p-3 md:p-6">
          {canNavigate && (
            <button
              type="button"
              onClick={(e) => {
                e.stopPropagation();
                goPrev();
              }}
              aria-label="Предыдущий пост"
              className="absolute top-1/2 left-3 z-10 flex h-11 w-11 -translate-y-1/2 cursor-pointer items-center justify-center rounded-full border border-white/20 bg-black/65 text-white hover:bg-white/20 md:left-5"
            >
              <ChevronLeft className="h-5 w-5" />
            </button>
          )}

          <div
            className={`relative flex max-h-full max-w-full items-center justify-center ${
              zoomed ? 'cursor-zoom-out' : !post.isVideo ? 'cursor-zoom-in' : ''
            }`}
            onClick={(e) => {
              e.stopPropagation();
              if (!post.isVideo) setZoomed((z) => !z);
              else setIsPlaying((p) => !p);
            }}
          >
            {!imgFailed ? (
              <img
                src={post.previewUrl}
                alt={post.title}
                referrerPolicy="no-referrer"
                onError={() => setImgFailed(true)}
                className={`rounded-md object-contain shadow-2xl transition-transform duration-200 ${
                  zoomed ? 'max-h-none max-w-none' : 'max-h-[calc(100vh-148px)] max-w-full'
                }`}
                style={{
                  transform: `rotate(${rotation}deg) scale(${zoomed ? 1.5 : 1})`,
                  filter: `brightness(${brightness}%)`,
                }}
                data-testid="media-viewer-image"
              />
            ) : (
              <div className="flex h-[50vh] w-[60vw] flex-col items-center justify-center gap-3 rounded-lg border border-white/10 bg-[#141418] text-white/60">
                {post.isVideo ? <Play className="h-10 w-10" /> : <ImageIcon className="h-10 w-10" />}
                <span className="text-sm">{post.title}</span>
              </div>
            )}

            {post.isVideo && !isPlaying && (
              <div className="pointer-events-none absolute inset-0 flex items-center justify-center">
                <span className="flex h-16 w-16 items-center justify-center rounded-full border border-white/30 bg-black/70 text-white shadow-xl">
                  <Play className="ml-0.5 h-7 w-7 fill-current" />
                </span>
              </div>
            )}
          </div>

          {canNavigate && (
            <button
              type="button"
              onClick={(e) => {
                e.stopPropagation();
                goNext();
              }}
              aria-label="Следующий пост"
              className="absolute top-1/2 right-3 z-10 flex h-11 w-11 -translate-y-1/2 cursor-pointer items-center justify-center rounded-full border border-white/20 bg-black/65 text-white hover:bg-white/20 md:right-5"
            >
              <ChevronRight className="h-5 w-5" />
            </button>
          )}
        </div>

        {/* Bottom Controls Bar */}
        <div
          className="flex shrink-0 flex-wrap items-center justify-between gap-3 border-t border-white/10 bg-black/70 px-4 py-2.5 md:px-6"
          onClick={(e) => e.stopPropagation()}
        >
          {post.isVideo ? (
            <div className="flex w-full flex-wrap items-center gap-2.5">
              <button
                type="button"
                onClick={() => stepFrame(-4)}
                title="Кадр назад (-1f)"
                className="flex h-8 w-8 cursor-pointer items-center justify-center rounded-md border border-white/15 bg-white/5 text-white/90 hover:bg-white/15"
              >
                <SkipBack className="h-3.5 w-3.5" />
              </button>
              <button
                type="button"
                onClick={() => setIsPlaying((p) => !p)}
                aria-label={isPlaying ? 'Пауза' : 'Воспроизвести'}
                className="flex h-8 w-8 shrink-0 cursor-pointer items-center justify-center rounded-full bg-[#E11D48] text-white"
              >
                {isPlaying ? <Pause className="h-4 w-4" /> : <Play className="ml-0.5 h-4 w-4 fill-current" />}
              </button>
              <button
                type="button"
                onClick={() => stepFrame(4)}
                title="Кадр вперёд (+1f)"
                className="flex h-8 w-8 cursor-pointer items-center justify-center rounded-md border border-white/15 bg-white/5 text-white/90 hover:bg-white/15"
              >
                <SkipForward className="h-3.5 w-3.5" />
              </button>
              <input
                type="range"
                min={0}
                max={100}
                step={0.5}
                value={progress}
                onChange={(e) => setProgress(Number(e.target.value))}
                aria-label="Позиция воспроизведения"
                className="rorno-slider min-w-[140px] flex-1"
              />
              <span className="font-mono-tabular shrink-0 text-[11px] text-white/70">
                {formatTime(progress)}
              </span>
              <select
                aria-label="Скорость воспроизведения"
                value={String(speed)}
                onChange={(e) => setSpeed(Number(e.target.value))}
                className="font-mono-tabular h-8 cursor-pointer rounded-md border border-white/15 bg-black/80 px-2 text-[11px] text-white"
              >
                {SPEED_OPTIONS.map((s) => (
                  <option key={s} value={s}>
                    {s}×
                  </option>
                ))}
              </select>
              <button
                type="button"
                onClick={() => setLoopEnabled((v) => !v)}
                title={loopEnabled ? 'Повтор вкл' : 'Повтор выкл'}
                className={`flex h-8 w-8 cursor-pointer items-center justify-center rounded-md border ${
                  loopEnabled ? 'border-[#FF6B00] bg-[#FF6B00]/20 text-[#FF8533]' : 'border-white/15 bg-white/5 text-white/70'
                }`}
              >
                <Repeat className="h-3.5 w-3.5" />
              </button>
              <button
                type="button"
                onClick={() => setIsMuted((m) => !m)}
                className="flex h-8 w-8 cursor-pointer items-center justify-center rounded-md border border-white/15 bg-white/5 text-white/90 hover:bg-white/15"
              >
                {isMuted ? <VolumeX className="h-4 w-4" /> : <Volume2 className="h-4 w-4" />}
              </button>
            </div>
          ) : (
            <div className="flex w-full flex-wrap items-center justify-between gap-3 text-xs text-white/60">
              <span className="truncate">
                <span className="font-medium text-white/90">{post.title}</span>
                {post.tags ? ` — ${post.tags}` : ''}
              </span>
              <div className="flex items-center gap-3">
                <label className="flex items-center gap-2 text-[11px] text-white/70">
                  <span>Яркость</span>
                  <input
                    type="range"
                    min={50}
                    max={150}
                    value={brightness}
                    onChange={(e) => setBrightness(Number(e.target.value))}
                    className="rorno-slider w-20"
                  />
                  <span className="font-mono-tabular w-8 text-right">{brightness}%</span>
                </label>
                <span className="font-mono-tabular hidden text-[11px] text-white/50 lg:inline">
                  ←/→ · I инфо · Q очередь · Esc выход
                </span>
              </div>
            </div>
          )}
        </div>
      </div>

      {/* Side Metadata Inspector inside viewer */}
      {showInfo && (
        <MediaInfoDrawer
          post={post}
          isInQueue={isInQueue}
          onClose={() => setShowInfo(false)}
          onToggleLike={onToggleLike}
          onDownload={onDownload}
          onToggleQueue={onToggleQueue}
          onSetRating={onSetRating}
          onSetColorLabel={onSetColorLabel}
          onSetNote={onSetNote}
          onTogglePinCache={onTogglePinCache}
          onTagClick={(tag) => {
            onTagClick(tag);
            onClose();
          }}
        />
      )}
    </div>
  );
}
