import { useEffect, useMemo, useState } from 'react';
import { Check, Copy, FileCode2, FolderOpen, Search, ShieldCheck } from 'lucide-react';
import type { WpfAuditSummary, WpfFileEntry } from '../types/rorno';

export function SourceExplorer() {
  const [files, setFiles] = useState<WpfFileEntry[]>([]);
  const [audit, setAudit] = useState<WpfAuditSummary | null>(null);
  const [selectedPath, setSelectedPath] = useState<string>('Views/MainWindow.xaml.cs');
  const [fileContent, setFileContent] = useState<string>('');
  const [loadingList, setLoadingList] = useState<boolean>(true);
  const [loadingFile, setLoadingFile] = useState<boolean>(false);
  const [query, setQuery] = useState<string>('');
  const [copied, setCopied] = useState<boolean>(false);
  const [error, setError] = useState<string>('');

  useEffect(() => {
    let active = true;
    setLoadingList(true);
    fetch('/api/wpf/files')
      .then((res) => {
        if (!res.ok) throw new Error('Не удалось загрузить список файлов проекта.');
        return res.json();
      })
      .then((data: { files: WpfFileEntry[]; audit: WpfAuditSummary }) => {
        if (!active) return;
        setFiles(data.files);
        setAudit(data.audit);
        const preferred =
          data.files.find((f) => f.path === 'Views/MainWindow.xaml.cs')?.path ||
          data.files[0]?.path ||
          '';
        if (preferred) setSelectedPath(preferred);
        setLoadingList(false);
      })
      .catch((err) => {
        if (!active) return;
        setError(err instanceof Error ? err.message : 'Ошибка загрузки');
        setLoadingList(false);
      });
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    if (!selectedPath) return;
    let active = true;
    setLoadingFile(true);
    setCopied(false);
    fetch(`/api/wpf/file?path=${encodeURIComponent(selectedPath)}`)
      .then((res) => {
        if (!res.ok) throw new Error('Файл недоступен');
        return res.json();
      })
      .then((data: { content: string }) => {
        if (!active) return;
        setFileContent(data.content);
        setLoadingFile(false);
      })
      .catch(() => {
        if (!active) return;
        setFileContent('Ошибка чтения файла.');
        setLoadingFile(false);
      });
    return () => {
      active = false;
    };
  }, [selectedPath]);

  const grouped = useMemo(() => {
    const q = query.trim().toLowerCase();
    const filtered = q ? files.filter((f) => f.path.toLowerCase().includes(q)) : files;
    const map = new Map<string, WpfFileEntry[]>();
    for (const file of filtered) {
      const list = map.get(file.category) || [];
      list.push(file);
      map.set(file.category, list);
    }
    const order = ['Root', 'Views', 'ViewModels', 'Models', 'Services', 'Themes', 'Controls', 'Converters', 'Properties'];
    return Array.from(map.entries()).sort((a, b) => {
      const ia = order.indexOf(a[0]);
      const ib = order.indexOf(b[0]);
      return (ia === -1 ? 99 : ia) - (ib === -1 ? 99 : ib);
    });
  }, [files, query]);

  const lines = useMemo(() => fileContent.split(/\r?\n/), [fileContent]);

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(fileContent);
      setCopied(true);
      setTimeout(() => setCopied(false), 1800);
    } catch {
      setCopied(false);
    }
  };

  return (
    <div
      className="mx-auto flex h-full w-full max-w-[1380px] flex-col gap-4 px-4 py-4 md:px-6"
      data-testid="source-explorer"
    >
      {/* Static migration audit strip */}
      {audit && (
        <div
          className="flex flex-wrap items-center justify-between gap-4 border px-4 py-3 text-xs"
          style={{
            background: 'var(--r-surface)',
            borderColor: 'var(--r-border)',
            borderRadius: 'var(--r-radius)',
          }}
        >
          <div className="flex items-center gap-2.5">
            <ShieldCheck className="h-4 w-4" style={{ color: 'var(--r-success)' }} />
            <span className="font-semibold" style={{ color: 'var(--r-text)' }}>
              Проверка миграции Rorno.*
            </span>
          </div>
          <div className="font-mono-tabular flex flex-wrap items-center gap-x-4 gap-y-1" style={{ color: 'var(--r-text-secondary)' }}>
            <span>Файлов: {audit.totalFiles}</span>
            <span>XML/XAML: {audit.xmlCount}</span>
            <span>Старые namespace: {audit.oldNamespaceCount}</span>
            <span>x:Class ошибок: {audit.xClassMismatches}</span>
            <span>Заглушек: {audit.placeholderCount}</span>
            <span>C# 7.3 нарушений: {audit.csharp73Issues}</span>
          </div>
        </div>
      )}

      {error && (
        <div className="rounded-lg border border-rose-500/40 bg-rose-500/10 p-3 text-xs text-rose-300">
          {error}
        </div>
      )}

      {/* Split explorer */}
      <div
        className="grid min-h-[600px] flex-1 grid-cols-1 overflow-hidden border lg:grid-cols-[290px_1fr]"
        style={{
          background: 'var(--r-surface)',
          borderColor: 'var(--r-border)',
          borderRadius: 'var(--r-radius)',
        }}
      >
        {/* File tree sidebar */}
        <aside
          className="flex flex-col border-b lg:border-r lg:border-b-0"
          style={{ borderColor: 'var(--r-border)', background: 'var(--r-sidebar)' }}
        >
          <div className="border-b p-3" style={{ borderColor: 'var(--r-border)' }}>
            <div className="relative">
              <Search
                className="pointer-events-none absolute top-1/2 left-2.5 h-3.5 w-3.5 -translate-y-1/2"
                style={{ color: 'var(--r-text-muted)' }}
              />
              <input
                type="text"
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                placeholder="Поиск файла..."
                aria-label="Поиск файла в проекте"
                className="h-8 w-full border pr-2.5 pl-8 text-xs outline-none"
                style={{
                  background: 'var(--r-input)',
                  borderColor: 'var(--r-border)',
                  color: 'var(--r-text)',
                  borderRadius: 'var(--r-radius-inner)',
                }}
              />
            </div>
          </div>

          <div className="rorno-scroll flex-1 overflow-y-auto p-2" style={{ maxHeight: '620px' }}>
            {loadingList ? (
              <div className="p-3 text-xs" style={{ color: 'var(--r-text-muted)' }}>
                Загрузка дерева файлов...
              </div>
            ) : (
              grouped.map(([category, items]) => (
                <div key={category} className="mb-3">
                  <div
                    className="flex items-center gap-1.5 px-2 py-1 text-[10.5px] font-semibold uppercase tracking-[0.06em]"
                    style={{ color: 'var(--r-text-muted)' }}
                  >
                    <FolderOpen className="h-3 w-3" />
                    <span>{category}</span>
                  </div>
                  <div className="space-y-0.5">
                    {items.map((file) => {
                      const active = file.path === selectedPath;
                      const label = file.path.includes('/')
                        ? file.path.split('/').slice(1).join('/')
                        : file.path;
                      return (
                        <button
                          key={file.path}
                          type="button"
                          onClick={() => setSelectedPath(file.path)}
                          className="flex w-full cursor-pointer items-center justify-between gap-2 px-2.5 py-1.5 text-left text-xs transition-colors"
                          style={{
                            borderRadius: 'var(--r-radius-inner)',
                            background: active ? 'var(--r-nav-active)' : 'transparent',
                            color: active ? 'var(--r-text)' : 'var(--r-text-secondary)',
                          }}
                        >
                          <span className="flex min-w-0 items-center gap-1.5">
                            <FileCode2 className="h-3.5 w-3.5 shrink-0 opacity-70" />
                            <span className="truncate">{label}</span>
                          </span>
                          <span
                            className="font-mono-tabular shrink-0 text-[10px]"
                            style={{ color: 'var(--r-text-muted)' }}
                          >
                            {file.lines}
                          </span>
                        </button>
                      );
                    })}
                  </div>
                </div>
              ))
            )}
          </div>
        </aside>

        {/* Code viewer */}
        <section className="flex min-w-0 flex-col">
          <div
            className="flex flex-wrap items-center justify-between gap-3 border-b px-4 py-2.5"
            style={{ borderColor: 'var(--r-border)', background: 'var(--r-elevated)' }}
          >
            <div className="min-w-0">
              <div className="font-mono-tabular truncate text-xs font-semibold" style={{ color: 'var(--r-text)' }}>
                wpf/Rorno/{selectedPath}
              </div>
              <div className="font-mono-tabular mt-0.5 text-[11px]" style={{ color: 'var(--r-text-muted)' }}>
                {lines.length} строк
              </div>
            </div>
            <button
              type="button"
              onClick={handleCopy}
              className="inline-flex h-8 cursor-pointer items-center gap-1.5 border px-3 text-xs font-medium whitespace-nowrap transition-colors"
              style={{
                background: 'var(--r-surface)',
                borderColor: 'var(--r-border)',
                color: 'var(--r-text)',
                borderRadius: 'var(--r-radius-inner)',
              }}
            >
              {copied ? <Check className="h-3.5 w-3.5" style={{ color: 'var(--r-success)' }} /> : <Copy className="h-3.5 w-3.5" />}
              <span>{copied ? 'Скопировано' : 'Копировать'}</span>
            </button>
          </div>

          <div className="rorno-scroll flex-1 overflow-auto p-4" style={{ maxHeight: '620px', background: 'var(--r-window)' }}>
            {loadingFile ? (
              <div className="text-xs" style={{ color: 'var(--r-text-muted)' }}>
                Чтение файла...
              </div>
            ) : (
              <pre className="font-mono-tabular m-0 text-[12px] leading-[1.6]" style={{ color: 'var(--r-text)' }}>
                <code>
                  {lines.map((line, idx) => (
                    <div key={idx} className="flex">
                      <span
                        className="mr-4 inline-block w-9 shrink-0 select-none text-right"
                        style={{ color: 'var(--r-text-muted)' }}
                      >
                        {idx + 1}
                      </span>
                      <span className="whitespace-pre">{line || ' '}</span>
                    </div>
                  ))}
                </code>
              </pre>
            )}
          </div>
        </section>
      </div>
    </div>
  );
}
