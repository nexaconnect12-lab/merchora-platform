import {chromium} from '@playwright/test';
import {spawn} from 'node:child_process';
import {randomBytes} from 'node:crypto';
import {mkdtempSync,rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {once} from 'node:events';
import {setTimeout as delay} from 'node:timers/promises';
import {fulfillment} from './fulfillment-steps.mjs';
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
  await fulfillment(page,origin,tenant,store,child,fixture);
}finally{
  await browser?.close();
  if(web.exitCode===null){const exit=once(web,'exit');web.kill();await exit;}
  rmSync(directory,{recursive:true,force:true,maxRetries:3});
}
