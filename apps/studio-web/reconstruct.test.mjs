import test from 'node:test';
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {once} from 'node:events';
import {serve} from './server.mjs';

const {chromium}=createRequire(new URL('../seller-web/package.json',import.meta.url))('@playwright/test');
test('local turntable images yield a non-flat mesh without changing previews',async t=>{
  const server=serve(0);
  t.after(()=>server.close());
  await once(server,'listening');
  const browser=await chromium.launch();
  t.after(()=>browser.close());
  const page=await browser.newPage({viewport:{width:360,height:780}});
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
});
