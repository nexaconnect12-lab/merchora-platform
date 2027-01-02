import assert from 'node:assert/strict';
import {build} from 'esbuild';
import {chromium} from 'playwright';

const {outputFiles}=await build({
  stdin:{resolveDir:process.cwd(),loader:'jsx',contents:`
    import {createRoot} from 'react-dom/client';
    import Dashboard from './app/stores/[tenantId]/[storeId]/studio/storefront/payments/dashboard.tsx';
    const row={id:'00000000-0000-4000-8000-000000000001',revision:7,status:'Delivered',
      captured:10000,refunded:2500,fee:0,net:0,pending:7500,settled:false,matched:true,entries:[]};
    window.calls=[];
    const send=async input=>{window.calls.push(input);return 409};
    createRoot(document.querySelector('main')).render(<Dashboard report={{...row,currency:'THB',lines:[row]}} send={send}/>);
  `},jsx:'automatic',bundle:true,write:false,define:{'process.env.NODE_ENV':'"production"'}
});
const browser=await chromium.launch();
try{
  const page=await browser.newPage({viewport:{width:390,height:840}});
  page.setDefaultTimeout(5000);
  await page.route('**/*',route=>route.fulfill({contentType:'text/html',body:'<main></main>'}));
  await page.goto('https://seller.invalid/');
  for(const action of ['refund','settlement']){
    await page.addScriptTag({content:outputFiles[0].text});
    const button=name=>page.getByRole('button',{name,exact:true});
    const review=button('Review '+action);
    const input=page.getByLabel('Refund amount (THB)');
    if(action==='refund'){
      await input.fill('75.01');
      await review.click();
      await page.getByText(/Enter a positive/).waitFor();
      await input.fill('25.00');
    }
    await review.click();
    await button('Go back').click();
    assert.equal(await page.evaluate(()=>window.calls.length),0);
    await review.click();
    const confirm=button('Confirm test '+action);
    await confirm.click();
    await page.getByText(/Order changed/).waitFor();
    assert.ok(await confirm.isDisabled());
    const calls=await page.evaluate(()=>window.calls);
    assert.equal(calls.length,1);
    assert.equal(calls[0].cents,action==='refund'?2500:7350);
    assert.equal(calls[0].revision,7);
    assert.equal(calls[0].confirmed,true);
    await page.reload();
  }
  console.log('Seller refund and settlement review passed at phone width.');
}finally{await browser.close();}
