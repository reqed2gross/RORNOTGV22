import type { CardFieldConfig, HomeViewMode, MediaPost, MediaTypeFilter } from '../types/rorno';

export const DEFAULT_SEARCH_HISTORY: string[] = ['tokyo', 'nordic'];

export const TAG_SUGGESTIONS: string[] = [
  '1girl',
  'cat',
  'animated',
  'solo',
  'video',
  'highres',
  'wallpaper',
  'dog',
  'tokyo',
  'nordic',
  'synth',
  'architecture',
  'landscape',
  'night',
];

export const SMART_TAG_ALIASES: Record<string, string> = {
  кот: 'cat',
  кошка: 'cat',
  котик: 'cat',
  собака: 'dog',
  пес: 'dog',
  пёс: 'dog',
  девушка: '1girl',
  девочка: '1girl',
  тян: '1girl',
  анимация: 'animated',
  гиф: 'animated',
  гифка: 'animated',
  видео: 'video',
  обои: 'wallpaper',
  токио: 'tokyo',
  ночь: 'night',
  пейзаж: 'landscape',
  архитектура: 'architecture',
  синтезатор: 'synth',
  север: 'nordic',
};

export function normalizeSmartQuery(raw: string): string {
  const cleaned = raw.replace(/,/g, ' ').trim();
  if (!cleaned) return '';

  const parts = cleaned.split(/\s+/).filter(Boolean);
  const seen = new Set<string>();
  const result: string[] = [];

  for (const part of parts) {
    const lower = part.toLowerCase();
    const mapped = SMART_TAG_ALIASES[lower] ?? lower;
    if (!seen.has(mapped)) {
      seen.add(mapped);
      result.push(mapped);
    }
  }

  return result.join(' ');
}

export function addSearchHistoryItem(
  history: string[],
  rawQuery: string,
  maxItems: number = 10,
): string[] {
  const cleaned = rawQuery.trim();
  if (!cleaned) return history;

  const lower = cleaned.toLowerCase();
  const deduped = history.filter((item) => item.trim().toLowerCase() !== lower);
  return [cleaned, ...deduped].slice(0, Math.max(1, maxItems));
}

export function removeSearchHistoryItem(history: string[], queryToRemove: string): string[] {
  const lower = queryToRemove.trim().toLowerCase();
  return history.filter((item) => item.trim().toLowerCase() !== lower);
}

export function getSearchDropdownItems(
  input: string,
  history: string[],
  suggestions: string[] = TAG_SUGGESTIONS,
  maxSuggestions: number = 8,
): {
  history: string[];
  suggestions: Array<{ tag: string; matchedAlias?: string }>;
} {
  const trimmed = input.trim().toLowerCase();
  const parts = trimmed.split(/[\s,]+/).filter(Boolean);
  const activeToken = parts.length > 0 ? parts[parts.length - 1] : '';

  const matchedHistory = history.filter((item) => {
    if (!trimmed) return true;
    const itemLower = item.toLowerCase();
    return itemLower.includes(trimmed) || (activeToken.length > 0 && itemLower.includes(activeToken));
  });

  const historyLowerSet = new Set(matchedHistory.map((h) => h.toLowerCase()));
  const seenTags = new Set<string>();
  const matchedSuggestions: Array<{ tag: string; matchedAlias?: string }> = [];

  if (activeToken) {
    for (const [alias, target] of Object.entries(SMART_TAG_ALIASES)) {
      if (alias.startsWith(activeToken) && !historyLowerSet.has(target) && !seenTags.has(target)) {
        seenTags.add(target);
        matchedSuggestions.push({ tag: target, matchedAlias: alias });
      }
    }
  }

  for (const tag of suggestions) {
    const tagLower = tag.toLowerCase();
    if (historyLowerSet.has(tagLower) || seenTags.has(tagLower)) continue;
    if (!activeToken || tagLower.includes(activeToken)) {
      seenTags.add(tagLower);
      matchedSuggestions.push({ tag });
    }
  }

  return {
    history: matchedHistory.slice(0, 6),
    suggestions: matchedSuggestions.slice(0, Math.max(1, maxSuggestions)),
  };
}

