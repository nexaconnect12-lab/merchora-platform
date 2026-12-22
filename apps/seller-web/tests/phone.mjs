// Serve only the synthetic scanner fixture, never a directory or the Seller app.
import {build} from 'esbuild';
import {createServer} from 'node:http';
const {outputFiles} = await build({
  entryPoints:['tests/phone.jsx'], bundle:true, write:false, minify:true,
  jsx:'automatic', outfile:'fixture.js', define:{'process.env.NODE_ENV':'"production"'}
});
const files = new Map([['/', ['text/html','<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>Scanner acceptance</title><link rel=stylesheet href=/fixture.css><div id=root></div><script src=/fixture.js></script>']]]);
for (const file of outputFiles) {
  const css=file.path.endsWith('.css');
  files.set(css?'/fixture.css':'/fixture.js',[css?'text/css':'text/javascript',file.contents]);
}
createServer((req,res)=>{
  const file=files.get(req.url);
  if (!file || req.method!=='GET' || req.headers.host!=='127.0.0.1:42821') return res.writeHead(404).end();
  res.writeHead(200,{'Content-Type':file[0]+'; charset=utf-8','Cache-Control':'no-store',
    'Content-Security-Policy':"default-src 'none'; script-src 'self'; style-src 'self'; img-src data:; media-src 'self' blob:; frame-ancestors 'none'; base-uri 'none'; form-action 'none'"});
  res.end(file[1]);
}).listen(42821,'127.0.0.1',()=>console.log('Scanner fixture http://127.0.0.1:42821/'));
