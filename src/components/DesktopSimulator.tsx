import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  Bell,
  Bookmark,
  Eye,
  EyeOff,
  FolderOpen,
  Heart,
  Home,
  Keyboard,
  LayoutGrid,
  List,
  ListVideo,
  Minus,
  Palette,
  Pause,
  Play,
  Plus,
  Search,
  Settings,
  Square,
  Trash2,
  X,
} from 'lucide-react';
import type {
  AdvancedFilterState,
  AnimationSpeedMs,
  AppTabId,
  CardFieldConfig,
  DownloadHistoryEntry,
  HomeViewMode,
  HotkeyMap,
  LayoutPreset,
  MediaColorLabel,
  MediaPost,
  MediaTypeFilter,
  NotificationItem,
  NotificationKind,
  NotificationPrefs,
  PinnedSearchItem,
  ThemeId,
} from '../types/rorno';
import { AVAILABLE_FONTS, RORNO_THEMES } from '../utils/rornoThemes';
import {
  BUILTIN_LAYOUT_PRESETS,
  DEFAULT_HOTKEYS,
  DEFAULT_NAV_ORDER,
  DEFAULT_PINNED_SEARCHES,
  SAMPLE_DOWNLOAD_HISTORY,
} from '../utils/rornoData';
import {
  DEFAULT_SEARCH_HISTORY,
  HOME_VIEW_MODE_OPTIONS,
  addSearchHistoryItem,
  applyAdvancedFilters,
  computeCacheBreakdown,
  computeNextGridIndex,
  computeStatusText,
  filterPostsByQuery,
  getAdjacentViewerIndex,
  getFeedContainerClass,
  getGridColumnsForViewMode,
  normalizeSmartQuery,
  removeSearchHistoryItem,
} from '../utils/rornoLogic';
import { MediaCard } from './MediaCard';
import { MediaViewerModal } from './MediaViewerModal';
import { SmartSearchInput } from './SmartSearchInput';
import { CardContextMenu } from './CardContextMenu';
import { MediaInfoDrawer } from './MediaInfoDrawer';
import { NotificationCenterPopover } from './NotificationCenterPopover';
import { WatchQueueDrawer } from './WatchQueueDrawer';
import { AdvancedFilterBar } from './AdvancedFilterBar';
import { FloatingQuickToolbar } from './FloatingQuickToolbar';
import {
  CacheManagerPanel,
  DownloadHistoryPanel,
  HotkeyEditorPanel,
  LayoutPresetsPanel,
  NavigationStudioPanel,
  SmartPipWindow,
} from './StudioPanels';

interface DesktopSimulatorProps {
  activeTab: AppTabId;
  onTabChange: (tab: AppTabId) => void;
  themeId: ThemeId;
  onThemeChange: (id: ThemeId) => void;
  appFont: string;
  onFontChange: (css: string) => void;
  cornerRadius: number;
  onCornerRadiusChange: (r: number) => void;
  performanceMode: boolean;
  onPerformanceModeChange: (v: boolean) => void;
  animationSpeed: AnimationSpeedMs;
  onAnimationSpeedChange: (ms: AnimationSpeedMs) => void;
  blurEnabled: boolean;
  onBlurEnabledChange: (v: boolean) => void;
  blurPhotos: boolean;
  onBlurPhotosChange: (v: boolean) => void;
  blurVideos: boolean;
  onBlurVideosChange: (v: boolean) => void;
  blurStrength: number;
  onBlurStrengthChange: (strength: number) => void;
  cardFields: CardFieldConfig[];
  onCardFieldsChange: (next: CardFieldConfig[]) => void;
  homeViewMode: HomeViewMode;
  onHomeViewModeChange: (mode: HomeViewMode) => void;
  posts: MediaPost[];
  onPostsChange: (next: MediaPost[]) => void;
  onLockSession: () => void;
}

const DEFAULT_FILTERS: AdvancedFilterState = {
  type: 'all',
  orientation: 'all',
  minRating: 0,
  colorLabel: 'all',
  sort: 'newest',
};

function formatNowShort(): string {
  const d = new Date();
  return `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
}

function formatNowFull(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')} ${formatNowShort()}`;
}

function loadJson<T>(key: string, fallback: T): T {
  try {
    const raw = window.localStorage.getItem(key);
    if (!raw) return fallback;
    return JSON.parse(raw) as T;
  } catch {
    return fallback;
  }
}

