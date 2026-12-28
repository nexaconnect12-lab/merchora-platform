import {spawn} from 'node:child_process';
import {createRequire} from 'node:module';
import {once} from 'node:events';
import {fileURLToPath} from 'node:url';
import {test} from 'node:test';
import assert from 'node:assert/strict';

const {chromium}=createRequire(new URL('../../apps/seller-web/package.json',import.meta.url))('@playwright/test');
const base='http://127.0.0.1:4180';
test('interactive inventory, expiry, shortage, fulfillment and pre-order rehearsal',async t=>{
  const host=spawn('dotnet',['bin/Release/net10.0/CommerceSimulator.dll'],{
    cwd:fileURLToPath(new URL('.',import.meta.url)),windowsHide:true,stdio:['ignore','pipe','inherit']});
  t.after(async()=>{
    if(host.exitCode===null){const done=once(host,'exit');host.kill();await done;}
  });
  const [line]=await once(host.stdout,'data',{signal:AbortSignal.timeout(12000)});
  assert.ok(line.toString().includes('Private commerce simulator '+base));
  assert.equal((await fetch(base+'/simulate',{method:'POST'})).status,403);
  const browser=await chromium.launch();
  t.after(()=>browser.close());
  const page=await browser.newPage();
  page.setDefaultTimeout(5000);
  const errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.goto(base);
  await page.waitForSelector('#metrics b');
  const act=async(label,status=200)=>{
    const [response]=await Promise.all([
      page.waitForResponse(r=>r.url()===base+'/simulate'),
      page.getByRole('button',{name:label,exact:true}).first().click()]);
    assert.equal(response.status(),status);
    await page.waitForFunction(()=>!document.body.inert);
  };
  const stock=async(...values)=>assert.deepEqual(await page.locator('#metrics b').allTextContents(),values.map(String));
  await stock(5,0,5,0);
  const old=await (await fetch(base+'/state')).json();
  await act('Reserve stock');
  await stock(5,1,4,0);
  const stale=await fetch(base+'/simulate',{method:'POST',headers:{Origin:base,'X-Simulation':'local','Content-Type':'application/json'},
    body:JSON.stringify({action:'reset',version:old.version})});
  assert.equal(stale.status,409);
  await page.getByLabel('Qty').first().fill('5');
  await act('Reserve stock',400);
  await act('+15 minutes');
  await stock(5,0,5,0);
  await page.getByText('Expired ·',{exact:false}).waitFor();
  await act('Reserve stock');
  await act('Seller · Confirm');
  await act('Buyer · Mock pay');
  await act('Seller · Pack');
  await page.fill('#units','0');
  await act('Apply count');
  await stock(0,1,0,1);
  await act('Seller · Ship',400);
  await page.fill('#units','4');
  await act('Apply count');
  await act('Seller · Ship');
  await act('Seller · Deliver');
  await stock(3,0,3,0);
  await page.getByText(/^TEST-/).waitFor();
  await act('Request pre-order');
  await page.getByLabel('Final total (cents)').fill('2599');
  await act('Seller · Quote');
  await act('Buyer · Accept quote');
  await act('Buyer · Mock pay');
  await act('Seller · Mock refund');
  await page.getByText('Refunded (mock) · S$25.99',{exact:true}).waitFor();
  await stock(3,0,3,0);
  await page.setViewportSize({width:375,height:810});
  assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  page.once('dialog',dialog=>dialog.accept());
  await act('Reset demo');
  await stock(5,0,5,0);
  assert.equal(await page.locator('#orders article').count(),0);
  assert.deepEqual(errors,[]);
});
