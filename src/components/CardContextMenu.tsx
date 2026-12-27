import { useEffect, useRef } from 'react';
import {
  Copy,
  Download,
  Heart,
  Info,
  ListPlus,
  Maximize2,
  Pin,
  PinOff,
  Star,
  Tag,
} from 'lucide-react';
import type { MediaColorLabel, MediaPost } from '../types/rorno';
import { COLOR_LABELS } from '../utils/rornoData';

interface CardContextMenuProps {
  post: MediaPost;
  x: number;
  y: number;
  isInQueue: boolean;
  onClose: () => void;
  onOpenViewer: (post: MediaPost) => void;
  onToggleLike: (id: number) => void;
  onDownload: (id: number) => void;
  onToggleQueue: (id: number) => void;
  onOpenInfo: (post: MediaPost) => void;
  onSetRating: (id: number, rating: number) => void;
  onSetColorLabel: (id: number, label: MediaColorLabel) => void;
  onTogglePinCache: (id: number) => void;
  onCopyText: (text: string, label: string) => void;
}

export function CardContextMenu({
  post,
  x,
  y,
  isInQueue,
  onClose,
  onOpenViewer,
  onToggleLike,
  onDownload,
  onToggleQueue,
  onOpenInfo,
  onSetRating,
  onSetColorLabel,
  onTogglePinCache,
  onCopyText,
}: CardContextMenuProps) {
  const menuRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    const onPointerDown = (e: MouseEvent) => {
      if (menuRef.current && !menuRef.current.contains(e.target as Node)) {
        onClose();
      }
    };
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('mousedown', onPointerDown);
    window.addEventListener('keydown', onKeyDown);
    return () => {
      window.removeEventListener('mousedown', onPointerDown);
      window.removeEventListener('keydown', onKeyDown);
    };
  }, [onClose]);

  const menuW = 248;
  const menuH = 408;
  const left = Math.max(8, Math.min(x, window.innerWidth - menuW - 8));
  const top = Math.max(8, Math.min(y, window.innerHeight - menuH - 8));

  const currentRating = post.userRating ?? 0;
  const currentLabel = post.colorLabel ?? 'none';

  return (
    <div
      ref={menuRef}
      role="menu"
      aria-label={`Меню поста #${post.id}`}
      data-testid="card-context-menu"
      className="rorno-view-enter fixed z-[80] w-[248px] overflow-hidden border py-1.5 text-xs"
      style={{
        left,
        top,
        background: 'var(--r-elevated)',
        borderColor: 'var(--r-border)',
        color: 'var(--r-text)',
        borderRadius: 'var(--r-radius)',
        boxShadow: 'var(--r-shadow)',
      }}
      onClick={(e) => e.stopPropagation()}
    >
      <div
        className="flex items-center justify-between border-b px-3 py-1.5"
        style={{ borderColor: 'var(--r-border)' }}
      >
        <span className="font-mono-tabular font-semibold">#{post.id}</span>
        <span className="truncate pl-2 text-[10.5px]" style={{ color: 'var(--r-text-muted)' }}>
          {post.title}
        </span>
      </div>

      <div className="py-1">
        <MenuBtn icon={<Maximize2 className="h-3.5 w-3.5" />} label="Открыть просмотр" onClick={() => { onOpenViewer(post); onClose(); }} />
        <MenuBtn icon={<Info className="h-3.5 w-3.5" />} label="Инспектор метаданных" hint="I" onClick={() => { onOpenInfo(post); onClose(); }} />
        <MenuBtn
          icon={<Heart className="h-3.5 w-3.5" fill={post.isLiked ? '#E11D48' : 'none'} stroke={post.isLiked ? '#E11D48' : 'currentColor'} />}
          label={post.isLiked ? 'Убрать из избранного' : 'В избранное'}
          hint="L"
          onClick={() => { onToggleLike(post.id); onClose(); }}
        />
        <MenuBtn
          icon={<ListPlus className="h-3.5 w-3.5" />}
          label={isInQueue ? 'Убрать из очереди' : 'В очередь просмотра'}
          hint="Q"
          onClick={() => { onToggleQueue(post.id); onClose(); }}
        />
        <MenuBtn
          icon={<Download className="h-3.5 w-3.5" />}
          label={post.isDownloaded ? 'Сохранить ещё раз' : 'Скачать'}
          hint="D"
          onClick={() => { onDownload(post.id); onClose(); }}
        />
        <MenuBtn
          icon={post.isPinnedInCache ? <PinOff className="h-3.5 w-3.5" /> : <Pin className="h-3.5 w-3.5" />}
          label={post.isPinnedInCache ? 'Открепить из кэша' : 'Закрепить в кэше'}
          onClick={() => { onTogglePinCache(post.id); onClose(); }}
        />
      </div>

      <div className="border-t px-3 py-2" style={{ borderColor: 'var(--r-border)' }}>
        <div className="mb-1.5 text-[10px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
          Оценка
        </div>
        <div className="flex items-center gap-1">
          {[1, 2, 3, 4, 5].map((star) => {
            const filled = star <= currentRating;
            return (
              <button
                key={star}
                type="button"
                onClick={() => {
                  onSetRating(post.id, currentRating === star ? 0 : star);
                  onClose();
                }}
                aria-label={`Оценить ${star} из 5`}
                className="flex h-7 w-7 cursor-pointer items-center justify-center rounded transition-transform hover:scale-110 hover:bg-[var(--r-hover)]"
              >
                <Star
                  className="h-3.5 w-3.5"
                  fill={filled ? '#F59E0B' : 'none'}
                  stroke={filled ? '#F59E0B' : 'var(--r-text-muted)'}
                />
              </button>
            );
          })}
          {currentRating > 0 && (
            <button
              type="button"
              onClick={() => {
                onSetRating(post.id, 0);
                onClose();
              }}
              className="ml-auto cursor-pointer text-[10.5px] hover:underline"
              style={{ color: 'var(--r-text-muted)' }}
            >
              Сброс
            </button>
          )}
        </div>
      </div>

      <div className="border-t px-3 py-2" style={{ borderColor: 'var(--r-border)' }}>
        <div className="mb-1.5 text-[10px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
          Цветовая метка
        </div>
        <div className="flex items-center gap-1.5">
          {COLOR_LABELS.map((lbl) => {
            const active = currentLabel === lbl.id;
            return (
              <button
                key={lbl.id}
                type="button"
                title={lbl.label}
                aria-label={`Метка: ${lbl.label}`}
                onClick={() => {
                  onSetColorLabel(post.id, lbl.id);
                  onClose();
                }}
                className="flex h-6 w-6 cursor-pointer items-center justify-center rounded-full border transition-transform hover:scale-110"
                style={{
                  borderColor: active ? 'var(--r-text)' : 'var(--r-border)',
                  background: lbl.id === 'none' ? 'var(--r-input)' : lbl.hex,
                }}
              >
                {lbl.id === 'none' && <span className="text-[10px]" style={{ color: 'var(--r-text-muted)' }}>×</span>}
              </button>
            );
          })}
        </div>
      </div>

      <div className="border-t py-1" style={{ borderColor: 'var(--r-border)' }}>
        <MenuBtn
          icon={<Tag className="h-3.5 w-3.5" />}
          label="Копировать теги"
          onClick={() => { onCopyText(post.tags, 'Теги скопированы'); onClose(); }}
        />
        <MenuBtn
          icon={<Copy className="h-3.5 w-3.5" />}
          label={`Копировать ID (#${post.id})`}
          onClick={() => { onCopyText(String(post.id), `ID #${post.id} скопирован`); onClose(); }}
        />
      </div>
    </div>
  );
}

function MenuBtn({
  icon,
  label,
  hint,
  onClick,
}: {
  icon: React.ReactNode;
  label: string;
  hint?: string;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      role="menuitem"
      onClick={onClick}
      className="flex w-full cursor-pointer items-center justify-between gap-2 px-3 py-1.5 text-left transition-colors hover:bg-[var(--r-hover)]"
    >
      <span className="flex items-center gap-2.5 truncate">
        <span style={{ color: 'var(--r-text-secondary)' }}>{icon}</span>
        <span className="truncate">{label}</span>
      </span>
      {hint && (
        <kbd className="font-mono-tabular text-[10px]" style={{ color: 'var(--r-text-muted)' }}>
          {hint}
        </kbd>
      )}
    </button>
  );
}
