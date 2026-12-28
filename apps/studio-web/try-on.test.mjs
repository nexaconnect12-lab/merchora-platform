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
  assert.deepEqual(errors,[]);
});
