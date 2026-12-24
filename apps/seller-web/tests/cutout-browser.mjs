// Run from apps/seller-web. The editor runs in Chromium with a synthetic private image.
import {build} from 'esbuild';
import {chromium,expect} from '@playwright/test';

const bundle=await build({bundle:true,write:false,jsx:'automatic',stdin:{
  resolveDir:process.cwd(),loader:'tsx',contents:`
    import {createRoot} from 'react-dom/client';
    import Versions from './app/stores/[tenantId]/[storeId]/studio/photos/versions';
    createRoot(document.querySelector('main')).render(
      <Versions id="sample" initial={[]} sources={['preview']} primary={0}
        create={async (source,operation,head,edit)=>{
          window.saved=edit;
          return {source,number:1,revision:1,edit,width:100,height:100,createdAt:new Date().toISOString()};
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
  const format=page.getByLabel('Format');
  await format.selectOption('jpeg');
  const mode=page.getByRole('combobox',{name:'Background'});
  await mode.selectOption('transparent');
  await expect(format).toHaveValue('png');
  const pixels=()=>page.locator('.photo-result').evaluate(c=>{
    const ctx=c.getContext('2d');
    return [0,50].map(p=>Array.from(ctx.getImageData(p,p,1,1).data));
  });
  await expect.poll(pixels).toEqual([[0,0,0,0],[170,170,170,255]]);
  const tolerance=page.getByLabel(/Color tolerance/);
  const save=page.getByRole('button',{name:'Create private version'});
  await tolerance.fill('100');
  await expect(save).toBeDisabled();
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
  await save.click();
  await expect(page.getByText('Version 1 saved privately.')).toBeVisible();
  expect(await page.evaluate(()=>window.saved.cutout)).toEqual({corner:0,tolerance:20,background:'#123456'});
  expect(await page.evaluate(()=>window.saved.enhance)).toEqual({brightness:10,contrast:20,saturation:-100,sharpen:50});
  console.log('Mobile-width cutout, comparison, enhancement reset and save recipe passed');
} finally { await browser.close(); }
