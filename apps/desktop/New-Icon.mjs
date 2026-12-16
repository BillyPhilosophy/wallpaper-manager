import { chromium } from '@playwright/test';
import { readFile, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const assets = path.join(here, 'Assets');
const svg = await readFile(path.join(assets, 'WallpaperAtelier.svg'), 'utf8');
const sizes = [16, 24, 32, 48, 64, 128, 256];

const browser = await chromium.launch();
try {
  const images = [];
  for (const size of sizes) {
    const page = await browser.newPage({
      viewport: { width: size, height: size },
      deviceScaleFactor: 1,
    });
    await page.setContent(
      '<!doctype html><html><head><style>' +
        'html,body{margin:0;padding:0;width:100%;height:100%;overflow:hidden;background:transparent}' +
        'svg{display:block;width:100%;height:100%}' +
        '</style></head><body>' + svg + '</body></html>'
    );
    const png = await page.screenshot({ type: 'png', omitBackground: true });
    if (png.readUInt32BE(16) !== size || png.readUInt32BE(20) !== size) {
      throw new Error('Rendered icon size mismatch: ' + size);
    }
    images.push([size, png]);
    await page.close();
  }

  const large = images.find(([size]) => size === 256)[1];
  await writeFile(path.join(assets, 'WallpaperAtelier.png'), large);

  const directorySize = 6 + 16 * images.length;
  const directory = Buffer.alloc(directorySize);
  directory.writeUInt16LE(0, 0);
  directory.writeUInt16LE(1, 2);
  directory.writeUInt16LE(images.length, 4);
  let offset = directorySize;
  for (let i = 0; i < images.length; i++) {
    const [size, png] = images[i];
    const entry = 6 + i * 16;
    directory.writeUInt8(size >= 256 ? 0 : size, entry);
    directory.writeUInt8(size >= 256 ? 0 : size, entry + 1);
    directory.writeUInt8(0, entry + 2);
    directory.writeUInt8(0, entry + 3);
    directory.writeUInt16LE(1, entry + 4);
    directory.writeUInt16LE(32, entry + 6);
    directory.writeUInt32LE(png.length, entry + 8);
    directory.writeUInt32LE(offset, entry + 12);
    offset += png.length;
  }
  await writeFile(
    path.join(assets, 'WallpaperAtelier.ico'),
    Buffer.concat([directory, ...images.map(([, png]) => png)])
  );
  console.log('Created WallpaperAtelier.ico and WallpaperAtelier.png (' + sizes.join(', ') + ')');
} finally {
  await browser.close();
}
