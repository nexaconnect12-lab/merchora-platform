import {chromium,expect} from '@playwright/test';
import {spawn} from 'node:child_process';
import {randomBytes} from 'node:crypto';
import {mkdtempSync,rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {once} from 'node:events';
import {setTimeout as delay} from 'node:timers/promises';
import {SessionStore} from '../lib/session-store.ts';

const bootstrap=process.env.MERCHORA_SELLER_FIXTURE;
if(!bootstrap)throw Error('Run scripts/test-android-split.ps1');
const api='http://127.0.0.1:15884',origin='http://127.0.0.1:15885';
async function fixture(phase=''){
  const res=await fetch(api+'/seller-fixture'+phase,{method:phase?'POST':'GET',
    headers:{authorization:'Bearer '+bootstrap},redirect:'error',signal:AbortSignal.timeout(5000)});
  if(!res.ok)throw Error('Fixture signal failed');
  if(!phase)return res.json();
}
const {tenant,store,child,accessToken}=await fixture();
const directory=mkdtempSync(join(tmpdir(),'merchora-fulfillment-'));
const key=randomBytes(32).toString('hex'),database=join(directory,'session.sqlite');
const sessions=new SessionStore(database,key);
const handle=sessions.create('session',{subject:'member',accessToken},Date.now()+180000);
sessions.close();
const web=spawn(process.execPath,['node_modules/next/dist/bin/next','start','-H','127.0.0.1','-p','15885'],{
  windowsHide:true,stdio:'ignore',env:{...process.env,MERCHORA_SELLER_FIXTURE:'',NODE_ENV:'production',NEXT_TELEMETRY_DISABLED:'1',
  SELLER_WEB_ORIGIN:origin,SELLER_API_ORIGIN:api,SELLER_OIDC_ISSUER:api,SELLER_OIDC_CLIENT_ID:'fixture-seller',
  SELLER_OIDC_CLIENT_SECRET:randomBytes(32).toString('hex'),SELLER_SESSION_DATABASE:database,SELLER_SESSION_KEY:key}});
let browser;
try{
  for(let n=0;n<80;n++){
    if(web.exitCode!==null)throw Error('Seller server failed');
    try{if((await fetch(origin+'/health')).ok)break;}catch{}
    await delay(150);
  }
  browser=await chromium.launch();
  const context=await browser.newContext({viewport:{width:390,height:844}});
  await context.addCookies([{name:'merchora-seller-local',value:handle,url:origin,httpOnly:true,sameSite:'Lax'}]);
  const page=await context.newPage();
  page.setDefaultTimeout(10000);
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
}finally{
  await browser?.close();
  if(web.exitCode===null){const exit=once(web,'exit');web.kill();await exit;}
  rmSync(directory,{recursive:true,force:true,maxRetries:3});
}
