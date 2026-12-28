import {readFileSync} from 'node:fs';
import test from 'node:test';
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {once} from 'node:events';
import {serve} from './server.mjs';

const {chromium}=createRequire(new URL('../seller-web/package.json',import.meta.url))('@playwright/test');
test('private mesh reconstruction, marker AR, camera cleanup and scoped export',async t=>{
  const server=serve(0);
  t.after(()=>server.close());
  await once(server,'listening');
  const browser=await chromium.launch();
  t.after(()=>browser.close());
  const context=await browser.newContext({viewport:{width:360,height:780}});
  const page=await context.newPage();
  page.setDefaultTimeout(6000);
  await page.goto('http://127.0.0.1:'+server.address().port);
  const frames=await page.evaluate(()=>Array.from({length:12},(_,i)=>{
    const c=document.createElement('canvas');
    c.width=c.height=192;
    const g=c.getContext('2d');
    if(i%2){g.fillStyle='white';g.fillRect(0,0,192,192);}
    const a=i*Math.PI/6;
    const w=Math.round(48*Math.abs(Math.cos(a))+24*Math.abs(Math.sin(a)));
    g.fillStyle='rgb('+(i*14)+',35,80)';
    g.fillRect(96-w,64,w*2,64);
    return {preview:c.toDataURL()};
  }));
  const result=await page.evaluate(async views=>{
    const {reconstruct}=await import('/reconstruct.mjs');
    const before=JSON.stringify(views);
    const mesh=await reconstruct(views);
    return [mesh.voxels,mesh.fit,before===JSON.stringify(views)];
  },frames);
  assert.ok(result[0]>4000&&result[0]<5000&&result[1]>0.9&&result[2]);
  await assert.rejects(page.evaluate(async views=>{
    const {reconstruct}=await import('/reconstruct.mjs');
    views[0].preview='/invalid';
    await reconstruct(views);
  },frames),/Local previews only/);
  const pass='isolated-shape-15';
  await page.fill('#pass',pass);
  await page.fill('#confirm',pass);
  await page.click('#enter');
  await page.fill('#name','Private fixture');
  await page.setInputFiles('#batch',frames.map(({preview},i)=>({
    name:'test-'+i+'.png',mimeType:'image/png',buffer:Buffer.from(preview.split(',')[1],'base64')})));
  await page.waitForSelector('#watch:enabled');
  assert.ok(await page.isDisabled('#buildMesh'));
  await page.click('#save');
  await page.click('#buildMesh');
  await page.waitForSelector('#model[open]');
  assert.match(await page.textContent('#stats'),/minimum silhouette coverage/);
  assert.ok(await page.isDisabled('#saveModel'));
  const pixels=()=>page.evaluate(()=>document.querySelector('#surface').toDataURL());
  const original=await pixels();
  await page.locator('#yaw').press('End');
  await page.locator('#tilt').press('Home');
  assert.notEqual(await pixels(),original);
  assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  await page.click('#openAR');
  await page.getByText('Markers locked').waitFor();
  const center=()=>page.evaluate(()=>{
    const data=document.querySelector('#scene').getContext('2d').getImageData(0,0,640,480).data;
    let sum=0,count=0;
    for(let i=0;i<data.length;i+=4)if(data[i+1]>data[i]+15&&data[i+2]<data[i+1]){
      sum+=i/4%640;
      count++;
    }
    return sum/count;
  });
  const x=await center();
  assert.ok(Math.abs(x-320)<10);
  await page.locator('#offset').press('End');
  assert.ok(Math.abs(await center()-x-140)<5);
  await page.selectOption('#placement','manual');
  await page.locator('#scene').click({position:{x:65,y:100}});
  assert.ok(await center()<200);
  await page.click('#resetAR');
  assert.ok(Math.abs(await center()-320)<10);
  await page.evaluate(()=>{
    const c=document.createElement('canvas');
    c.width=640;c.height=480;
    const g=c.getContext('2d');
    window.markers=offset=>{
      g.fillStyle='white';g.fillRect(0,0,640,480);
      if(offset===null)return;
      g.fillStyle='#ff00ff';g.fillRect(208+offset,224,32,32);
      g.fillStyle='#00ffff';g.fillRect(400+offset,224,32,32);
    };
    window.markers(-100);
    window.requests=[];
    Object.defineProperty(navigator.mediaDevices,'getUserMedia',{value:async options=>{
      window.requests.push(options);
      if(window.requests.length===1)throw Error('denied');
      window.feed=c.captureStream(15);
      const track=window.feed.getVideoTracks()[0];
      const pulse=setInterval(()=>{
        if(track.readyState==='ended')clearInterval(pulse);
        else {g.fillStyle='white';g.fillRect(0,0,2,2);track.requestFrame();}
      },60);
      if(window.delay)await new Promise(resolve=>{window.release=resolve;});
      return window.feed;
    }});
  });
  await page.click('#videoAR');
  await page.getByText(/unavailable or denied/).waitFor();
  await page.click('#videoAR');
  await page.getByText(/Camera active/).waitFor();
  await page.waitForFunction(()=>document.querySelector('#scene').getContext('2d').getImageData(110,226,1,1).data[1]<50);
  assert.ok(Math.abs(await center()-220)<10);
  await page.evaluate(()=>window.markers(null));
  await page.getByText('Find both markers').waitFor();
  assert.ok(Number.isNaN(await center()));
  await page.evaluate(()=>window.markers(80));
  await page.getByText('Markers locked').waitFor();
  assert.ok(Math.abs(await center()-400)<10);
  await page.click('#videoAR');
  const stopped=()=>page.evaluate(()=>window.feed.getTracks().every(t=>t.readyState==='ended'));
  assert.ok(await stopped());
  await page.click('#videoAR');
  await page.getByText(/Camera active/).waitFor();
  await page.click('#closeAR');
  await page.waitForFunction(()=>window.feed.getTracks()[0].readyState==='ended');
  await page.click('#openAR');
  assert.ok(await page.evaluate(()=>{
    const dialog=document.querySelector('#ar');
    return dialog.scrollWidth<=dialog.clientWidth&&document.documentElement.scrollWidth<=innerWidth;
  }));
  await page.click('#videoAR');
  await page.getByText(/Camera active/).waitFor();
  await page.evaluate(()=>{
    Object.defineProperty(document,'hidden',{configurable:true,value:true});
    document.dispatchEvent(new Event('visibilitychange'));
    delete document.hidden;
  });
  assert.ok(await stopped());
  await page.evaluate(()=>{window.delay=true;});
  await page.click('#videoAR');
  await page.getByText('Cancel camera').waitFor();
  await page.click('#videoAR');
  await page.evaluate(()=>window.release());
  await page.waitForFunction(()=>window.feed.getTracks()[0].readyState==='ended');
  await page.getByText('Generated tabletop',{exact:true}).waitFor();
  await page.click('#closeAR');
  assert.ok(await page.evaluate(()=>window.requests.every(r=>r.audio===false)));
  await page.check('#agreeModel');
  const [download]=await Promise.all([page.waitForEvent('download'),page.click('#saveModel')]);
  const text=readFileSync(await download.path(),'utf8');
  assert.ok(!text.includes('Private fixture'));
  const rows=text.trim().split('\n');
  const vertices=rows.filter(s=>s.startsWith('v '));
  const faces=rows.filter(s=>s.startsWith('f '));
  assert.ok(vertices.length>100&&faces.length>100);
  for(const row of faces){
    const ids=row.split(' ').slice(1).map(Number);
    assert.equal(new Set(ids).size,4);
    assert.ok(ids.every(i=>Number.isInteger(i)&&i>=1&&i<=vertices.length));
  }
  await page.click('#buildMesh');
  await page.waitForSelector('#model[open]');
  assert.ok(await page.isDisabled('#saveModel'));
  const second=await page.context().newPage();
  await second.goto(page.url());
  await second.fill('#pass',pass);
  await second.click('#enter');
  await second.fill('#description','New revision');
  await second.click('#save');
  await second.getByText('Saved on this device.').waitFor();
  await page.check('#agreeModel');
  await page.click('#saveModel');
  await page.getByText('Workspace changed. Lock and reopen.').waitFor();
  await page.click('#closeModel');
  await page.fill('#description','Unsaved');
  assert.ok(await page.isDisabled('#buildMesh'));
});
