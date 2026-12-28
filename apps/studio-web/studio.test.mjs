import {test} from 'node:test';
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {once} from 'node:events';
import {serve} from './server.mjs';
import {derive,seal,unlock} from './vault.mjs';

test('encrypted projects require the same passphrase and revision',async()=>{
  const keys=await derive('workspace-test-pass');
  const record=await seal(keys,4,['private example']);
  assert.deepEqual(await unlock(keys,record),['private example']);
  assert.equal(Buffer.from(record.bytes).includes('private example'),false);
  await assert.rejects(unlock(keys,{...record,revision:3}));
  await assert.rejects(unlock(await derive('wrong-secret-key',record.salt),record));
});

test('loopback workspace, explicit saves, restart, stale tab rejection and lock',async t=>{
  const server=serve(0);
  t.after(()=>server.close());
  await once(server,'listening');
  const base='http://127.0.0.1:'+server.address().port;
  assert.equal((await fetch(base+'/vault.mjs',{method:'POST'})).status,404);
  assert.equal((await fetch(base+'/.env')).status,404);
  const {chromium}=createRequire(new URL('../seller-web/package.json',import.meta.url))('@playwright/test');
  const browser=await chromium.launch();
  t.after(()=>browser.close());
  const context=await browser.newContext();
  const unexpected=[];
  await context.route('**/*',route=>{
    if(new URL(route.request().url()).origin!==base){unexpected.push('external');return route.abort();}
    return route.continue();
  });
  const page=await context.newPage();
  page.setDefaultTimeout(5000);
  page.on('pageerror',e=>unexpected.push(e.message));
  await page.goto(base);
  const pass='local-only-test-pass';
  async function login(p,create=false){
    await p.fill('#pass',pass);
    if(create)await p.fill('#confirm',pass);
    await p.click('#enter');
    await p.waitForSelector('#workspace');
  }
  await login(page,true);
  await page.fill('#name','Private flask');
  await page.click('#save');
  await page.getByText('Saved on this device.').waitFor();
  const stale=await context.newPage();
  stale.setDefaultTimeout(5000);
  await stale.goto(base);
  await login(stale);
  await page.click('#new');
  await page.fill('#name','Sample mug');
  await page.click('#save');
  await page.getByText('Saved on this device.').waitFor();
  await stale.fill('#name','Stale');
  await stale.click('#save');
  await stale.getByText(/Another tab saved/).waitFor();
  await stale.close();
  await page.fill('#name','unsaved');
  await page.reload();
  await login(page);
  assert.equal(await page.inputValue('#name'),'Sample mug');
  await page.fill('#search','flask');
  assert.equal(await page.locator('#list button').count(),1);
  await page.click('#list button');
  assert.equal(await page.inputValue('#name'),'Private flask');
  const picture=async width=>({
    name:'private.png',mimeType:'image/png',
    buffer:Buffer.from(await page.evaluate(w=>{
      const c=document.createElement('canvas');c.width=w;c.height=50;
      c.getContext('2d').fillRect(0,0,10,10);
      return c.toDataURL().split(',')[1];
    },width),'base64')
  });
  const first=await picture(80),second=await picture(60);
  const input=page.locator('#photos');
  await input.setInputFiles([first,{...second,buffer:Buffer.from('invalid')}]);
  await page.getByText(/Choose a valid PNG/).waitFor();
  assert.equal(await page.locator('figure').count(),0);
  await input.setInputFiles([first,second]);
  await page.getByText('Make primary').click();
  await input.setInputFiles(first);
  await page.getByText(/already in the project/).waitFor();
  await page.click('#save');
  await page.getByText('Saved on this device.').waitFor();
  await page.reload();
  await login(page);
  assert.deepEqual(await page.locator('figcaption').allTextContents(),['Primary · 60 × 50','Photo 2 · 80 × 50']);
  await page.getByText('Move later').click();
  page.once('dialog',d=>d.accept());
  await page.getByRole('button',{name:'Remove',exact:true}).first().click();
  assert.equal(await page.locator('figure').count(),1);
  await page.reload();
  await login(page);
  assert.equal(await page.locator('figure').count(),2);
  await page.click('#lock');
  await page.waitForSelector('#pass');
  assert.equal(await page.inputValue('#name'),'');
  assert.deepEqual(unexpected,[]);
});
