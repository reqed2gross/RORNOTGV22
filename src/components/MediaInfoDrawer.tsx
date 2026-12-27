import {
  Camera,
  Cpu,
  Download,
  Film,
  HardDrive,
  Heart,
  ListPlus,
  Pin,
  PinOff,
  Star,
  Tag,
  X,
} from 'lucide-react';
import type { MediaColorLabel, MediaPost } from '../types/rorno';
import { COLOR_LABELS } from '../utils/rornoData';
import { detectOrientation } from '../utils/rornoLogic';

interface MediaInfoDrawerProps {
  post: MediaPost;
  isInQueue: boolean;
  onClose: () => void;
  onToggleLike: (id: number) => void;
  onDownload: (id: number) => void;
  onToggleQueue: (id: number) => void;
  onSetRating: (id: number, rating: number) => void;
  onSetColorLabel: (id: number, label: MediaColorLabel) => void;
  onSetNote: (id: number, note: string) => void;
  onTogglePinCache: (id: number) => void;
  onTagClick: (tag: string) => void;
}

export function MediaInfoDrawer({
  post,
  isInQueue,
  onClose,
  onToggleLike,
  onDownload,
  onToggleQueue,
  onSetRating,
  onSetColorLabel,
  onSetNote,
  onTogglePinCache,
  onTagClick,
}: MediaInfoDrawerProps) {
  const tags = post.tags.split(/\s+/).filter(Boolean);
  const orientation = detectOrientation(post.width, post.height);
  const orientationLabel =
    orientation === 'landscape' ? 'Альбомная' : orientation === 'portrait' ? 'Портретная' : 'Квадрат';
  const ratio = post.height > 0 ? (post.width / post.height).toFixed(2) : '—';
  const megapixels = post.width > 0 && post.height > 0 ? ((post.width * post.height) / 1_000_000).toFixed(1) : '—';
  const currentRating = post.userRating ?? 0;
  const currentLabel = post.colorLabel ?? 'none';

  return (
    <aside
      aria-label={`Инспектор медиа #${post.id}`}
      data-testid="media-info-drawer"
      className="rorno-scroll flex h-full w-full max-w-[340px] shrink-0 flex-col overflow-y-auto border-l"
      style={{
        background: 'var(--r-sidebar)',
        borderColor: 'var(--r-border)',
        color: 'var(--r-text)',
      }}
      onClick={(e) => e.stopPropagation()}
    >
      <div
        className="flex shrink-0 items-center justify-between border-b px-4 py-3"
        style={{ borderColor: 'var(--r-border)' }}
      >
        <div className="min-w-0">
          <div className="flex items-center gap-2">
            <span className="font-mono-tabular text-sm font-bold">#{post.id}</span>
            <span
              className="rounded border px-1.5 py-0.5 text-[9.5px] font-bold"
              style={{
                borderColor: 'var(--r-border)',
                background: 'var(--r-elevated)',
                color: 'var(--r-text-secondary)',
              }}
            >
              {post.isVideo ? 'VIDEO' : 'PHOTO'}
            </span>
          </div>
          <div className="truncate text-xs" style={{ color: 'var(--r-text-muted)' }}>
            {post.title}
          </div>
        </div>
        <button
          type="button"
          onClick={onClose}
          aria-label="Закрыть инспектор"
          className="flex h-8 w-8 cursor-pointer items-center justify-center rounded transition-colors hover:bg-[var(--r-hover)]"
          style={{ color: 'var(--r-text-secondary)' }}
        >
          <X className="h-4 w-4" />
        </button>
      </div>

      <div className="space-y-4 p-4 text-xs">
        {/* Preview thumbnail */}
        <div className="overflow-hidden border" style={{ borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius-inner)' }}>
          <img
            src={post.previewUrl}
            alt={post.title}
            className="aspect-[16/10] w-full object-cover"
          />
        </div>

        {/* Quick actions */}
        <div className="grid grid-cols-2 gap-2">
          <button
            type="button"
            onClick={() => onToggleLike(post.id)}
            className="flex h-8 cursor-pointer items-center justify-center gap-1.5 border font-medium transition-colors hover:bg-[var(--r-hover)]"
            style={{
              background: 'var(--r-elevated)',
              borderColor: 'var(--r-border)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          >
            <Heart className="h-3.5 w-3.5" fill={post.isLiked ? '#E11D48' : 'none'} stroke={post.isLiked ? '#E11D48' : 'currentColor'} />
            <span>{post.isLiked ? 'Лайкнуто' : 'Лайк'}</span>
          </button>
          <button
            type="button"
            onClick={() => onDownload(post.id)}
            className="flex h-8 cursor-pointer items-center justify-center gap-1.5 border font-medium transition-colors hover:opacity-90"
            style={{
              background: 'var(--r-accent)',
              borderColor: 'var(--r-accent)',
              color: 'var(--r-accent-text)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          >
            <Download className="h-3.5 w-3.5" />
            <span>{post.isDownloaded ? 'Сохранено' : 'Скачать'}</span>
          </button>
          <button
            type="button"
            onClick={() => onToggleQueue(post.id)}
            className="flex h-8 cursor-pointer items-center justify-center gap-1.5 border font-medium transition-colors hover:bg-[var(--r-hover)]"
            style={{
              background: isInQueue ? 'var(--r-nav-active)' : 'var(--r-elevated)',
              borderColor: isInQueue ? 'var(--r-accent)' : 'var(--r-border)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          >
            <ListPlus className="h-3.5 w-3.5" />
            <span>{isInQueue ? 'В очереди' : 'В очередь'}</span>
          </button>
          <button
            type="button"
            onClick={() => onTogglePinCache(post.id)}
            className="flex h-8 cursor-pointer items-center justify-center gap-1.5 border font-medium transition-colors hover:bg-[var(--r-hover)]"
            style={{
              background: post.isPinnedInCache ? 'var(--r-nav-active)' : 'var(--r-elevated)',
              borderColor: post.isPinnedInCache ? 'var(--r-accent)' : 'var(--r-border)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          >
            {post.isPinnedInCache ? <PinOff className="h-3.5 w-3.5" /> : <Pin className="h-3.5 w-3.5" />}
            <span>{post.isPinnedInCache ? 'В кэше (pin)' : 'Закрепить'}</span>
          </button>
        </div>

        {/* Rating & Color Label */}
        <section className="space-y-3 border-t pt-3.5" style={{ borderColor: 'var(--r-border)' }}>
          <div>
            <div className="mb-1.5 flex items-center justify-between">
              <span className="text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                Личная оценка
              </span>
              <span className="font-mono-tabular text-[11px]" style={{ color: 'var(--r-text-secondary)' }}>
                {currentRating > 0 ? `${currentRating} / 5` : 'Без оценки'}
              </span>
            </div>
            <div className="flex items-center gap-1">
              {[1, 2, 3, 4, 5].map((star) => {
                const filled = star <= currentRating;
                return (
                  <button
                    key={star}
                    type="button"
                    onClick={() => onSetRating(post.id, currentRating === star ? 0 : star)}
                    aria-label={`Поставить оценку ${star}`}
                    className="flex h-8 w-8 cursor-pointer items-center justify-center border transition-transform hover:scale-105"
                    style={{
                      background: 'var(--r-elevated)',
                      borderColor: filled ? '#F59E0B' : 'var(--r-border)',
                      borderRadius: 'var(--r-radius-inner)',
                    }}
                  >
                    <Star className="h-4 w-4" fill={filled ? '#F59E0B' : 'none'} stroke={filled ? '#F59E0B' : 'var(--r-text-muted)'} />
                  </button>
                );
              })}
            </div>
          </div>

          <div>
            <div className="mb-1.5 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
              Цветовая метка
            </div>
            <div className="flex flex-wrap gap-1.5">
              {COLOR_LABELS.map((lbl) => {
                const active = currentLabel === lbl.id;
                return (
                  <button
                    key={lbl.id}
                    type="button"
                    onClick={() => onSetColorLabel(post.id, lbl.id)}
                    className="inline-flex cursor-pointer items-center gap-1.5 border px-2 py-1 text-[11px] transition-colors"
                    style={{
                      background: active ? 'var(--r-nav-active)' : 'var(--r-elevated)',
                      borderColor: active ? 'var(--r-accent)' : 'var(--r-border)',
                      borderRadius: '6px',
                    }}
                  >
                    <span
                      className="h-2.5 w-2.5 rounded-full border border-white/20"
                      style={{ background: lbl.id === 'none' ? 'transparent' : lbl.hex }}
                    />
                    <span>{lbl.label}</span>
                  </button>
                );
              })}
            </div>
          </div>

          <div>
            <label
              htmlFor={`note-${post.id}`}
              className="mb-1.5 block text-[10.5px] font-semibold uppercase tracking-[0.06em]"
              style={{ color: 'var(--r-text-muted)' }}
            >
              Заметка / комментарий
            </label>
            <textarea
              id={`note-${post.id}`}
              rows={2}
              value={post.note ?? ''}
              onChange={(e) => onSetNote(post.id, e.target.value)}
              placeholder="Добавьте личную заметку к файлу..."
              className="w-full resize-none border px-2.5 py-2 text-xs outline-none focus:border-[var(--r-accent)]"
              style={{
                background: 'var(--r-input)',
                borderColor: 'var(--r-border)',
                color: 'var(--r-text)',
                borderRadius: 'var(--r-radius-inner)',
              }}
            />
          </div>
        </section>

        {/* Technical Metadata Inspector */}
        <section className="space-y-2 border-t pt-3.5" style={{ borderColor: 'var(--r-border)' }}>
          <div className="flex items-center gap-1.5 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
            <Cpu className="h-3.5 w-3.5" />
            <span>Инспектор метаданных</span>
          </div>
          <div className="divide-y border" style={{ borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius-inner)', background: 'var(--r-surface)' }}>
            <MetaRow label="Автор" value={post.owner} />
            <MetaRow label="Разрешение" value={`${post.width} × ${post.height} (${megapixels} МП)`} mono />
            <MetaRow label="Ориентация" value={`${orientationLabel} (${ratio}:1)`} />
            <MetaRow label="Размер файла" value={`${post.fileSizeMb.toFixed(1)} МБ`} mono />
            <MetaRow label="Кодек / Формат" value={post.codec ?? (post.isVideo ? 'H.264 / AAC' : 'JPEG')} mono />
            {post.isVideo && <MetaRow label="FPS / Битрейт" value={`${post.fps ?? 30} fps · ${post.bitrateMbps ?? 8.5} Мбит/с`} mono />}
            {!post.isVideo && post.cameraModel && <MetaRow icon={<Camera className="h-3 w-3" />} label="EXIF / Камера" value={post.cameraModel} />}
            <MetaRow icon={<Film className="h-3 w-3" />} label="Цвет. пространство" value={post.colorSpace ?? 'sRGB'} mono />
            <MetaRow label="Рейтинг поста" value={`${post.score} · ${post.rating}`} mono />
            <MetaRow label="Дата" value={post.createdAtText} mono />
            <MetaRow icon={<HardDrive className="h-3 w-3" />} label="Путь" value={post.localPath || 'Только в кэше'} mono />
          </div>
        </section>

        {/* Clickable tags */}
        <section className="space-y-2 border-t pt-3.5" style={{ borderColor: 'var(--r-border)' }}>
          <div className="flex items-center gap-1.5 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
            <Tag className="h-3.5 w-3.5" />
            <span>Теги (клик — фильтр)</span>
          </div>
          <div className="flex flex-wrap gap-1.5">
            {tags.map((tag) => (
              <button
                key={tag}
                type="button"
                onClick={() => onTagClick(tag)}
                className="cursor-pointer border px-2 py-1 text-[11px] transition-colors hover:border-[var(--r-accent)] hover:text-[var(--r-accent)]"
                style={{
                  background: 'var(--r-elevated)',
                  borderColor: 'var(--r-border)',
                  borderRadius: '5px',
                }}
              >
                #{tag}
              </button>
            ))}
          </div>
        </section>
      </div>
    </aside>
  );
}

function MetaRow({
  label,
  value,
  mono,
  icon,
}: {
  label: string;
  value: string;
  mono?: boolean;
  icon?: React.ReactNode;
}) {
  return (
    <div className="flex items-start justify-between gap-3 px-2.5 py-2" style={{ borderColor: 'var(--r-border)' }}>
      <span className="inline-flex shrink-0 items-center gap-1 text-[11px]" style={{ color: 'var(--r-text-muted)' }}>
        {icon}
        {label}
      </span>
      <span
        className={`text-right text-[11px] break-all ${mono ? 'font-mono-tabular' : ''}`}
        style={{ color: 'var(--r-text-secondary)' }}
      >
        {value}
      </span>
    </div>
  );
}