export function filterPostsByQuery(
  posts: MediaPost[],
  query: string,
  mediaFilter: MediaTypeFilter = 'all',
  includeLocalPath: boolean = false,
): MediaPost[] {
  const normalized = normalizeSmartQuery(query);
  const tokens = normalized ? normalized.split(' ').filter(Boolean) : [];

  return posts.filter((post) => {
    if (mediaFilter === 'photo' && post.isVideo) return false;
    if (mediaFilter === 'video' && !post.isVideo) return false;
    if (tokens.length === 0) return true;

    const haystacks = [
      String(post.id),
      post.title,
      post.owner,
      post.tags,
      post.isVideo ? 'video animated' : 'photo',
      ...(includeLocalPath ? [post.localPath] : []),
    ].map((item) => item.toLowerCase());

    return tokens.every((token) => haystacks.some((h) => h.includes(token)));
  });
}

export function resolveCardMetaValue(post: MediaPost, field: CardFieldConfig): string {
  switch (field.key) {
    case 'owner':
      return post.owner || '—';
    case 'score':
      return String(post.score);
    case 'resolution':
      return post.width > 0 && post.height > 0 ? `${post.width}×${post.height}` : '—';
    case 'rating':
      return post.rating || 'general';
    case 'fileSize':
      return post.fileSizeMb > 0 ? `${post.fileSizeMb.toFixed(1)} МБ` : '—';
    case 'createdAt':
      return post.createdAtText || '—';
    case 'tags':
      return post.tags.length > 26 ? `${post.tags.slice(0, 26)}…` : post.tags;
    case 'custom':
    default:
      return field.customValue || '—';
  }
}

export function buildCardMetaChips(
  post: MediaPost,
  configs: CardFieldConfig[],
): Array<{ id: string; label: string; value: string }> {
  return configs
    .filter((cfg) => cfg.isEnabled && cfg.label.trim().length > 0)
    .map((cfg) => ({
      id: cfg.id,
      label: cfg.label.trim(),
      value: resolveCardMetaValue(post, cfg),
    }));
}

export function clampBlurStrength(strength: number): number {
  if (!Number.isFinite(strength)) return 0;
  return Math.max(0, Math.min(100, Math.round(strength)));
}

export function blurStrengthToCssPx(strength: number): number {
  const clamped = clampBlurStrength(strength);
  if (clamped === 0) return 0;
  return Math.round((clamped / 100) * 40 * 10) / 10;
}

export function computeEffectiveBlur(
  isVideo: boolean,
  blurEnabled: boolean,
  blurPhotos: boolean,
  blurVideos: boolean,
  blurStrength: number,
  performanceMode: boolean,
  isHovered: boolean,
): number {
  if (!blurEnabled || performanceMode || isHovered) return 0;
  const shouldBlur = isVideo ? blurVideos : blurPhotos;
  if (!shouldBlur) return 0;
  return blurStrengthToCssPx(blurStrength);
}

export function computeNextGridIndex(
  currentIndex: number,
  total: number,
  columns: number,
  direction: 'left' | 'right' | 'up' | 'down',
): number {
  if (total <= 0) return -1;
  const safeCols = Math.max(1, columns);
  if (currentIndex < 0 || currentIndex >= total) return 0;

  switch (direction) {
    case 'right':
      return Math.min(total - 1, currentIndex + 1);
    case 'left':
      return Math.max(0, currentIndex - 1);
    case 'down':
      return Math.min(total - 1, currentIndex + safeCols);
    case 'up':
      return Math.max(0, currentIndex - safeCols);
    default:
      return currentIndex;
  }
}

export function computeStatusText(post: Pick<MediaPost, 'isLiked' | 'isDownloaded'>): string {
  if (post.isLiked) return 'В избранном';
  if (post.isDownloaded) return 'Скачано';
  return 'Готово';
}

export interface HomeViewModeOption {
  id: HomeViewMode;
  label: string;
  description: string;
}

export const HOME_VIEW_MODE_OPTIONS: HomeViewModeOption[] = [
  {
    id: 'grid',
    label: 'Сетка',
    description: 'Крупные карточки с метаданными и кнопкой скачивания',
  },
  {
    id: 'tiles',
    label: 'Плитка',
    description: 'Плотная мозаика из превью с оверлеем при наведении',
  },
  {
    id: 'compact',
    label: 'Компактный',
    description: 'Больше карточек в ряд, компактные отступы и превью',
  },
  {
    id: 'list',
    label: 'Список',
    description: 'Горизонтальные строки с миниатюрой и данными в линию',
  },
];

export function normalizeHomeViewMode(value: unknown): HomeViewMode {
  if (value === 'tiles' || value === 'compact' || value === 'list' || value === 'grid') {
    return value;
  }
  return 'grid';
}

