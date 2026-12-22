const cacheName='merchora-quick-v3';
const assets=['index.html','style.css','capture.js','vault.js','transfer.js','guide.js'].map(name=>new URL(name,self.registration.scope).href);
self.addEventListener('install',event=>event.waitUntil((async()=>{
  const cache=await caches.open(cacheName);
  await cache.addAll(assets.map(url=>new Request(url,{credentials:'omit',cache:'reload'})));
  await self.skipWaiting();
})()));
self.addEventListener('activate',event=>event.waitUntil((async()=>{
  for (const key of await caches.keys()) {
    if (key.startsWith('merchora-quick-') && key!==cacheName) await caches.delete(key);
  }
  await self.clients.claim();
})()));
self.addEventListener('fetch',event=>{
  const request=event.request;
  if (request.method==='GET' && assets.includes(request.url)) {
    event.respondWith(caches.open(cacheName).then(async cache=>(await cache.match(request)) || fetch(request)));
  }
});
