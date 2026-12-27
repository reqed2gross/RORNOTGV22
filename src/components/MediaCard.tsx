import { useState } from 'react';
import {
  Download,
  Heart,
  Image as ImageIcon,
  ListVideo,
  Maximize2,
  MoreVertical,
  Pin,
  Play,
  Star,
} from 'lucide-react';
import type { AnimationSpeedMs, CardFieldConfig, HomeViewMode, MediaPost } from '../types/rorno';
import { COLOR_LABELS } from '../utils/rornoData';
import { buildCardMetaChips, computeEffectiveBlur } from '../utils/rornoLogic';

interface MediaCardProps {
  post: MediaPost;
  cardFields: CardFieldConfig[];
  viewMode?: HomeViewMode;
  blurEnabled: boolean;
  blurPhotos: boolean;
  blurVideos: boolean;
  blurStrength: number;
  animationSpeed: AnimationSpeedMs;
  performanceMode: boolean;
  isKeyboardFocused?: boolean;
  isInQueue?: boolean;
  index?: number;
  onToggleLike: (id: number) => void;
  onDownload: (id: number) => void;
  onSelect?: (post: MediaPost) => void;
  onContextMenu?: (post: MediaPost, x: number, y: number) => void;
}

export function MediaCard({
  post,
  cardFields,
  viewMode = 'grid',
  blurEnabled,
  blurPhotos,
  blurVideos,
  blurStrength,
  animationSpeed,
  performanceMode,
  isKeyboardFocused = false,
  isInQueue = false,
  index = 0,
  onToggleLike,
  onDownload,
  onSelect,
  onContextMenu,
}: MediaCardProps) {
  const [hovered, setHovered] = useState(false);
  const [imgFailed, setImgFailed] = useState(false);

  const effectiveBlur = computeEffectiveBlur(
    post.isVideo,
    blurEnabled,
    blurPhotos,
    blurVideos,
    blurStrength,
    performanceMode,
    hovered,
  );
  const chips = buildCardMetaChips(post, cardFields);
  const transitionMs = performanceMode ? 0 : animationSpeed;
  const staggerDelay = performanceMode || animationSpeed === 0 ? 0 : Math.min(index * 30, 160);
  const labelHex =
    post.colorLabel && post.colorLabel !== 'none'
      ? COLOR_LABELS.find((c) => c.id === post.colorLabel)?.hex
      : undefined;
  const userRating = post.userRating ?? 0;

  const openFullscreen = () => onSelect?.(post);

  const handleContext = (e: React.MouseEvent) => {
    if (!onContextMenu) return;
    e.preventDefault();
    e.stopPropagation();
    onContextMenu(post, e.clientX, e.clientY);
  };

  const handleMenuButton = (e: React.MouseEvent<HTMLButtonElement>) => {
    if (!onContextMenu) return;
    e.stopPropagation();
    const rect = e.currentTarget.getBoundingClientRect();
    onContextMenu(post, rect.right, rect.bottom + 4);
  };

  const renderMediaElement = (aspectClass: string, scaleOnHover: string) => (
    <div
      className={`relative ${aspectClass} w-full overflow-hidden bg-[#0D0D10]`}
      onMouseEnter={() => setHovered(true)}
      onMouseLeave={() => setHovered(false)}
      onClick={openFullscreen}
      role="button"
      tabIndex={0}
      onKeyDown={(e) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault();
          openFullscreen();
        }
      }}
      aria-label={`Открыть #${post.id} ${post.title} во весь экран`}
    >
      {!imgFailed ? (
        <img
          src={post.previewUrl}
          alt={post.title}
          referrerPolicy="no-referrer"
          onError={() => setImgFailed(true)}
          className="h-full w-full object-cover"
          style={{
            filter: effectiveBlur > 0 ? `blur(${effectiveBlur}px)` : 'none',
            transform: effectiveBlur > 0 ? 'scale(1.12)' : hovered && !performanceMode ? scaleOnHover : 'scale(1)',
            transition:
              transitionMs > 0
                ? `filter ${transitionMs}ms cubic-bezier(0.16, 1, 0.3, 1), transform ${transitionMs}ms cubic-bezier(0.16, 1, 0.3, 1)`
                : 'none',
          }}
        />
      ) : (
        <div className="flex h-full w-full flex-col items-center justify-center gap-2 bg-gradient-to-br from-[#181920] to-[#0E0F14] text-[#71717A]">
          {post.isVideo ? <Play className="h-6 w-6" /> : <ImageIcon className="h-6 w-6" />}
          <span className="text-xs">{post.title}</span>
        </div>
      )}

      {/* Subtle hover fullscreen cue */}
      <div
        className={`pointer-events-none absolute inset-0 flex items-center justify-center bg-black/25 transition-opacity ${
          hovered ? 'opacity-100' : 'opacity-0'
        }`}
        style={{ transitionDuration: transitionMs > 0 ? '150ms' : '0ms' }}
      >
        <span className="flex h-9 w-9 items-center justify-center rounded-full border border-white/25 bg-black/65 text-white">
          <Maximize2 className="h-4 w-4" />
        </span>
      </div>
    </div>
  );

  // TILES MODE
  if (viewMode === 'tiles') {
    return (
      <article
        className="rorno-card-enter group relative overflow-hidden border transition-all"
        style={{
          background: 'var(--r-surface)',
          borderColor: isKeyboardFocused ? 'var(--r-accent)' : 'var(--r-border)',
          borderRadius: 'var(--r-radius-inner)',
          boxShadow: isKeyboardFocused ? '0 0 0 1px var(--r-accent)' : 'none',
          animationDelay: `${staggerDelay}ms`,
        }}
        data-testid={`media-card-${post.id}`}
        data-focused={isKeyboardFocused ? 'true' : 'false'}
        onMouseEnter={() => setHovered(true)}
        onMouseLeave={() => setHovered(false)}
        onContextMenu={handleContext}
      >
        {renderMediaElement('aspect-square', 'scale(1.04)')}

        <div className="pointer-events-none absolute top-1.5 left-1.5 flex items-center gap-1">
          <span className="inline-flex items-center gap-1 rounded border border-white/20 bg-black/70 px-1.5 py-0.5 text-[9.5px] font-bold tracking-wide text-[#F4F4F6]">
            {post.isVideo && <Play className="h-2.5 w-2.5 fill-current" />}
            {post.isVideo ? 'VIDEO' : 'PHOTO'}
          </span>
          {labelHex && <span className="h-2.5 w-2.5 rounded-full border border-white/60" style={{ background: labelHex }} />}
        </div>

        <button
          type="button"
          onClick={(e) => {
            e.stopPropagation();
            onToggleLike(post.id);
          }}
          aria-label={post.isLiked ? `Убрать #${post.id} из избранного` : `Добавить #${post.id} в избранное`}
          className={`absolute top-1.5 right-1.5 flex h-7 w-7 cursor-pointer items-center justify-center rounded border border-white/20 bg-black/70 text-[#F4F4F6] transition-opacity ${
            hovered || post.isLiked ? 'opacity-100' : 'opacity-0 group-focus-within:opacity-100'
          }`}
        >
          <Heart className="h-3.5 w-3.5" fill={post.isLiked ? '#E11D48' : 'none'} stroke={post.isLiked ? '#E11D48' : '#F4F4F6'} />
        </button>

        <div
          className={`pointer-events-none absolute inset-x-0 bottom-0 flex items-center justify-between gap-2 bg-gradient-to-t from-black/85 via-black/45 to-transparent px-2 pt-5 pb-1.5 transition-opacity ${
            hovered ? 'opacity-100' : 'opacity-0 group-focus-within:opacity-100'
          }`}
        >
          <span className="font-mono-tabular flex items-center gap-1 truncate text-[11px] font-semibold text-white">
            #{post.id}
            {userRating > 0 && <span className="text-[10px] text-[#F59E0B]">{userRating}★</span>}
          </span>
          <div className="pointer-events-auto flex items-center gap-1">
            {onContextMenu && (
              <button
                type="button"
                onClick={handleMenuButton}
                aria-label={`Меню #${post.id}`}
                className="flex h-6 w-6 cursor-pointer items-center justify-center rounded border border-white/25 bg-black/70 text-white hover:bg-white/20"
              >
                <MoreVertical className="h-3 w-3" />
              </button>
            )}
            <button
              type="button"
              onClick={(e) => {
                e.stopPropagation();
                onDownload(post.id);
              }}
              aria-label={`Скачать #${post.id}`}
              className="flex h-6 w-6 cursor-pointer items-center justify-center rounded border border-white/25 bg-black/70 text-white hover:bg-white/20"
            >
              <Download className="h-3 w-3" />
            </button>
          </div>
        </div>
      </article>
    );
  }

  // LIST MODE
  if (viewMode === 'list') {
    return (
      <article
        className="rorno-card-enter group flex items-center gap-3 overflow-hidden border p-2 transition-all"
        style={{
          background: 'var(--r-surface)',
          borderColor: isKeyboardFocused ? 'var(--r-accent)' : 'var(--r-border)',
          borderRadius: 'var(--r-radius-inner)',
          boxShadow: isKeyboardFocused ? '0 0 0 1px var(--r-accent)' : 'none',
          animationDelay: `${staggerDelay}ms`,
        }}
        data-testid={`media-card-${post.id}`}
        data-focused={isKeyboardFocused ? 'true' : 'false'}
        onContextMenu={handleContext}
      >
        <div className="w-[104px] shrink-0 overflow-hidden rounded-[6px] sm:w-[128px]">
          {renderMediaElement('aspect-[16/10]', 'scale(1.04)')}
        </div>

        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            {labelHex && <span className="h-2.5 w-2.5 shrink-0 rounded-full" style={{ background: labelHex }} />}
            <span className="font-mono-tabular text-[13px] font-semibold" style={{ color: 'var(--r-text)' }}>
              #{post.id}
            </span>
            <span
              className="inline-flex items-center gap-1 rounded border px-1.5 py-0.5 text-[9.5px] font-bold tracking-wide"
              style={{
                borderColor: 'var(--r-border)',
                background: 'var(--r-elevated)',
                color: 'var(--r-text-secondary)',
              }}
            >
              {post.isVideo && <Play className="h-2.5 w-2.5 fill-current" />}
              {post.isVideo ? 'VIDEO' : 'PHOTO'}
            </span>
            {userRating > 0 && (
              <span className="inline-flex items-center gap-0.5 text-[11px] font-semibold text-[#F59E0B]">
                <Star className="h-3 w-3 fill-current" />
                {userRating}
              </span>
            )}
            {post.isPinnedInCache && <Pin className="h-3 w-3" style={{ color: 'var(--r-accent)' }} />}
            {isInQueue && <ListVideo className="h-3 w-3" style={{ color: 'var(--r-accent)' }} />}
            <span className="truncate text-xs" style={{ color: 'var(--r-text-muted)' }}>
              {post.statusText}
            </span>
          </div>

          {chips.length > 0 && (
            <div className="mt-1.5 flex flex-wrap items-center gap-x-3 gap-y-1 text-[11px]">
              {chips.map((chip) => (
                <span key={chip.id} className="inline-flex items-center gap-1 whitespace-nowrap">
                  <span style={{ color: 'var(--r-text-muted)' }}>{chip.label}:</span>
                  <span className="font-mono-tabular font-medium" style={{ color: 'var(--r-text-secondary)' }}>
                    {chip.value}
                  </span>
                </span>
              ))}
            </div>
          )}
        </div>

        <div className="flex shrink-0 items-center gap-1.5">
          {onContextMenu && (
            <button
              type="button"
              onClick={handleMenuButton}
              aria-label={`Меню #${post.id}`}
              className="flex h-8 w-8 cursor-pointer items-center justify-center border transition-colors hover:bg-[var(--r-hover)]"
              style={{
                background: 'var(--r-elevated)',
                borderColor: 'var(--r-border)',
                color: 'var(--r-text-secondary)',
                borderRadius: 'var(--r-radius-inner)',
              }}
            >
              <MoreVertical className="h-3.5 w-3.5" />
            </button>
          )}
          <button
            type="button"
            onClick={() => onToggleLike(post.id)}
            aria-label={post.isLiked ? `Убрать #${post.id} из избранного` : `Добавить #${post.id} в избранное`}
            className="flex h-8 w-8 cursor-pointer items-center justify-center border transition-transform active:scale-95"
            style={{
              background: 'var(--r-elevated)',
              borderColor: 'var(--r-border)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          >
            <Heart className="h-3.5 w-3.5" fill={post.isLiked ? '#E11D48' : 'none'} stroke={post.isLiked ? '#E11D48' : 'var(--r-text-secondary)'} />
          </button>
          <button
            type="button"
            onClick={() => onDownload(post.id)}
            className="inline-flex h-8 cursor-pointer items-center gap-1.5 border px-3 text-xs font-medium whitespace-nowrap transition-all active:scale-[0.98]"
            style={{
              background: 'var(--r-elevated)',
              borderColor: 'var(--r-border)',
              color: 'var(--r-text)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          >
            <Download className="h-3.5 w-3.5" />
            <span className="hidden sm:inline">{post.isDownloaded ? 'Сохранено' : 'Скачать'}</span>
          </button>
        </div>
      </article>
    );
  }

  // GRID & COMPACT MODES
  const isCompact = viewMode === 'compact';

  return (
    <article
      className="rorno-card-enter group overflow-hidden border transition-all"
      style={{
        background: 'var(--r-surface)',
        borderColor: isKeyboardFocused ? 'var(--r-accent)' : 'var(--r-border)',
        borderRadius: 'var(--r-radius)',
        boxShadow: isKeyboardFocused ? '0 0 0 1px var(--r-accent)' : 'none',
        animationDelay: `${staggerDelay}ms`,
        transitionDuration: transitionMs > 0 ? `${Math.min(transitionMs, 220)}ms` : '0ms',
        transform: hovered && !performanceMode ? 'translateY(-2px)' : 'translateY(0)',
      }}
      data-testid={`media-card-${post.id}`}
      data-focused={isKeyboardFocused ? 'true' : 'false'}
      onContextMenu={handleContext}
    >
      <div className="relative">
        {renderMediaElement(isCompact ? 'aspect-[4/3]' : 'aspect-[4/3]', 'scale(1.03)')}

        <div className="pointer-events-none absolute inset-x-0 top-0 h-12 bg-gradient-to-b from-black/55 to-transparent" />

        <div className={`pointer-events-none absolute flex items-center gap-1 ${isCompact ? 'top-1.5 left-1.5' : 'top-2.5 left-2.5'}`}>
          <span
            className={`inline-flex items-center gap-1 rounded border border-white/20 bg-black/70 px-1.5 py-0.5 font-bold tracking-wide text-[#F4F4F6] ${
              isCompact ? 'text-[9.5px]' : 'text-[10px]'
            }`}
          >
            {post.isVideo && <Play className="h-2.5 w-2.5 fill-current" />}
            {post.isVideo ? 'VIDEO' : 'PHOTO'}
          </span>
          {labelHex && (
            <span
              className="h-2.5 w-2.5 rounded-full border border-white/70"
              style={{ background: labelHex }}
              title="Цветовая метка"
            />
          )}
          {userRating > 0 && (
            <span className="inline-flex items-center gap-0.5 rounded border border-white/20 bg-black/70 px-1.5 py-0.5 text-[9.5px] font-bold text-[#F59E0B]">
              <Star className="h-2.5 w-2.5 fill-current" />
              {userRating}
            </span>
          )}
        </div>

        <div className={`absolute flex items-center gap-1 ${isCompact ? 'top-1.5 right-1.5' : 'top-2 right-2'}`}>
          <button
            type="button"
            onClick={(e) => {
              e.stopPropagation();
              onToggleLike(post.id);
            }}
            aria-label={post.isLiked ? `Убрать #${post.id} из избранного` : `Добавить #${post.id} в избранное`}
            className={`flex cursor-pointer items-center justify-center rounded-[var(--r-radius-inner)] border border-white/20 bg-black/70 text-[#F4F4F6] transition-transform hover:scale-105 active:scale-95 ${
              isCompact ? 'h-7 w-7' : 'h-8 w-8'
            }`}
          >
            <Heart
              className={isCompact ? 'h-3.5 w-3.5' : 'h-4 w-4'}
              fill={post.isLiked ? '#E11D48' : 'none'}
              stroke={post.isLiked ? '#E11D48' : '#F4F4F6'}
            />
          </button>
          {onContextMenu && (
            <button
              type="button"
              onClick={handleMenuButton}
              aria-label={`Действия #${post.id}`}
              className={`flex cursor-pointer items-center justify-center rounded-[var(--r-radius-inner)] border border-white/20 bg-black/70 text-[#F4F4F6] transition-transform hover:scale-105 active:scale-95 ${
                isCompact ? 'h-7 w-7' : 'h-8 w-8'
              }`}
            >
              <MoreVertical className={isCompact ? 'h-3.5 w-3.5' : 'h-4 w-4'} />
            </button>
          )}
        </div>

        {(post.isPinnedInCache || isInQueue) && (
          <div className="pointer-events-none absolute right-2 bottom-2 flex items-center gap-1">
            {post.isPinnedInCache && (
              <span className="flex h-5 w-5 items-center justify-center rounded bg-black/75 text-[#FF8533]" title="Закреплено в кэше">
                <Pin className="h-3 w-3" />
              </span>
            )}
            {isInQueue && (
              <span className="flex h-5 w-5 items-center justify-center rounded bg-black/75 text-[#38BDF8]" title="В очереди просмотра">
                <ListVideo className="h-3 w-3" />
              </span>
            )}
          </div>
        )}
      </div>

      <div className={isCompact ? 'p-2' : 'p-3'}>
        <div className="flex items-center justify-between gap-2">
          <span
            className={`font-mono-tabular font-semibold ${isCompact ? 'text-[12px]' : 'text-[13px]'}`}
            style={{ color: 'var(--r-text)' }}
          >
            #{post.id}
          </span>
          <span className="truncate text-[10.5px]" style={{ color: 'var(--r-text-muted)' }}>
            {post.statusText}
          </span>
        </div>

        {!isCompact && chips.length > 0 && (
          <div className="mt-2 flex flex-wrap items-center gap-x-2.5 gap-y-1 text-[11px]">
            {chips.map((chip) => (
              <span key={chip.id} className="inline-flex items-center gap-1 whitespace-nowrap">
                <span style={{ color: 'var(--r-text-muted)' }}>{chip.label}:</span>
                <span className="font-mono-tabular font-medium" style={{ color: 'var(--r-text-secondary)' }}>
                  {chip.value}
                </span>
              </span>
            ))}
          </div>
        )}

        <button
          type="button"
          onClick={() => onDownload(post.id)}
          className={`flex w-full cursor-pointer items-center justify-center gap-1.5 border text-xs font-medium transition-all active:scale-[0.98] ${
            isCompact ? 'mt-2 h-7 text-[11px]' : 'mt-3 h-8'
          }`}
          style={{
            background: 'var(--r-elevated)',
            borderColor: 'var(--r-border)',
            color: 'var(--r-text)',
            borderRadius: 'var(--r-radius-inner)',
          }}
        >
          <Download className="h-3.5 w-3.5" />
          <span>{post.isDownloaded ? 'Сохранено' : 'Скачать'}</span>
        </button>
      </div>
    </article>
  );
}
