// Mobile-width Gallery with synthetic metadata. No provider, storage or product writes.
import {build} from 'esbuild';
import {chromium,expect} from '@playwright/test';

const bundle=await build({bundle:true,write:false,jsx:'automatic',stdin:{
  resolveDir:process.cwd(),loader:'tsx',contents:`
    import {createRoot} from 'react-dom/client';
    import Gallery from './app/stores/[tenantId]/[storeId]/studio/gallery';
    const mug={id:'aa000000-0000-0000-0000-000000000001',name:'Mug',revision:4,ready:true,confirmed:true,
      mediaStatus:'preview',transferStatus:'none',recognitionStatus:'matched',reviewStatus:'complete',
      hasPreview:true,photoHead:2,approvedPhoto:1,processingStatus:'enhanced',approvalStatus:'prior'};
    const bag={...mug,id:'aa000000-0000-0000-0000-000000000002',name:'Bag',hasPreview:false,
      mediaStatus:'photos',photoHead:1,approvedPhoto:1,processingStatus:'processed',approvalStatus:'approved'};
    const first={items:[mug,bag],total:2,page:1,pageSize:12};
    createRoot(document.querySelector('main')).render(<Gallery first={first} editing={false}
      photoHistory={async id=>{
        if(window.offline) throw Error();
        return [2,1].map(number=>({number,width:256,height:256,approved:number===1,revision:4,
          method:number===2?'enhance-png-v1':'crop-fit-png-v1',createdAt:'2026-12-25T00:00:00Z'}));
      }}
      browse={async (page,f)=>{
        window.query=f;
        const items=first.items.filter(x=>(!f.processingStatus || x.processingStatus===f.processingStatus) &&
          (!f.approvalStatus || x.approvalStatus===f.approvalStatus));
        return {...first,items,total:items.length};
      }}
      review={async refs=>refs.map(ref=>({...first.items.find(x=>x.id===ref.id),
        approvedPhoto:2,approvalStatus:'approved'}))}/>);
  `
}});
const browser=await chromium.launch();
try{
  const page=await browser.newPage({viewport:{width:390,height:844}});
  page.setDefaultTimeout(5000);
  let unavailable=true;
  await page.route('**/*',route=>{
    const url=new URL(route.request().url());
    if(url.pathname==='/studio') return route.fulfill({contentType:'text/html',body:'<main></main>'});
    if(url.pathname!=='/studio/preview' || (unavailable && url.searchParams.get('version')==='2'))
      return route.fulfill({status:404});
    return route.fulfill({contentType:'image/png',body:Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=','base64')});
  });
  await page.goto('https://studio.invalid/studio');
  await page.addStyleTag({path:'app/style.css'});
  await page.addScriptTag({content:bundle.outputFiles[0].text});
  const button=name=>page.getByRole('button',{name,exact:true});
  await expect(button('Preview Mug')).toContainText('Preview unavailable');
  await expect(button('Preview Bag').locator('img')).toHaveAttribute('src',/version=1&size=thumbnail$/);
  await page.evaluate(()=>{window.offline=true;});
  await button('Photo history (2)').click();
  await expect(page.getByText(/Photo history unavailable/)).toBeVisible();
  await page.evaluate(()=>{window.offline=false;});
  await button('Preview Mug').click();
  const dialog=page.getByRole('dialog',{name:'Photo preview'});
  await expect(dialog.getByRole('alert')).toBeVisible();
  await dialog.getByLabel('Photo version').selectOption('1');
  await expect(dialog.locator('img')).toHaveAttribute('src',/version=1$/);
  await expect(dialog).toContainText('Approved privately');
  await dialog.getByLabel('Photo version').selectOption('0');
  await expect(dialog.locator('img')).toHaveAttribute('src',/size=preview$/);
  await button('Close').click();
  unavailable=false;
  await page.getByLabel('Photo processing').selectOption('enhanced');
  await page.getByLabel('Photo approval').selectOption('prior');
  await button('Search').click();
  await expect(button('Preview Bag')).toHaveCount(0);
  await expect(button('Preview Mug').locator('img')).toHaveAttribute('src',/version=2&size=thumbnail$/);
  await button('Preview Mug').click();
  await expect(dialog).toContainText('Awaiting approval');
  await expect(dialog).toContainText('Enhanced');
  await expect(dialog.locator('img')).toHaveAttribute('src',/version=2$/);
  await button('Close').click();
  await page.getByLabel('Select Mug').check();
  await button('Review selected').click();
  const batch=page.getByRole('dialog',{name:'Selected draft review'});
  await expect(batch).toContainText('1 latest approved');
  await expect(batch).toContainText('1 ready');
  await expect(batch.getByRole('button')).toHaveCount(1);
  await button('Close review').click();
  await button('Clear').click();
  await expect(button('Preview Bag')).toBeVisible();
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
  console.log('Gallery photo previews, recovery, approval filtering and refreshed read-only batch passed');
} finally {await browser.close();}
