import {execFileSync,spawn} from 'node:child_process';
import {randomBytes} from 'node:crypto';
import {setTimeout as delay} from 'node:timers/promises';
import {chromium} from '@playwright/test';
import {resolve} from 'node:path';
import {once} from 'node:events';

const run=(app,args,input)=>execFileSync(app,args,{input,windowsHide:true,encoding:'utf8',stdio:['pipe','pipe','pipe'],timeout:45000}).trim();
const adb=(...args)=>run('adb',['-s','emulator-5554',...args]);
const linked=process.env.CUSTOMER_LINK_REALM;
if(linked && !/^merchora-customer-test-[a-f0-9]{16}$/.test(linked))throw Error('Generated realm required');
const realm=linked||'merchora-customer-test-'+randomBytes(8).toString('hex');
const password=randomBytes(24).toString('hex');
const issuer='http://localhost:18880/realms/'+realm;
const id='merchora-customer-mobile';
const config={realm,enabled:true,sslRequired:'none',registrationAllowed:false,
 users:[{username:'sample-customer',enabled:true,emailVerified:true,firstName:'Sample',lastName:'Customer',
  email:'customer@example.invalid',credentials:[{type:'password',value:password,temporary:false}]}],
 clients:[{clientId:id,publicClient:true,standardFlowEnabled:true,directAccessGrantsEnabled:false,protocol:'openid-connect',
 redirectUris:['dev.merchora.customer:/oauthredirect'],
 attributes:{'pkce.code.challenge.method':'S256','post.logout.redirect.uris':'dev.merchora.customer:/logout'},
 protocolMappers:[{name:'Customer audience',protocol:'openid-connect',protocolMapper:'oidc-audience-mapper',
 config:{'included.custom.audience':'customer-preview','access.token.claim':'true'}}]}]};