export function getAdjacentViewerIndex(
  currentIndex: number,
  total: number,
  step: -1 | 1,
): number {
  if (total <= 0) return -1;
  if (currentIndex < 0 || currentIndex >= total) return 0;
  return (currentIndex + step + total) % total;
}

export function getGridColumnsForViewMode(viewMode: HomeViewMode, viewportWidth: number): number {
  if (viewMode === 'list') return 1;
  if (viewMode === 'tiles') {
    if (viewportWidth >= 1200) return 5;
    if (viewportWidth >= 900) return 4;
    if (viewportWidth >= 640) return 3;
    return 2;
  }
  if (viewMode === 'compact') {
    if (viewportWidth >= 1100) return 4;
    if (viewportWidth >= 768) return 3;
    if (viewportWidth >= 520) return 2;
    return 1;
  }
  if (viewportWidth >= 1024) return 3;
  if (viewportWidth >= 640) return 2;
  return 1;
}

export function getFeedContainerClass(viewMode: HomeViewMode): string {
  switch (viewMode) {
    case 'tiles':
      return 'grid grid-cols-2 gap-1.5 sm:grid-cols-3 md:grid-cols-4 xl:grid-cols-5';
    case 'compact':
      return 'grid grid-cols-1 gap-2.5 sm:grid-cols-2 md:grid-cols-3 xl:grid-cols-4';
    case 'list':
      return 'flex flex-col gap-2';
    case 'grid':
    default:
      return 'grid grid-cols-1 gap-3.5 sm:grid-cols-2 lg:grid-cols-3';
  }
}

export function detectOrientation(width: number, height: number): 'landscape' | 'portrait' | 'square' {
  if (width <= 0 || height <= 0) return 'square';
  const ratio = width / height;
  if (ratio >= 1.12) return 'landscape';
  if (ratio <= 0.89) return 'portrait';
  return 'square';
}

export function applyAdvancedFilters(
  posts: MediaPost[],
  filters: {
    orientation?: 'all' | 'landscape' | 'portrait' | 'square';
    minRating?: number;
    colorLabel?: string;
    sort?: 'newest' | 'score' | 'rating' | 'size' | 'resolution';
  },
): MediaPost[] {
  const orientation = filters.orientation ?? 'all';
  const minRating = filters.minRating ?? 0;
  const colorLabel = filters.colorLabel ?? 'all';
  const sort = filters.sort ?? 'newest';

  const filtered = posts.filter((post) => {
    if (orientation !== 'all' && detectOrientation(post.width, post.height) !== orientation) {
      return false;
    }
    if (minRating > 0 && (post.userRating ?? 0) < minRating) {
      return false;
    }
    if (colorLabel !== 'all' && (post.colorLabel ?? 'none') !== colorLabel) {
      return false;
    }
    return true;
  });

  const sorted = [...filtered];
  sorted.sort((a, b) => {
    switch (sort) {
      case 'score':
        return b.score - a.score;
      case 'rating':
        return (b.userRating ?? 0) - (a.userRating ?? 0) || b.score - a.score;
      case 'size':
        return b.fileSizeMb - a.fileSizeMb;
      case 'resolution':
        return b.width * b.height - a.width * a.height;
      case 'newest':
      default:
        return b.createdAtText.localeCompare(a.createdAtText) || b.id - a.id;
    }
  });
  return sorted;
}

export function computeCacheBreakdown(posts: MediaPost[]) {
  let photoMb = 0;
  let videoMb = 0;
  let previewMb = 0;
  let pinnedMb = 0;

  for (const post of posts) {
    if (post.isPinnedInCache) {
      pinnedMb += post.fileSizeMb;
    }
    if (post.cacheCategory === 'video' || (!post.cacheCategory && post.isVideo)) {
      videoMb += post.fileSizeMb;
    } else if (post.cacheCategory === 'preview') {
      previewMb += post.fileSizeMb;
    } else {
      photoMb += post.fileSizeMb;
    }
  }

  const totalMb = photoMb + videoMb + previewMb;
  const topFiles = [...posts]
    .sort((a, b) => b.fileSizeMb - a.fileSizeMb)
    .slice(0, 5);

  return {
    photoMb: Math.round(photoMb * 10) / 10,
    videoMb: Math.round(videoMb * 10) / 10,
    previewMb: Math.round(previewMb * 10) / 10,
    pinnedMb: Math.round(pinnedMb * 10) / 10,
    totalMb: Math.round(totalMb * 10) / 10,
    topFiles,
  };
}

