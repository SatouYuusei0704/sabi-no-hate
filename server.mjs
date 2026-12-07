// 依存ライブラリなしの小さな配信サーバー(自分のPCからのみ接続可)
import http from 'node:http';
import { readFile } from 'node:fs/promises';
import { exec } from 'node:child_process';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.dirname(fileURLToPath(import.meta.url));
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.png': 'image/png' };
const PORT = 5180;
const url = `http://localhost:${PORT}`;
const open = () => { if (!process.argv.includes('--no-open')) exec(`start "" "${url}"`); };

const server = http.createServer(async (req, res) => {
  try {
    let p = decodeURIComponent(new URL(req.url, url).pathname);
    if (p === '/') p = '/index.html';
    const file = path.join(root, p);
    const type = types[path.extname(file)];
    if (!file.startsWith(root + path.sep) || !type) throw new Error('not found');
    const body = await readFile(file);
    res.writeHead(200, { 'Content-Type': `${type}; charset=utf-8`, 'Cache-Control': 'no-cache' });
    res.end(body);
  } catch {
    res.writeHead(404);
    res.end('Not found');
  }
});
server.on('error', (e) => {
  if (e.code === 'EADDRINUSE') { console.log(`すでに起動しています: ${url}`); open(); } else throw e;
});
// localhost は IPv4/IPv6 のどちらにも解決されるため、名前で待ち受ける
server.listen(PORT, 'localhost', () => { console.log(`起動しました: ${url}  (終了は Ctrl+C)`); open(); });
