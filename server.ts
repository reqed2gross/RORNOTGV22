import express from 'express';
import fs from 'fs';
import path from 'path';
import JSZip from 'jszip';
import { fileURLToPath } from 'url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const WPF_ROOT = path.resolve(__dirname, 'wpf', 'Rorno');
const DIST_DIR = path.resolve(__dirname, 'dist');
const PORT = Number(process.env.PORT) || 3000;

interface WpfFileEntry {
  path: string;
  size: number;
  lines: number;
  category: string;
  language: string;
}

function detectCategory(relPath: string): string {
  const first = relPath.split('/')[0];
  if (relPath.includes('/')) {
    return first;
  }
  return 'Root';
}

function isBinaryAsset(relPath: string): boolean {
  const lower = relPath.toLowerCase();
  return lower.endsWith('.ico') || lower.endsWith('.png') || lower.endsWith('.jpg') || lower.endsWith('.jpeg');
}

function detectLanguage(relPath: string): string {
  const lower = relPath.toLowerCase();
  if (isBinaryAsset(lower)) return 'binary';
  if (lower.endsWith('.cs')) return 'csharp';
  if (lower.endsWith('.xaml') || lower.endsWith('.csproj') || lower.endsWith('.config')) return 'xml';
  if (lower.endsWith('.md')) return 'markdown';
  if (lower.endsWith('.sln')) return 'text';
  return 'text';
}

function collectWpfFiles(dir: string, base: string = dir): string[] {
  if (!fs.existsSync(dir)) return [];
  const entries = fs.readdirSync(dir, { withFileTypes: true });
  const results: string[] = [];
  for (const entry of entries) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      results.push(...collectWpfFiles(full, base));
    } else if (entry.isFile()) {
      results.push(path.relative(base, full).replace(/\\/g, '/'));
    }
  }
  return results.sort();
}

function safeResolveWpfPath(relPath: string): string | null {
  if (!relPath || relPath.includes('\0')) return null;
  const normalized = path.posix.normalize(relPath.replace(/\\/g, '/')).replace(/^\/+/, '');
  const resolved = path.resolve(WPF_ROOT, normalized);
  if (!resolved.startsWith(WPF_ROOT + path.sep) && resolved !== WPF_ROOT) {
    return null;
  }
  return resolved;
}

function computeAudit(relPaths: string[]) {
  let oldNamespaceCount = 0;
  let placeholderCount = 0;
  let xClassMismatches = 0;
  let csharp73Issues = 0;
  let xmlCount = 0;

  for (const rel of relPaths) {
    if (isBinaryAsset(rel)) {
      continue;
    }
    const full = path.join(WPF_ROOT, rel);
    const content = fs.readFileSync(full, 'utf8');

    if (/Rule34\.(Views|ViewModels|Models|Services|App|Converters|Controls)/.test(content)) {
      oldNamespaceCount++;
    }
    if (/\/\/\s*\.\.\./.test(content)) {
      placeholderCount++;
    }
    if (rel.endsWith('.cs')) {
      if (/^\s*namespace\s+[\w.]+\s*;/m.test(content) || /\busing\s+var\s+/.test(content)) {
        csharp73Issues++;
      }
    }
    if (rel.endsWith('.xaml') || rel.endsWith('.csproj') || rel.endsWith('.config')) {
      xmlCount++;
    }
    if (rel.endsWith('.xaml')) {
      const m = content.match(/x:Class="([^"]+)"/);
      if (m) {
        const parts = m[1].split('.');
        const cls = parts.pop() || '';
        const ns = parts.join('.');
        const csFull = path.join(WPF_ROOT, rel + '.cs');
        if (!fs.existsSync(csFull)) {
          xClassMismatches++;
        } else {
          const cs = fs.readFileSync(csFull, 'utf8');
          if (!cs.includes('namespace ' + ns) || !new RegExp(`class\\s+${cls}\\b`).test(cs)) {
            xClassMismatches++;
          }
        }
      }
    }
  }

  return {
    totalFiles: relPaths.length,
    xmlCount,
    oldNamespaceCount,
    placeholderCount,
    xClassMismatches,
    csharp73Issues,
    clean: oldNamespaceCount === 0 && placeholderCount === 0 && xClassMismatches === 0 && csharp73Issues === 0,
  };
}

async function startServer() {
  const app = express();
  app.use(express.json());

  app.get('/api/wpf/files', (_req, res) => {
    try {
      const relPaths = collectWpfFiles(WPF_ROOT);
      const files: WpfFileEntry[] = relPaths.map((rel) => {
        const full = path.join(WPF_ROOT, rel);
        const stat = fs.statSync(full);
        const lines = isBinaryAsset(rel)
          ? 0
          : fs.readFileSync(full, 'utf8').split(/\r?\n/).length;
        return {
          path: rel,
          size: stat.size,
          lines,
          category: detectCategory(rel),
          language: detectLanguage(rel),
        };
      });
      res.json({
        files,
        audit: computeAudit(relPaths),
      });
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Failed to list files';
      res.status(500).json({ error: message });
    }
  });

  app.get('/api/wpf/file', (req, res) => {
    const rel = typeof req.query.path === 'string' ? req.query.path : '';
    const full = safeResolveWpfPath(rel);
    if (!full || !fs.existsSync(full) || !fs.statSync(full).isFile()) {
      res.status(404).json({ error: 'Файл не найден' });
      return;
    }
    try {
      const content = fs.readFileSync(full, 'utf8');
      const normalized = path.relative(WPF_ROOT, full).replace(/\\/g, '/');
      res.json({
        path: normalized,
        language: detectLanguage(normalized),
        size: Buffer.byteLength(content, 'utf8'),
        lines: content.split(/\r?\n/).length,
        content,
      });
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Failed to read file';
      res.status(500).json({ error: message });
    }
  });

  app.get('/api/wpf/download', async (_req, res) => {
    try {
      const relPaths = collectWpfFiles(WPF_ROOT);
      const zip = new JSZip();
      for (const rel of relPaths) {
        const full = path.join(WPF_ROOT, rel);
        zip.file('Rorno/' + rel, fs.readFileSync(full));
      }
      const buffer = await zip.generateAsync({ type: 'nodebuffer', compression: 'DEFLATE' });
      res.setHeader('Content-Type', 'application/zip');
      res.setHeader('Content-Disposition', 'attachment; filename="Rorno-WPF.zip"');
      res.send(buffer);
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Failed to create archive';
      res.status(500).json({ error: message });
    }
  });

  const isProd = process.env.NODE_ENV === 'production' && fs.existsSync(DIST_DIR);
  if (isProd) {
    app.use(express.static(DIST_DIR));
    app.get('*', (_req, res) => {
      res.sendFile(path.join(DIST_DIR, 'index.html'));
    });
  } else {
    const { createServer: createViteServer } = await import('vite');
    const vite = await createViteServer({
      server: { middlewareMode: true },
      appType: 'spa',
    });
    app.use(vite.middlewares);
  }

  app.listen(PORT, '0.0.0.0', () => {
    console.log(`Rorno Studio listening on http://localhost:${PORT}`);
  });
}

startServer().catch((err) => {
  console.error(err);
  process.exit(1);
});
