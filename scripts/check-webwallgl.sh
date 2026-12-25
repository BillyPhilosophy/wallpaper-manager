#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
corepack pnpm why webwallgl
node -e '
const fs = require("fs");
const apiVersion = JSON.parse(fs.readFileSync("apps/api/package.json", "utf8")).dependencies.webwallgl;
const webVersion = JSON.parse(fs.readFileSync("apps/web/package.json", "utf8")).dependencies.webwallgl;
if (apiVersion !== webVersion) {
  console.error(`apps/api (${apiVersion}) 与 apps/web (${webVersion}) 的 webwallgl 声明版本不一致`);
  process.exit(1);
}
const installed = JSON.parse(fs.readFileSync("apps/web/node_modules/webwallgl/package.json", "utf8")).version;
console.log(`网站 WebWallGL 版本：声明 ${webVersion}，实际安装 ${installed}`);
if (installed !== webVersion) {
  console.error("webwallgl 实际安装版本与声明不一致，请执行 corepack pnpm install");
  process.exit(1);
}
'
