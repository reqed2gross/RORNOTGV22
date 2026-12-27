import { Download, Eye, EyeOff, Heart, Info, ListPlus, Maximize2, PictureInPicture2 } from 'lucide-react';
import type { MediaPost } from '../types/rorno';

interface FloatingQuickToolbarProps {
  post: MediaPost;
  isInQueue: boolean;
  blurEnabled: boolean;
  onOpenViewer: () => void;
  onToggleLike: () => void;
  onDownload: () => void;
  onToggleQueue: () => void;
  onOpenInfo: () => void;
  onToggleBlur: () => void;
  onOpenPip: () => void;
}

export function FloatingQuickToolbar({
  post,
  isInQueue,
  blurEnabled,
  onOpenViewer,
  onToggleLike,
  onDownload,
  onToggleQueue,
  onOpenInfo,
  onToggleBlur,
  onOpenPip,
}: FloatingQuickToolbarProps) {
  return (
    <div
      data-testid="floating-quick-toolbar"
      className="rorno-view-enter absolute bottom-10 left-1/2 z-30 flex -translate-x-1/2 items-center gap-1 border px-2 py-1.5 backdrop-blur-md"
      style={{
        background: 'var(--r-elevated)',
        borderColor: 'var(--r-border)',
        borderRadius: '999px',
        boxShadow: 'var(--r-shadow)',
      }}
    >
      <span className="font-mono-tabular hidden px-2 text-[11px] font-semibold sm:inline" style={{ color: 'var(--r-text-secondary)' }}>
        #{post.id}
      </span>
      <span className="hidden h-4 w-px sm:inline-block" style={{ background: 'var(--r-border)' }} />

      <ToolBtn title="Открыть просмотр (Enter)" onClick={onOpenViewer}>
        <Maximize2 className="h-3.5 w-3.5" />
      </ToolBtn>
      <ToolBtn title={post.isLiked ? 'Убрать лайк (L)' : 'Лайк (L)'} onClick={onToggleLike} active={post.isLiked}>
        <Heart className="h-3.5 w-3.5" fill={post.isLiked ? '#E11D48' : 'none'} stroke={post.isLiked ? '#E11D48' : 'currentColor'} />
      </ToolBtn>
      <ToolBtn title={isInQueue ? 'Убрать из очереди (Q)' : 'В очередь (Q)'} onClick={onToggleQueue} active={isInQueue}>
        <ListPlus className="h-3.5 w-3.5" />
      </ToolBtn>
      <ToolBtn title="Скачать (D)" onClick={onDownload} active={post.isDownloaded}>
        <Download className="h-3.5 w-3.5" />
      </ToolBtn>
      <ToolBtn title="Инспектор метаданных (I)" onClick={onOpenInfo}>
        <Info className="h-3.5 w-3.5" />
      </ToolBtn>
      <ToolBtn title="Smart PiP" onClick={onOpenPip}>
        <PictureInPicture2 className="h-3.5 w-3.5" />
      </ToolBtn>
      <span className="h-4 w-px" style={{ background: 'var(--r-border)' }} />
      <ToolBtn title={blurEnabled ? 'Выключить блюр (B)' : 'Включить блюр (B)'} onClick={onToggleBlur} active={blurEnabled}>
        {blurEnabled ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
      </ToolBtn>
    </div>
  );
}

function ToolBtn({
  title,
  onClick,
  active,
  children,
}: {
  title: string;
  onClick: () => void;
  active?: boolean;
  children: React.ReactNode;
}) {
  return (
    <button
      type="button"
      title={title}
      aria-label={title}
      onClick={onClick}
      className="flex h-7 w-7 cursor-pointer items-center justify-center rounded-full transition-colors hover:bg-[var(--r-hover)]"
      style={{
        color: active ? 'var(--r-accent)' : 'var(--r-text)',
      }}
    >
      {children}
    </button>
  );
}
