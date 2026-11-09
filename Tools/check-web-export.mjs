import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import { gunzipSync } from 'node:zlib';
const root=path.resolve('Builds/WebLatest');
const html=fs.readFileSync(path.join(root,'index.html'),'utf8');
const names=[...html.matchAll(/buildUrl \+ "\/([^"\n]+)"/g)].map(m=>m[1]);
if(names.length<4) throw Error('Missing Unity build references');
for(const name of names){
  let bytes=fs.readFileSync(path.join(root,'Build',name));
  if(bytes[0]===0x1f && bytes[1]===0x8b) bytes=gunzipSync(bytes);
  if(name.includes('.wasm') && bytes.subarray(0,4).toString('hex')!=='0061736d') throw Error('Invalid WebAssembly');
  if(name.includes('.js')) new vm.Script(bytes.toString('utf8'));
  console.log(name,fs.statSync(path.join(root,'Build',name)).size,'bytes');
}
const manifest=JSON.parse(fs.readFileSync(path.join(root,'manifest.webmanifest'),'utf8'));
for(const size of [32,180,192,512]){
  const png=fs.readFileSync(path.join(root,`icon-${size}.png`));
  if(png.readUInt32BE(16)!==size || png.readUInt32BE(20)!==size) throw Error('Incorrect icon dimensions');
}
if(manifest.name!=='VLLIARDS' || !html.includes('apple-touch-icon') || !html.includes('viewport-fit=cover')) throw Error('Missing iPhone metadata');
console.log('PASS: WebAssembly, JavaScript, build paths, manifest and icon sizes.');
