import {build} from 'esbuild';
import {chromium,expect} from '@playwright/test';

const bundle=await build({bundle:true,write:false,jsx:'automatic',stdin:{
  resolveDir:process.cwd(),loader:'tsx',contents:`
    import {createRoot} from 'react-dom/client';
    import {Inventory} from './app/stores/[tenantId]/[storeId]/studio/products/products';
    const root=createRoot(document.querySelector('main'));
    window.show=(sameCount,canApprove)=>root.render(<Inventory key={String(sameCount)+canApprove}
      verified item={{id:'variant',revision:3,stock:{revision:7,damaged:1,movements:[
        {revision:7,action:'inspect',grade:'damaged',note:'Broken clasp',units:1,before:4,after:4,damageDelta:1}]},
        returns:[{order:'order',quantity:3,uninspected:1,pending:1,damaged:1,sameCount,canApprove}]}}
      save={async (path,input)=>{window.command={path,input};return 409}}/>);
    window.show(true,true);
  `
}});
const browser=await chromium.launch();
try{
  const page=await browser.newPage({viewport:{width:375,height:760}});
  await page.setContent('<main></main>');
  await page.addScriptTag({content:bundle.outputFiles[0].text});
  const summary=name=>page.locator('summary').filter({hasText:name});
  await summary('Inventory movement history').click();
  await expect(page.getByText('Broken clasp')).toBeVisible();
  for(const [label,action] of [['Record inspection','inspect'],['Approve restock','restock'],['Write off damaged units','write-off']]){
    await summary(label).click();
    const form=summary(label).locator('..');
    if(action==='inspect')await form.locator('select').selectOption('damaged');
    await form.locator('input[name=note]').fill('Checked');
    await form.locator('button').click();
    expect(await page.evaluate(()=>window.command?.input.action)).not.toBe(action);
    await form.locator('input[type=checkbox]').check();
    await form.locator('button').click();
    await expect(form.getByRole('alert')).toBeVisible();
    expect(await page.evaluate(()=>window.command)).toEqual({path:'returns',input:{id:'variant',order:'order',
      variantRevision:3,expectedRevision:7,action,units:1,grade:action==='inspect'?'damaged':'',note:'Checked',confirmed:true}});
  }
  await page.evaluate(()=>window.show(false,true));
  await expect(summary('Confirm already counted')).toBeVisible();
  await expect(summary('Approve restock')).toHaveCount(0);
  await page.evaluate(()=>window.show(true,false));
  await expect(page.getByText(/product approver/)).toBeVisible();
  await expect(summary(/Approve restock|Write off/)).toHaveCount(0);
  console.log('Seller inspection, approval, damage, recount and role controls passed.');
}finally{await browser.close();}
