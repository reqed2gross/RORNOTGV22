import { forwardRef, useEffect, useId, useMemo, useRef, useState } from 'react';
import { Clock, Search, Tag, Trash2, X } from 'lucide-react';
import { getSearchDropdownItems } from '../utils/rornoLogic';

interface SmartSearchInputProps {
  id: string;
  label: string;
  value: string;
  onChange: (nextValue: string) => void;
  onSubmit: (query: string) => void;
  history: string[];
  onRemoveHistoryItem: (query: string) => void;
  onClearHistory: () => void;
  placeholder?: string;
}

type FlatOption =
  | { kind: 'history'; value: string }
  | { kind: 'suggestion'; value: string; matchedAlias?: string };

export const SmartSearchInput = forwardRef<HTMLInputElement, SmartSearchInputProps>(
  function SmartSearchInput(
    {
      id,
      label,
      value,
      onChange,
      onSubmit,
      history,
      onRemoveHistoryItem,
      onClearHistory,
      placeholder = 'например: 1girl, cat, animated, tokyo',
    },
    forwardedRef,
  ) {
    const [isOpen, setIsOpen] = useState(false);
    const [highlightedIndex, setHighlightedIndex] = useState(-1);
    const containerRef = useRef<HTMLDivElement | null>(null);
    const listboxId = useId();

    const dropdown = useMemo(() => getSearchDropdownItems(value, history), [value, history]);

    const flatOptions = useMemo<FlatOption[]>(() => {
      const items: FlatOption[] = [];
      for (const h of dropdown.history) {
        items.push({ kind: 'history', value: h });
      }
      for (const s of dropdown.suggestions) {
        items.push({ kind: 'suggestion', value: s.tag, matchedAlias: s.matchedAlias });
      }
      return items;
    }, [dropdown.history, dropdown.suggestions]);

    useEffect(() => {
      if (!isOpen) {
        setHighlightedIndex(-1);
        return;
      }
      if (highlightedIndex >= flatOptions.length) {
        setHighlightedIndex(flatOptions.length > 0 ? 0 : -1);
      }
    }, [flatOptions.length, highlightedIndex, isOpen]);

    useEffect(() => {
      const handleClickOutside = (event: MouseEvent) => {
        if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
          setIsOpen(false);
        }
      };
      document.addEventListener('mousedown', handleClickOutside);
      return () => document.removeEventListener('mousedown', handleClickOutside);
    }, []);

    const selectOption = (query: string) => {
      onChange(query);
      setIsOpen(false);
      setHighlightedIndex(-1);
      onSubmit(query);
    };

    const handleKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
      if (e.key === 'ArrowDown') {
        e.preventDefault();
        if (!isOpen) {
          setIsOpen(true);
          setHighlightedIndex(flatOptions.length > 0 ? 0 : -1);
          return;
        }
        if (flatOptions.length > 0) {
          setHighlightedIndex((prev) => (prev + 1) % flatOptions.length);
        }
        return;
      }

      if (e.key === 'ArrowUp') {
        e.preventDefault();
        if (!isOpen) {
          setIsOpen(true);
          setHighlightedIndex(flatOptions.length > 0 ? flatOptions.length - 1 : -1);
          return;
        }
        if (flatOptions.length > 0) {
          setHighlightedIndex((prev) => (prev <= 0 ? flatOptions.length - 1 : prev - 1));
        }
        return;
      }

      if (e.key === 'Enter') {
        e.preventDefault();
        e.stopPropagation();
        if (isOpen && highlightedIndex >= 0 && highlightedIndex < flatOptions.length) {
          selectOption(flatOptions[highlightedIndex].value);
        } else {
          setIsOpen(false);
          setHighlightedIndex(-1);
          onSubmit(value);
        }
        return;
      }

      if (e.key === 'Escape' && isOpen) {
        e.preventDefault();
        e.stopPropagation();
        setIsOpen(false);
        setHighlightedIndex(-1);
      }
    };

    const showDropdown = isOpen && flatOptions.length > 0;
    const activeOptionId =
      showDropdown && highlightedIndex >= 0 ? `${listboxId}-opt-${highlightedIndex}` : undefined;

    return (
      <div ref={containerRef} className="relative">
        <label
          htmlFor={id}
          className="mb-1 block text-[10.5px] font-semibold uppercase tracking-[0.06em]"
          style={{ color: 'var(--r-text-muted)' }}
        >
          {label}
        </label>
        <div className="relative">
          <Search
            className="pointer-events-none absolute top-1/2 left-2.5 h-3.5 w-3.5 -translate-y-1/2"
            style={{ color: 'var(--r-text-muted)' }}
          />
          <input
            ref={forwardedRef}
            id={id}
            type="text"
            role="combobox"
            aria-expanded={showDropdown}
            aria-controls={showDropdown ? listboxId : undefined}
            aria-autocomplete="list"
            aria-activedescendant={activeOptionId}
            value={value}
            autoComplete="off"
            onFocus={() => setIsOpen(true)}
            onChange={(e) => {
              onChange(e.target.value);
              setIsOpen(true);
              setHighlightedIndex(-1);
            }}
            onKeyDown={handleKeyDown}
            placeholder={placeholder}
            className="h-[34px] w-full border pr-8 pl-8 text-[12.5px] outline-none transition-colors focus:border-[var(--r-accent)]"
            style={{
              background: 'var(--r-input)',
              borderColor: showDropdown ? 'var(--r-accent)' : 'var(--r-border)',
              color: 'var(--r-text)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          />
          {value.length > 0 && (
            <button
              type="button"
              aria-label="Очистить поле поиска"
              onMouseDown={(e) => e.preventDefault()}
              onClick={() => {
                onChange('');
                setHighlightedIndex(-1);
                setIsOpen(true);
              }}
              className="absolute top-1/2 right-2 flex h-5 w-5 -translate-y-1/2 cursor-pointer items-center justify-center rounded transition-colors hover:bg-[var(--r-hover)]"
              style={{ color: 'var(--r-text-muted)' }}
            >
              <X className="h-3 w-3" />
            </button>
          )}
        </div>

        {showDropdown && (
          <div
            id={listboxId}
            role="listbox"
            aria-label="История поиска и подсказки тегов"
            data-testid="smart-search-dropdown"
            className="absolute top-full right-0 left-0 z-40 mt-1.5 overflow-hidden border"
            style={{
              background: 'var(--r-elevated)',
              borderColor: 'var(--r-border)',
              borderRadius: 'var(--r-radius-inner)',
              boxShadow: '0 16px 36px rgba(0, 0, 0, 0.52)',
            }}
          >
            {dropdown.history.length > 0 && (
              <div className="p-1.5">
                <div className="flex items-center justify-between px-2 py-1">
                  <span
                    className="text-[10px] font-semibold uppercase tracking-[0.06em]"
                    style={{ color: 'var(--r-text-muted)' }}
                  >
                    Недавние запросы
                  </span>
                  <button
                    type="button"
                    onMouseDown={(e) => e.preventDefault()}
                    onClick={() => {
                      onClearHistory();
                      setHighlightedIndex(-1);
                    }}
                    className="inline-flex cursor-pointer items-center gap-1 rounded px-1.5 py-0.5 text-[10.5px] transition-colors hover:bg-[var(--r-hover)]"
                    style={{ color: 'var(--r-text-muted)' }}
                  >
                    <Trash2 className="h-2.5 w-2.5" />
                    <span>Очистить</span>
                  </button>
                </div>
                <div className="space-y-0.5">
                  {dropdown.history.map((item, idx) => {
                    const isActive = highlightedIndex === idx;
                    return (
                      <div
                        key={`hist-${item}`}
                        className="group flex items-center justify-between rounded-md pr-1 transition-colors"
                        style={{
                          background: isActive ? 'var(--r-nav-active)' : 'transparent',
                        }}
                      >
                        <button
                          id={`${listboxId}-opt-${idx}`}
                          role="option"
                          type="button"
                          aria-selected={isActive}
                          onMouseEnter={() => setHighlightedIndex(idx)}
                          onMouseDown={(e) => e.preventDefault()}
                          onClick={() => selectOption(item)}
                          className="flex min-w-0 flex-1 cursor-pointer items-center gap-2 rounded-md px-2 py-1.5 text-left text-[12.5px] transition-colors hover:bg-[var(--r-hover)]"
                          style={{
                            color: isActive ? 'var(--r-text)' : 'var(--r-text-secondary)',
                          }}
                        >
                          <Clock
                            className="h-3.5 w-3.5 shrink-0"
                            style={{ color: isActive ? 'var(--r-accent)' : 'var(--r-text-muted)' }}
                          />
                          <span className="truncate font-mono-tabular">{item}</span>
                        </button>
                        <button
                          type="button"
                          aria-label={`Удалить запрос "${item}"`}
                          onMouseDown={(e) => e.preventDefault()}
                          onClick={(e) => {
                            e.stopPropagation();
                            onRemoveHistoryItem(item);
                          }}
                          className="flex h-6 w-6 shrink-0 cursor-pointer items-center justify-center rounded transition-colors hover:bg-[var(--r-hover)]"
                          style={{ color: 'var(--r-text-muted)' }}
                        >
                          <X className="h-3 w-3" />
                        </button>
                      </div>
                    );
                  })}
                </div>
              </div>
            )}

            {dropdown.suggestions.length > 0 && (
              <div
                className={`p-1.5 ${dropdown.history.length > 0 ? 'border-t' : ''}`}
                style={{ borderColor: 'var(--r-border)' }}
              >
                <div className="px-2 py-1">
                  <span
                    className="text-[10px] font-semibold uppercase tracking-[0.06em]"
                    style={{ color: 'var(--r-text-muted)' }}
                  >
                    Подсказки тегов
                  </span>
                </div>
                <div className="space-y-0.5">
                  {dropdown.suggestions.map((item, sIdx) => {
                    const flatIdx = dropdown.history.length + sIdx;
                    const isActive = highlightedIndex === flatIdx;
                    return (
                      <button
                        key={`sug-${item.tag}`}
                        id={`${listboxId}-opt-${flatIdx}`}
                        role="option"
                        type="button"
                        aria-selected={isActive}
                        onMouseEnter={() => setHighlightedIndex(flatIdx)}
                        onMouseDown={(e) => e.preventDefault()}
                        onClick={() => selectOption(item.tag)}
                        className="flex w-full cursor-pointer items-center justify-between gap-2 rounded-md px-2 py-1.5 text-left text-[12.5px] transition-colors hover:bg-[var(--r-hover)]"
                        style={{
                          background: isActive ? 'var(--r-nav-active)' : 'transparent',
                          color: isActive ? 'var(--r-text)' : 'var(--r-text-secondary)',
                        }}
                      >
                        <span className="flex min-w-0 items-center gap-2">
                          <Tag
                            className="h-3.5 w-3.5 shrink-0"
                            style={{ color: isActive ? 'var(--r-accent)' : 'var(--r-text-muted)' }}
                          />
                          <span className="truncate font-mono-tabular">{item.tag}</span>
                        </span>
                        {item.matchedAlias && (
                          <span className="shrink-0 text-[11px]" style={{ color: 'var(--r-text-muted)' }}>
                            {item.matchedAlias} → {item.tag}
                          </span>
                        )}
                      </button>
                    );
                  })}
                </div>
              </div>
            )}

            <div
              className="flex items-center justify-between border-t px-2.5 py-1.5 text-[10.5px]"
              style={{
                borderColor: 'var(--r-border)',
                color: 'var(--r-text-muted)',
                background: 'var(--r-surface)',
              }}
            >
              <span>↑↓ выбор · Enter поиск · Esc закрыть</span>
              <span className="font-mono-tabular">1girl · cat · animated</span>
            </div>
          </div>
        )}
      </div>
    );
  },
);