let container,host,forward,driver,browser;
const mappings=[];
let stage='startup',installed=false;
async function waitFor(check,ms=100000){
 const end=Date.now()+ms;
 while(Date.now()<end){
  try{const value=await check();if(value)return value;}catch{}
  await delay(500);
 }
 throw Error('timeout');
}
async function connect(){
 return await waitFor(async()=>{
 const url='http://127.0.0.1:'+forward;
 const pages=await (await fetch(url+'/json/list',{signal:AbortSignal.timeout(1500)})).json();
 if(!pages.some(p=>p.url.startsWith(issuer+'/')))return;
 browser??=await chromium.connectOverCDP(url,{timeout:7000});
 return browser.contexts().flatMap(c=>c.pages()).find(p=>p.url().startsWith(issuer+'/'));
 },300000);
}
async function drive(){
 const page=await connect();
 const u=new URL(page.url());
 if(u.searchParams.get('client_id')!==id || u.searchParams.get('code_challenge_method')!=='S256' ||
 u.searchParams.get('redirect_uri')!=='dev.merchora.customer:/oauthredirect')throw Error('Unexpected authorization request');
 console.log('Customer PKCE verified');
 await page.locator('#kc-login').waitFor({timeout:15000});
 await page.evaluate(({issuer,password})=>{
  const form=document.querySelector('#kc-login').form;
  if(!form.action.startsWith(issuer+'/login-actions/'))throw Error();
  for(const [key,value] of Object.entries({username:'sample-customer',password})){
   const input=document.getElementById(key);
   input.value=value;
   input.dispatchEvent(new Event('input',{bubbles:true}));
   input.dispatchEvent(new Event('change',{bubbles:true}));
  }
 },{issuer,password});
 page.on('console',msg=>{if(/blocked|not allowed|user gesture|ERR_UNKNOWN_URL_SCHEME/i.test(msg.text()))console.log('Browser navigation restriction observed');});
 await page.locator('#kc-login').evaluate(el=>el.form.requestSubmit(el));
 console.log('Generated customer form submitted');
 await waitFor(async()=>{
 for(const tab of browser.contexts().flatMap(c=>c.pages())){
 if(!tab.url().startsWith(issuer+'/'))continue;
 const button=tab.locator('#kc-logout');
 if(await button.isVisible()){await button.evaluate(el=>el.form.requestSubmit(el));return true;}
 }
 },160000);
}
try{
 if(adb('shell','getprop','sys.boot_completed')!=='1')throw Error('Emulator unavailable');
 if(adb('shell','pm','list','packages','dev.merchora.customer'))throw Error('Customer package already present');
 stage='owned realm';
 container=run('docker',['run','-d','--rm','--label','customer.test='+realm,'-p','127.0.0.1:18880:8080',
 '--entrypoint','/bin/bash','quay.io/keycloak/keycloak:26.4.7','-c',
 'mkdir -p /opt/keycloak/data/import; until test -f /tmp/customer-ready; do sleep 1; done; exec /opt/keycloak/bin/kc.sh start-dev --import-realm --hostname=http://localhost:18880']);
 if(!/^[a-f0-9]{64}$/.test(container))throw Error('Invalid container');
 run('docker',['exec','-i',container,'/bin/bash','-c','mkdir -p /opt/keycloak/data/import && cat > /opt/keycloak/data/import/'+realm+'-realm.json && touch /tmp/customer-ready'],JSON.stringify(config));
 await waitFor(async()=> (await (await fetch(issuer+'/.well-known/openid-configuration',{signal:AbortSignal.timeout(2000)})).json()).issuer===issuer);
 stage='customer API';
 if(!linked)host=spawn('dotnet',[resolve('tests/CustomerPreview/bin/Debug/net10.0/CustomerPreview.dll')],{
 windowsHide:true,stdio:'ignore',env:{...process.env,CUSTOMER_TEST_REALM:realm}});
 const api='http://127.0.0.1:15880';
 await waitFor(async()=> (await (await fetch(api+'/health')).json()).realm===realm,18000);
 if((await fetch(api+'/orders')).status!==401)throw Error('Expected guest denial');
 if(linked&&(await fetch(api+'/catalog')).status!==401)throw Error('Expected catalog denial');
 for(const port of ['tcp:18880','tcp:15880']){
 adb('reverse','--no-rebind',port,port);mappings.push(port);
 }
 forward=adb('forward','tcp:0','localabstract:chrome_devtools_remote');
 stage='Flutter build';installed=true;
 const command='flutter test --no-pub -d emulator-5554 --reporter expanded --dart-define=CUSTOMER_TEST_REALM='+realm+(linked?' --dart-define=CUSTOMER_SELLER_LINK=true':'')+' integration_test/customer_test.dart;exit $LASTEXITCODE';
 driver=spawn('pwsh',['-NoProfile','-Command',command],{windowsHide:true,cwd:'apps/customer-mobile',stdio:['ignore','pipe','pipe']});
 const exit=once(driver,'exit');
 let completed=false;
 for(const stream of [driver.stdout,driver.stderr])stream.on('data',chunk=>{
 for(const line of chunk.toString().split('\n')){
 const match=line.match(/CUSTOMER_STAGE ([a-z]+)/);
 if(/Expected:|Actual:|Failed to load|Exception|Error:|Test failed|Could not|No element|timed out|error:|customer_test.dart:\d+/.test(line) && !/http|token|password|authorization|secret/i.test(line))console.log(line.trim().slice(0,155));
 if(match){stage=match[1];console.log('Customer stage '+stage);if(stage==='complete')completed=true;}
 if(/All tests passed/.test(line))console.log('Flutter integration passed');
 }
 });
 void drive().catch(e=>{console.log('Browser automation ended during '+stage+' ('+e.name+')');});
 const [code]=await exit;
 if(code!==0||!completed)throw Error('Incomplete Flutter flow');
 console.log('Customer acceptance passed');
} catch {
 console.error('Customer acceptance failed at '+stage);
 process.exitCode=1;
} finally {
 if(browser)await browser.close().catch(()=>{});
 const cleanup=(name,action)=>{try{action();}catch{console.error('Check fixture cleanup: '+name);process.exitCode=1;}};
 if(host)host.kill();
 if(container && /^[a-f0-9]{64}$/.test(container))cleanup('identity',()=>{
 if(run('docker',['inspect',container,'--format','{{index .Config.Labels "customer.test"}}'])!==realm)throw Error();
 run('docker',['rm','-f',container]);
 });
 if(forward)cleanup('forward',()=>adb('forward','--remove','tcp:'+forward));
 for(const port of mappings)cleanup(port,()=>adb('reverse','--remove',port));
 if(installed)cleanup('test package',()=>{
 if(adb('shell','pm','list','packages','dev.merchora.customer')==='package:dev.merchora.customer')adb('uninstall','dev.merchora.customer');
 });
 process.exit(process.exitCode??0);
}
