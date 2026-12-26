import {build} from 'esbuild';
import {chromium,expect} from '@playwright/test';
const bundle=await build({bundle:true,write:false,jsx:'automatic',stdin:{
  resolveDir:process.cwd(),loader:'tsx',contents:`
    import {createRoot} from 'react-dom/client';
    import Window from './app/stores/[tenantId]/[storeId]/studio/storefront/window';
    const p={id:'bag',draftId:'draft',revision:1,listingRevision:3,title:'Canvas bag',brand:'Sky',category:'Bags',
      description:'Cotton',mode:'ready-stock',photo:2,options:[
        {id:'s',size:'S',color:'Blue',price:'3.00',currency:'USD',available:2},
        {id:'m',size:'M',color:'Red',price:'4.50',currency:'USD',available:1}]};
    createRoot(document.querySelector('main')).render(<Window scope={location.hash||'shop'} studio="/studio"
      page={1} filters={{sort:'asc'}} shop={{name:'Test store',slug:'test',items:[p]}}/>);
  `
}});
const browser=await chromium.launch();
try{
  const page=await browser.newPage({viewport:{width:360,height:800}});
  page.setDefaultTimeout(4000);
  await page.route('**/*',r=>r.fulfill({contentType:'text/html',body:'<!doctype html><main></main>'}));
  async function open(hash=''){
    await page.goto('https://fixture.test/'+hash);
    await page.reload();
    await page.addScriptTag({content:bundle.outputFiles[0].text});
  }
  const button=name=>page.getByRole('button',{name,exact:true});
  await open();
  await page.getByRole('combobox',{name:'Choose variant'}).selectOption('m');
  await expect(page.locator('strong')).toHaveText('USD 4.50');
  await button('Add to cart').click();
  await expect(page.getByText('Estimated subtotal · USD 4.50')).toBeVisible();
  await button('Follow store').click();
  await button('Add favorite').click();
  await open();
  await expect(button('Remove favorite')).toBeVisible();
  await expect(button('Clear cart')).toBeVisible();
  await expect(button('Unfollow store')).toBeVisible();
  await open('#other');
  await expect(button('Clear cart')).toHaveCount(0);
  await expect(button('Add favorite')).toBeVisible();
  await expect(button('Follow store')).toBeVisible();
  console.log('Private storefront browser checks passed');
}finally{await browser.close();}
