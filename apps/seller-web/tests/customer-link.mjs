import {expect} from '@playwright/test';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {resolve} from 'node:path';
import {createInterface} from 'node:readline';

export async function handoff(context,origin,ids,mark){
  mark('customer startup');
  const env=Object.fromEntries(Object.entries(process.env).filter(([key])=>
    !/^(WEB_TEST_|MERCHORA_|SELLER_|MINIO_|MC_HOST_|CUSTOMER_)|PASSWORD|SECRET|TOKEN/i.test(key)));
  env.CUSTOMER_LINK_REALM=process.env.WEB_TEST_LINK_REALM;
  const child=spawn(process.execPath,['apps/seller-web/tests/customer-native.mjs'],{
    cwd:resolve('../..'),env,windowsHide:true,stdio:['ignore','pipe','pipe']});
  const exit=once(child,'exit');
  const submitted=new Promise(done=>{
    for(const input of [child.stdout,child.stderr]){
      createInterface({input}).on('line',line=>{
        const stage=/^Customer (?:stage |acceptance failed at )([a-zA-Z ]+)$/.exec(line);
        if(stage){
          mark('customer '+stage[1]);
          if(stage[1]==='submitted')done(true);
        }
      });
    }
  });
  const page=await context.newPage();
  page.setDefaultTimeout(15000);
  try{
    if(!await Promise.race([submitted,exit.then(()=>false)]))throw Error('No request');
    mark('Seller receives Customer order');
    await page.goto(origin+'/stores/'+ids.previewTenant+'/'+ids.previewStore+'/studio/storefront');
    await page.waitForLoadState('networkidle');
    const heading=await page.getByRole('heading',{name:/Requested ·/}).innerText();
    const reference=heading.split(' · ')[1];
    for(const [action,result] of [['Confirm and reserve test stock','Accepted'],['Record mock payment','Paid (mock)'],
      ['Start packing','Packing'],['Simulate shipment','Shipped'],['Mark delivered','Delivered']]){
      mark('Seller '+action);
      await page.getByText(action,{exact:true}).click();
      if(result==='Shipped')await page.getByLabel('Test tracking reference').fill('TEST-LINK');
      await page.getByLabel('I confirm this test action.').filter({visible:true}).check();
      await page.getByRole('button',{name:'Confirm · '+action,exact:true}).click();
      await page.getByRole('heading',{name:result+' · '+reference,exact:true}).waitFor();
      await page.waitForLoadState('networkidle');
    }
    await page.reload();
    await expect(page.getByText('2 verified units')).toBeVisible();
    await expect(page.getByText('Test tracking · TEST-LINK')).toBeVisible();
    if((await exit)[0]!==0)throw Error('Customer failed');
    console.log('WEB_LINK_PASSED');
  }finally{await page.close();await exit;}
}
