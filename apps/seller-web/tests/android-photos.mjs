import {chromium,expect} from '@playwright/test';
import {execFileSync} from 'node:child_process';
import assert from 'node:assert/strict';
import {photoStage} from './photo-acceptance.mjs';

export async function androidPhotos({origin,issuer,ids,context,mark,restart}){
  // Desktop regression and mobile requests share a per-subject one-minute API budget.
  const nextWindow=()=>new Promise(resolve=>setTimeout(resolve,61000));
  await nextWindow();
  mark('Android fixture');
  assert.match(origin,/^http:\/\/127\.0\.0\.1:\d+$/);
  assert.match(issuer,/^http:\/\/localhost:8080\/realms\/merchora-integration-[a-z0-9-]+$/);
  const port=process.env.WEB_TEST_ANDROID_PORT;
  assert.match(port,/^\d+$/);
  const desktop=await context.newPage();
  desktop.setDefaultTimeout(8000);
  await desktop.goto(origin+'/stores/'+ids.tenantId+'/'+ids.skuStoreId+'/studio');
  await desktop.waitForLoadState('networkidle');
  await desktop.locator('#product-name').fill('Canvas pouch (Gallery sample)');
  await desktop.getByLabel('Confirm this product name').check();
  for(const [key,value] of Object.entries({brand:'Canvas',category:'Accessories',model:'P1',description:'Blue pouch',sellerSku:'P-11',manufacturerSku:'A-11',gtin:'4006381333931'})){
    mark('Android '+key);
    const field=desktop.locator('#fact-'+key);
    await field.fill(value);
    await desktop.getByLabel('Confirm '+({sellerSku:'Seller SKU',manufacturerSku:'Manufacturer SKU',gtin:'GTIN'}[key]??key)+' on save').check();
  }
  mark('Android save');
  const buffer=Buffer.from(await desktop.evaluate(()=>{
    const c=document.createElement('canvas');
    c.width=c.height=800;
    const ctx=c.getContext('2d');
    ctx.fillStyle='white';ctx.fillRect(0,0,800,800);
    ctx.fillStyle='#305598';ctx.fillRect(210,280,350,240);
    ctx.fillStyle='#efaf42';ctx.fillRect(216,290,338,14);
    return c.toDataURL().split(',')[1];
  }),'base64');
  const file={name:'pouch.png',mimeType:'image/png',buffer};
  await desktop.getByLabel('Photo library').setInputFiles(file);
  await desktop.getByRole('button',{name:'Save private draft'}).click();
  await desktop.waitForURL(u=>u.searchParams.has('draft'));
  await desktop.getByLabel('Original photo').setInputFiles(file);
  await desktop.getByRole('button',{name:'Save original'}).click();
  await desktop.getByText('Private original saved.').waitFor();
  const url=desktop.url().replace('/studio?','/studio/photos?');
  await desktop.close();

  mark('Android connection');
  const browser=await chromium.connectOverCDP('http://127.0.0.1:'+port);
  const reverse=(...args)=>execFileSync('adb',['-s','emulator-5554','reverse',...args],{windowsHide:true});
  const owned=[];
  let page;
  try{
    for(const endpoint of ['tcp:'+new URL(origin).port,'tcp:8080']){
      reverse('--no-rebind',endpoint,endpoint);
      owned.push(endpoint);
    }
    page=await browser.contexts()[0].newPage();
    page.setDefaultTimeout(20000);
    mark('Android login');
    await page.bringToFront();
    mark('Android open test origin');
    await page.goto(origin);
    mark('Android sign-in button');
    assert.match(await page.evaluate(()=>navigator.userAgent),/Android/);
    await page.getByRole('button',{name:'Sign in to your workspace'}).press('Enter');
    mark('Android provider form');
    await page.locator('#username').waitFor();
    assert.ok(page.url().startsWith(issuer+'/'));
    await page.locator('#username').fill('web-owner');
    await page.locator('#password').fill(process.env.WEB_TEST_PASSWORD);
    mark('Android login submit');
    await page.locator('#kc-login').press('Enter');
    await page.waitForURL(origin+'/dashboard');
    await page.goto(url);
    const photoWindow=Date.now()+61000;
    for(const stage of ['profile','edit','approve','restore','gallery','restart','verify','gallery']){
      mark('Android '+stage);
      if(stage==='restart'){
        await new Promise(resolve=>setTimeout(resolve,Math.max(0,photoWindow-Date.now())));
        await restart();
        mark('Android restart health');
        await expect.poll(async()=>fetch(origin+'/health').then(r=>r.ok).catch(()=>false),{timeout:20000}).toBe(true);
      }else {
        try{ await photoStage(page,stage,url,1); }
        catch(error){
          const line=error.stack?.match(/photo-acceptance\.mjs:(\d+)/)?.[1];
          mark('Android '+stage+' line '+(line??'unknown'));
          throw error;
        }
      }
    }
    if(process.env.WEB_TEST_PHASE4==='1'){
      const {androidCatalog}=await import('./android-catalog.mjs');
      let stage='Android catalog';
      try{
        await androidCatalog(page,url,file,restart,value=>{stage=value;mark(value);});
      }catch(error){
        const line=error.stack?.match(/android-catalog\.mjs:(\d+)/)?.[1];
        mark(stage+' line '+(line??'unknown'));
        throw error;
      }
      console.log('WEB_ANDROID_CATALOG');
    }
  }finally{
    await page?.close().catch(()=>{});
    for(const endpoint of owned) reverse('--remove',endpoint);
    await browser.close();
  }
  console.log('WEB_ANDROID_PHOTOS');
}
