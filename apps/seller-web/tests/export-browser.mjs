import {build} from 'esbuild';
import {chromium,expect} from '@playwright/test';
import {unzipSync,strFromU8} from 'fflate';
import assert from 'node:assert/strict';
const bundle=await build({bundle:true,write:false,jsx:'automatic',stdin:{
  resolveDir:process.cwd(),loader:'tsx',contents:`
    import {createRoot} from 'react-dom/client';
    import ExportPanel from './app/stores/[tenantId]/[storeId]/studio/catalog/export-panel';
    const product={title:'Pouch',description:'Blue',photo:2,mode:'ready-stock',attributes:{category:'Bags',brand:'Canvas',model:'P1'},
      variants:[{sku:'B1',color:'Blue',size:'S',price:'9.00',stock:3,currency:'USD'}]};
    const inspect=async()=>({products:[product],errors:[],pin:window.change && ++window.count===2?'changed':'fresh'});
    createRoot(document.querySelector('main')).render(<ExportPanel items={[{draftId:'sample',id:'product',revision:2}]}
      scope="fixture" inspect={inspect} studio="/studio"/>);
  `
}});
const browser=await chromium.launch();
try{
  const page=await browser.newPage({viewport:{width:390,height:844}});
  page.setDefaultTimeout(5000);
  let deny=false;
  page.on('pageerror',e=>console.error(e.message));
  const requests=[];
  await page.route('**/*',async route=>{
    const url=route.request().url();
    requests.push(url);
    if(url==='https://fixture.test/') return route.fulfill({contentType:'text/html',body:'<main></main>'});
    if(url!=='https://fixture.test/studio/preview?id=sample&version=2') return route.abort();
    if(deny) return route.fulfill({status:403});
    const png=await page.evaluate(()=>document.createElement('canvas').toDataURL().split(',')[1]);
    await route.fulfill({contentType:'image/png',body:Buffer.from(png,'base64')});
  });
  await page.goto('https://fixture.test/');
  await page.addScriptTag({content:bundle.outputFiles[0].text});
  const button=name=>page.getByRole('button',{name});
  const ready=async channel=>{
    await page.getByRole('combobox',{name:'Destination',exact:true}).selectOption(channel);
    await button('Check export readiness').click();
    await page.getByLabel('Shipping service or instructions').fill('Parcel');
    await page.getByLabel('Packed weight').fill('500');
  };
  const downloads=[];
  page.on('download',d=>downloads.push(d.suggestedFilename()));
  const get=async()=>{
    const pending=page.waitForEvent('download');
    await button('Download private ZIP').click();
    const d=await pending;
    const stream=await d.createReadStream();
    const chunks=[];
    for await(const chunk of stream) chunks.push(chunk);
    return unzipSync(Buffer.concat(chunks));
  };
  for(const channel of ['store','shopee','lazada','tiktok']){
    await ready(channel);
    const files=await get();
    const result=JSON.parse(strFromU8(files['products.json']));
    assert.equal(result.channel,channel);
    assert.equal(result.products[0].mapping.shipping.grams,500);
    assert.ok(files[result.products[0].image].length);
    if(channel!=='store'){
      const sheet=JSON.parse(strFromU8(files[channel+'-worksheet.json']));
      assert.equal(sheet.rows.length,1);
      assert.match(JSON.stringify(sheet),/B1/);
    }
  }
  await get();
  assert.equal(downloads[3],downloads[4]);
  await page.getByText('Download requests in this tab').click();
  await expect(page.locator('details p')).toHaveCount(5);
  await page.evaluate(()=>{window.change=true;window.count=0;});
  await button('Download private ZIP').click();
  await expect(page.getByRole('status')).toContainText('unavailable');
  deny=true;
  await ready('store');
  await button('Download private ZIP').click();
  await expect(page.getByRole('status')).toContainText('unavailable');
  assert.equal(downloads.length,5);
  assert.ok(requests.every(u=>u.startsWith('https://fixture.test/')));
  console.log('Four private ZIPs, stable retry, changed approval and denied photo passed');
}finally{await browser.close();}
