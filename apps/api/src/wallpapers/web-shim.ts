import { promises as fs } from 'node:fs';
import { createRequire } from 'node:module';
import path from 'node:path';

const nodeRequire = createRequire(__filename);
let cachedShim = '';

function cookTemplateLiteral(raw: string): string {
  const simple: Record<string, string> = { n: '\n', t: '\t', r: '\r', b: '\b', f: '\f', v: '\v', '0': '\0' };
  return raw.replace(/\\(u\{[0-9a-fA-F]+\}|u[0-9a-fA-F]{4}|x[0-9a-fA-F]{2}|\r\n|[\s\S])/g, (_, escape: string) => {
    if (escape[0] === 'u' && escape.length > 1) return String.fromCodePoint(parseInt(escape[1] === '{' ? escape.slice(2, -1) : escape.slice(1), 16));
    if (escape[0] === 'x' && escape.length === 3) return String.fromCharCode(parseInt(escape.slice(1), 16));
    if (escape === '\n' || escape === '\r\n' || escape === '\r') return '';
    return simple[escape] ?? escape;
  });
}

export function extractWebShim(bundle: string): string {
  const match = /const shimSource = `((?:\\[\s\S]|[^`\\])*)`;/.exec(bundle);
  return match && !/(^|[^\\])\$\{/.test(match[1]) ? cookTemplateLiteral(match[1]) : '';
}

export async function extractWebShimFromPackage(packageDir: string): Promise<string> {
  const manifest = JSON.parse(await fs.readFile(path.join(packageDir, 'package.json'), 'utf8')) as { module?: string };
  const entryName = path.basename(manifest.module || 'webwallgl.mjs');
  const entryShim = extractWebShim(await fs.readFile(path.join(packageDir, entryName), 'utf8'));
  if (entryShim) return entryShim;

  const chunksDir = path.join(packageDir, 'chunks');
  const chunkNames = (await fs.readdir(chunksDir).catch(() => [] as string[]))
    .filter((name) => name.endsWith('.mjs'))
    .sort((a, b) => Number(b.startsWith('index-')) - Number(a.startsWith('index-')) || a.localeCompare(b));
  const candidates = chunkNames.map((name) => path.join(chunksDir, name));

  const rootNames = (await fs.readdir(packageDir).catch(() => [] as string[]))
    .filter((name) => name.endsWith('.mjs') && name !== entryName);
  for (const name of rootNames) candidates.push(path.join(packageDir, name));

  for (const file of candidates) {
    const shim = extractWebShim(await fs.readFile(file, 'utf8'));
    if (shim) return shim;
  }
  return '';
}

export function webwallglVersion(): string {
  const manifest = nodeRequire('webwallgl/package.json') as { version?: string };
  return manifest.version || 'unknown';
}

export async function readWebShim(): Promise<string> {
  if (cachedShim) return cachedShim;
  const packageDir = path.dirname(nodeRequire.resolve('webwallgl/package.json'));
  const shim = await extractWebShimFromPackage(packageDir);
  if (!shim) {
    console.warn(`[web-shim] 未能从 webwallgl 包提取 shimSource（${packageDir}），网页壁纸 shim 注入将跳过`);
    return '';
  }
  cachedShim = shim;
  return shim;
}

export function injectWebShim(html: string, shim: string, siteRoot: string): string {
  if (!shim || html.includes('data-wm-we-shim')) return html;
  const escapeScript = (value: string) => value.replace(/<\/script/gi, '<\\/script');
  const tags = `<script>window.__weSiteRoot=${JSON.stringify(siteRoot)};</script><script data-wm-we-shim>${escapeScript(shim)}</script>`;
  const head = /<head[^>]*>/i.exec(html);
  return head ? `${html.slice(0, head.index + head[0].length)}${tags}${html.slice(head.index + head[0].length)}` : `${tags}${html}`;
}
