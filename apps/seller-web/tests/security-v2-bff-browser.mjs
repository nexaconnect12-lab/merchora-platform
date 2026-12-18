// Owned generated stack only. No raw browser, SQL or token diagnostics.
import assert from 'node:assert/strict';
import http from 'node:http';
import https from 'node:https';
import net from 'node:net';
import {spawn} from 'node:child_process';
import {randomBytes,createHash,X509Certificate} from 'node:crypto';
import {join} from 'node:path';
import {writeFileSync} from 'node:fs';
import {chromium} from '@playwright/test';
import {root} from '../../../scripts/lib/development-tls.mjs';
import {request} from './ios-native-fixture.mjs';
import {reviewSecurityProfiles} from './review-v2-provider-contract.mjs';
import {totp} from './admin-mfa-contract.mjs';
const sessionName='__Host-merchora-review-security-v2';
const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
async function listen(server){await new Promise((resolve,reject)=>{server.once('error',reject);server.listen(0,'127.0.0.1',resolve);});return server.address().port;}
async function close(server){if(!server)return;server.closeAllConnections?.();await new Promise(resolve=>server.close(resolve));}
async function stop(child){if(!child||child.exitCode!==null||child.signalCode!==null)return;
  if(process.platform==='win32')await new Promise((resolve,reject)=>{const end=spawn('taskkill',['/PID',String(child.pid),'/T','/F'],{windowsHide:true,stdio:'ignore'});end.once('error',reject);end.once('exit',code=>code===0||child.exitCode!==null?resolve():reject(Error()));});else child.kill();
  await Promise.race([new Promise(resolve=>child.once('exit',resolve)),delay(3000)]);if(child.exitCode===null&&child.signalCode===null){child.kill('SIGKILL');await new Promise(resolve=>child.once('exit',resolve));}}