export function DesktopSimulator({
  activeTab,
  onTabChange,
  themeId,
  onThemeChange,
  appFont,
  onFontChange,
  cornerRadius,
  onCornerRadiusChange,
  performanceMode,
  onPerformanceModeChange,
  animationSpeed,
  onAnimationSpeedChange,
  blurEnabled,
  onBlurEnabledChange,
  blurPhotos,
  onBlurPhotosChange,
  blurVideos,
  onBlurVideosChange,
  blurStrength,
  onBlurStrengthChange,
  cardFields,
  onCardFieldsChange,
  homeViewMode,
  onHomeViewModeChange,
  posts,
  onPostsChange,
  onLockSession,
}: DesktopSimulatorProps) {
  const [userId, setUserId] = useState('48201');
  const [apiKey, setApiKey] = useState('dpapi-demo-key-9x');
  const [tags, setTags] = useState('');
  const [searchHistory, setSearchHistory] = useState<string[]>(() => {
    const parsed = loadJson<unknown>('rorno_search_history', DEFAULT_SEARCH_HISTORY);
    return Array.isArray(parsed) && parsed.every((i) => typeof i === 'string') ? parsed : DEFAULT_SEARCH_HISTORY;
  });
  const [limit, setLimit] = useState('24');
  const [pages, setPages] = useState('1');
  const [skipHistory, setSkipHistory] = useState(true);
  const [isLoading, setIsLoading] = useState(false);
  const [progress, setProgress] = useState(100);
  const [statusMessage, setStatusMessage] = useState('Готов к загрузке');
  const [credNotice, setCredNotice] = useState('');
  const timerRef = useRef<number | null>(null);
  const toastTimerRef = useRef<number | null>(null);

  const tagsInputRef = useRef<HTMLInputElement | null>(null);
  const likedSearchRef = useRef<HTMLInputElement | null>(null);
  const savedSearchRef = useRef<HTMLInputElement | null>(null);

  const [likedSearch, setLikedSearch] = useState('');
  const [likedFilter, setLikedFilter] = useState<MediaTypeFilter>('all');
  const [downloadFolder, setDownloadFolder] = useState('C:\\Users\\Demo\\Pictures\\Rorno');
  const [savedSearch, setSavedSearch] = useState('');
  const [selectedVideo, setSelectedVideo] = useState<MediaPost | null>(null);
  const [isVideoPlaying, setIsVideoPlaying] = useState(false);

  const [newFieldLabel, setNewFieldLabel] = useState('');
  const [newFieldValue, setNewFieldValue] = useState('');
  const [settingsNotice, setSettingsNotice] = useState('');

  const [isMaximized, setIsMaximized] = useState(false);
  const [showHotkeys, setShowHotkeys] = useState(false);
  const [focusedIndex, setFocusedIndex] = useState<number>(0);
  const [viewerIndex, setViewerIndex] = useState<number | null>(null);
  const [viewerInitialInfo, setViewerInitialInfo] = useState(false);
  const [viewerQueueMode, setViewerQueueMode] = useState(false);
  const [toast, setToast] = useState<string>('');

  // New studio state
  const [filters, setFilters] = useState<AdvancedFilterState>(DEFAULT_FILTERS);
  const [contextMenu, setContextMenu] = useState<{ post: MediaPost; x: number; y: number } | null>(null);
  const [infoPostId, setInfoPostId] = useState<number | null>(null);
  const [showNotifications, setShowNotifications] = useState(false);
  const [showQueue, setShowQueue] = useState(false);
  const [pipPostId, setPipPostId] = useState<number | null>(null);

  const [adaptiveMinWidth, setAdaptiveMinWidth] = useState<number>(() =>
    loadJson<number>('rorno_adaptive_min_width', 260),
  );
  const [cacheLimitMb, setCacheLimitMb] = useState<number>(() =>
    loadJson<number>('rorno_cache_limit_mb', 512),
  );
  const [autoCleanupCache, setAutoCleanupCache] = useState<boolean>(() =>
    loadJson<boolean>('rorno_auto_cleanup_cache', true),
  );
  const [hotkeys, setHotkeys] = useState<HotkeyMap>(() => ({
    ...DEFAULT_HOTKEYS,
    ...loadJson<Partial<HotkeyMap>>('rorno_hotkeys', {}),
  }));
  const [queueIds, setQueueIds] = useState<number[]>(() => loadJson<number[]>('rorno_queue_ids', []));
  const [downloadHistory, setDownloadHistory] = useState<DownloadHistoryEntry[]>(() =>
    loadJson<DownloadHistoryEntry[]>('rorno_download_history', SAMPLE_DOWNLOAD_HISTORY),
  );
  const [customPresets, setCustomPresets] = useState<LayoutPreset[]>(() =>
    loadJson<LayoutPreset[]>('rorno_custom_presets', []),
  );
  const [activePresetId, setActivePresetId] = useState<string | null>(null);
  const [navOrder, setNavOrder] = useState<AppTabId[]>(() => {
    const saved = loadJson<AppTabId[]>('rorno_nav_order', DEFAULT_NAV_ORDER);
    return Array.isArray(saved) && saved.length === 3 ? saved : DEFAULT_NAV_ORDER;
  });
  const [pinnedSearches, setPinnedSearches] = useState<PinnedSearchItem[]>(() =>
    loadJson<PinnedSearchItem[]>('rorno_pinned_searches', DEFAULT_PINNED_SEARCHES),
  );
  const [notifPrefs, setNotifPrefs] = useState<NotificationPrefs>(() =>
    loadJson<NotificationPrefs>('rorno_notif_prefs', { downloads: true, system: true, errors: true }),
  );
  const [notifications, setNotifications] = useState<NotificationItem[]>(() => [
    {
      id: 'init-1',
      kind: 'system',
      title: 'Rorno Studio готов',
      message: 'Добавлены инспектор метаданных, контекстное меню, очередь просмотра, пресеты и Cache Manager Pro.',
      timestamp: formatNowShort(),
      read: false,
    },
  ]);

  useEffect(() => {
    try {
      window.localStorage.setItem('rorno_search_history', JSON.stringify(searchHistory));
      window.localStorage.setItem('rorno_adaptive_min_width', JSON.stringify(adaptiveMinWidth));
      window.localStorage.setItem('rorno_cache_limit_mb', JSON.stringify(cacheLimitMb));
      window.localStorage.setItem('rorno_auto_cleanup_cache', JSON.stringify(autoCleanupCache));
      window.localStorage.setItem('rorno_hotkeys', JSON.stringify(hotkeys));
      window.localStorage.setItem('rorno_queue_ids', JSON.stringify(queueIds));
      window.localStorage.setItem('rorno_download_history', JSON.stringify(downloadHistory));
      window.localStorage.setItem('rorno_custom_presets', JSON.stringify(customPresets));
      window.localStorage.setItem('rorno_nav_order', JSON.stringify(navOrder));
      window.localStorage.setItem('rorno_pinned_searches', JSON.stringify(pinnedSearches));
      window.localStorage.setItem('rorno_notif_prefs', JSON.stringify(notifPrefs));
    } catch {
      // Ignore storage quota errors
    }
  }, [
    searchHistory,
    adaptiveMinWidth,
    cacheLimitMb,
    autoCleanupCache,
    hotkeys,
    queueIds,
    downloadHistory,
    customPresets,
    navOrder,
    pinnedSearches,
    notifPrefs,
  ]);

  const showToast = useCallback((message: string) => {
    setToast(message);
    if (toastTimerRef.current !== null) window.clearTimeout(toastTimerRef.current);
    toastTimerRef.current = window.setTimeout(() => {
      setToast('');
      toastTimerRef.current = null;
    }, 1900);
  }, []);

  const pushNotification = useCallback(
    (kind: NotificationKind, title: string, message: string) => {
      if (kind === 'download' && !notifPrefs.downloads) return;
      if (kind === 'system' && !notifPrefs.system) return;
      if (kind === 'error' && !notifPrefs.errors) return;
      const item: NotificationItem = {
        id: `n-${Date.now()}-${Math.random().toString(36).slice(2, 6)}`,
        kind,
        title,
        message,
        timestamp: formatNowShort(),
        read: false,
      };
      setNotifications((prev) => [item, ...prev].slice(0, 40));
    },
    [notifPrefs],
  );

  const likedPosts = useMemo(() => {
    const base = filterPostsByQuery(posts.filter((p) => p.isLiked), likedSearch, likedFilter);
    return applyAdvancedFilters(base, filters);
  }, [posts, likedSearch, likedFilter, filters]);

  const savedPosts = useMemo(() => {
    const base = filterPostsByQuery(posts.filter((p) => p.isDownloaded), savedSearch, filters.type, true);
    return applyAdvancedFilters(base, filters);
  }, [posts, savedSearch, filters]);

  const homePosts = useMemo(() => {
    const base = filterPostsByQuery(posts, tags, filters.type);
    return applyAdvancedFilters(base, filters);
  }, [posts, tags, filters]);

  const queuePosts = useMemo(
    () => queueIds.map((id) => posts.find((p) => p.id === id)).filter((p): p is MediaPost => Boolean(p)),
    [queueIds, posts],
  );

  const visibleCards = useMemo(() => {
    if (activeTab === 'TabHome') return homePosts;
    if (activeTab === 'TabLiked') return likedPosts;
    if (activeTab === 'TabSaved') return savedPosts;
    return [];
  }, [activeTab, homePosts, likedPosts, savedPosts]);

  const viewerPosts = viewerQueueMode ? queuePosts : visibleCards;
  const infoPost = infoPostId !== null ? posts.find((p) => p.id === infoPostId) ?? null : null;
  const pipPost = pipPostId !== null ? posts.find((p) => p.id === pipPostId) ?? null : null;
  const focusedCard = visibleCards[focusedIndex] ?? null;

  const cacheStats = useMemo(() => computeCacheBreakdown(posts), [posts]);
  const unreadNotifCount = notifications.filter((n) => !n.read).length;

  useEffect(() => {
    if (focusedIndex >= visibleCards.length) setFocusedIndex(Math.max(0, visibleCards.length - 1));
    if (viewerIndex !== null && viewerIndex >= viewerPosts.length) {
      setViewerIndex(viewerPosts.length > 0 ? viewerPosts.length - 1 : null);
    }
  }, [visibleCards.length, viewerPosts.length, focusedIndex, viewerIndex]);

  useEffect(() => {
    setViewerIndex(null);
    setViewerQueueMode(false);
    setContextMenu(null);
  }, [activeTab]);

  const handleToggleLike = useCallback(
    (id: number) => {
      onPostsChange(
        posts.map((p) => {
          if (p.id !== id) return p;
          const nextLiked = !p.isLiked;
          return {
            ...p,
            isLiked: nextLiked,
            statusText: computeStatusText({ isLiked: nextLiked, isDownloaded: p.isDownloaded }),
          };
        }),
      );
    },
    [posts, onPostsChange],
  );

  const handleDownload = useCallback(
    (id: number) => {
      const target = posts.find((p) => p.id === id);
      const savedPath = `${downloadFolder}\\rorno_${id}.${target?.isVideo ? 'mp4' : 'jpg'}`;
      onPostsChange(
        posts.map((p) => {
          if (p.id !== id) return p;
          return {
            ...p,
            isDownloaded: true,
            localPath: savedPath,
            statusText: computeStatusText({ isLiked: p.isLiked, isDownloaded: true }),
          };
        }),
      );
      if (target) {
        setDownloadHistory((prev) => [
          {
            id: `dl-${Date.now()}`,
            postId: target.id,
            title: target.title,
            fileSizeMb: target.fileSizeMb,
            path: savedPath,
            timestamp: formatNowFull(),
            status: 'completed' as const,
          },
          ...prev,
        ].slice(0, 50));
        pushNotification('download', `Скачано #${target.id}`, `${target.title} (${target.fileSizeMb.toFixed(1)} МБ)`);
      }
      setStatusMessage(`Сохранено: #${id}`);
      showToast(`Сохранено #${id}`);
    },
    [posts, onPostsChange, downloadFolder, showToast, pushNotification],
  );

  const handleSetRating = useCallback(
    (id: number, rating: number) => {
      onPostsChange(posts.map((p) => (p.id === id ? { ...p, userRating: rating } : p)));
      showToast(rating > 0 ? `Оценка #${id}: ${rating}★` : `Оценка #${id} сброшена`);
    },
    [posts, onPostsChange, showToast],
  );

  const handleSetColorLabel = useCallback(
    (id: number, label: MediaColorLabel) => {
      onPostsChange(posts.map((p) => (p.id === id ? { ...p, colorLabel: label } : p)));
      showToast(`Метка обновлена (#${id})`);
    },
    [posts, onPostsChange, showToast],
  );

  const handleSetNote = useCallback(
    (id: number, note: string) => {
      onPostsChange(posts.map((p) => (p.id === id ? { ...p, note } : p)));
    },
    [posts, onPostsChange],
  );

  const handleTogglePinCache = useCallback(
    (id: number) => {
      const target = posts.find((p) => p.id === id);
      const next = !target?.isPinnedInCache;
      onPostsChange(posts.map((p) => (p.id === id ? { ...p, isPinnedInCache: next } : p)));
      showToast(next ? `#${id} закреплён в кэше` : `#${id} откреплён`);
    },
    [posts, onPostsChange, showToast],
  );

  const handleToggleQueue = useCallback(
    (id: number) => {
      setQueueIds((prev) => {
        if (prev.includes(id)) {
          showToast(`Убрано из очереди #${id}`);
          return prev.filter((item) => item !== id);
        }
        showToast(`Добавлено в очередь #${id}`);
        pushNotification('system', 'Очередь просмотра', `Добавлен пост #${id}`);
        return [...prev, id];
      });
    },
    [showToast, pushNotification],
  );

  const handleMoveQueueItem = useCallback((id: number, direction: -1 | 1) => {
    setQueueIds((prev) => {
      const idx = prev.indexOf(id);
      const nextIdx = idx + direction;
      if (idx < 0 || nextIdx < 0 || nextIdx >= prev.length) return prev;
      const copy = [...prev];
      const tmp = copy[idx];
      copy[idx] = copy[nextIdx];
      copy[nextIdx] = tmp;
      return copy;
    });
  }, []);

  const handleCopyText = useCallback(
    async (text: string, label: string) => {
      try {
        await navigator.clipboard.writeText(text);
      } catch {
        // Ignore clipboard permissions inside iframe
      }
      showToast(label);
    },
    [showToast],
  );

  const handleClearUnpinnedCache = useCallback(() => {
    const freed = posts.filter((p) => !p.isPinnedInCache).reduce((sum, p) => sum + p.fileSizeMb, 0);
    pushNotification(
      'download',
      'Кэш очищен',
      `Освобождено ~${freed.toFixed(1)} МБ. Закреплённые файлы сохранены.`,
    );
    showToast(`Очищено ~${freed.toFixed(1)} МБ (pinned сохранены)`);
  }, [posts, pushNotification, showToast]);

  const handleApplyPreset = useCallback(
    (preset: LayoutPreset) => {
      onThemeChange(preset.themeId);
      onHomeViewModeChange(preset.viewMode);
      onCornerRadiusChange(preset.cornerRadius);
      setAdaptiveMinWidth(preset.adaptiveMinWidth);
      onBlurEnabledChange(preset.blurEnabled);
      onAnimationSpeedChange(preset.animationSpeed);
      onPerformanceModeChange(preset.performanceMode);
      setActivePresetId(preset.id);
      pushNotification('system', 'Layout Preset', `Применён пресет «${preset.name}»`);
      showToast(`Пресет: ${preset.name}`);
    },
    [
      onThemeChange,
      onHomeViewModeChange,
      onCornerRadiusChange,
      onBlurEnabledChange,
      onAnimationSpeedChange,
      onPerformanceModeChange,
      pushNotification,
      showToast,
    ],
  );

  const handleSaveCustomPreset = useCallback(
    (name: string) => {
      const next: LayoutPreset = {
        id: `custom-${Date.now()}`,
        name,
        description: `${themeId.toUpperCase()} · ${homeViewMode} · ${cornerRadius}px · min ${adaptiveMinWidth}px`,
        themeId,
        viewMode: homeViewMode,
        cornerRadius,
        adaptiveMinWidth,
        blurEnabled,
        animationSpeed,
        performanceMode,
      };
      setCustomPresets((prev) => [next, ...prev]);
      setActivePresetId(next.id);
      pushNotification('system', 'Пресет сохранён', `Создана схема «${name}»`);
      showToast(`Сохранён пресет: ${name}`);
    },
    [themeId, homeViewMode, cornerRadius, adaptiveMinWidth, blurEnabled, animationSpeed, performanceMode, pushNotification, showToast],
  );

  const handleSaveCreds = () => {
    setCredNotice('Ключ сохранён (DPAPI)');
    setStatusMessage('Учётные данные API защищены через DPAPI и сохранены.');
    pushNotification('system', 'Учётные данные', 'API-ключ защищён через Windows DPAPI.');
  };

  const handleSearchSubmit = useCallback(
    (rawQuery?: string) => {
      const queryValue = rawQuery !== undefined ? rawQuery : tags;
      if (rawQuery !== undefined) setTags(rawQuery);

      const trimmed = queryValue.trim();
      if (trimmed.length > 0) setSearchHistory((prev) => addSearchHistoryItem(prev, trimmed));

      if (timerRef.current !== null) {
        window.clearInterval(timerRef.current);
        timerRef.current = null;
      }

      const matchedCount = filterPostsByQuery(posts, queryValue, 'all').length;
      const normalized = normalizeSmartQuery(trimmed);
      const aliasHint = trimmed.length > 0 && normalized !== trimmed.toLowerCase() ? ` («${trimmed}» → ${normalized})` : '';

      setIsLoading(true);
      setProgress(12);
      setStatusMessage(trimmed.length > 0 ? `Поиск: ${trimmed}${aliasHint}...` : 'Загрузка страницы 1...');

      let step = 12;
      timerRef.current = window.setInterval(() => {
        step += 28;
        if (step >= 100) {
          if (timerRef.current !== null) window.clearInterval(timerRef.current);
          timerRef.current = null;
          setProgress(100);
          setIsLoading(false);
          setStatusMessage(
            trimmed.length > 0
              ? `Поиск: ${trimmed}${aliasHint} · записей: ${matchedCount}`
              : `Загружено записей: ${matchedCount}`,
          );
        } else {
          setProgress(step);
        }
      }, 120);
    },
    [posts, tags],
  );

  const handleStart = useCallback(() => {
    if (isLoading) return;
    handleSearchSubmit();
  }, [isLoading, handleSearchSubmit]);

  const handleStop = useCallback(() => {
    if (timerRef.current !== null) {
      window.clearInterval(timerRef.current);
      timerRef.current = null;
    }
    setIsLoading(false);
    setStatusMessage('Остановлено пользователем.');
  }, []);

  const handleTagFilter = useCallback(
    (tag: string) => {
      onTabChange('TabHome');
      handleSearchSubmit(tag);
      showToast(`Фильтр по тегу: #${tag}`);
    },
    [onTabChange, handleSearchSubmit, showToast],
  );

  const openViewerForPost = useCallback(
    (post: MediaPost, withInfo = false) => {
      const idx = visibleCards.findIndex((p) => p.id === post.id);
      if (idx >= 0) {
        setFocusedIndex(idx);
        setViewerQueueMode(false);
        setViewerInitialInfo(withInfo);
        setViewerIndex(idx);
      } else {
        setInfoPostId(post.id);
      }
    },
    [visibleCards],
  );

  // Global keyboard shortcuts using customizable HotkeyMap
  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      const target = e.target as HTMLElement | null;
      const tag = target?.tagName?.toLowerCase();
      const isEditing = tag === 'input' || tag === 'textarea' || tag === 'select' || target?.isContentEditable;

      if (e.key === 'F1') {
        e.preventDefault();
        setShowHotkeys((prev) => !prev);
        return;
      }

      if (e.key === 'Escape') {
        if (contextMenu) {
          setContextMenu(null);
        } else if (viewerIndex !== null) {
          e.preventDefault();
          setViewerIndex(null);
        } else if (infoPostId !== null) {
          setInfoPostId(null);
        } else if (showNotifications) {
          setShowNotifications(false);
        } else if (showQueue) {
          setShowQueue(false);
        } else if (showHotkeys) {
          e.preventDefault();
          setShowHotkeys(false);
        } else if (isEditing && target) {
          target.blur();
        }
        return;
      }

      if (isEditing || e.ctrlKey || e.metaKey || e.altKey) return;

      const key = e.key.toLowerCase();

      if (e.key === '?') {
        e.preventDefault();
        setShowHotkeys((prev) => !prev);
        return;
      }

      if (key === '1') { onTabChange('TabHome'); showToast('Главный экран'); return; }
      if (key === '2') { onTabChange('TabLiked'); showToast('Понравившиеся'); return; }
      if (key === '3') { onTabChange('TabSaved'); showToast('Скачанные'); return; }
      if (key === '4') { onTabChange('TabSettings'); showToast('Настройки'); return; }
      if (key === '5') { onTabChange('TabPersonalize'); showToast('Персонализация'); return; }

      if (key === hotkeys.blur.toLowerCase() || (hotkeys.blur === 'b' && key === 'и')) {
        e.preventDefault();
        const next = !blurEnabled;
        onBlurEnabledChange(next);
        showToast(next ? `Блюр включён (${blurStrength}/100)` : 'Блюр выключен');
        return;
      }

      if (key === hotkeys.startStop.toLowerCase() || (hotkeys.startStop === 's' && key === 'ы')) {
        if (activeTab === 'TabHome') {
          e.preventDefault();
          if (isLoading) { handleStop(); showToast('Загрузка остановлена'); }
          else { handleStart(); showToast('Загрузка запущена'); }
        }
        return;
      }

      if (e.key === hotkeys.search || key === hotkeys.search.toLowerCase()) {
        e.preventDefault();
        if (activeTab === 'TabHome') tagsInputRef.current?.focus();
        else if (activeTab === 'TabLiked') likedSearchRef.current?.focus();
        else if (activeTab === 'TabSaved') savedSearchRef.current?.focus();
        return;
      }

      if (viewerIndex !== null && viewerPosts.length > 0) {
        if (e.key === 'ArrowRight') {
          e.preventDefault();
          setViewerIndex(getAdjacentViewerIndex(viewerIndex, viewerPosts.length, 1));
          return;
        }
        if (e.key === 'ArrowLeft') {
          e.preventDefault();
          setViewerIndex(getAdjacentViewerIndex(viewerIndex, viewerPosts.length, -1));
          return;
        }
        const activePost = viewerPosts[viewerIndex];
        if (activePost) {
          if (key === hotkeys.like.toLowerCase()) { e.preventDefault(); handleToggleLike(activePost.id); return; }
          if (key === hotkeys.download.toLowerCase()) { e.preventDefault(); handleDownload(activePost.id); return; }
          if (key === hotkeys.queue.toLowerCase()) { e.preventDefault(); handleToggleQueue(activePost.id); return; }
        }
        return;
      }

      if (visibleCards.length > 0) {
        const cols = getGridColumnsForViewMode(homeViewMode, window.innerWidth);
        if (e.key === 'ArrowRight') { e.preventDefault(); setFocusedIndex((i) => computeNextGridIndex(i, visibleCards.length, cols, 'right')); return; }
        if (e.key === 'ArrowLeft') { e.preventDefault(); setFocusedIndex((i) => computeNextGridIndex(i, visibleCards.length, cols, 'left')); return; }
        if (e.key === 'ArrowDown') { e.preventDefault(); setFocusedIndex((i) => computeNextGridIndex(i, visibleCards.length, cols, 'down')); return; }
        if (e.key === 'ArrowUp') { e.preventDefault(); setFocusedIndex((i) => computeNextGridIndex(i, visibleCards.length, cols, 'up')); return; }

        const currentCard = visibleCards[focusedIndex];
        if (!currentCard) return;

        if (e.key === 'Enter' && target === document.body) {
          e.preventDefault();
          setViewerQueueMode(false);
          setViewerInitialInfo(false);
          setViewerIndex(focusedIndex);
          return;
        }
        if (key === hotkeys.like.toLowerCase()) { e.preventDefault(); handleToggleLike(currentCard.id); return; }
        if (key === hotkeys.download.toLowerCase()) { e.preventDefault(); handleDownload(currentCard.id); return; }
        if (key === hotkeys.queue.toLowerCase()) { e.preventDefault(); handleToggleQueue(currentCard.id); return; }
        if (key === hotkeys.info.toLowerCase()) {
          e.preventDefault();
          setInfoPostId((prev) => (prev === currentCard.id ? null : currentCard.id));
          return;
        }
      }
    };

    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [
    activeTab,
    blurEnabled,
    blurStrength,
    contextMenu,
    focusedIndex,
    handleDownload,
    handleStart,
    handleStop,
    handleToggleLike,
    handleToggleQueue,
    homeViewMode,
    hotkeys,
    infoPostId,
    isLoading,
    onBlurEnabledChange,
    onTabChange,
    showHotkeys,
    showNotifications,
    showQueue,
    showToast,
    viewerIndex,
    viewerPosts,
    visibleCards,
  ]);

  const handleAddField = () => {
    const label = newFieldLabel.trim();
    if (!label) {
      setSettingsNotice('Введите название поля.');
      return;
    }
    const next: CardFieldConfig = {
      id: `f-${Date.now()}`,
      key: 'custom',
      label,
      isEnabled: true,
      customValue: newFieldValue.trim() || '—',
    };
    onCardFieldsChange([...cardFields, next]);
    setNewFieldLabel('');
    setNewFieldValue('');
    setSettingsNotice(`Поле добавлено: ${label}`);
  };

  const handlePickFolder = () => {
    const presets = [
      'C:\\Users\\Demo\\Pictures\\Rorno',
      'D:\\MediaArchive\\Rorno',
      'C:\\Users\\Demo\\Downloads\\RornoCollection',
    ];
    setDownloadFolder(presets[(presets.indexOf(downloadFolder) + 1) % presets.length]);
  };

  const navMeta: Record<AppTabId, { label: string; count?: number; icon: typeof Home }> = {
    TabHome: { label: 'Главный экран', count: homePosts.length, icon: Home },
    TabLiked: { label: 'Понравившиеся', count: posts.filter((p) => p.isLiked).length, icon: Heart },
    TabSaved: { label: 'Скачанные', count: posts.filter((p) => p.isDownloaded).length, icon: Bookmark },
    TabSettings: { label: 'Настройки', icon: Settings },
    TabPersonalize: { label: 'Персонализация', icon: Palette },
  };

  const bottomNavItems: Array<{ id: AppTabId; hint: string }> = [
    { id: 'TabSettings', hint: '4' },
    { id: 'TabPersonalize', hint: '5' },
  ];

  // Adaptive grid inline template style when in grid/compact/tiles modes
  const adaptiveGridStyle: React.CSSProperties | undefined =
    homeViewMode === 'list'
      ? undefined
      : {
          display: 'grid',
          gridTemplateColumns: `repeat(auto-fill, minmax(${
            homeViewMode === 'tiles'
              ? Math.max(130, adaptiveMinWidth - 90)
              : homeViewMode === 'compact'
              ? Math.max(170, adaptiveMinWidth - 45)
              : adaptiveMinWidth
          }px, 1fr))`,
        };

  const allPresets = useMemo(() => [...BUILTIN_LAYOUT_PRESETS, ...customPresets], [customPresets]);
  const availableCovers = useMemo(() => posts.map((p) => p.previewUrl), [posts]);

  const renderFeedCards = (items: MediaPost[], isSavedTab = false) => (
    <div
      className={homeViewMode === 'list' ? getFeedContainerClass('list') : 'grid gap-3'}
      style={adaptiveGridStyle}
      data-testid={isSavedTab ? 'saved-feed-container' : 'home-feed-container'}
      data-view-mode={homeViewMode}
    >
      {items.map((post, idx) => (
        <MediaCard
          key={post.id}
          post={post}
          index={idx}
          viewMode={homeViewMode}
          cardFields={cardFields}
          blurEnabled={blurEnabled}
          blurPhotos={blurPhotos}
          blurVideos={blurVideos}
          blurStrength={blurStrength}
          animationSpeed={animationSpeed}
          performanceMode={performanceMode}
          isKeyboardFocused={focusedIndex === idx}
          isInQueue={queueIds.includes(post.id)}
          onToggleLike={handleToggleLike}
          onDownload={handleDownload}
          onContextMenu={(p, x, y) => {
            setFocusedIndex(idx);
            setContextMenu({ post: p, x, y });
          }}
          onSelect={(p) => {
            setFocusedIndex(idx);
            if (isSavedTab) {
              setSelectedVideo(p);
              setIsVideoPlaying(true);
            }
            setViewerQueueMode(false);
            setViewerInitialInfo(false);
            setViewerIndex(idx);
          }}
        />
      ))}
    </div>
  );

  return (
    <div
      className="mx-auto flex w-full flex-1 flex-col px-3 py-3 md:px-5 md:py-4"
      onClick={() => {
        setShowNotifications(false);
        setShowQueue(false);
      }}
    >
      <div
        className={`relative mx-auto flex w-full flex-col overflow-hidden border transition-all md:h-[calc(100vh-88px)] md:min-h-[620px] ${
          isMaximized ? 'max-w-none' : 'max-w-[1380px]'
        }`}
        style={{
          background: 'var(--r-window)',
          borderColor: 'var(--r-border)',
          borderRadius: isMaximized ? '0px' : 'var(--r-radius)',
          boxShadow: performanceMode ? 'none' : 'var(--r-shadow)',
          fontFamily: appFont,
        }}
        data-testid="rorno-main-window"
      >
        {/* Custom 40px Title Bar */}
        <div
          className="relative flex h-10 shrink-0 items-center justify-between border-b pl-3.5"
          style={{ background: 'var(--r-sidebar)', borderColor: 'var(--r-border)' }}
        >
          <div className="flex items-center gap-2.5">
            <img src="/assets/rorno-icon.png" alt="Rorno" className="h-5 w-5 rounded object-contain" />
            <span className="text-[12.5px] font-bold tracking-tight" style={{ color: 'var(--r-text)' }}>
              RORNO
            </span>
            <span className="hidden text-[12px] sm:inline" style={{ color: 'var(--r-text-secondary)' }}>
              Медиа-библиотека
            </span>
          </div>

          <div className="flex items-center">
            <button
              type="button"
              onClick={(e) => {
                e.stopPropagation();
                setShowQueue((v) => !v);
                setShowNotifications(false);
              }}
              aria-label="Очередь просмотра"
              title="Очередь просмотра"
              className="relative flex h-10 w-10 cursor-pointer items-center justify-center transition-colors hover:bg-[var(--r-hover)]"
              style={{ color: showQueue || queueIds.length > 0 ? 'var(--r-accent)' : 'var(--r-text-secondary)' }}
            >
              <ListVideo className="h-3.5 w-3.5" />
              {queueIds.length > 0 && (
                <span
                  className="font-mono-tabular absolute top-1.5 right-1.5 flex h-3.5 min-w-[14px] items-center justify-center rounded-full px-0.5 text-[9px] font-bold"
                  style={{ background: 'var(--r-accent)', color: 'var(--r-accent-text)' }}
                >
                  {queueIds.length}
                </span>
              )}
            </button>
            <button
              type="button"
              onClick={(e) => {
                e.stopPropagation();
                setShowNotifications((v) => !v);
                setShowQueue(false);
              }}
              aria-label="Центр уведомлений"
              title="Центр уведомлений"
              className="relative flex h-10 w-10 cursor-pointer items-center justify-center transition-colors hover:bg-[var(--r-hover)]"
              style={{ color: showNotifications ? 'var(--r-accent)' : 'var(--r-text-secondary)' }}
            >
              <Bell className="h-3.5 w-3.5" />
              {unreadNotifCount > 0 && (
                <span className="absolute top-2 right-2 h-2 w-2 rounded-full" style={{ background: 'var(--r-accent)' }} />
              )}
            </button>
            <button
              type="button"
              onClick={() => {
                const next = !blurEnabled;
                onBlurEnabledChange(next);
                showToast(next ? `Блюр включён (${blurStrength}/100)` : 'Блюр выключен');
              }}
              aria-label={blurEnabled ? 'Выключить блюр' : 'Включить блюр'}
              title={blurEnabled ? 'Блюр вкл' : 'Блюр выкл'}
              className="flex h-10 w-10 cursor-pointer items-center justify-center transition-colors hover:bg-[var(--r-hover)]"
              style={{ color: blurEnabled ? 'var(--r-accent)' : 'var(--r-text-muted)' }}
            >
              {blurEnabled ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
            </button>
            <button
              type="button"
              onClick={() => setIsMaximized(false)}
              aria-label="Свернуть окно"
              className="flex h-10 w-10 cursor-pointer items-center justify-center transition-colors hover:bg-[var(--r-hover)]"
              style={{ color: 'var(--r-text-secondary)' }}
            >
              <Minus className="h-3.5 w-3.5" />
            </button>
            <button
              type="button"
              onClick={() => setIsMaximized((prev) => !prev)}
              aria-label={isMaximized ? 'Восстановить окно' : 'Развернуть окно'}
              className="flex h-10 w-10 cursor-pointer items-center justify-center transition-colors hover:bg-[var(--r-hover)]"
              style={{ color: 'var(--r-text-secondary)' }}
            >
              <Square className="h-3 w-3" />
            </button>
            <button
              type="button"
              onClick={onLockSession}
              aria-label="Открыть окно приветствия и входа"
              className="flex h-10 w-10 cursor-pointer items-center justify-center transition-colors hover:bg-[#E11D48] hover:text-white"
              style={{ color: 'var(--r-text-secondary)' }}
            >
              <X className="h-3.5 w-3.5" />
            </button>
          </div>

          {showQueue && (
            <WatchQueueDrawer
              posts={queuePosts}
              onPlayQueue={() => {
                setViewerQueueMode(true);
                setViewerInitialInfo(false);
                setViewerIndex(0);
              }}
              onMoveItem={handleMoveQueueItem}
              onRemoveItem={(id) => setQueueIds((prev) => prev.filter((item) => item !== id))}
              onClear={() => setQueueIds([])}
              onClose={() => setShowQueue(false)}
            />
          )}

          {showNotifications && (
            <NotificationCenterPopover
              items={notifications}
              prefs={notifPrefs}
              onPrefsChange={setNotifPrefs}
              onMarkAllRead={() => setNotifications((prev) => prev.map((n) => ({ ...n, read: true })))}
              onClearAll={() => setNotifications([])}
              onClose={() => setShowNotifications(false)}
            />
          )}
        </div>

        {/* Body: Sidebar + Main + Optional Info Drawer */}
        <div className="flex min-h-0 flex-1 flex-col md:flex-row">
          <nav
            aria-label="Разделы Rorno"
            className="flex w-full shrink-0 flex-row justify-between gap-2 overflow-x-auto border-b p-2.5 md:w-[228px] md:flex-col md:overflow-y-auto md:border-r md:border-b-0 md:p-3"
            style={{ background: 'var(--r-sidebar)', borderColor: 'var(--r-border)' }}
          >
            <div className="flex flex-row gap-1 md:flex-col">
              {navOrder.map((tabId) => {
                const item = navMeta[tabId];
                const Icon = item.icon;
                const active = activeTab === tabId;
                return (
                  <button
                    key={tabId}
                    type="button"
                    onClick={() => onTabChange(tabId)}
                    aria-current={active ? 'page' : undefined}
                    className="relative flex cursor-pointer items-center justify-between gap-2 px-3 py-2.5 text-[13px] font-medium whitespace-nowrap transition-all active:scale-[0.985]"
                    style={{
                      borderRadius: 'var(--r-radius-inner)',
                      background: active ? 'var(--r-nav-active)' : 'transparent',
                      color: active ? 'var(--r-text)' : 'var(--r-text-secondary)',
                    }}
                  >
                    <span className="flex items-center gap-2.5">
                      <Icon className="h-4 w-4 shrink-0" style={active ? { color: 'var(--r-accent)' } : undefined} />
                      <span>{item.label}</span>
                    </span>
                    <span
                      className="font-mono-tabular text-[11.5px]"
                      style={{ color: active ? 'var(--r-text)' : 'var(--r-text-muted)' }}
                      data-testid={`counter-${tabId}`}
                    >
                      {item.count}
                    </span>
                  </button>
                );
              })}

              {/* Pinned searches (Navigation Studio) */}
              {pinnedSearches.length > 0 && (
                <div className="mt-3 hidden border-t pt-2.5 md:block" style={{ borderColor: 'var(--r-border)' }}>
                  <div className="mb-1.5 px-2 text-[10px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                    Закреплённые
                  </div>
                  <div className="space-y-1">
                    {pinnedSearches.map((pin) => (
                      <button
                        key={pin.id}
                        type="button"
                        onClick={() => {
                          onTabChange('TabHome');
                          handleSearchSubmit(pin.query);
                        }}
                        className="flex w-full cursor-pointer items-center gap-2 px-2 py-1.5 text-left text-xs transition-colors hover:bg-[var(--r-hover)]"
                        style={{ borderRadius: 'var(--r-radius-inner)', color: 'var(--r-text-secondary)' }}
                      >
                        {pin.coverUrl ? (
                          <img src={pin.coverUrl} alt="" className="h-5 w-5 shrink-0 rounded object-cover" />
                        ) : (
                          <Search className="h-3.5 w-3.5 shrink-0" />
                        )}
                        <span className="truncate">{pin.label}</span>
                      </button>
                    ))}
                  </div>
                </div>
              )}
            </div>

            <div className="flex flex-row gap-1 md:mt-auto md:flex-col md:border-t md:pt-2.5" style={{ borderColor: 'var(--r-border)' }}>
              {bottomNavItems.map(({ id, hint }) => {
                const item = navMeta[id];
                const Icon = item.icon;
                const active = activeTab === id;
                return (
                  <button
                    key={id}
                    type="button"
                    onClick={() => onTabChange(id)}
                    aria-current={active ? 'page' : undefined}
                    className="relative flex cursor-pointer items-center justify-between gap-2 px-3 py-2.5 text-[13px] font-medium whitespace-nowrap transition-all active:scale-[0.985]"
                    style={{
                      borderRadius: 'var(--r-radius-inner)',
                      background: active ? 'var(--r-nav-active)' : 'transparent',
                      color: active ? 'var(--r-text)' : 'var(--r-text-secondary)',
                    }}
                  >
                    <span className="flex items-center gap-2.5">
                      <Icon className="h-4 w-4 shrink-0" style={active ? { color: 'var(--r-accent)' } : undefined} />
                      <span>{item.label}</span>
                    </span>
                    <span className="font-mono-tabular hidden text-[10px] md:inline" style={{ color: 'var(--r-text-muted)' }}>
                      {hint}
                    </span>
                  </button>
                );
              })}
              <button
                type="button"
                onClick={() => setShowHotkeys(true)}
                className="flex cursor-pointer items-center justify-between gap-2 px-3 py-2 text-[12px] whitespace-nowrap transition-colors hover:bg-[var(--r-hover)]"
                style={{ borderRadius: 'var(--r-radius-inner)', color: 'var(--r-text-muted)' }}
              >
                <span className="flex items-center gap-2.5">
                  <Keyboard className="h-3.5 w-3.5 shrink-0" />
                  <span>Клавиши</span>
                </span>
                <span className="font-mono-tabular text-[10px]">F1</span>
              </button>
            </div>
          </nav>

          {/* Main Content Area */}
          <main className="rorno-scroll min-w-0 flex-1 overflow-y-auto p-4 pb-16 md:p-5 md:pb-16">
            <div key={activeTab} className="rorno-view-enter">
              {activeTab === 'TabHome' && (
                <div className="space-y-3" data-testid="tab-home">
                  <div className="space-y-3 border p-3.5" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}>
                    <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-[160px_1fr_auto]">
                      <div>
                        <label htmlFor="user-id" className="mb-1 block text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                          User ID
                        </label>
                        <input
                          id="user-id"
                          type="text"
                          value={userId}
                          onChange={(e) => setUserId(e.target.value)}
                          className="font-mono-tabular h-[34px] w-full border px-2.5 text-[12.5px] outline-none focus:border-[var(--r-accent)]"
                          style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                        />
                      </div>
                      <div>
                        <label htmlFor="api-key" className="mb-1 block text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                          API Key (DPAPI)
                        </label>
                        <input
                          id="api-key"
                          type="password"
                          value={apiKey}
                          onChange={(e) => setApiKey(e.target.value)}
                          className="font-mono-tabular h-[34px] w-full border px-2.5 text-[12.5px] outline-none focus:border-[var(--r-accent)]"
                          style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                        />
                      </div>
                      <div className="flex items-end">
                        <button
                          type="button"
                          onClick={handleSaveCreds}
                          className="h-[34px] cursor-pointer border px-3.5 text-[12.5px] font-semibold whitespace-nowrap transition-all active:scale-[0.98]"
                          style={{ background: 'var(--r-elevated)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                        >
                          Сохранить ключ
                        </button>
                      </div>
                    </div>

                    <div className="grid grid-cols-1 gap-2.5 lg:grid-cols-[1fr_76px_76px_auto_auto]">
                      <SmartSearchInput
                        ref={tagsInputRef}
                        id="tags-input"
                        label="Tags (нажмите / · Enter — поиск)"
                        value={tags}
                        onChange={setTags}
                        onSubmit={handleSearchSubmit}
                        history={searchHistory}
                        onRemoveHistoryItem={(item) => setSearchHistory((prev) => removeSearchHistoryItem(prev, item))}
                        onClearHistory={() => { setSearchHistory([]); showToast('История поиска очищена'); }}
                      />
                      <div>
                        <label htmlFor="limit-input" className="mb-1 block text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                          Limit
                        </label>
                        <input
                          id="limit-input"
                          type="number"
                          min={1}
                          max={100}
                          value={limit}
                          onChange={(e) => setLimit(e.target.value)}
                          className="font-mono-tabular h-[34px] w-full border px-2.5 text-[12.5px] outline-none focus:border-[var(--r-accent)]"
                          style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                        />
                      </div>
                      <div>
                        <label htmlFor="pages-input" className="mb-1 block text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                          Pages
                        </label>
                        <input
                          id="pages-input"
                          type="number"
                          min={1}
                          max={20}
                          value={pages}
                          onChange={(e) => setPages(e.target.value)}
                          className="font-mono-tabular h-[34px] w-full border px-2.5 text-[12.5px] outline-none focus:border-[var(--r-accent)]"
                          style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                        />
                      </div>
                      <label className="flex h-[34px] cursor-pointer items-center gap-2 self-end text-[12.5px] whitespace-nowrap select-none" style={{ color: 'var(--r-text-secondary)' }}>
                        <input type="checkbox" checked={skipHistory} onChange={(e) => setSkipHistory(e.target.checked)} className="h-4 w-4 accent-[var(--r-accent)]" />
                        <span>Пропускать историю</span>
                      </label>
                      <div className="flex items-end gap-2">
                        <button
                          type="button"
                          onClick={handleStart}
                          disabled={isLoading}
                          className="h-[34px] cursor-pointer px-4.5 text-[12.5px] font-semibold whitespace-nowrap disabled:opacity-50"
                          style={{ background: 'var(--r-accent)', color: 'var(--r-accent-text)', borderRadius: 'var(--r-radius-inner)' }}
                        >
                          Старт
                        </button>
                        <button
                          type="button"
                          onClick={handleStop}
                          disabled={!isLoading}
                          className="h-[34px] cursor-pointer border px-4 text-[12.5px] font-semibold whitespace-nowrap disabled:opacity-45"
                          style={{ background: 'var(--r-elevated)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                        >
                          Стоп
                        </button>
                      </div>
                    </div>
                  </div>

                  <AdvancedFilterBar
                    filters={filters}
                    onChange={setFilters}
                    totalCount={posts.length}
                    filteredCount={homePosts.length}
                  />

                  <div className="h-1 w-full overflow-hidden rounded-full" style={{ background: 'var(--r-border)' }}>
                    <div
                      className="h-full transition-all"
                      style={{ width: `${progress}%`, background: 'var(--r-accent)', transitionDuration: performanceMode ? '0ms' : '180ms' }}
                    />
                  </div>

                  <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                    <span style={{ color: 'var(--r-text-secondary)' }}>{statusMessage}</span>
                    {credNotice && <span style={{ color: 'var(--r-success)' }}>{credNotice}</span>}
                  </div>

                  {renderFeedCards(homePosts)}
                  {homePosts.length === 0 && (
                    <div className="border p-8 text-center text-sm" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', color: 'var(--r-text-muted)', borderRadius: 'var(--r-radius)' }}>
                      По текущему фильтру записей не найдено.
                    </div>
                  )}
                </div>
              )}

              {activeTab === 'TabLiked' && (
                <div className="space-y-3" data-testid="tab-liked">
                  <div className="flex flex-col gap-3 border p-3.5 sm:flex-row sm:items-end" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}>
                    <div className="flex-1">
                      <label htmlFor="liked-search" className="mb-1 block text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                        Поиск по тегам / ID / автору (/)
                      </label>
                      <div className="relative">
                        <Search className="pointer-events-none absolute top-1/2 left-2.5 h-3.5 w-3.5 -translate-y-1/2" style={{ color: 'var(--r-text-muted)' }} />
                        <input
                          ref={likedSearchRef}
                          id="liked-search"
                          type="text"
                          value={likedSearch}
                          onChange={(e) => setLikedSearch(e.target.value)}
                          placeholder="Введите тег, ID или автора..."
                          className="h-[34px] w-full border pr-2.5 pl-8 text-[12.5px] outline-none focus:border-[var(--r-accent)]"
                          style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                        />
                      </div>
                    </div>
                    <div className="inline-flex shrink-0 border p-1" style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius-inner)' }}>
                      {([{ id: 'all', label: 'Все' }, { id: 'photo', label: 'Photo' }, { id: 'video', label: 'Video' }] as const).map((opt) => (
                        <button
                          key={opt.id}
                          type="button"
                          onClick={() => setLikedFilter(opt.id)}
                          className="cursor-pointer px-3.5 py-1.5 text-xs font-medium whitespace-nowrap"
                          style={{
                            borderRadius: '5px',
                            background: likedFilter === opt.id ? 'var(--r-accent)' : 'transparent',
                            color: likedFilter === opt.id ? 'var(--r-accent-text)' : 'var(--r-text-secondary)',
                          }}
                        >
                          {opt.label}
                        </button>
                      ))}
                    </div>
                  </div>

                  <AdvancedFilterBar
                    filters={filters}
                    onChange={setFilters}
                    totalCount={posts.filter((p) => p.isLiked).length}
                    filteredCount={likedPosts.length}
                    showTypeSelector={false}
                  />

                  {renderFeedCards(likedPosts)}
                  {likedPosts.length === 0 && (
                    <div className="border p-8 text-center text-sm" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', color: 'var(--r-text-muted)', borderRadius: 'var(--r-radius)' }}>
                      Нет понравившихся записей по выбранному фильтру.
                    </div>
                  )}
                </div>
              )}

              {activeTab === 'TabSaved' && (
                <div className="space-y-4" data-testid="tab-saved">
                  <div className="grid grid-cols-1 gap-2.5 border p-3.5 lg:grid-cols-[1.2fr_auto_1fr]" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}>
                    <div>
                      <label htmlFor="folder-path" className="mb-1 block text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                        Папка сохранения
                      </label>
                      <input
                        id="folder-path"
                        type="text"
                        value={downloadFolder}
                        onChange={(e) => setDownloadFolder(e.target.value)}
                        className="font-mono-tabular h-[34px] w-full border px-2.5 text-[12.5px] outline-none focus:border-[var(--r-accent)]"
                        style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                      />
                    </div>
                    <div className="flex items-end">
                      <button
                        type="button"
                        onClick={handlePickFolder}
                        className="inline-flex h-[34px] cursor-pointer items-center gap-1.5 border px-3.5 text-[12.5px] font-semibold whitespace-nowrap"
                        style={{ background: 'var(--r-elevated)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                      >
                        <FolderOpen className="h-3.5 w-3.5" />
                        <span>Выбрать папку</span>
                      </button>
                    </div>
                    <div>
                      <label htmlFor="saved-search" className="mb-1 block text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                        Локальный поиск (/)
                      </label>
                      <input
                        ref={savedSearchRef}
                        id="saved-search"
                        type="text"
                        value={savedSearch}
                        onChange={(e) => setSavedSearch(e.target.value)}
                        placeholder="Поиск по имени файла, ID или тегу..."
                        className="h-[34px] w-full border px-2.5 text-[12.5px] outline-none focus:border-[var(--r-accent)]"
                        style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                      />
                    </div>
                  </div>

                  {renderFeedCards(savedPosts, true)}

                  <div className="flex flex-wrap items-center justify-between gap-3 border px-4 py-3" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}>
                    <div className="flex items-center gap-3">
                      <button
                        type="button"
                        onClick={() => setIsVideoPlaying((prev) => !prev)}
                        className="flex h-9 w-9 cursor-pointer items-center justify-center rounded-full"
                        style={{ background: 'var(--r-accent)', color: 'var(--r-accent-text)' }}
                      >
                        {isVideoPlaying ? <Pause className="h-4 w-4" /> : <Play className="h-4 w-4 fill-current" />}
                      </button>
                      <div>
                        <div className="text-[13px] font-semibold">
                          {selectedVideo ? `#${selectedVideo.id} — ${selectedVideo.title}` : 'Встроенный медиаплеер (YouTubePlayerControl)'}
                        </div>
                        <div className="text-xs" style={{ color: 'var(--r-text-muted)' }}>
                          {selectedVideo ? selectedVideo.localPath : 'Нажмите на любую карточку выше, чтобы открыть локальный файл.'}
                        </div>
                      </div>
                    </div>
                  </div>

                  <DownloadHistoryPanel
                    entries={downloadHistory}
                    onClear={() => setDownloadHistory([])}
                    onOpenPost={(postId) => {
                      const p = posts.find((item) => item.id === postId);
                      if (p) openViewerForPost(p, true);
                    }}
                  />
                </div>
              )}

              {activeTab === 'TabSettings' && (
                <div className="max-w-[820px] space-y-4" data-testid="tab-settings">
                  <div>
                    <h2 className="text-[22px] font-bold tracking-tight">Настройки</h2>
                    <p className="mt-1 text-[13px]" style={{ color: 'var(--r-text-secondary)' }}>
                      Adaptive Grid, Cache Manager Pro, горячие клавиши, блюр и конструктор метаданных.
                    </p>
                  </div>

                  {/* Home View Mode + Adaptive Grid */}
                  <section className="space-y-4 border p-4.5" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}>
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                        Вид главного экрана & Adaptive Grid
                      </span>
                      <span className="text-[11px]" style={{ color: 'var(--r-text-muted)' }}>
                        {HOME_VIEW_MODE_OPTIONS.find((o) => o.id === homeViewMode)?.label}
                      </span>
                    </div>
                    <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2">
                      {HOME_VIEW_MODE_OPTIONS.map((opt) => {
                        const active = homeViewMode === opt.id;
                        return (
                          <button
                            key={opt.id}
                            type="button"
                            onClick={() => { onHomeViewModeChange(opt.id); showToast(`Вид: ${opt.label}`); }}
                            data-testid={`view-mode-btn-${opt.id}`}
                            className="flex cursor-pointer items-center gap-3.5 border p-3 text-left transition-all"
                            style={{
                              borderRadius: 'var(--r-radius-inner)',
                              background: active ? 'var(--r-nav-active)' : 'var(--r-elevated)',
                              borderColor: active ? 'var(--r-accent)' : 'var(--r-border)',
                            }}
                          >
                            <div className="flex h-10 w-12 shrink-0 items-center justify-center rounded border" style={{ background: 'var(--r-input)', borderColor: active ? 'var(--r-accent)' : 'var(--r-border)' }}>
                              {opt.id === 'list' ? <List className="h-5 w-5" /> : <LayoutGrid className="h-5 w-5" />}
                            </div>
                            <div className="min-w-0">
                              <div className="text-[13px] font-semibold">{opt.label}</div>
                              <div className="mt-0.5 text-[11px] leading-snug" style={{ color: 'var(--r-text-muted)' }}>{opt.description}</div>
                            </div>
                          </button>
                        );
                      })}
                    </div>

                    <div className="border-t pt-3.5" style={{ borderColor: 'var(--r-border)' }}>
                      <div className="mb-1.5 flex items-center justify-between text-xs">
                        <span style={{ color: 'var(--r-text-secondary)' }}>Adaptive Grid — мин. ширина карточки</span>
                        <span className="font-mono-tabular font-semibold">{adaptiveMinWidth} px</span>
                      </div>
                      <input
                        type="range"
                        min={180}
                        max={380}
                        step={10}
                        value={adaptiveMinWidth}
                        onChange={(e) => setAdaptiveMinWidth(Number(e.target.value))}
                        className="rorno-slider"
                      />
                    </div>
                  </section>

                  <CacheManagerPanel
                    posts={posts}
                    cacheLimitMb={cacheLimitMb}
                    autoCleanup={autoCleanupCache}
                    onLimitChange={setCacheLimitMb}
                    onAutoCleanupChange={setAutoCleanupCache}
                    onTogglePinCache={handleTogglePinCache}
                    onClearUnpinned={handleClearUnpinnedCache}
                  />

                  <HotkeyEditorPanel
                    hotkeys={hotkeys}
                    onChange={(next) => {
                      setHotkeys(next);
                      showToast('Горячие клавиши обновлены');
                    }}
                  />

                  {/* Animation speed */}
                  <section className="border p-4.5" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}>
                    <div className="mb-2.5 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                      Скорость анимаций
                    </div>
                    <div className="flex flex-wrap gap-2">
                      {([{ label: 'Плавнее (350 мс)', value: 350 }, { label: 'Резче (120 мс)', value: 120 }, { label: 'Без анимаций (0 мс)', value: 0 }] as const).map((opt) => (
                        <button
                          key={opt.value}
                          type="button"
                          onClick={() => onAnimationSpeedChange(opt.value)}
                          className="cursor-pointer border px-3.5 py-2 text-xs font-medium"
                          style={{
                            borderRadius: 'var(--r-radius-inner)',
                            background: animationSpeed === opt.value ? 'var(--r-accent)' : 'var(--r-elevated)',
                            borderColor: animationSpeed === opt.value ? 'var(--r-accent)' : 'var(--r-border)',
                            color: animationSpeed === opt.value ? 'var(--r-accent-text)' : 'var(--r-text)',
                          }}
                        >
                          {opt.label}
                        </button>
                      ))}
                    </div>
                  </section>

                  {/* Blur */}
                  <section className="border p-4.5" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}>
                    <div className="mb-3 flex items-center justify-between gap-2">
                      <span className="text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                        Блюр медиакарточек
                      </span>
                      <span className="font-mono-tabular text-[11px]" style={{ color: 'var(--r-text-muted)' }}>
                        Клавиша {hotkeys.blur.toUpperCase()}
                      </span>
                    </div>
                    <div className="space-y-2.5">
                      <label className="flex cursor-pointer items-center gap-2.5 text-[13.5px] font-semibold">
                        <input type="checkbox" checked={blurEnabled} onChange={(e) => onBlurEnabledChange(e.target.checked)} className="h-4 w-4 accent-[var(--r-accent)]" />
                        <span>Включить блюр</span>
                      </label>
                      <label className={`flex cursor-pointer items-center gap-2.5 text-[13px] ${!blurEnabled ? 'opacity-45' : ''}`} style={{ color: 'var(--r-text-secondary)' }}>
                        <input type="checkbox" checked={blurPhotos} disabled={!blurEnabled} onChange={(e) => onBlurPhotosChange(e.target.checked)} className="h-4 w-4 accent-[var(--r-accent)]" />
                        <span>Размывать фото до наведения</span>
                      </label>
                      <label className={`flex cursor-pointer items-center gap-2.5 text-[13px] ${!blurEnabled ? 'opacity-45' : ''}`} style={{ color: 'var(--r-text-secondary)' }}>
                        <input type="checkbox" checked={blurVideos} disabled={!blurEnabled} onChange={(e) => onBlurVideosChange(e.target.checked)} className="h-4 w-4 accent-[var(--r-accent)]" />
                        <span>Размывать видео до наведения</span>
                      </label>
                    </div>
                    <div className={`mt-4 ${!blurEnabled ? 'opacity-45' : ''}`}>
                      <div className="mb-1.5 flex items-center justify-between text-xs">
                        <span style={{ color: 'var(--r-text-secondary)' }}>Сила блюра (0–100)</span>
                        <span className="font-mono-tabular font-semibold" data-testid="blur-value-label">
                          {blurEnabled ? `${blurStrength} / 100` : 'Выключен'}
                        </span>
                      </div>
                      <input type="range" min={0} max={100} value={blurStrength} disabled={!blurEnabled} onChange={(e) => onBlurStrengthChange(Number(e.target.value))} className="rorno-slider" />
                    </div>
                  </section>

                  {/* Card Metadata Constructor */}
                  <section className="border p-4.5" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}>
                    <div className="mb-3 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                      Конструктор метаданных карточки
                    </div>
                    <div className="space-y-2">
                      {cardFields.map((field) => (
                        <div key={field.id} className="grid grid-cols-[auto_1fr_140px_auto] items-center gap-2.5">
                          <input
                            type="checkbox"
                            checked={field.isEnabled}
                            onChange={(e) => onCardFieldsChange(cardFields.map((f) => (f.id === field.id ? { ...f, isEnabled: e.target.checked } : f)))}
                            className="h-4 w-4 accent-[var(--r-accent)]"
                          />
                          <input
                            type="text"
                            value={field.label}
                            onChange={(e) => onCardFieldsChange(cardFields.map((f) => (f.id === field.id ? { ...f, label: e.target.value } : f)))}
                            className="h-8 border px-2.5 text-xs outline-none focus:border-[var(--r-accent)]"
                            style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                          />
                          <input
                            type="text"
                            value={field.customValue}
                            placeholder={field.key === 'custom' ? 'Значение' : 'Авто'}
                            disabled={field.key !== 'custom'}
                            onChange={(e) => onCardFieldsChange(cardFields.map((f) => (f.id === field.id ? { ...f, customValue: e.target.value } : f)))}
                            className="h-8 border px-2.5 text-xs outline-none disabled:opacity-45"
                            style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                          />
                          <button
                            type="button"
                            onClick={() => onCardFieldsChange(cardFields.filter((f) => f.id !== field.id))}
                            className="flex h-8 w-8 cursor-pointer items-center justify-center border hover:border-[#E11D48] hover:text-[#E11D48]"
                            style={{ background: 'var(--r-elevated)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius-inner)' }}
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        </div>
                      ))}
                    </div>
                    <div className="mt-4 flex flex-col gap-2 border-t pt-3.5 sm:flex-row" style={{ borderColor: 'var(--r-border)' }}>
                      <input type="text" value={newFieldLabel} onChange={(e) => setNewFieldLabel(e.target.value)} placeholder="Новое поле" className="h-9 flex-1 border px-2.5 text-xs outline-none" style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }} />
                      <input type="text" value={newFieldValue} onChange={(e) => setNewFieldValue(e.target.value)} placeholder="Значение" className="h-9 w-full border px-2.5 text-xs outline-none sm:w-44" style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }} />
                      <button type="button" onClick={handleAddField} className="inline-flex h-9 cursor-pointer items-center justify-center gap-1.5 px-4 text-xs font-semibold" style={{ background: 'var(--r-accent)', color: 'var(--r-accent-text)', borderRadius: 'var(--r-radius-inner)' }}>
                        <Plus className="h-3.5 w-3.5" />
                        <span>Добавить</span>
                      </button>
                    </div>
                    {settingsNotice && <p className="mt-2.5 text-xs" style={{ color: 'var(--r-success)' }}>{settingsNotice}</p>}
                  </section>
                </div>
              )}

              {activeTab === 'TabPersonalize' && (
                <div className="max-w-[820px] space-y-4" data-testid="tab-personalize">
                  <div>
                    <h2 className="text-[22px] font-bold tracking-tight">Персонализация</h2>
                    <p className="mt-1 text-[13px]" style={{ color: 'var(--r-text-secondary)' }}>
                      Layout Presets, Navigation Studio, 6 тем оформления, шрифт и скругления.
                    </p>
                  </div>

                  <LayoutPresetsPanel
                    presets={allPresets}
                    activePresetId={activePresetId}
                    onApplyPreset={handleApplyPreset}
                    onSaveCustomPreset={handleSaveCustomPreset}
                    onDeletePreset={(id) => {
                      setCustomPresets((prev) => prev.filter((p) => p.id !== id));
                      if (activePresetId === id) setActivePresetId(null);
                    }}
                  />

                  <NavigationStudioPanel
                    navOrder={navOrder}
                    onNavOrderChange={setNavOrder}
                    pinnedSearches={pinnedSearches}
                    onAddPinnedSearch={(item) => {
                      setPinnedSearches((prev) => [...prev, item]);
                      showToast(`Закреплено: ${item.label}`);
                    }}
                    onRemovePinnedSearch={(id) => setPinnedSearches((prev) => prev.filter((p) => p.id !== id))}
                    onRunPinnedSearch={(q) => {
                      onTabChange('TabHome');
                      handleSearchSubmit(q);
                    }}
                    availableCovers={availableCovers}
                  />

                  {/* 6 Themes */}
                  <section className="border p-4.5" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}>
                    <div className="mb-3 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                      Тема оформления (6 тем)
                    </div>
                    <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2 lg:grid-cols-3">
                      {RORNO_THEMES.map((theme) => {
                        const active = theme.id === themeId;
                        return (
                          <button
                            key={theme.id}
                            type="button"
                            onClick={() => onThemeChange(theme.id)}
                            className="cursor-pointer border p-3.5 text-left transition-all"
                            style={{
                              borderRadius: 'var(--r-radius-inner)',
                              background: active ? 'var(--r-nav-active)' : 'var(--r-elevated)',
                              borderColor: active ? 'var(--r-accent)' : 'var(--r-border)',
                            }}
                          >
                            <div className="flex items-center justify-between gap-2">
                              <span className="text-[13.5px] font-semibold">{theme.name}</span>
                              <div className="flex items-center gap-1">
                                {theme.swatches.map((hex) => (
                                  <span key={hex} className="h-3.5 w-3.5 rounded-sm border border-white/15" style={{ background: hex }} />
                                ))}
                              </div>
                            </div>
                            <div className="font-mono-tabular mt-1.5 text-[10.5px]" style={{ color: 'var(--r-text-muted)' }}>
                              {theme.subtitle}
                            </div>
                          </button>
                        );
                      })}
                    </div>
                  </section>

                  <section className="space-y-4 border p-4.5" style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}>
                    <div>
                      <label htmlFor="app-font-select" className="mb-1.5 block text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
                        Шрифт интерфейса
                      </label>
                      <select
                        id="app-font-select"
                        value={appFont}
                        onChange={(e) => onFontChange(e.target.value)}
                        className="h-9 w-full max-w-[300px] border px-3 text-[13px] outline-none"
                        style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
                      >
                        {AVAILABLE_FONTS.map((f) => (
                          <option key={f.label} value={f.css}>{f.label}</option>
                        ))}
                      </select>
                    </div>
                    <div>
                      <div className="mb-1.5 flex items-center justify-between text-xs">
                        <span style={{ color: 'var(--r-text-secondary)' }}>Скругление углов</span>
                        <span className="font-mono-tabular font-semibold">{cornerRadius} px</span>
                      </div>
                      <input type="range" min={0} max={20} value={cornerRadius} onChange={(e) => onCornerRadiusChange(Number(e.target.value))} className="rorno-slider" />
                    </div>
                    <label className="flex cursor-pointer items-start gap-3 border-t pt-3.5" style={{ borderColor: 'var(--r-border)' }}>
                      <input type="checkbox" checked={performanceMode} onChange={(e) => onPerformanceModeChange(e.target.checked)} className="mt-0.5 h-4 w-4 accent-[var(--r-accent)]" />
                      <div>
                        <div className="text-[13.5px] font-semibold">Жёсткий режим производительности</div>
                        <p className="mt-0.5 text-xs" style={{ color: 'var(--r-text-muted)' }}>
                          Отключает BlurEffect, тени и плавные анимации.
                        </p>
                      </div>
                    </label>
                  </section>
                </div>
              )}
            </div>
          </main>

          {/* Optional slide-in Media Info Inspector Drawer */}
          {infoPost && viewerIndex === null && (
            <MediaInfoDrawer
              post={infoPost}
              isInQueue={queueIds.includes(infoPost.id)}
              onClose={() => setInfoPostId(null)}
              onToggleLike={handleToggleLike}
              onDownload={handleDownload}
              onToggleQueue={handleToggleQueue}
              onSetRating={handleSetRating}
              onSetColorLabel={handleSetColorLabel}
              onSetNote={handleSetNote}
              onTogglePinCache={handleTogglePinCache}
              onTagClick={handleTagFilter}
            />
          )}
        </div>

        {/* Floating Quick Actions Toolbar */}
        {focusedCard && visibleCards.length > 0 && viewerIndex === null && (
          <FloatingQuickToolbar
            post={focusedCard}
            isInQueue={queueIds.includes(focusedCard.id)}
            blurEnabled={blurEnabled}
            onOpenViewer={() => openViewerForPost(focusedCard, false)}
            onToggleLike={() => handleToggleLike(focusedCard.id)}
            onDownload={() => handleDownload(focusedCard.id)}
            onToggleQueue={() => handleToggleQueue(focusedCard.id)}
            onOpenInfo={() => setInfoPostId((prev) => (prev === focusedCard.id ? null : focusedCard.id))}
            onToggleBlur={() => onBlurEnabledChange(!blurEnabled)}
            onOpenPip={() => setPipPostId(focusedCard.id)}
          />
        )}

        {/* Live Status Bar */}
        <footer
          data-testid="live-status-bar"
          className="font-mono-tabular flex h-7 shrink-0 items-center justify-between gap-3 border-t px-3.5 text-[10.5px]"
          style={{ background: 'var(--r-sidebar)', borderColor: 'var(--r-border)', color: 'var(--r-text-muted)' }}
        >
          <div className="flex items-center gap-3 truncate">
            <span className="inline-flex items-center gap-1.5">
              <span className="h-1.5 w-1.5 rounded-full" style={{ background: isLoading ? 'var(--r-accent)' : 'var(--r-success)' }} />
              {isLoading ? 'Загрузка…' : 'Готов'}
            </span>
            <span>Постов: {visibleCards.length}/{posts.length}</span>
            <span className="hidden sm:inline">Очередь: {queueIds.length}</span>
            <span className="hidden md:inline">Кэш: {cacheStats.totalMb.toFixed(1)}/{cacheLimitMb} МБ</span>
          </div>
          <div className="flex shrink-0 items-center gap-3">
            <span className="hidden sm:inline">Блюр: {blurEnabled ? `${blurStrength}%` : 'выкл'}</span>
            <span className="uppercase">{themeId}</span>
            <span className="hidden md:inline">ПКМ — меню · F1 — клавиши</span>
          </div>
        </footer>

        {/* Right-click Card Context Menu */}
        {contextMenu && (
          <CardContextMenu
            post={contextMenu.post}
            x={contextMenu.x}
            y={contextMenu.y}
            isInQueue={queueIds.includes(contextMenu.post.id)}
            onClose={() => setContextMenu(null)}
            onOpenViewer={(p) => openViewerForPost(p, false)}
            onToggleLike={handleToggleLike}
            onDownload={handleDownload}
            onToggleQueue={handleToggleQueue}
            onOpenInfo={(p) => setInfoPostId(p.id)}
            onSetRating={handleSetRating}
            onSetColorLabel={handleSetColorLabel}
            onTogglePinCache={handleTogglePinCache}
            onCopyText={handleCopyText}
          />
        )}

        {/* Smart PiP floating mini-window */}
        {pipPost && (
          <SmartPipWindow
            post={pipPost}
            onExpand={() => {
              openViewerForPost(pipPost, false);
              setPipPostId(null);
            }}
            onClose={() => setPipPostId(null)}
          />
        )}

        {/* Transient Toast */}
        {toast && (
          <div
            role="status"
            aria-live="polite"
            className="rorno-view-enter pointer-events-none fixed right-6 bottom-12 z-40 border px-3.5 py-2 text-xs font-medium"
            style={{
              background: 'var(--r-elevated)',
              borderColor: 'var(--r-border)',
              color: 'var(--r-text)',
              borderRadius: 'var(--r-radius-inner)',
              boxShadow: 'var(--r-shadow)',
            }}
          >
            {toast}
          </div>
        )}

        {/* Hotkeys Reference Overlay */}
        {showHotkeys && (
          <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 p-4 backdrop-blur-xs" onClick={() => setShowHotkeys(false)}>
            <div
              role="dialog"
              aria-modal="true"
              className="rorno-welcome-enter w-full max-w-[500px] overflow-hidden border p-6"
              style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)', boxShadow: 'var(--r-shadow)' }}
              onClick={(e) => e.stopPropagation()}
            >
              <div className="flex items-center justify-between gap-3">
                <div className="flex items-center gap-2.5">
                  <Keyboard className="h-4 w-4" style={{ color: 'var(--r-accent)' }} />
                  <h3 className="text-base font-bold">Горячие клавиши</h3>
                </div>
                <button type="button" onClick={() => setShowHotkeys(false)} className="flex h-8 w-8 cursor-pointer items-center justify-center rounded-md hover:bg-[var(--r-hover)]">
                  <X className="h-4 w-4" />
                </button>
              </div>
              <div className="mt-4 divide-y text-xs" style={{ borderColor: 'var(--r-border)' }}>
                {[
                  { key: '1 – 5', desc: 'Переключение разделов' },
                  { key: '← ↑ ↓ →', desc: 'Навигация по карточкам / просмотрщику' },
                  { key: 'Enter', desc: 'Открыть выбранную карточку' },
                  { key: hotkeys.like.toUpperCase(), desc: 'Лайк / убрать лайк' },
                  { key: hotkeys.download.toUpperCase(), desc: 'Скачать карточку' },
                  { key: hotkeys.queue.toUpperCase(), desc: 'Добавить / убрать из очереди просмотра' },
                  { key: hotkeys.info.toUpperCase(), desc: 'Открыть / закрыть инспектор метаданных' },
                  { key: hotkeys.blur.toUpperCase(), desc: 'Включить / выключить блюр' },
                  { key: hotkeys.search, desc: 'Фокус на поиск' },
                  { key: 'F1 / ?', desc: 'Эта справка' },
                ].map((item) => (
                  <div key={item.desc} className="flex items-center justify-between gap-4 border-b py-2 last:border-b-0" style={{ borderColor: 'var(--r-border)' }}>
                    <span style={{ color: 'var(--r-text-secondary)' }}>{item.desc}</span>
                    <kbd className="font-mono-tabular shrink-0 border px-2 py-0.5 text-[11px] font-semibold" style={{ background: 'var(--r-elevated)', borderColor: 'var(--r-border)', color: 'var(--r-accent)', borderRadius: '5px' }}>
                      {item.key}
                    </kbd>
                  </div>
                ))}
              </div>
            </div>
          </div>
        )}

        {/* Fullscreen Media Viewer */}
        {viewerIndex !== null && viewerPosts[viewerIndex] && (
          <MediaViewerModal
            posts={viewerPosts}
            activeIndex={viewerIndex}
            initialShowInfo={viewerInitialInfo}
            queueIds={queueIds}
            onIndexChange={(nextIdx) => {
              setViewerIndex(nextIdx);
              if (!viewerQueueMode) setFocusedIndex(nextIdx);
            }}
            onClose={() => {
              setViewerIndex(null);
              setViewerQueueMode(false);
            }}
            onToggleLike={handleToggleLike}
            onDownload={handleDownload}
            onToggleQueue={handleToggleQueue}
            onSetRating={handleSetRating}
            onSetColorLabel={handleSetColorLabel}
            onSetNote={handleSetNote}
            onTogglePinCache={handleTogglePinCache}
            onTagClick={handleTagFilter}
            onOpenPip={(p) => {
              setPipPostId(p.id);
              setViewerIndex(null);
            }}
          />
        )}
      </div>
    </div>
  );
}
