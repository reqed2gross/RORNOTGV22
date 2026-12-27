export type ThemeId = 'oled' | 'graphite' | 'paper' | 'nordic' | 'frosted' | 'monochrome';

export type AppTabId = 'TabHome' | 'TabLiked' | 'TabSaved' | 'TabSettings' | 'TabPersonalize';

export type StudioMode = 'preview' | 'code' | 'build';

export type MediaTypeFilter = 'all' | 'photo' | 'video';

export type MediaOrientationFilter = 'all' | 'landscape' | 'portrait' | 'square';

export type MediaSortMode = 'newest' | 'score' | 'rating' | 'size' | 'resolution';

export type MediaColorLabel = 'none' | 'red' | 'amber' | 'emerald' | 'sky' | 'violet';

export type HomeViewMode = 'grid' | 'tiles' | 'compact' | 'list';

export type AnimationSpeedMs = 350 | 120 | 0;

export type NotificationKind = 'download' | 'system' | 'error';

export type HotkeyActionId =
  | 'like'
  | 'download'
  | 'blur'
  | 'info'
  | 'queue'
  | 'search'
  | 'startStop';

export type CardFieldKey =
  | 'owner'
  | 'score'
  | 'resolution'
  | 'rating'
  | 'fileSize'
  | 'createdAt'
  | 'tags'
  | 'custom';

export interface CardFieldConfig {
  id: string;
  key: CardFieldKey;
  label: string;
  isEnabled: boolean;
  customValue: string;
}

export interface MediaPost {
  id: number;
  title: string;
  owner: string;
  tags: string;
  previewUrl: string;
  rating: string;
  width: number;
  height: number;
  score: number;
  isVideo: boolean;
  isLiked: boolean;
  isDownloaded: boolean;
  statusText: string;
  createdAtText: string;
  fileSizeMb: number;
  localPath: string;
  userRating?: number;
  colorLabel?: MediaColorLabel;
  note?: string;
  isPinnedInCache?: boolean;
  codec?: string;
  fps?: number;
  bitrateMbps?: number;
  colorSpace?: string;
  cameraModel?: string;
  cacheCategory?: 'photo' | 'video' | 'preview';
}

export interface NotificationItem {
  id: string;
  kind: NotificationKind;
  title: string;
  message: string;
  timestamp: string;
  read: boolean;
}

export interface NotificationPrefs {
  downloads: boolean;
  system: boolean;
  errors: boolean;
}

export interface DownloadHistoryEntry {
  id: string;
  postId: number;
  title: string;
  fileSizeMb: number;
  path: string;
  timestamp: string;
  status: 'completed' | 'restored' | 'removed';
}

export interface PinnedSearchItem {
  id: string;
  label: string;
  query: string;
  coverUrl?: string;
}

export interface LayoutPreset {
  id: string;
  name: string;
  description: string;
  isBuiltIn?: boolean;
  themeId: ThemeId;
  viewMode: HomeViewMode;
  cornerRadius: number;
  adaptiveMinWidth: number;
  blurEnabled: boolean;
  animationSpeed: AnimationSpeedMs;
  performanceMode: boolean;
}

export interface AdvancedFilterState {
  type: MediaTypeFilter;
  orientation: MediaOrientationFilter;
  minRating: number;
  colorLabel: MediaColorLabel | 'all';
  sort: MediaSortMode;
}

export interface HotkeyMap {
  like: string;
  download: string;
  blur: string;
  info: string;
  queue: string;
  search: string;
  startStop: string;
}

export interface ThemePalette {
  id: ThemeId;
  name: string;
  subtitle: string;
  swatches: [string, string, string];
  vars: Record<string, string>;
}

export interface WpfFileEntry {
  path: string;
  size: number;
  lines: number;
  category: string;
  language: string;
}

export interface WpfAuditSummary {
  totalFiles: number;
  xmlCount: number;
  oldNamespaceCount: number;
  placeholderCount: number;
  xClassMismatches: number;
  csharp73Issues: number;
  clean: boolean;
}
