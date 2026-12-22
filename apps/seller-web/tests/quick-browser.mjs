import {chromium} from '@playwright/test';
import {createServer} from 'node:http';
import {readFileSync,mkdtempSync,rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import assert from 'node:assert/strict';
import {randomBytes} from 'node:crypto';

const profile=mkdtempSync(join(tmpdir(),'merchora-quick-'));
const server=createServer((req,res)=>{
  const name=req.url.split('/').at(-1);
  if (!['index.html','vault.js','capture.js','transfer.js','style.css','sw.js'].includes(name) || req.method!=='GET')
    return res.writeHead(404).end();
  res.writeHead(200,{'Content-Type':name.endsWith('js')?'text/javascript':name.endsWith('css')?'text/css':'text/html'});
  res.end(readFileSync('public/quick/'+name));
});
let context,page;
const password=randomBytes(24).toString('hex');
const launch=async()=>{
  context=await chromium.launchPersistentContext(profile,{headless:true,viewport:{width:390,height:844}});
  context.setDefaultTimeout(6000);
  page=context.pages()[0];
};
const unlock=async(pass=password)=>{
  await page.locator('#password').fill(pass);
  await page.locator('#unlock').click();
};
try {
  await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
  const url='http://127.0.0.1:'+server.address().port+'/quick/index.html';
  await launch();
  const cookie={name:'studio-local',domain:'127.0.0.1',path:'/quick',value:randomBytes(32).toString('hex'),
    sameSite:'Strict',expires:Math.floor(Date.now()/1000)+600};
  await context.addCookies([cookie]);
  await page.goto(url);
  await page.locator('#again').fill(password);
  await unlock();
  await page.locator('#workspace').waitFor();
  assert.deepEqual(await page.evaluate(async()=>{
    const cache=await caches.open('merchora-quick-v2');
    return (await cache.keys()).map(r=>new URL(r.url).pathname).sort();
  }),['/quick/capture.js','/quick/index.html','/quick/style.css','/quick/transfer.js','/quick/vault.js']);
  const png=await page.evaluate(()=>document.createElement('canvas').toDataURL().split(',')[1]);
  const photo={name:'test.png',mimeType:'image/png',buffer:Buffer.from(png,'base64')};
  server.close(); server.closeAllConnections();
  await context.setOffline(true);
  for (const name of ['Cup','Plate']) {
    await page.locator('#name').fill(name);
    await page.locator('#photos').setInputFiles([photo,photo]);
    await page.locator('#angles img').nth(1).waitFor();
    await page.locator('#save').click();
    await page.locator('#list').getByText(new RegExp(name)).waitFor();
  }
  await context.close();
  await launch();
  await context.setOffline(true);
  await page.goto(url);
  await unlock(password+'wrong');
  await page.getByText(/Cannot open local drafts/).waitFor();
  assert.equal(await page.locator('#list li').count(),0);
  await unlock();
  await page.locator('#list li').nth(1).waitFor();
  assert.deepEqual(await page.locator('li span').allTextContents(),['1. Cup · Photos 2','2. Plate · Photos 2']);
  await page.getByText('Edit',{exact:true}).first().click();
  await page.locator('#angles img').first().evaluate(img=>img.decode());
  await page.locator('#name').fill('Uncommitted');
  await page.locator('#cancel').click();
  await page.getByText(/1. Cup/).waitFor();
  await page.locator('#name').fill('Plate 2');
  await page.evaluate(()=>{
    const put=IDBObjectStore.prototype.put;
    IDBObjectStore.prototype.put=function(){
      IDBObjectStore.prototype.put=put;
      throw new DOMException('Full','QuotaExceededError');
    };
  });
  await page.locator('#save').click();
  await page.getByText(/Storage limit reached/).waitFor();
  assert.equal(await page.locator('#name').inputValue(),'Plate 2');
  await page.locator('#cancel').click();
  const stale=await context.newPage();
  await stale.goto(url);
  await stale.locator('#password').fill(password);
  await stale.locator('#unlock').click();
  await stale.locator('#workspace').waitFor();
  page.on('dialog',dialog=>dialog.accept());
  await page.getByText('Discard',{exact:true}).first().click();
  await page.getByText(/1. Plate/).waitFor();
  await stale.locator('#name').fill('Old version');
  await stale.locator('#save').click();
  await stale.getByText(/Another tab/).waitFor();
  await stale.close();
  await context.addCookies([{...cookie,value:randomBytes(32).toString('hex')}]);
  await page.getByText(/Locked\. Reload/).waitFor();
  await page.reload();
  await page.getByText('Set up encrypted storage').waitFor();
  await context.addCookies([cookie]);
  await page.reload();
  await unlock();
  await page.getByText(/1. Plate/).waitFor();
  assert.equal(await page.locator('#list li').count(),1);
  await page.locator('#erase').click();
  await page.getByText('Set up encrypted storage').waitFor();
  console.log('Offline restart, recovery, cancellation, storage failure, scope change and erase passed.');
} finally {
  server.close();server.closeAllConnections();
  await context?.close();
  rmSync(profile,{recursive:true,force:true,maxRetries:3});
}