export async function prepareSecurityBff(directory,tls,audit,remember){
  let next,upstream,input,apiEdge,browser,stage='start',unexpected=0,drop=false,blocked=false;
  const observations=[],key=randomBytes(32).toString('hex');remember(key);
  const edge=https.createServer(tls,(incoming,response)=>{
    if(!upstream||incoming.headers.host!=='localhost:'+response.socket.localPort){response.writeHead(503).end();return;}
    const headers={...incoming.headers,host:'localhost:'+response.socket.localPort};delete headers.forwarded;
    const outgoing=http.request(upstream+incoming.url,{method:incoming.method,headers,timeout:15000},result=>{response.writeHead(result.statusCode,result.headers);result.pipe(response);});
    outgoing.on('error',()=>{if(!response.headersSent)response.writeHead(502);response.end();});outgoing.on('timeout',()=>outgoing.destroy());incoming.pipe(outgoing);
  });
  const origin='https://localhost:'+await listen(edge);
  const writes=()=>observations.filter(x=>x.method==='POST'&&x.path.endsWith('/transitions'));
  async function start(enabled=true){await stop(next);const probe=net.createServer(),port=await listen(probe);await close(probe);upstream='http://127.0.0.1:'+port;
    next=spawn(process.execPath,[join(root,'apps/security-web/node_modules/next/dist/bin/next'),'start',join(root,'apps/security-web'),'--hostname','127.0.0.1','--port',String(port)],{cwd:root,windowsHide:true,stdio:['ignore','pipe','pipe'],env:{...process.env,NODE_ENV:'production',NEXT_TELEMETRY_DISABLED:'1',NODE_EXTRA_CA_CERTS:join(directory,'ca.pem'),
      SECURITY_WEB_ISOLATED_TESTING:enabled?'1':'0',SECURITY_WEB_ORIGIN:origin,SECURITY_API_ORIGIN:input.apiOrigin,SECURITY_BROKER_ORIGIN:input.metadata.brokerOrigin.replace('https://127.0.0.1:','https://localhost:'),SECURITY_CANDIDATE_ORIGIN:input.candidateOrigin,
      SECURITY_OIDC_ISSUER:input.issuer,SECURITY_OIDC_CLIENT_ID:'fixture-review-security-web-v2',SECURITY_OIDC_CLIENT_SECRET:input.secret,SECURITY_CSRF_KEY:key,SECURITY_FIXTURE_ID:input.id,
      SECURITY_API_CA:join(directory,'security-api-ca.pem'),SECURITY_SERVICE_PFX:input.metadata.servicePfx,SECURITY_SERVICE_PASSWORD:input.servicePassword}});
    next.stdout.on('data',audit);next.stderr.on('data',data=>{audit(data);for(const m of String(data).matchAll(/SECURITY_AUTH_FAILURE: (transaction|exchange|profile|session)/g))console.error('SECURITY_BFF_AUTH_STAGE: '+m[1]);});next.on('error',()=>{});
    for(let n=0;n<120;n++){try{if((await request(origin+'/health',{ca:input.ca,timeout:1000})).status===(enabled?200:503))return;}catch{}await delay(100);}throw Error();
  }
  async function context(){const c=await browser.newContext();await c.route('**/*',route=>{const url=new URL(route.request().url());if(![origin,input.identityOrigin,input.candidateOrigin].includes(url.origin)||route.request().headers().authorization){unexpected++;return route.abort();}return route.continue();});return c;}
  async function login(c,who){const page=await c.newPage();page.setDefaultTimeout(20000);await page.goto(origin);await page.getByRole('button',{name:'Sign in with MFA',exact:true}).click();await page.locator('#username').fill(reviewSecurityProfiles[who].username);await page.locator('#password').fill(input.password);await page.locator('#kc-login').click();await otp(page,who);await page.waitForURL(origin+'/workspace');await page.getByRole('heading',{name:'Security workspace',exact:true}).waitFor();return page;}
  async function otp(page,who){await page.locator('#otp').waitFor();if(input.lastOtp.get(who)===totp(input.seeds[who]))await delay(30250-Date.now()%30000);const code=totp(input.seeds[who]);input.lastOtp.set(who,code);await page.locator('#otp').fill(code);await page.locator('#kc-login').click();}
  async function fields(page,action){return await page.locator('form').filter({has:page.locator('input[name="action"][value="'+action+'"]')}).locator('input[type="hidden"]').evaluateAll(xs=>Object.fromEntries(xs.map(x=>[x.name,x.value])));}
  async function post(c,body,from=origin){return request(origin+'/action',{ca:input.ca,method:'POST',headers:{origin:from,cookie:(await c.cookies(origin)).map(x=>x.name+'='+x.value).join('; '),'content-type':'application/x-www-form-urlencoded'},body:new URLSearchParams(body).toString()});}
  async function action(page,name){const form=page.locator('form').filter({has:page.locator('input[name="action"][value="'+name+'"]')});if(await form.locator('[name="confirm"]').count())await form.locator('[name="confirm"]').check();await form.locator('button').click();}
  async function prepare(page,command){await page.goto(origin+'/enrollments/'+input.metadata.enrollmentId);const form=page.locator('form').filter({has:page.locator('input[name="command"][value="'+command+'"]')});await form.locator('[name="selection"]').check();await form.locator('button').click();await page.waitForURL(url=>url.origin===origin&&url.pathname.startsWith('/intents/'));return page.url();}
  async function ceremony(page){await action(page,'proof');const link=await page.getByRole('link',{name:'Open candidate consent and MFA'}).getAttribute('href');remember(link.split('/').at(-1));const c=await context(),candidate=await c.newPage();candidate.setDefaultTimeout(20000);
    try{const before=writes().length;await candidate.goto(link);await candidate.locator('[name="consent"]').check();await candidate.getByRole('button',{name:'Continue to MFA',exact:true}).click();await candidate.locator('#username').fill(reviewSecurityProfiles.candidate.username);await candidate.locator('#password').fill(input.password);await candidate.locator('#kc-login').click();await otp(candidate,'candidate');await candidate.waitForURL(input.candidateOrigin+'/candidate/complete');assert.equal(writes().length,before);await input.verify();await action(page,'derive');await page.getByRole('heading',{name:'Lifecycle ready',exact:true}).waitFor();assert.equal(writes().length,before);}finally{await c.close();}
  }
  async function privacy(c,page){const html=await page.content(),cookies=await c.cookies(origin),cookie=cookies.find(x=>x.name===sessionName);assert.ok(cookie?.httpOnly&&cookie.secure&&cookie.sameSite==='Lax');remember(cookie.value);
    assert.ok(!/eyJ[A-Za-z0-9_-]+\.eyJ/.test(html));for(const secret of [input.secret,input.password,...Object.values(input.seeds),cookie.value,'mfaAttestationRef','identityAttestationRef','accessToken','localHash'])assert.ok(!html.includes(secret));
    const storage=await page.evaluate(()=>JSON.stringify([Object.entries(localStorage),Object.entries(sessionStorage)]));assert.equal(storage,'[[],[]]');assert.equal(unexpected,0);
  }
  return{origin,async run(value){input=value;let a,b,page,peer;const pass=name=>console.log('SECURITY_BFF_PASS: '+name);
    try{
      writeFileSync(join(directory,'security-api-ca.pem'),Buffer.concat([input.ca,Buffer.from('\n'+input.serverCa)]),{mode:0o600});
      apiEdge=https.createServer(tls,(incoming,response)=>{
        const route=incoming.url??'';if(incoming.headers.host!=='localhost:'+response.socket.localPort||!(route==='/private/security-web'||/^\/api\/admin\/v2\/reviewer-enrollments\/[a-f0-9-]{36}\/(transition-context|confirmation-context|transitions|operations\/[a-f0-9-]{36})$/.test(route))){response.writeHead(404).end();return;}
        if(blocked){response.writeHead(503,{'cache-control':'no-store','content-type':'application/json'}).end('{"error":"operation_unavailable"}');return;}
        const observation={method:incoming.method,path:route,body:''};observations.push(observation);
        incoming.on('data',chunk=>{observation.body+=chunk;if(observation.body.length>20000)incoming.destroy();});
        const outgoing=https.request(input.metadata.origin+route,{method:incoming.method,ca:input.serverCa,pfx:input.service,passphrase:input.servicePassword,agent:false,timeout:15000,headers:{...incoming.headers,host:new URL(input.metadata.origin).host}},result=>{
          if(drop&&route.endsWith('/transitions')&&incoming.method==='POST'){drop=false;result.resume();result.on('end',()=>response.destroy());return;}
          response.writeHead(result.statusCode,result.headers);result.pipe(response);
        });outgoing.on('error',()=>{if(!response.headersSent)response.writeHead(502);response.end();});outgoing.on('timeout',()=>outgoing.destroy());incoming.pipe(outgoing);
      });input.apiOrigin='https://localhost:'+await listen(apiEdge);
      stage='default-off-and-real-operator-login';await start(false);await start();
      const spki=cert=>createHash('sha256').update(new X509Certificate(cert).publicKey.export({type:'spki',format:'der'})).digest('base64');
      browser=await chromium.launch({headless:true,args:[`--ignore-certificate-errors-spki-list=${spki(tls.cert)},${spki(input.serverCa)}`,'--host-resolver-rules=MAP localhost 127.0.0.1']});
      a=await context();page=await login(a,'security');b=await context();peer=await login(b,'securityPeer');await privacy(a,page);await privacy(b,peer);assert.equal(writes().length,0);pass(stage);
      stage='read-only-confirmation-explicit-selection-csrf-and-restart';await page.goto(origin+'/enrollments/'+input.metadata.enrollmentId);await page.getByRole('heading',{name:'Reviewer confirmation'}).waitFor();const prep=await fields(page,'prepare');
      assert.equal((await post(a,prep)).status,400);assert.equal((await post(a,{...prep,selection:'yes'},'https://foreign.invalid')).status,403);
      // A wrong-origin action ends only that browser cookie. Restore the independently pinned original cookie for further denial checks.
      await page.goto(origin+'/enrollments/'+input.metadata.enrollmentId);
      assert.equal((await post(a,{...prep,selection:'yes',_csrf:'wrong'})).status,403);
      assert.equal((await post(a,{...prep,selection:'yes',mfaAttestationRef:randomBytes(32).toString('base64url')})).status,400);
      const selected=await prepare(page,'ValidateMfa');await page.reload();await start();await page.goto(selected);await page.getByRole('heading',{name:'Lifecycle prepared',exact:true}).waitFor();assert.equal(writes().length,0);await privacy(a,page);pass(stage);
      stage='session-owned-intent-and-broker-callback-no-dispatch';await peer.goto(selected);await peer.getByRole('heading',{name:'Security view unavailable'}).waitFor();await page.goto(selected);await ceremony(page);await privacy(a,page);
      const confirm=await fields(page,'confirm');assert.equal((await post(a,confirm)).status,400);assert.equal(writes().length,0);await action(page,'confirm');await page.getByRole('heading',{name:'Lifecycle complete',exact:true}).waitFor();input.committed();await input.verify();assert.equal(writes().length,1);await page.reload();assert.equal(writes().length,1);await action(page,'check');assert.equal(writes().length,1);pass(stage);
      stage='independent-reviewer-selection-and-proof-replacement';await page.goto(origin+'/enrollments/'+input.metadata.enrollmentId);assert.equal(await page.getByRole('button',{name:'Prepare Review',exact:true}).count(),0);const peerIntent=await prepare(peer,'Review');await ceremony(peer);await action(peer,'replace');await peer.getByRole('heading',{name:'Lifecycle ready',exact:true}).waitFor();await action(peer,'confirm');await peer.getByRole('heading',{name:'Lifecycle complete',exact:true}).waitFor();const peerOperation=(await peer.locator('p').filter({hasText:/^Original operation /}).textContent()).slice('Original operation '.length),peerEnrollment=input.metadata.enrollmentId;input.committed();await input.verify();assert.equal(writes().length,2);pass(stage);
      stage='committed-response-loss-restart-and-receipt-first-recovery';const activate=await prepare(page,'Activate');await ceremony(page);drop=true;await action(page,'confirm');await page.getByRole('heading',{name:'Lifecycle unknown',exact:true}).waitFor();input.committed();await input.verify();assert.equal(writes().length,3);
      await start();await page.goto(activate);await action(page,'retry');await page.getByRole('heading',{name:'Lifecycle complete',exact:true}).waitFor();assert.equal(writes().length,3);await privacy(a,page);pass(stage);
      stage='exact-retry-conflict-and-no-automatic-rebase';const suspend=await prepare(page,'Suspend');const prepared=await fields(page,'confirm');
      // The peer can prepare its own exact selection but cannot borrow the first operator's intent.
      await prepare(peer,'Suspend');await action(peer,'confirm');await peer.getByRole('heading',{name:'Lifecycle complete',exact:true}).waitFor();input.committed();await input.verify();const before=writes().length;
      await page.goto(suspend);await action(page,'confirm');await page.getByRole('heading',{name:'Lifecycle conflict',exact:true}).waitFor();assert.equal(writes().length,before);await action(page,'check');assert.equal(writes().length,before);await input.verify();pass(stage);
      stage='unavailable-state-retains-intent-and-current-authority-denial';blocked=true;assert.equal((await request(suspend,{ca:input.ca,headers:{cookie:(await a.cookies(origin)).map(c=>c.name+'='+c.value).join('; ')}})).status,503);blocked=false;await page.goto(suspend);await page.getByRole('heading',{name:'Lifecycle conflict',exact:true}).waitFor();await input.control('revoke-caller');const denied=await post(a,{...prepared,confirm:'yes'});assert.equal(denied.status,403);assert.ok(denied.headers['set-cookie']?.some(x=>x.startsWith(sessionName+'=;')));await input.control('restore-caller');pass(stage);
      stage='revocation-and-self-denial-receipt-only-on-confirmed-post';await prepare(peer,'Revoke');await action(peer,'confirm');await peer.getByRole('heading',{name:'Lifecycle complete',exact:true}).waitFor();input.committed();await input.verify();
      const self=await input.self();input.metadata={...input.metadata,enrollmentId:self.enrollmentId};const selfIntent=await prepare(page,'Revoke');await action(page,'confirm');await page.getByText('Transition recorded. This security session has ended.',{exact:false}).waitFor();input.committed();await input.verify();
      assert.ok(!(await a.cookies(origin)).some(c=>c.name===sessionName));await page.goto(selfIntent);await page.waitForURL(url=>url.pathname==='/');pass(stage);
      stage='local-session-revocation-and-provider-logout';await peer.goto(origin+'/workspace');const logout=await peer.locator('form[action="/auth/logout"] input[name="_csrf"]').inputValue();const cookie=(await b.cookies(origin)).find(x=>x.name===sessionName).value;
      const result=await request(origin+'/auth/logout',{ca:input.ca,method:'POST',headers:{origin,cookie:sessionName+'='+cookie,'content-type':'application/x-www-form-urlencoded'},body:new URLSearchParams({_csrf:logout}).toString()});assert.equal(result.status,303);assert.equal(new URL(result.headers.location).origin,input.identityOrigin);
      const old=await request(origin+'/workspace',{ca:input.ca,headers:{cookie:sessionName+'='+cookie}});assert.equal(old.status,307);
      await peer.goto(result.headers.location);await peer.locator('#kc-logout').click();await peer.waitForURL(url=>url.origin===origin&&url.searchParams.get('signedout')==='1');
      const fresh=await login(b,'securityPeer');await fresh.goto(origin+'/receipts/'+peerEnrollment+'/'+peerOperation);await fresh.getByRole('heading',{name:'Original lifecycle receipt',exact:true}).waitFor();await fresh.goto(peerIntent);await fresh.getByRole('heading',{name:'Security view unavailable',exact:true}).waitFor();await fresh.close();await input.control('verify-web');assert.equal(unexpected,0);pass(stage);
    }catch(error){console.error('SECURITY_BFF_FAILED_STAGE: '+stage);console.error('SECURITY_BFF_FAILURE_CATEGORY: '+(['TimeoutError','AssertionError','TypeError'].includes(error?.name)?error.name:'owned-operation'));throw error;}
    finally{await a?.close();await b?.close();}
  },async close(){await browser?.close();await stop(next);await close(edge);await close(apiEdge);}};
}
