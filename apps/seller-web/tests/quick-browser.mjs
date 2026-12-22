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
  if (!['index.html','vault.js','capture.js','transfer.js','guide.js','style.css','sw.js'].includes(name) || req.method!=='GET')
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
    const cache=await caches.open('merchora-quick-v3');
    return (await cache.keys()).map(r=>new URL(r.url).pathname).sort();
  }),['/quick/capture.js','/quick/guide.js','/quick/index.html','/quick/style.css','/quick/transfer.js','/quick/vault.js']);
  const fixture=async(mode)=>({
    name:mode+'.png',mimeType:'image/png',buffer:Buffer.from(await page.evaluate(mode=>{
      const canvas=document.createElement('canvas');
      canvas.width=canvas.height=128;
      const ctx=canvas.getContext('2d');
      ctx.fillStyle=mode==='outdoor'?'white':mode==='indoor'?'#111':'#999';
      ctx.fillRect(0,0,128,128);
      if(mode==='shop' || mode==='blur') {
        if(mode==='blur') ctx.filter='blur(7px)';
        ctx.fillStyle='black';
        for(let x=16;x<112;x+=4) ctx.fillRect(x,16,2,96);
      }
      return canvas.toDataURL().split(',')[1];
    },mode),'base64')
  });
  const dark=await fixture('indoor'), bright=await fixture('outdoor'), shop=await fixture('shop');
  const blurred=await fixture('blur');
  server.close(); server.closeAllConnections();
  await context.setOffline(true);
  for (const name of ['Cup','Plate']) {
    await page.locator('#name').fill(name);
    await page.locator('#photos').setInputFiles([dark,bright]);
    await page.locator('#angles img').nth(1).waitFor();
    if(name==='Cup') {
      const cards=page.locator('#angles article');
      await cards.first().getByText(/Too dark.*Possible blur/).waitFor();
      await cards.last().getByText(/Too bright/).waitFor();
      await cards.first().locator('input').setInputFiles(blurred);
      await cards.first().getByText(/^Possible blur/).waitFor();
      await page.locator('#undo').click();
      await cards.last().getByText('Make primary').click();
      await cards.last().getByText('Move earlier').click();
      await cards.first().getByText('Angle 1 · Primary').waitFor();
      await cards.last().locator('input').setInputFiles(shop);
      await cards.last().getByText(/Check focus and framing/).waitFor();
      await page.locator('#undo').click();
      await cards.last().getByText(/Too dark/).waitFor();
      await cards.last().locator('input').setInputFiles(shop);
      await cards.last().getByText(/Check focus and framing/).waitFor();
      await cards.last().getByText('Make primary').click();
      await page.evaluate(()=>{
        navigator.mediaDevices.getUserMedia=async()=>{
          const canvas=document.createElement('canvas');
          canvas.width=canvas.height=128;
          const stream=canvas.captureStream(10);
          window.track=stream.getVideoTracks()[0];
          const timer=setInterval(()=>{
            if(window.track.readyState==='ended') clearInterval(timer);
            else canvas.getContext('2d').fillRect(0,0,128,128);
          },20);
          return stream;
        };
      });
      await cards.first().getByText('Retake').click();
      await page.locator('#shutter').click();
      await cards.first().getByText(/Too dark/).waitFor();
      assert.equal(await page.evaluate(()=>window.track.readyState),'ended');
      await page.locator('#undo').click();
      await cards.first().getByText(/Too bright/).waitFor();
      await page.locator('#guide').click();
      await page.waitForFunction(()=>window.track.readyState==='live');
      await page.locator('#closeCamera').click();
      assert.equal(await page.evaluate(()=>window.track.readyState),'ended');
    }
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
  await page.locator('#angles article').first().getByText(/Too bright/).waitFor();
  await page.getByText('Angle 2 · Primary').waitFor();
  await page.locator('#angles article').last().getByText(/Check focus and framing/).waitFor();
  await page.locator('#angles article').first().getByText('Move later').click();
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
  await page.locator('#batch').setInputFiles([dark,{...shop,buffer:Buffer.from('invalid')}]);
  await page.getByText(/Batch cancelled/).waitFor();
  assert.equal(await page.locator('#list li').count(),1);
  await page.locator('#batch').setInputFiles([dark,shop]);
  await page.getByText(/3. Untitled product/).waitFor();
  await page.locator('#erase').click();
  await page.getByText('Set up encrypted storage').waitFor();
  console.log('Offline restart, recovery, cancellation, storage failure, scope change and erase passed.');
} finally {
  server.close();server.closeAllConnections();
  await context?.close();
  rmSync(profile,{recursive:true,force:true,maxRetries:3});
}
