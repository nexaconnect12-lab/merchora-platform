// Run from apps/seller-web. The editor runs in Chromium with a synthetic private image.
import {build} from 'esbuild';
import {chromium,expect} from '@playwright/test';

const bundle=await build({bundle:true,write:false,jsx:'automatic',stdin:{
  resolveDir:process.cwd(),loader:'tsx',contents:`
    import {createRoot} from 'react-dom/client';
    import Versions from './app/stores/[tenantId]/[storeId]/studio/photos/versions';
    createRoot(document.querySelector('main')).render(
      <Versions id="sample" initial={[]} sources={['preview','original']} primary={0} review={{canApprove:true,history:[]}}
        restore={async (number,head,operation,confirmed)=>{
          window.restores??=[];
          window.restores.push({number,head,operation,confirmed});
          if(window.restores.length===1) return 503;
          return {source:'version-'+number,number:head+1,method:'restore-v1',revision:1,
            edit:window.saved,width:100,height:100,createdAt:new Date().toISOString()};
        }}
        approve={async (number,head,operation,confirmed)=>{
          window.requests??=[];
          window.requests.push({number,head,operation,confirmed});
          if(window.requests.length===1) return 503;
          return {number,revision:1,byYou:true,approvedAt:new Date().toISOString()};
        }}
        create={async (source,operation,head,edit)=>{
          window.saved=edit;
          return {source,number:head+1,revision:1,edit,width:100,height:100,byteCount:12345,createdAt:new Date().toISOString()};
        }}/>);
  `
}});
const browser=await chromium.launch();
try {
  const page=await browser.newPage({viewport:{width:390,height:844}});
  const png=await page.evaluate(()=>{
    const c=document.createElement('canvas');
    c.width=c.height=100;
    const ctx=c.getContext('2d');
    ctx.fillStyle='white';ctx.fillRect(0,0,100,100);
    ctx.fillStyle='#aaa';ctx.fillRect(25,25,50,50);
    return c.toDataURL().split(',')[1];
  });
  await page.route('**/*',route=>route.request().resourceType()==='image'?
    route.fulfill({contentType:'image/png',body:Buffer.from(png,'base64')}):
    route.fulfill({contentType:'text/html',body:'<main></main>'}));
  await page.goto('https://studio.invalid/');
  await page.addStyleTag({path:'app/style.css'});
  await page.addScriptTag({content:bundle.outputFiles[0].text});
  await page.getByLabel('Source photo').selectOption('preview');
  const apply=page.getByRole('button',{name:'Apply suggested crop'});
  const reviewDetails=page.getByRole('button',{name:'I checked product details'});
  const save=page.getByRole('button',{name:'Create private version'});
  await apply.click();
  await expect(page.getByLabel('Crop width')).toHaveValue('60');
  await expect(page.getByLabel('Left offset')).toHaveValue('20');
  await page.getByRole('button',{name:'Hide guides'}).click();
  await expect(page.locator('.photo-frame')).toHaveCount(0);
  await page.getByRole('button',{name:'Show guides'}).click();
  expect(await page.evaluate(()=>window.saved)).toBeUndefined();
  await expect(save).toBeDisabled();
  await reviewDetails.click();
  await expect(save).toBeEnabled();
  await page.getByLabel(/Padding per side/).fill('20');
  await apply.click();
  await expect(page.getByLabel('Crop width')).toHaveValue('70');
  await expect(save).toBeDisabled();
  await page.getByLabel('Left offset').fill('0');
  await expect(page.getByText(/cuts into the detected product/)).toBeVisible();
  await page.getByRole('button',{name:'Reset',exact:true}).click();
  const format=page.getByLabel('Format');
  await format.selectOption('jpeg');
  await page.getByLabel(/Compression quality/).fill('67');
  const mode=page.getByRole('combobox',{name:'Background'});
  await mode.selectOption('transparent');
  await expect(format).toHaveValue('png');
  await expect(page.getByLabel(/Compression quality/)).toHaveCount(0);
  await expect(page.getByLabel('Size preset').locator('option[value="Grid tile"]')).toBeDisabled();
  const pixels=()=>page.locator('.photo-result').evaluate(c=>{
    const ctx=c.getContext('2d');
    return [0,50].map(p=>Array.from(ctx.getImageData(p,p,1,1).data));
  });
  await expect.poll(pixels).toEqual([[0,0,0,0],[170,170,170,255]]);
  const tolerance=page.getByLabel(/Color tolerance/);
  await tolerance.fill('100');
  await expect(save).toBeDisabled();
  await expect(reviewDetails).toBeDisabled();
  await tolerance.fill('20');
  await mode.selectOption('solid');
  await page.getByLabel('Background color').fill('#123456');
  await expect.poll(pixels).toEqual([[18,52,86,255],[170,170,170,255]]);
  const brightness=page.getByLabel(/Brightness/);
  await brightness.fill('10');
  await expect.poll(()=>page.getByLabel('Edited photo').evaluate(c=>c.getContext('2d').getImageData(50,50,1,1).data[0])).toBe(180);
  await page.getByRole('button',{name:'Reset enhancements'}).click();
  await expect.poll(pixels).toEqual([[18,52,86,255],[170,170,170,255]]);
  await brightness.fill('10');
  await page.getByLabel(/Contrast/).fill('20');
  await page.getByLabel(/Saturation/).fill('-100');
  await page.getByLabel(/Sharpening/).fill('50');
  const sample=label=>page.getByLabel(label).evaluate(c=>{
    const ctx=c.getContext('2d');
    return [0,50].map(p=>Array.from(ctx.getImageData(p,p,1,1).data));
  });
  await expect.poll(()=>sample('Before enhancement')).toEqual([[18,52,86,255],[170,170,170,255]]);
  await expect.poll(()=>sample('Edited photo')).toEqual([[18,52,86,255],[188,188,188,255]]);
  await reviewDetails.click();
  await save.click();
  await expect(page.getByText('Version 1 saved privately.')).toBeVisible();
  expect(await page.evaluate(()=>window.saved.quality)).toBeNull();
  await expect(page.locator('.version-thumb')).toHaveAttribute('src','preview?id=sample&version=1&size=thumbnail');
  expect(await page.evaluate(()=>window.saved.cutout)).toEqual({corner:0,tolerance:20,background:'#123456'});
  expect(await page.evaluate(()=>window.saved.enhance)).toEqual({brightness:10,contrast:20,saturation:-100,sharpen:50});
  console.log('Mobile-width cutout, comparison, enhancement reset and save recipe passed');
  await brightness.fill('5');
  await expect(save).toBeDisabled();
  await reviewDetails.click();
  await save.click();
  await expect(page.getByText('Version 2 saved privately.')).toBeVisible();
  await page.getByLabel('Compare with').selectOption('1');
  await expect(page.getByAltText('Comparison version 1')).toBeVisible();
  const check=page.getByRole('checkbox');
  const approve=page.getByRole('button',{name:'Approve version 2'});
  await expect(approve).toBeDisabled();
  await check.check();
  await page.getByRole('button',{name:/Version 1 · Gallery preview/}).click();
  await expect(check).not.toBeChecked();
  await page.getByRole('button',{name:/Version 2 · Gallery preview/}).click();
  await check.check();
  await approve.click();
  await expect(check).toBeDisabled();
  await page.getByRole('button',{name:'Retry approval'}).click();
  await expect(page.getByText('Version 2 approved privately.')).toBeVisible();
  await expect(page.getByText('Approved by you')).toBeVisible();
  const requests=await page.evaluate(()=>window.requests);
  expect(requests).toHaveLength(2);
  expect(requests[0]).toMatchObject({number:2,head:2,confirmed:true});
  expect(requests[1]).toEqual(requests[0]);
  await page.getByRole('button',{name:/Version 1 · Gallery preview/}).click();
  await expect(page.getByRole('button',{name:'Approve version 1'})).toBeDisabled();
  await expect(page.getByText('Approved by you')).toBeVisible();
  console.log('Comparison, confirmation reset, exact approval retry and retained history passed');
  await save.click();
  await expect(page.getByText('Version 3 saved privately.')).toBeVisible();
  await expect(page.getByRole('button',{name:'Restore version 3'})).toHaveCount(0);
  const previous=page.getByRole('button',{name:/Version 2 · Gallery preview · Approved/});
  await previous.click();
  const restore=page.getByRole('button',{name:'Restore version 2'});
  await restore.click();
  const confirm=page.getByRole('button',{name:'Confirm restoration'});
  await expect(confirm).toBeDisabled();
  await check.check();
  await page.getByRole('button',{name:'Cancel restoration'}).click();
  await restore.click();
  await expect(check).not.toBeChecked();
  await check.check();
  await confirm.click();
  await expect(previous).toBeDisabled();
  await expect(save).toBeDisabled();
  await page.getByRole('button',{name:'Retry restoration'}).click();
  await expect(page.getByText('Restored version 2 as version 4. The new copy is unapproved.')).toBeVisible();
  await expect(page.getByRole('button',{name:'Version 4 · Restored from version 2'})).toBeVisible();
  await expect(page.getByRole('button',{name:'Approve version 4'})).toBeDisabled();
  await expect(previous).toBeVisible();
  await expect(page.getByText('Approved by you')).toBeVisible();
  const restores=await page.evaluate(()=>window.restores);
  expect(restores).toHaveLength(2);
  expect(restores[0]).toMatchObject({number:2,head:3,confirmed:true});
  expect(restores[1]).toEqual(restores[0]);
  console.log('Restoration, cancellation, exact retry and preserved approval passed');
  const large=await page.evaluate(()=>{
    const c=document.createElement('canvas');
    c.width=1200;c.height=1100;
    const ctx=c.getContext('2d');
    ctx.fillStyle='white';ctx.fillRect(0,0,c.width,c.height);
    ctx.fillStyle='teal';ctx.fillRect(400,300,400,500);
    return c.toDataURL().split(',')[1];
  });
  await page.route('**/original?draft=sample',route=>route.fulfill({contentType:'image/png',body:Buffer.from(large,'base64')}));
  await page.getByLabel('Source photo').selectOption('original');
  await page.getByLabel('Size preset').selectOption('Portrait listing');
  await format.selectOption('webp');
  await expect(page.getByText('800 × 1000 px · 0° · WEBP')).toBeVisible();
  await reviewDetails.click();
  await page.getByLabel(/Compression quality/).fill('74');
  await expect(save).toBeDisabled();
  await reviewDetails.click();
  await save.click();
  await expect(page.getByText('12345 bytes · WEBP quality 74')).toBeVisible();
  expect(await page.evaluate(()=>window.saved)).toMatchObject({width:880,height:1100,x:160,y:0,longEdge:1000,quality:74});
  console.log('Portrait sizing, quality review and private history thumbnails passed');
} finally { await browser.close(); }
