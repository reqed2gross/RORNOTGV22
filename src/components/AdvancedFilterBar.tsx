import { RotateCcw, SlidersHorizontal, Star } from 'lucide-react';
import type {
  AdvancedFilterState,
  MediaColorLabel,
  MediaOrientationFilter,
  MediaSortMode,
  MediaTypeFilter,
} from '../types/rorno';
import { COLOR_LABELS } from '../utils/rornoData';

interface AdvancedFilterBarProps {
  filters: AdvancedFilterState;
  onChange: (next: AdvancedFilterState) => void;
  totalCount: number;
  filteredCount: number;
  showTypeSelector?: boolean;
}

export function AdvancedFilterBar({
  filters,
  onChange,
  totalCount,
  filteredCount,
  showTypeSelector = true,
}: AdvancedFilterBarProps) {
  const hasActiveFilters =
    filters.type !== 'all' ||
    filters.orientation !== 'all' ||
    filters.minRating > 0 ||
    filters.colorLabel !== 'all' ||
    filters.sort !== 'newest';

  const reset = () =>
    onChange({
      type: 'all',
      orientation: 'all',
      minRating: 0,
      colorLabel: 'all',
      sort: 'newest',
    });

  return (
    <div
      className="flex flex-wrap items-center gap-2 border px-3 py-2 text-[11.5px]"
      style={{
        background: 'var(--r-surface)',
        borderColor: 'var(--r-border)',
        borderRadius: 'var(--r-radius-inner)',
      }}
      data-testid="advanced-filter-bar"
    >
      <span className="inline-flex items-center gap-1.5 font-semibold" style={{ color: 'var(--r-text-muted)' }}>
        <SlidersHorizontal className="h-3.5 w-3.5" />
        <span className="hidden sm:inline">Фильтры:</span>
      </span>

      {showTypeSelector && (
        <select
          aria-label="Тип медиа"
          value={filters.type}
          onChange={(e) => onChange({ ...filters, type: e.target.value as MediaTypeFilter })}
          className="h-7 cursor-pointer border px-2 outline-none focus:border-[var(--r-accent)]"
          style={{
            background: 'var(--r-input)',
            borderColor: 'var(--r-border)',
            color: 'var(--r-text)',
            borderRadius: '6px',
          }}
        >
          <option value="all">Все типы</option>
          <option value="photo">Фото</option>
          <option value="video">Видео</option>
        </select>
      )}

      <select
        aria-label="Ориентация"
        value={filters.orientation}
        onChange={(e) => onChange({ ...filters, orientation: e.target.value as MediaOrientationFilter })}
        className="h-7 cursor-pointer border px-2 outline-none focus:border-[var(--r-accent)]"
        style={{
          background: 'var(--r-input)',
          borderColor: 'var(--r-border)',
          color: 'var(--r-text)',
          borderRadius: '6px',
        }}
      >
        <option value="all">Любые пропорции</option>
        <option value="landscape">Альбомная</option>
        <option value="portrait">Портретная</option>
        <option value="square">Квадрат</option>
      </select>

      <select
        aria-label="Минимальная оценка"
        value={String(filters.minRating)}
        onChange={(e) => onChange({ ...filters, minRating: Number(e.target.value) })}
        className="h-7 cursor-pointer border px-2 outline-none focus:border-[var(--r-accent)]"
        style={{
          background: 'var(--r-input)',
          borderColor: 'var(--r-border)',
          color: 'var(--r-text)',
          borderRadius: '6px',
        }}
      >
        <option value="0">Любая оценка</option>
        <option value="3">3★ и выше</option>
        <option value="4">4★ и выше</option>
        <option value="5">Только 5★</option>
      </select>

      <select
        aria-label="Цветовая метка"
        value={filters.colorLabel}
        onChange={(e) => onChange({ ...filters, colorLabel: e.target.value as MediaColorLabel | 'all' })}
        className="h-7 cursor-pointer border px-2 outline-none focus:border-[var(--r-accent)]"
        style={{
          background: 'var(--r-input)',
          borderColor: 'var(--r-border)',
          color: 'var(--r-text)',
          borderRadius: '6px',
        }}
      >
        <option value="all">Все метки</option>
        {COLOR_LABELS.filter((c) => c.id !== 'none').map((c) => (
          <option key={c.id} value={c.id}>
            {c.label}
          </option>
        ))}
      </select>

      <select
        aria-label="Сортировка"
        value={filters.sort}
        onChange={(e) => onChange({ ...filters, sort: e.target.value as MediaSortMode })}
        className="h-7 cursor-pointer border px-2 outline-none focus:border-[var(--r-accent)]"
        style={{
          background: 'var(--r-input)',
          borderColor: 'var(--r-border)',
          color: 'var(--r-text)',
          borderRadius: '6px',
        }}
      >
        <option value="newest">Сначала новые</option>
        <option value="score">По рейтингу поста</option>
        <option value="rating">По моей оценке (★)</option>
        <option value="size">По размеру файла</option>
        <option value="resolution">По разрешению</option>
      </select>

      {filters.minRating > 0 && (
        <span className="inline-flex items-center gap-0.5 font-semibold" style={{ color: '#F59E0B' }}>
          <Star className="h-3 w-3 fill-current" />
          {filters.minRating}+
        </span>
      )}

      {hasActiveFilters && (
        <button
          type="button"
          onClick={reset}
          className="inline-flex h-7 cursor-pointer items-center gap-1 border px-2 text-[11px] transition-colors hover:bg-[var(--r-hover)]"
          style={{
            background: 'var(--r-elevated)',
            borderColor: 'var(--r-border)',
            color: 'var(--r-text-secondary)',
            borderRadius: '6px',
          }}
        >
          <RotateCcw className="h-3 w-3" />
          <span>Сброс</span>
        </button>
      )}

      <span className="font-mono-tabular ml-auto text-[11px]" style={{ color: 'var(--r-text-muted)' }}>
        {filteredCount} / {totalCount}
      </span>
    </div>
  );
}
