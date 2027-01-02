import test from 'node:test';
import assert from 'node:assert/strict';
import {once} from 'node:events';
import {createRequire} from 'node:module';
import {serve} from './server.mjs';

const {chromium}=createRequire(new URL('../seller-web/package.json',import.meta.url))('@playwright/test');
test('private accessory comparison and alignment at mobile width',async t=>{
  const server=serve(0);
  t.after(()=>server.close());
  await once(server,'listening');
  const browser=await chromium.launch();
  t.after(()=>browser.close());
  const page=await browser.newPage({viewport:{width:360,height:780}});
  page.setDefaultTimeout(6000);
  const errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.goto('http://127.0.0.1:'+server.address().port);
  await page.fill('#pass','private-try-on-fixture');
  await page.fill('#confirm','private-try-on-fixture');
  await page.click('#enter');
  await page.waitForSelector('#workspace');
  await page.context().setOffline(true);
  await page.evaluate(()=>{
    window.mediaCalls=0;
    Object.defineProperty(navigator.mediaDevices,'getUserMedia',{value:async()=>{
      window.mediaCalls++;
      throw Error('Unexpected media request');
    }});
  });
  page.on('request',r=>{if(/^https?:/.test(r.url()))errors.push('Unexpected network request');});
  await page.click('#tryOn');
  const pixels=()=>page.evaluate(()=>document.querySelector('#portrait').toDataURL());
  for(const [kind,id] of [['glasses','oval'],['earrings','broad'],['necklace','narrow']]){
    await page.selectOption('#kind',kind);
    await page.selectOption('#person',id);
    const fitted=await pixels();
    await page.click('#compareFit');
    assert.ok(await pixels()!==fitted);
    await page.click('#compareFit');
    assert.ok(await pixels()===fitted);
    await page.locator('#fitX').press('End');
    assert.ok(await pixels()!==fitted);
    await page.click('#fitReset');
    assert.ok(await pixels()===fitted);
  }
  assert.ok(await page.evaluate(()=>{
    const d=document.querySelector('#fitting');
    return d.scrollWidth<=d.clientWidth&&document.documentElement.scrollWidth<=innerWidth;
  }));
  await page.click('#fitClose');
  assert.equal(await page.textContent('#state'),'NEW PROJECT');
  const files=await page.evaluate(()=>[true,false].map(draw=>{
    const c=document.createElement('canvas');
    c.width=200;c.height=100;
    const g=c.getContext('2d');
    g.fillStyle='white';g.fillRect(0,0,200,100);
    if(draw){
      g.fillStyle='#ff00ff';g.fillRect(60,30,80,40);
    }
    return c.toDataURL().split(',')[1];
  }));
  await page.fill('#name','Synthetic accessory');
  await page.setInputFiles('#photos',files.map((bytes,i)=>({
    name:i+'.png',mimeType:'image/png',buffer:Buffer.from(bytes,'base64')
  })));
  await page.waitForSelector('#strip figure:nth-child(2)');
  await page.click('#save');
  await page.getByText('Saved on this device.').waitFor();
  const originals=()=>page.locator('#strip img').evaluateAll(imgs=>imgs.map(i=>i.src));
  const before=await originals();
  await page.click('#tryOn');
  await page.selectOption('#fitPhoto',{index:1});
  await page.getByText('Product ready').waitFor();
  await page.check('#fitWhite');
  await page.getByText('Product ready').waitFor();
  const pink=(x,y)=>page.evaluate(([x,y])=>{
    const [r,g,b]=document.querySelector('#portrait').getContext('2d').getImageData(x,y,1,1).data;
    return r>210&&g<50&&b>210;
  },[x,y]);
  assert.ok(await pink(145,210));
  await page.selectOption('#kind','earrings');
  assert.ok(await pink(121,272)&&await pink(359,272));
  await page.selectOption('#kind','necklace');
  assert.ok(await pink(240,411));
  await page.selectOption('#fitPhoto',{index:2});
  await page.getByText(/No usable product/).waitFor();
  assert.ok(await page.isDisabled('#compareFit'));
  await page.keyboard.press('Escape');
  await page.waitForSelector('#fitting',{state:'hidden'});
  assert.deepEqual(await originals(),before);
  assert.equal(await page.textContent('#state'),'SAVED PROJECT');
  await page.waitForFunction(()=>document.querySelector('#fitPhoto').options.length===0);
  assert.ok(await page.evaluate(()=>document.querySelector('#portrait').getContext('2d')
    .getImageData(0,0,480,540).data.every(v=>v===0)));
  await page.click('#new');
  await page.click('#tryOn');
  assert.equal(await page.locator('#fitPhoto option').count(),1);
  assert.equal(await page.inputValue('#kind'),'glasses');
  assert.equal(await page.inputValue('#person'),'oval');
  assert.ok(!await page.isChecked('#fitWhite'));
  await page.click('#fitClose');
  await page.click('#list button');
  await page.click('#tryOn');
  assert.equal(await page.locator('#fitPhoto option').count(),3);
  assert.equal(await page.inputValue('#fitPhoto'),'');
  assert.equal(await page.evaluate(()=>window.mediaCalls),0);
  assert.deepEqual(errors,[]);
});
