import { useState } from 'react';
import {
  ArrowDown,
  ArrowUp,
  BookmarkPlus,
  Download,
  HardDrive,
  Keyboard,
  LayoutTemplate,
  Pin,
  PinOff,
  Play,
  Plus,
  RotateCcw,
  Trash2,
  X,
} from 'lucide-react';
import type {
  AppTabId,
  DownloadHistoryEntry,
  HotkeyActionId,
  HotkeyMap,
  LayoutPreset,
  MediaPost,
  PinnedSearchItem,
} from '../types/rorno';
import { DEFAULT_HOTKEYS, HOTKEY_LABELS } from '../utils/rornoData';
import { computeCacheBreakdown } from '../utils/rornoLogic';

/* ----------------------------- Cache Manager Pro ----------------------------- */
export function CacheManagerPanel({
  posts,
  cacheLimitMb,
  autoCleanup,
  onLimitChange,
  onAutoCleanupChange,
  onTogglePinCache,
  onClearUnpinned,
}: {
  posts: MediaPost[];
  cacheLimitMb: number;
  autoCleanup: boolean;
  onLimitChange: (mb: number) => void;
  onAutoCleanupChange: (v: boolean) => void;
  onTogglePinCache: (id: number) => void;
  onClearUnpinned: () => void;
}) {
  const stats = computeCacheBreakdown(posts);
  const usagePct = Math.min(100, Math.round((stats.totalMb / Math.max(1, cacheLimitMb)) * 100));

  return (
    <section
      className="space-y-4 border p-4.5"
      style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}
      data-testid="cache-manager-pro"
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-2 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
          <HardDrive className="h-3.5 w-3.5" />
          <span>Cache Manager Pro</span>
        </div>
        <span className="font-mono-tabular text-xs font-semibold" style={{ color: usagePct > 85 ? '#EF4444' : 'var(--r-text)' }}>
          {stats.totalMb.toFixed(1)} МБ / {cacheLimitMb} МБ ({usagePct}%)
        </span>
      </div>

      {/* Category stacked bar */}
      <div className="flex h-2.5 w-full overflow-hidden rounded-full" style={{ background: 'var(--r-border)' }}>
        <div style={{ width: `${(stats.photoMb / Math.max(1, stats.totalMb)) * usagePct}%`, background: '#38BDF8' }} title={`Фото: ${stats.photoMb} МБ`} />
        <div style={{ width: `${(stats.videoMb / Math.max(1, stats.totalMb)) * usagePct}%`, background: 'var(--r-accent)' }} title={`Видео: ${stats.videoMb} МБ`} />
        <div style={{ width: `${(stats.previewMb / Math.max(1, stats.totalMb)) * usagePct}%`, background: '#A855F7' }} title={`Превью: ${stats.previewMb} МБ`} />
      </div>

      <div className="grid grid-cols-2 gap-2 text-[11.5px] sm:grid-cols-4">
        <StatChip color="#38BDF8" label="Фото" value={`${stats.photoMb} МБ`} />
        <StatChip color="var(--r-accent)" label="Видео" value={`${stats.videoMb} МБ`} />
        <StatChip color="#A855F7" label="Превью" value={`${stats.previewMb} МБ`} />
        <StatChip color="#22C55E" label="Закреплено" value={`${stats.pinnedMb} МБ`} />
      </div>

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-[1fr_auto] sm:items-end">
        <div>
          <div className="mb-1.5 flex items-center justify-between text-xs">
            <span style={{ color: 'var(--r-text-secondary)' }}>Лимит кэша</span>
            <span className="font-mono-tabular font-semibold">{cacheLimitMb} МБ</span>
          </div>
          <input
            type="range"
            min={64}
            max={2048}
            step={64}
            value={cacheLimitMb}
            onChange={(e) => onLimitChange(Number(e.target.value))}
            className="rorno-slider"
          />
        </div>
        <button
          type="button"
          onClick={onClearUnpinned}
          className="inline-flex h-8 cursor-pointer items-center justify-center gap-1.5 border px-3 text-xs font-medium transition-colors hover:border-[#EF4444] hover:text-[#EF4444]"
          style={{
            background: 'var(--r-elevated)',
            borderColor: 'var(--r-border)',
            borderRadius: 'var(--r-radius-inner)',
          }}
        >
          <Trash2 className="h-3.5 w-3.5" />
          <span>Очистить незакреплённый</span>
        </button>
      </div>

      <label className="flex cursor-pointer items-center gap-2 text-xs" style={{ color: 'var(--r-text-secondary)' }}>
        <input
          type="checkbox"
          checked={autoCleanup}
          onChange={(e) => onAutoCleanupChange(e.target.checked)}
          className="h-4 w-4 accent-[var(--r-accent)]"
        />
        <span>Автоочистка старых файлов при превышении лимита</span>
      </label>

      {/* Top largest files */}
      <div className="space-y-1.5 border-t pt-3" style={{ borderColor: 'var(--r-border)' }}>
        <div className="text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
          Топ больших файлов
        </div>
        {stats.topFiles.map((file) => (
          <div
            key={file.id}
            className="flex items-center justify-between gap-2 border px-2.5 py-1.5 text-xs"
            style={{
              background: 'var(--r-elevated)',
              borderColor: 'var(--r-border)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          >
            <div className="min-w-0 flex-1 truncate">
              <span className="font-mono-tabular font-semibold">#{file.id}</span>
              <span className="ml-2" style={{ color: 'var(--r-text-secondary)' }}>{file.title}</span>
            </div>
            <span className="font-mono-tabular shrink-0 text-[11px]" style={{ color: 'var(--r-text-muted)' }}>
              {file.fileSizeMb.toFixed(1)} МБ
            </span>
            <button
              type="button"
              onClick={() => onTogglePinCache(file.id)}
              title={file.isPinnedInCache ? 'Открепить' : 'Закрепить в кэше'}
              className="flex h-6 w-6 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)]"
              style={{ color: file.isPinnedInCache ? 'var(--r-accent)' : 'var(--r-text-muted)' }}
            >
              {file.isPinnedInCache ? <Pin className="h-3 w-3" /> : <PinOff className="h-3 w-3" />}
            </button>
          </div>
        ))}
      </div>
    </section>
  );
}

function StatChip({ color, label, value }: { color: string; label: string; value: string }) {
  return (
    <div
      className="flex items-center justify-between gap-2 border px-2.5 py-1.5"
      style={{ background: 'var(--r-elevated)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius-inner)' }}
    >
      <span className="flex items-center gap-1.5 text-[11px]" style={{ color: 'var(--r-text-secondary)' }}>
        <span className="h-2 w-2 rounded-full" style={{ background: color }} />
        {label}
      </span>
      <span className="font-mono-tabular font-semibold">{value}</span>
    </div>
  );
}

/* ----------------------------- Custom Hotkeys Editor ----------------------------- */
export function HotkeyEditorPanel({
  hotkeys,
  onChange,
}: {
  hotkeys: HotkeyMap;
  onChange: (next: HotkeyMap) => void;
}) {
  const [capturing, setCapturing] = useState<HotkeyActionId | null>(null);

  const handleKeyCapture = (action: HotkeyActionId, e: React.KeyboardEvent) => {
    e.preventDefault();
    e.stopPropagation();
    if (e.key === 'Escape') {
      setCapturing(null);
      return;
    }
    const nextKey = e.key.length === 1 ? e.key.toLowerCase() : e.key;
    onChange({ ...hotkeys, [action]: nextKey });
    setCapturing(null);
  };

  return (
    <section
      className="space-y-3 border p-4.5"
      style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}
      data-testid="custom-hotkeys-panel"
    >
      <div className="flex items-center justify-between gap-2">
        <div className="flex items-center gap-2 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
          <Keyboard className="h-3.5 w-3.5" />
          <span>Настраиваемые горячие клавиши</span>
        </div>
        <button
          type="button"
          onClick={() => onChange(DEFAULT_HOTKEYS)}
          className="inline-flex cursor-pointer items-center gap-1 text-[11px] hover:underline"
          style={{ color: 'var(--r-text-muted)' }}
        >
          <RotateCcw className="h-3 w-3" />
          Сбросить
        </button>
      </div>

      <div className="divide-y border" style={{ borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius-inner)' }}>
        {(Object.keys(HOTKEY_LABELS) as HotkeyActionId[]).map((action) => {
          const isCapturing = capturing === action;
          return (
            <div key={action} className="flex items-center justify-between gap-3 px-3 py-2 text-xs">
              <span style={{ color: 'var(--r-text-secondary)' }}>{HOTKEY_LABELS[action]}</span>
              <button
                type="button"
                onClick={() => setCapturing(isCapturing ? null : action)}
                onKeyDown={(e) => {
                  if (isCapturing) handleKeyCapture(action, e);
                }}
                onBlur={() => setCapturing(null)}
                className="font-mono-tabular min-w-[68px] cursor-pointer border px-2.5 py-1 text-center text-[11px] font-semibold uppercase transition-colors"
                style={{
                  background: isCapturing ? 'var(--r-nav-active)' : 'var(--r-elevated)',
                  borderColor: isCapturing ? 'var(--r-accent)' : 'var(--r-border)',
                  color: isCapturing ? 'var(--r-accent)' : 'var(--r-text)',
                  borderRadius: '5px',
                }}
              >
                {isCapturing ? 'Нажмите...' : hotkeys[action]}
              </button>
            </div>
          );
        })}
      </div>
    </section>
  );
}

/* ----------------------------- Layout Presets ----------------------------- */
export function LayoutPresetsPanel({
  presets,
  activePresetId,
  onApplyPreset,
  onSaveCustomPreset,
  onDeletePreset,
}: {
  presets: LayoutPreset[];
  activePresetId: string | null;
  onApplyPreset: (preset: LayoutPreset) => void;
  onSaveCustomPreset: (name: string) => void;
  onDeletePreset: (id: string) => void;
}) {
  const [name, setName] = useState('');

  return (
    <section
      className="space-y-3 border p-4.5"
      style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}
      data-testid="layout-presets-panel"
    >
      <div className="flex items-center gap-2 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
        <LayoutTemplate className="h-3.5 w-3.5" />
        <span>Layout Presets (схемы интерфейса)</span>
      </div>

      <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
        {presets.map((preset) => {
          const active = preset.id === activePresetId;
          return (
            <div
              key={preset.id}
              className="flex flex-col justify-between gap-2 border p-3 transition-colors"
              style={{
                background: active ? 'var(--r-nav-active)' : 'var(--r-elevated)',
                borderColor: active ? 'var(--r-accent)' : 'var(--r-border)',
                borderRadius: 'var(--r-radius-inner)',
              }}
            >
              <div>
                <div className="flex items-center justify-between gap-2">
                  <span className="text-[13px] font-semibold">{preset.name}</span>
                  {!preset.isBuiltIn && (
                    <button
                      type="button"
                      onClick={() => onDeletePreset(preset.id)}
                      aria-label={`Удалить пресет ${preset.name}`}
                      className="cursor-pointer text-[var(--r-text-muted)] hover:text-[#EF4444]"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  )}
                </div>
                <p className="mt-1 text-[11px] leading-snug" style={{ color: 'var(--r-text-muted)' }}>
                  {preset.description}
                </p>
              </div>
              <button
                type="button"
                onClick={() => onApplyPreset(preset)}
                className="h-7 w-full cursor-pointer border text-[11.5px] font-semibold transition-colors hover:opacity-90"
                style={{
                  background: active ? 'var(--r-accent)' : 'var(--r-input)',
                  borderColor: active ? 'var(--r-accent)' : 'var(--r-border)',
                  color: active ? 'var(--r-accent-text)' : 'var(--r-text)',
                  borderRadius: '6px',
                }}
              >
                {active ? 'Применено' : 'Применить'}
              </button>
            </div>
          );
        })}
      </div>

      <div className="flex flex-col gap-2 border-t pt-3 sm:flex-row" style={{ borderColor: 'var(--r-border)' }}>
        <input
          type="text"
          value={name}
          onChange={(e) => setName(e.target.value)}
          placeholder="Название своего пресета (напр. Ночной разбор)"
          className="h-8 flex-1 border px-2.5 text-xs outline-none focus:border-[var(--r-accent)]"
          style={{
            background: 'var(--r-input)',
            borderColor: 'var(--r-border)',
            color: 'var(--r-text)',
            borderRadius: 'var(--r-radius-inner)',
          }}
        />
        <button
          type="button"
          onClick={() => {
            if (!name.trim()) return;
            onSaveCustomPreset(name.trim());
            setName('');
          }}
          className="inline-flex h-8 cursor-pointer items-center justify-center gap-1.5 px-3.5 text-xs font-semibold"
          style={{
            background: 'var(--r-accent)',
            color: 'var(--r-accent-text)',
            borderRadius: 'var(--r-radius-inner)',
          }}
        >
          <Plus className="h-3.5 w-3.5" />
          <span>Сохранить текущую</span>
        </button>
      </div>
    </section>
  );
}

