import { useState } from 'react';
import { Bell, CheckCheck, Download, Info, Settings, Trash2, AlertTriangle, X } from 'lucide-react';
import type { NotificationItem, NotificationKind, NotificationPrefs } from '../types/rorno';

interface NotificationCenterPopoverProps {
  items: NotificationItem[];
  prefs: NotificationPrefs;
  onPrefsChange: (next: NotificationPrefs) => void;
  onMarkAllRead: () => void;
  onClearAll: () => void;
  onClose: () => void;
}

export function NotificationCenterPopover({
  items,
  prefs,
  onPrefsChange,
  onMarkAllRead,
  onClearAll,
  onClose,
}: NotificationCenterPopoverProps) {
  const [filter, setFilter] = useState<'all' | NotificationKind>('all');
  const [showPrefs, setShowPrefs] = useState(false);

  const filtered = filter === 'all' ? items : items.filter((n) => n.kind === filter);
  const unreadCount = items.filter((n) => !n.read).length;

  return (
    <div
      role="dialog"
      aria-label="Центр уведомлений"
      data-testid="notification-center"
      className="rorno-view-enter absolute top-11 right-2 z-[60] flex w-[340px] max-w-[calc(100vw-24px)] flex-col overflow-hidden border"
      style={{
        background: 'var(--r-surface)',
        borderColor: 'var(--r-border)',
        borderRadius: 'var(--r-radius)',
        boxShadow: 'var(--r-shadow)',
        maxHeight: '460px',
      }}
      onClick={(e) => e.stopPropagation()}
    >
      <div className="flex items-center justify-between border-b px-3.5 py-2.5" style={{ borderColor: 'var(--r-border)' }}>
        <div className="flex items-center gap-2">
          <Bell className="h-3.5 w-3.5" style={{ color: 'var(--r-accent)' }} />
          <span className="text-xs font-bold">Центр уведомлений</span>
          {unreadCount > 0 && (
            <span
              className="font-mono-tabular rounded px-1.5 py-0.5 text-[10px] font-bold"
              style={{ background: 'var(--r-accent)', color: 'var(--r-accent-text)' }}
            >
              {unreadCount}
            </span>
          )}
        </div>
        <div className="flex items-center gap-1">
          <button
            type="button"
            title="Настройки уведомлений"
            onClick={() => setShowPrefs((v) => !v)}
            className="flex h-7 w-7 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)]"
            style={{ color: showPrefs ? 'var(--r-accent)' : 'var(--r-text-secondary)' }}
          >
            <Settings className="h-3.5 w-3.5" />
          </button>
          <button
            type="button"
            title="Отметить все прочитанными"
            onClick={onMarkAllRead}
            className="flex h-7 w-7 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)]"
            style={{ color: 'var(--r-text-secondary)' }}
          >
            <CheckCheck className="h-3.5 w-3.5" />
          </button>
          <button
            type="button"
            title="Очистить историю"
            onClick={onClearAll}
            className="flex h-7 w-7 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)]"
            style={{ color: 'var(--r-text-secondary)' }}
          >
            <Trash2 className="h-3.5 w-3.5" />
          </button>
          <button
            type="button"
            onClick={onClose}
            aria-label="Закрыть уведомления"
            className="flex h-7 w-7 cursor-pointer items-center justify-center rounded hover:bg-[var(--r-hover)]"
            style={{ color: 'var(--r-text-secondary)' }}
          >
            <X className="h-3.5 w-3.5" />
          </button>
        </div>
      </div>

      {showPrefs && (
        <div className="space-y-1.5 border-b px-3.5 py-2.5 text-[11.5px]" style={{ background: 'var(--r-elevated)', borderColor: 'var(--r-border)' }}>
          <div className="text-[10px] font-semibold uppercase tracking-[0.06em]" style={{ color: 'var(--r-text-muted)' }}>
            Типы уведомлений
          </div>
          {(
            [
              { key: 'downloads', label: 'Загрузки и кэш' },
              { key: 'system', label: 'Системные события и пресеты' },
              { key: 'errors', label: 'Ошибки и предупреждения' },
            ] as const
          ).map((item) => (
            <label key={item.key} className="flex cursor-pointer items-center gap-2">
              <input
                type="checkbox"
                checked={prefs[item.key]}
                onChange={(e) => onPrefsChange({ ...prefs, [item.key]: e.target.checked })}
                className="h-3.5 w-3.5 accent-[var(--r-accent)]"
              />
              <span>{item.label}</span>
            </label>
          ))}
        </div>
      )}

      <div className="flex items-center gap-1 border-b px-2.5 py-2 text-[11px]" style={{ borderColor: 'var(--r-border)' }}>
        {(
          [
            { id: 'all', label: 'Все' },
            { id: 'download', label: 'Загрузки' },
            { id: 'system', label: 'Система' },
            { id: 'error', label: 'Ошибки' },
          ] as const
        ).map((tab) => {
          const active = filter === tab.id;
          return (
            <button
              key={tab.id}
              type="button"
              onClick={() => setFilter(tab.id)}
              className="cursor-pointer rounded px-2.5 py-1 font-medium transition-colors"
              style={{
                background: active ? 'var(--r-nav-active)' : 'transparent',
                color: active ? 'var(--r-accent)' : 'var(--r-text-secondary)',
              }}
            >
              {tab.label}
            </button>
          );
        })}
      </div>

      <div className="rorno-scroll flex-1 overflow-y-auto">
        {filtered.length === 0 ? (
          <div className="px-4 py-8 text-center text-xs" style={{ color: 'var(--r-text-muted)' }}>
            Уведомлений пока нет.
          </div>
        ) : (
          filtered.map((n) => {
            const Icon = n.kind === 'download' ? Download : n.kind === 'error' ? AlertTriangle : Info;
            const iconColor =
              n.kind === 'download' ? 'var(--r-success)' : n.kind === 'error' ? '#EF4444' : 'var(--r-accent)';
            return (
              <div
                key={n.id}
                className="flex gap-2.5 border-b px-3.5 py-2.5 text-xs last:border-b-0"
                style={{
                  borderColor: 'var(--r-border)',
                  background: n.read ? 'transparent' : 'var(--r-elevated)',
                }}
              >
                <Icon className="mt-0.5 h-3.5 w-3.5 shrink-0" style={{ color: iconColor }} />
                <div className="min-w-0 flex-1">
                  <div className="flex items-center justify-between gap-2">
                    <span className="truncate font-semibold">{n.title}</span>
                    <span className="font-mono-tabular shrink-0 text-[10px]" style={{ color: 'var(--r-text-muted)' }}>
                      {n.timestamp}
                    </span>
                  </div>
                  <p className="mt-0.5 text-[11px] leading-snug" style={{ color: 'var(--r-text-secondary)' }}>
                    {n.message}
                  </p>
                </div>
              </div>
            );
          })
        )}
      </div>
    </div>
  );
}
