import { ArrowDown, ArrowUp, ListVideo, Play, Trash2, X } from 'lucide-react';
import type { MediaPost } from '../types/rorno';

interface WatchQueueDrawerProps {
  posts: MediaPost[];
  onPlayQueue: () => void;
  onMoveItem: (id: number, direction: -1 | 1) => void;
  onRemoveItem: (id: number) => void;
  onClear: () => void;
  onClose: () => void;
}

export function WatchQueueDrawer({
  posts,
  onPlayQueue,
  onMoveItem,
  onRemoveItem,
  onClear,
  onClose,
}: WatchQueueDrawerProps) {
  return (
    <div
      role="dialog"
      aria-label="Очередь просмотра"
      data-testid="watch-queue-popover"
      className="rorno-view-enter absolute top-11 right-12 z-[60] flex w-[320px] max-w-[calc(100vw-24px)] flex-col overflow-hidden border"
      style={{
        background: 'var(--r-surface)',
        borderColor: 'var(--r-border)',
        borderRadius: 'var(--r-radius)',
        boxShadow: 'var(--r-shadow)',
        maxHeight: '440px',
      }}
      onClick={(e) => e.stopPropagation()}
    >
      <div className="flex items-center justify-between border-b px-3.5 py-2.5" style={{ borderColor: 'var(--r-border)' }}>
        <div className="flex items-center gap-2">
          <ListVideo className="h-3.5 w-3.5" style={{ color: 'var(--r-accent)' }} />
          <span className="text-xs font-bold">Очередь просмотра</span>
          <span className="font-mono-tabular text-[11px]" style={{ color: 'var(--r-text-muted)' }}>
            ({posts.length})
          </span>
        </div>
        <div className="flex items-center gap-1">
          {posts.length > 0 && (
            <button
              type="button"
              onClick={onClear}
              title="Очистить очередь"
              className="flex h-7 w-7 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)]"
              style={{ color: 'var(--r-text-secondary)' }}
            >
              <Trash2 className="h-3.5 w-3.5" />
            </button>
          )}
          <button
            type="button"
            onClick={onClose}
            aria-label="Закрыть очередь"
            className="flex h-7 w-7 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)]"
            style={{ color: 'var(--r-text-secondary)' }}
          >
            <X className="h-3.5 w-3.5" />
          </button>
        </div>
      </div>

      <div className="rorno-scroll flex-1 overflow-y-auto">
        {posts.length === 0 ? (
          <div className="px-4 py-8 text-center text-xs" style={{ color: 'var(--r-text-muted)' }}>
            Очередь пуста. Нажмите ПКМ на карточке или клавишу Q, чтобы добавить медиа.
          </div>
        ) : (
          posts.map((post, idx) => (
            <div
              key={post.id}
              className="flex items-center gap-2.5 border-b px-3 py-2 text-xs last:border-b-0"
              style={{ borderColor: 'var(--r-border)' }}
            >
              <img
                src={post.previewUrl}
                alt={post.title}
                className="h-9 w-12 shrink-0 rounded object-cover"
              />
              <div className="min-w-0 flex-1">
                <div className="truncate font-semibold">{post.title}</div>
                <div className="font-mono-tabular text-[10.5px]" style={{ color: 'var(--r-text-muted)' }}>
                  #{post.id} · {post.isVideo ? 'VIDEO' : 'PHOTO'}
                </div>
              </div>
              <div className="flex shrink-0 items-center gap-0.5">
                <button
                  type="button"
                  disabled={idx === 0}
                  onClick={() => onMoveItem(post.id, -1)}
                  aria-label="Выше"
                  className="flex h-6 w-6 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)] disabled:opacity-30"
                >
                  <ArrowUp className="h-3 w-3" />
                </button>
                <button
                  type="button"
                  disabled={idx === posts.length - 1}
                  onClick={() => onMoveItem(post.id, 1)}
                  aria-label="Ниже"
                  className="flex h-6 w-6 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)] disabled:opacity-30"
                >
                  <ArrowDown className="h-3 w-3" />
                </button>
                <button
                  type="button"
                  onClick={() => onRemoveItem(post.id)}
                  aria-label="Удалить из очереди"
                  className="flex h-6 w-6 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)] hover:text-[#EF4444]"
                >
                  <X className="h-3 w-3" />
                </button>
              </div>
            </div>
          ))
        )}
      </div>

      {posts.length > 0 && (
        <div className="border-t p-2.5" style={{ borderColor: 'var(--r-border)' }}>
          <button
            type="button"
            onClick={() => {
              onPlayQueue();
              onClose();
            }}
            className="flex h-8 w-full cursor-pointer items-center justify-center gap-1.5 text-xs font-semibold transition-opacity hover:opacity-90"
            style={{
              background: 'var(--r-accent)',
              color: 'var(--r-accent-text)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          >
            <Play className="h-3.5 w-3.5 fill-current" />
            <span>Смотреть очередь ({posts.length})</span>
          </button>
        </div>
      )}
    </div>
  );
}