/* ----------------------------- Navigation Studio ----------------------------- */
const TAB_LABELS: Record<AppTabId, string> = {
  TabHome: 'Главный экран',
  TabLiked: 'Понравившиеся',
  TabSaved: 'Скачанные',
  TabSettings: 'Настройки',
  TabPersonalize: 'Персонализация',
};

export function NavigationStudioPanel({
  navOrder,
  onNavOrderChange,
  pinnedSearches,
  onAddPinnedSearch,
  onRemovePinnedSearch,
  onRunPinnedSearch,
  availableCovers,
}: {
  navOrder: AppTabId[];
  onNavOrderChange: (next: AppTabId[]) => void;
  pinnedSearches: PinnedSearchItem[];
  onAddPinnedSearch: (item: PinnedSearchItem) => void;
  onRemovePinnedSearch: (id: string) => void;
  onRunPinnedSearch: (query: string) => void;
  availableCovers: string[];
}) {
  const [label, setLabel] = useState('');
  const [query, setQuery] = useState('');
  const [coverUrl, setCoverUrl] = useState(availableCovers[0] ?? '');

  const move = (idx: number, dir: -1 | 1) => {
    const target = idx + dir;
    if (target < 0 || target >= navOrder.length) return;
    const copy = [...navOrder];
    const tmp = copy[idx];
    copy[idx] = copy[target];
    copy[target] = tmp;
    onNavOrderChange(copy);
  };

  return (
    <section
      className="space-y-4 border p-4.5"
      style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}
      data-testid="navigation-studio-panel"
    >
      <div className="flex items-center gap-2 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
        <BookmarkPlus className="h-3.5 w-3.5" />
        <span>Navigation Studio & Custom Covers</span>
      </div>

      {/* Section ordering */}
      <div className="space-y-1.5">
        <div className="text-xs font-medium" style={{ color: 'var(--r-text-secondary)' }}>
          Порядок основных разделов в боковой панели
        </div>
        {navOrder.map((tabId, idx) => (
          <div
            key={tabId}
            className="flex items-center justify-between border px-3 py-1.5 text-xs"
            style={{ background: 'var(--r-elevated)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius-inner)' }}
          >
            <span className="font-medium">{TAB_LABELS[tabId]}</span>
            <div className="flex items-center gap-1">
              <button
                type="button"
                disabled={idx === 0}
                onClick={() => move(idx, -1)}
                className="flex h-6 w-6 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)] disabled:opacity-30"
              >
                <ArrowUp className="h-3.5 w-3.5" />
              </button>
              <button
                type="button"
                disabled={idx === navOrder.length - 1}
                onClick={() => move(idx, 1)}
                className="flex h-6 w-6 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)] disabled:opacity-30"
              >
                <ArrowDown className="h-3.5 w-3.5" />
              </button>
            </div>
          </div>
        ))}
      </div>

      {/* Pinned searches with custom covers */}
      <div className="space-y-2 border-t pt-3" style={{ borderColor: 'var(--r-border)' }}>
        <div className="text-xs font-medium" style={{ color: 'var(--r-text-secondary)' }}>
          Закреплённые поиски (с обложками)
        </div>
        <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
          {pinnedSearches.map((pin) => (
            <div
              key={pin.id}
              className="flex items-center gap-2.5 border p-2 text-xs"
              style={{ background: 'var(--r-elevated)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius-inner)' }}
            >
              {pin.coverUrl && (
                <img src={pin.coverUrl} alt={pin.label} className="h-9 w-9 shrink-0 rounded object-cover" />
              )}
              <button
                type="button"
                onClick={() => onRunPinnedSearch(pin.query)}
                className="min-w-0 flex-1 cursor-pointer text-left"
              >
                <div className="truncate font-semibold hover:text-[var(--r-accent)]">{pin.label}</div>
                <div className="font-mono-tabular truncate text-[10.5px]" style={{ color: 'var(--r-text-muted)' }}>
                  {pin.query}
                </div>
              </button>
              <button
                type="button"
                onClick={() => onRemovePinnedSearch(pin.id)}
                className="cursor-pointer p-1 text-[var(--r-text-muted)] hover:text-[#EF4444]"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            </div>
          ))}
        </div>

        <div className="grid grid-cols-1 gap-2 pt-1 sm:grid-cols-[1fr_1fr_auto_auto]">
          <input
            type="text"
            value={label}
            onChange={(e) => setLabel(e.target.value)}
            placeholder="Название ярлыка"
            className="h-8 border px-2.5 text-xs outline-none focus:border-[var(--r-accent)]"
            style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
          />
          <input
            type="text"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Теги (напр. tokyo night)"
            className="h-8 border px-2.5 text-xs outline-none focus:border-[var(--r-accent)]"
            style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
          />
          <select
            aria-label="Обложка ярлыка"
            value={coverUrl}
            onChange={(e) => setCoverUrl(e.target.value)}
            className="h-8 border px-2 text-xs outline-none"
            style={{ background: 'var(--r-input)', borderColor: 'var(--r-border)', color: 'var(--r-text)', borderRadius: 'var(--r-radius-inner)' }}
          >
            {availableCovers.map((url, idx) => (
              <option key={url} value={url}>
                Обложка {idx + 1}
              </option>
            ))}
          </select>
          <button
            type="button"
            onClick={() => {
              if (!label.trim() || !query.trim()) return;
              onAddPinnedSearch({
                id: `pin-${Date.now()}`,
                label: label.trim(),
                query: query.trim(),
                coverUrl,
              });
              setLabel('');
              setQuery('');
            }}
            className="h-8 cursor-pointer px-3 text-xs font-semibold"
            style={{ background: 'var(--r-accent)', color: 'var(--r-accent-text)', borderRadius: 'var(--r-radius-inner)' }}
          >
            Закрепить
          </button>
        </div>
      </div>
    </section>
  );
}

