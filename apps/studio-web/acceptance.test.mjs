import test from 'node:test';
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {once} from 'node:events';
import {readFileSync,mkdtempSync,rmSync} from 'node:fs';
import {join} from 'node:path';
import {tmpdir} from 'node:os';
import {serve} from './server.mjs';

const {chromium}=createRequire(new URL('../seller-web/package.json',import.meta.url))('@playwright/test');
test('offline mobile-width save and encrypted recovery in a restarted browser',async()=>{
  const server=serve(0);
  await once(server,'listening');
  const base='http://127.0.0.1:'+server.address().port;
  const profile=mkdtempSync(join(tmpdir(),'merchora-studio-test-'));
  let context;
  const unexpected=[];
  const pass='fixture-passphrase-1';
  const title='<b>Sample cup</b>';
  async function open(){
    context=await chromium.launchPersistentContext(profile,{viewport:{width:360,height:780}});
    context.setDefaultTimeout(6000);
    await context.route('**/*',route=>{
      if(new URL(route.request().url()).origin!==base){unexpected.push('external');return route.abort();}
      return route.continue();
    });
    const page=context.pages()[0];
    page.on('pageerror',e=>unexpected.push(e.message));
    const response=await page.goto(base);
    assert.match(response.headers()['content-security-policy'],/default-src 'none'/);
    await page.waitForSelector('#pass');
    return page;
  }
  async function fits(page){
    assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  }
  try{
    const first=await open();
    await fits(first);
    await first.fill('#pass',pass);
    await first.fill('#confirm',pass);
    await first.click('#enter');
    await first.waitForSelector('#workspace');
    await context.setOffline(true);
    await first.fill('#name',title);
    await first.fill('#description','Private test details');
    const bytes=await first.evaluate(()=>{
      const c=document.createElement('canvas');
      c.width=168;c.height=94;
      return c.toDataURL().split(',')[1];
    });
    await first.setInputFiles('#photos',{name:'sample.png',mimeType:'image/png',buffer:Buffer.from(bytes,'base64')});
    await first.waitForSelector('figure img');
    const view={name:'angle.png',mimeType:'image/png',buffer:Buffer.from(bytes,'base64')};
    await first.selectOption('#count','24');
    await first.setInputFiles('#batch',[view,view]);
    await first.getByText(/Duplicate view/).waitFor();
    await first.getByText('0 / 24 views',{exact:false}).waitFor();
    await first.setInputFiles('#camera',view);
    await first.getByText('1 / 24 views · 15° selected').waitFor();
    await first.click('#save');
    await first.getByText('Saved on this device.').waitFor();
    await fits(first);
    assert.equal(await first.locator('#list b').count(),0);
    await context.close();
    const second=await open();
    assert.equal(await second.inputValue('#name'),'');
    await second.fill('#pass','wrong-passphrase');
    await second.click('#enter');
    await second.getByText(/Could not open/).waitFor();
    assert.ok(await second.isHidden('#workspace'));
    await second.fill('#pass',pass);
    await second.click('#enter');
    await second.waitForSelector('#workspace');
    assert.equal(await second.inputValue('#name'),title);
    assert.equal(await second.inputValue('#description'),'Private test details');
    assert.equal(await second.locator('figcaption').textContent(),'Primary · 168 × 94');
    await second.getByText('1 / 24 views · 0° selected').waitFor();
    await second.waitForSelector('#view');
    await second.click('#review');
    await fits(second);
    assert.equal(await second.locator('#title b').count(),0);
    assert.ok(await second.isDisabled('#download'));
    await second.click('#cancel');
    assert.ok(await second.isHidden('#export'));
    assert.ok(await second.isDisabled('#watch'));
    await second.click('#angles button:nth-child(2)');
    const batch=await second.evaluate(()=>Array.from({length:23},(_,i)=>{
      const c=document.createElement('canvas');
      c.width=168;c.height=94;
      const g=c.getContext('2d');
      g.fillRect(4+i*5,20,20,40);
      return c.toDataURL().split(',')[1];
    }));
    await second.setInputFiles('#batch',batch.map((value,i)=>({
      name:'private-'+i+'.png',mimeType:'image/png',buffer:Buffer.from(value,'base64')})));
    await second.click('#watch');
    assert.ok(await second.isDisabled('#agreeSpin'));
    await second.click('#done');
    await second.click('#save');
    await second.getByText('Saved on this device.').waitFor();
    await second.click('#watch');
    await second.keyboard.press('ArrowLeft');
    await second.getByText('345° · 24 / 24').waitFor();
    await second.click('#next');
    await second.getByText('0° · 1 / 24').waitFor();
    const rect=await second.locator('#spinImage').boundingBox();
    await second.mouse.move(rect.x+10,rect.y+10);
    await second.mouse.down();
    await second.mouse.move(rect.x+60,rect.y+10);
    await second.mouse.up();
    await second.getByText('30° · 3 / 24').waitFor();
    await second.click('#play');
    await second.waitForFunction(()=>!document.querySelector('#degrees').textContent.startsWith('30°'));
    await second.click('#play');
    await fits(second);
    assert.ok(await second.isDisabled('#spinZip'));
    await second.check('#agreeSpin');
    const [download]=await Promise.all([second.waitForEvent('download'),second.click('#spinZip')]);
    const {unzipSync}=createRequire(new URL('../seller-web/package.json',import.meta.url))('fflate');
    const files=unzipSync(readFileSync(await download.path()));
    const manifest=JSON.parse(new TextDecoder().decode(files['turn.json']));
    assert.equal(Object.keys(files).length,25);
    assert.equal(manifest.views.length,24);
    manifest.views.forEach(({path,degrees},i)=>{
      assert.equal(degrees,15*i);
      assert.ok(files[path].length>0);
      assert.match(path,/^views\/\d\d\.(webp|png)$/);
    });
    await context.close();
    const third=await open();
    await third.fill('#pass',pass);
    await third.click('#enter');
    await third.getByText('24 / 24 views · 0° selected').waitFor();
    await third.click('#watch');
    await third.click('#prev');
    await third.getByText('345° · 24 / 24').waitFor();
    assert.ok(await third.isDisabled('#spinZip'));
    await third.click('#done');
    third.once('dialog',d=>d.dismiss());
    await third.click('#clearView');
    assert.ok(await third.isEnabled('#watch'));
    third.once('dialog',d=>d.accept());
    await third.click('#clearView');
    assert.ok(await third.isDisabled('#watch'));
    assert.deepEqual(unexpected,[]);
  }finally{
    await context?.close();
    server.close();
    rmSync(profile,{recursive:true,force:true,maxRetries:4});
  }
});
