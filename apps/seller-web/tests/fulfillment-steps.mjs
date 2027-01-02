import {expect} from '@playwright/test';
import {setTimeout as delay} from 'node:timers/promises';

export async function fulfillment(page,origin,tenant,store,child,fixture){
  const shop=origin+'/stores/'+tenant+'/'+store+'/studio/storefront';
  const button=name=>page.getByRole('button',{name,exact:true});
  const go=async path=>{await page.goto(path,{waitUntil:'networkidle'});};
  async function submit(name){
    await Promise.all([page.waitForEvent('load'),button(name).click()]);
    await page.waitForLoadState('networkidle');
  }
  const order=page.locator('article').filter({hasText:child.slice(0,8)});
  async function step(action){
    console.log('Seller · '+action);
    await order.getByText(action,{exact:true}).click();
    if(action==='Simulate shipment')await order.locator('input[name=tracking]').fill('TEST-ANDROID');
    await order.locator('input[name=confirm]:visible').check();
    await submit('Confirm · '+action);
  }
  const analytics=origin+'/stores/'+tenant+'/'+store+'/analytics';
  async function checkDashboard(days,refund,pending,held){
    await go(analytics+'?days='+days);
    async function value(label,amount){
      const term=page.locator('dt').filter({hasText:new RegExp('^'+label+'$')}).first();
      await expect(term.locator('..').locator('dd')).toHaveText(amount);
    }
    await expect(page.getByRole('heading',{name:'Commerce dashboard'})).toBeVisible();
    await value('Gross sales','THB 100.00');
    await value('Refunds',refund);
    await value('Net sales',pending);
    await value('Pending settlement',pending);
    await value('Reserved',held);
    await value('Available','1');
    await expect(page.getByText('Low',{exact:true})).toBeVisible();
    await page.getByText('Daily sales report',{exact:true}).click();
    await expect(page.locator('tbody tr')).toHaveCount(days);
    await expect(page.locator('tbody tr').first()).toContainText(refund);
    await expect(page.locator('body')).not.toContainText(/Demo home|TEST-ANDROID/);
    if(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth))throw Error('Dashboard overflows phone');
    console.log('Verified '+days+' days of seller sales, refunds, pending funds and stock.');
  }
  await checkDashboard(7,'THB 0.00','THB 100.00','2');
  await go(shop+'/payments');
  await page.getByLabel('Refund amount (THB)').fill('25.00');
  await button('Review refund').click();
  await submit('Confirm test refund');
  await expect(order).toContainText('Refunded THB 25.00');
  await go(shop);
  for(const action of ['Start packing','Simulate shipment','Mark in transit','Mark delivered'])await step(action);
  await expect(order).toContainText('Delivered');
  await fixture('/delivered');
  for(let n=0;n<60 && !(await fixture()).returns;n++)await delay(300);
  await go(shop);
  const alerts=page.getByRole('region',{name:'Seller alerts'});
  const reference=child.slice(0,8);
  await alerts.getByText('Return Requested · '+reference+' · 9 unread',{exact:true}).click();
  await submit('Mark through update 9 read');
  await expect(alerts).not.toContainText(reference);
  await step('Approve return');
  await step('Confirm returned goods received');
  await go(shop+'/payments');
  await button('Review return refund · THB 75.00').click();
  await submit('Confirm test refund');
  await expect(order).toContainText('Refunded THB 100.00');
  await expect(order).toContainText('Pending THB 0.00');
  await expect(page.getByText('Ledger balanced')).toBeVisible();
  await go(shop);
  await expect(alerts).toContainText('Refund issued · '+reference+' · 3 unread');
  await checkDashboard(30,'THB 100.00','THB 0.00','1');
  await fixture('/refunded');
  console.log('Seller browser confirmed full return reconciliation.');
}
