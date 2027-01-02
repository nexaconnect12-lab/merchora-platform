import {expect} from '@playwright/test';
import assert from 'node:assert/strict';

export async function storefront(context,origin,ids,mark){
  const page=await context.newPage();
  await page.setViewportSize({width:390,height:844});
  page.setDefaultTimeout(12000);
  const url=origin+'/stores/'+ids.previewTenant+'/'+ids.previewStore+'/studio/storefront';
  const button=name=>page.getByRole('button',{name,exact:true});
  try{
    mark('private storefront');
    await page.goto(url);
    await page.waitForLoadState('networkidle');
    await page.getByRole('link',{name:'Test canvas bag'}).click();
    await page.waitForLoadState('networkidle');
    await page.getByAltText('Test canvas bag').evaluate(img=>img.decode());
    await expect(page.locator('body')).not.toContainText(/SUPPLIER-PRIVATE|Private outlet|Purchase cost|Profit/);
    assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
    mark('private checkout');
    await button('Add to cart').click();
    await page.getByLabel('Simulated delivery address').selectOption('Demo office');
    await page.getByLabel(/I reviewed this test request/).check();
    await button('Submit test request').click();
    await page.getByRole('heading',{name:/Requested ·/}).waitFor();
    await page.waitForLoadState('networkidle');
    await expect(button('Clear cart')).toHaveCount(0);
    for(const [action,result] of [['Confirm and reserve test stock','Accepted'],['Cancel request','Cancelled']]){
      mark('private '+action);
      await page.getByText(action,{exact:true}).click();
      await page.getByLabel('I confirm this test action.').filter({visible:true}).check();
      await button('Confirm · '+action).click();
      if(result==='Accepted') await page.getByRole('heading',{name:/Accepted ·/}).waitFor();
      else await expect(page.getByRole('heading',{name:/Cancelled ·/})).toHaveCount(3,{timeout:12000});
      await page.waitForLoadState('networkidle');
    }
    await page.reload();
    await expect(page.getByText('3 verified units')).toBeVisible();
    await expect(page.getByText(/Demo office/)).toHaveCount(1);
    assert.equal(await button('Publish').count(),0);
    console.log('WEB_STOREFRONT');
  }finally{await page.close();}
}
