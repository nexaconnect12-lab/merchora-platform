import {stripTypeScriptTypes} from 'node:module';
import {createServer} from 'node:http';
import {readFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';

const files=new Map(['index.html','studio.css','app.mjs','spin.mjs','accessories.mjs','try-on.mjs','marker.mjs','ar.mjs','hull.mjs','reconstruct.mjs','vault.mjs','photos.mjs','archive.mjs'].map(name=>[
  name==='index.html'?'/':'/'+name,readFileSync(new URL(name,import.meta.url))
]));
// Reuse the existing Studio formatter and pinned offline ZIP library. No dynamic filesystem paths.
files.set('/format.mjs',stripTypeScriptTypes(readFileSync(new URL('../seller-web/lib/export-image.ts',import.meta.url),'utf8')));
files.set('/fflate.mjs',readFileSync(new URL('../seller-web/node_modules/fflate/esm/browser.js',import.meta.url)));
export function serve(port=4179){
  const server=createServer((req,res)=>{
    const host='127.0.0.1:'+server.address().port;
    res.setHeader('Cache-Control','no-store');
    res.setHeader('Content-Security-Policy',"default-src 'none'; script-src 'self'; style-src 'self'; img-src blob: data:; base-uri 'none'; frame-ancestors 'none'; form-action 'none'");
    res.setHeader('Referrer-Policy','no-referrer');
    res.setHeader('X-Content-Type-Options','nosniff');
    res.setHeader('Cross-Origin-Resource-Policy','same-origin');
    if(req.headers.host!==host||req.method!=='GET'||!files.has(req.url)){
      res.writeHead(404);res.end();return;
    }
    res.setHeader('Content-Type',(req.url==='/'?'text/html':req.url.endsWith('.css')?'text/css':'text/javascript')+'; charset=utf-8');
    res.end(files.get(req.url));
  });
  return server.listen(port,'127.0.0.1');
}
if(process.argv[1]===fileURLToPath(import.meta.url))
  serve().on('listening',()=>console.log('Private Merchora Studio http://127.0.0.1:4179'));
