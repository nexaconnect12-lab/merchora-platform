import {build} from 'esbuild';
import {chromium,expect} from '@playwright/test';

const bundle=await build({bundle:true,write:false,jsx:'automatic',stdin:{
  resolveDir:process.cwd(),loader:'tsx',contents:`
    import {createRoot} from 'react-dom/client';
    import {Supply} from './app/stores/[tenantId]/[storeId]/studio/products/supply';
    import {AvailabilityNotice} from './app/stores/[tenantId]/[storeId]/studio/products/products';
    const root=createRoot(document.querySelector('main'));
    window.show=seconds=>root.render(<AvailabilityNotice expiresAt={Date.now()/1000+seconds}/>);
    window.stock=(available)=>root.render(<Supply view={{canApproveStock:true,listings:{channels:[{channel:"store",status:"Approved privately",revision:8,preview:{mode:"ready-stock",options:[{currency:"THB"}]}}]},verification:{},supplier:{name:"Mill"}}} verified item={{id:'x',revision:1,available,stock:{purchases:[{reference:"PO-2",outstanding:4}],revision:2,reorderAt:3}}}
      save={async (_,input)=>{window.sent=input;return 409}}/>);
    window.show(120);
  `
}});
const browser=await chromium.launch();
try{
  const page=await browser.newPage({viewport:{width:375,height:760}});
  await page.setContent('<main></main>');
  await page.addScriptTag({content:bundle.outputFiles[0].text});
  await expect(page.getByRole('status')).toContainText('within an hour');
  await page.evaluate(()=>window.show(-1));
  await expect(page.getByRole('status')).toContainText('expired');
  await page.evaluate(()=>window.stock(4));
  await expect(page.getByText('Low stock alert')).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
  await page.evaluate(()=>window.stock(3));
  await expect(page.getByRole('alert')).toContainText('3 available');
  await page.getByText('Low stock alert').click();
  await page.getByLabel('Apply to this SKU').check();
  await page.getByText('Save threshold').click();
  expect(await page.evaluate(()=>window.sent.action)).toBe('threshold');
  await page.getByText('Supplier purchase orders').click();
  await page.getByLabel('PO reference').fill('PO-1');
  await page.getByLabel('Ordered units').fill('6');
  await page.getByLabel('I ordered',{exact:false}).check();
  await page.getByText('Record purchase order').click();
  expect(await page.evaluate(()=>window.sent.reference)).toBe('PO-1');
  await page.getByLabel('Delivery reference').fill('BOX1');
  await page.getByLabel('Received units').fill('2');
  await page.getByLabel('I inspected').check();
  await page.getByText('Receive stock').click();
  expect(await page.evaluate(()=>window.sent.delivery)).toBe('BOX1');
  await page.getByText('Adjust sellable inventory').click();
  await page.getByLabel('Adjustment units').fill('1');
  await page.getByLabel('Adjustment reason').fill('Shelf breakage');
  await page.getByLabel('I verified').check();
  await page.getByText('Save adjustment').click();
  expect(await page.evaluate(()=>window.sent.action)).toBe('decrease');
  await page.getByText('Multi-store promotions').click();
  await page.getByLabel('Discount percent').fill('15');
  await page.getByLabel('Visible coupon code').fill('SAVE15');
  await page.getByText('Start campaign').click();
  expect(await page.evaluate(()=>window.sent.action)).toBe('decrease');
  await page.getByLabel('Apply this discount immediately').check();
  await page.getByText('Start campaign').click();
  expect(await page.evaluate(()=>window.sent)).toMatchObject({percent:15,hours:24,coupon:'SAVE15',listingRevision:8,confirmed:true});
}finally{await browser.close()}