/* ----------------------------- Download History ----------------------------- */
export function DownloadHistoryPanel({
  entries,
  onClear,
  onOpenPost,
}: {
  entries: DownloadHistoryEntry[];
  onClear: () => void;
  onOpenPost: (postId: number) => void;
}) {
  return (
    <section
      className="space-y-2.5 border p-4"
      style={{ background: 'var(--r-surface)', borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius)' }}
      data-testid="download-history-panel"
    >
      <div className="flex items-center justify-between gap-2">
        <div className="flex items-center gap-2 text-[10.5px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
          <Download className="h-3.5 w-3.5" />
          <span>История загрузок ({entries.length})</span>
        </div>
        {entries.length > 0 && (
          <button
            type="button"
            onClick={onClear}
            className="cursor-pointer text-[11px] hover:underline"
            style={{ color: 'var(--r-text-muted)' }}
          >
            Очистить
          </button>
        )}
      </div>

      {entries.length === 0 ? (
        <div className="py-4 text-center text-xs" style={{ color: 'var(--r-text-muted)' }}>
          История загрузок пуста.
        </div>
      ) : (
        <div className="divide-y border" style={{ borderColor: 'var(--r-border)', borderRadius: 'var(--r-radius-inner)' }}>
          {entries.slice(0, 8).map((entry) => (
            <div key={entry.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-xs">
              <div className="min-w-0 flex-1">
                <button
                  type="button"
                  onClick={() => onOpenPost(entry.postId)}
                  className="cursor-pointer font-semibold hover:text-[var(--r-accent)]"
                >
                  #{entry.postId} — {entry.title}
                </button>
                <div className="font-mono-tabular truncate text-[10.5px]" style={{ color: 'var(--r-text-muted)' }}>
                  {entry.path}
                </div>
              </div>
              <span className="font-mono-tabular text-[11px]" style={{ color: 'var(--r-text-secondary)' }}>
                {entry.fileSizeMb.toFixed(1)} МБ
              </span>
              <span className="font-mono-tabular text-[10.5px]" style={{ color: 'var(--r-text-muted)' }}>
                {entry.timestamp}
              </span>
            </div>
          ))}
        </div>
      )}
    </section>
  );
}

/* ----------------------------- Smart PiP Window ----------------------------- */
export function SmartPipWindow({
  post,
  onExpand,
  onClose,
}: {
  post: MediaPost;
  onExpand: () => void;
  onClose: () => void;
}) {
  return (
    <div
      data-testid="smart-pip-window"
      className="rorno-view-enter fixed right-5 bottom-12 z-[65] w-[264px] overflow-hidden border"
      style={{
        background: 'var(--r-elevated)',
        borderColor: 'var(--r-accent)',
        borderRadius: 'var(--r-radius)',
        boxShadow: 'var(--r-shadow)',
      }}
    >
      <div className="relative cursor-pointer" onClick={onExpand}>
        <img src={post.previewUrl} alt={post.title} className="aspect-[16/10] w-full object-cover" />
        <span className="absolute top-1.5 left-1.5 rounded bg-black/75 px-1.5 py-0.5 text-[9.5px] font-bold text-white">
          PiP · {post.isVideo ? 'VIDEO' : 'PHOTO'}
        </span>
        {post.isVideo && (
          <span className="absolute inset-0 flex items-center justify-center bg-black/15">
            <Play className="h-8 w-8 fill-white text-white drop-shadow" />
          </span>
        )}
      </div>
      <div className="flex items-center justify-between gap-2 px-2.5 py-2 text-xs">
        <div className="min-w-0 flex-1">
          <div className="truncate font-semibold">{post.title}</div>
          <div className="font-mono-tabular text-[10px]" style={{ color: 'var(--r-text-muted)' }}>
            #{post.id} · {post.width}×{post.height}
          </div>
        </div>
        <button
          type="button"
          onClick={onClose}
          aria-label="Закрыть Smart PiP"
          className="flex h-6 w-6 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)]"
        >
          <X className="h-3.5 w-3.5" />
        </button>
      </div>
    </div>
  );
}
