import http from 'node:http';
import { createReadStream, statSync, existsSync } from 'node:fs';
import { resolve, dirname, sep, extname } from 'node:path';
import { fileURLToPath } from 'node:url';
const here = dirname(fileURLToPath(import.meta.url));
const root = existsSync(resolve(here,'index.html')) ? here : resolve(here,'../Builds/WebLatest');
const types = {'.html':'text/html; charset=utf-8','.js':'application/javascript','.wasm':'application/wasm','.json':'application/json','.webmanifest':'application/manifest+json','.png':'image/png','.css':'text/css','.ico':'image/x-icon'};
http.createServer((req,res)=>{
  try {
    const path = resolve(root,'.'+decodeURIComponent(new URL(req.url,'http://localhost').pathname).replace(/\/$/,'/index.html'));
    if(!path.startsWith(root+sep)) { res.writeHead(403).end(); return; }
    const info=statSync(path); if(!info.isFile()) throw Error();
    res.writeHead(200,{'Content-Type':types[extname(path)]||'application/octet-stream','Content-Length':info.size,'Cache-Control':'no-cache'});
    createReadStream(path).pipe(res);
  } catch { res.writeHead(404).end('Not found'); }
}).listen(8788,'0.0.0.0',()=>console.log('VLLIARDS: http://localhost:8788 (same Wi-Fi: use this PC LAN address)'));
