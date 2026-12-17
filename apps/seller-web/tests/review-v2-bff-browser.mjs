import https from 'node:https';
import http from 'node:http';
import net from 'node:net';
import { spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { DatabaseSync } from 'node:sqlite';
import { join } from 'node:path';
import { request } from './ios-native-fixture.mjs';
import { root } from '../../../scripts/lib/development-tls.mjs';
import { totp } from './admin-mfa-contract.mjs';
import assert from 'node:assert/strict';
const cookieName = '__Host-merchora-review-v2';
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
async function listen(server) { await new Promise((res,rej)=>{server.once('error',rej);server.listen(0,'127.0.0.1',res);}); return server.address().port; }
async function stop(child) {
  if(!child || child.exitCode!==null || child.signalCode!==null)return;
  if(process.platform==='win32') await new Promise((res,rej)=>{const end=spawn('taskkill',['/PID',String(child.pid),'/T','/F'],{windowsHide:true,stdio:'ignore'});end.once('error',rej);end.once('exit',code=>code===0||child.exitCode!==null?res():rej(Error()));}); else child.kill();
  await Promise.race([new Promise(res=>child.once('exit',res)),delay(3000)]);
  if(child.exitCode===null&&child.signalCode===null){child.kill('SIGKILL');await new Promise(res=>child.once('exit',res));}
}
export async function prepareReviewBff(directory, tls, audit, remember) {
  let next, upstream, context, page, phase='prepare', passed=0, currentKey;
  const sessionKey=randomBytes(32).toString('hex'), database=join(directory,'review-v2-sessions.sqlite'); remember(sessionKey);
  const edge=https.createServer(tls,(incoming,response)=>{
    if(incoming.headers.host!=='localhost:'+response.socket.localPort||!upstream){response.writeHead(503).end();return;}
    const headers={...incoming.headers,host:'localhost:'+response.socket.localPort}; delete headers.forwarded;
    const outgoing=http.request(upstream+incoming.url,{method:incoming.method,headers,timeout:15000},result=>{response.writeHead(result.statusCode,result.headers);result.pipe(response);});
    outgoing.on('timeout',()=>outgoing.destroy());outgoing.on('error',()=>{if(!response.headersSent)response.writeHead(502);response.end();});incoming.pipe(outgoing);
  });
  const origin='https://localhost:'+await listen(edge), pass=name=>{passed++;console.log('REVIEW_V2_BFF_PASS: '+name);};
  let input, pendingDecision;
  async function start({enabled=true,key=sessionKey}={}) {
    await stop(next);const probe=net.createServer();const port=await listen(probe);await new Promise(res=>probe.close(res));upstream='http://127.0.0.1:'+port;currentKey=key;remember(key);
    next=spawn(process.execPath,[join(root,'apps/review-web/node_modules/next/dist/bin/next'),'start',join(root,'apps/review-web'),'--hostname','127.0.0.1','--port',String(port)],{cwd:root,windowsHide:true,stdio:['ignore','pipe','pipe'],env:{...process.env,NODE_ENV:'production',NEXT_TELEMETRY_DISABLED:'1',NODE_EXTRA_CA_CERTS:join(directory,'ca.pem'),
      REVIEW_WEB_DECISIONS:input.decisions?'1':'0',REVIEW_WEB_COMPLETIONS:input.completions?'1':'0',REVIEW_WEB_ISOLATED_TESTING:enabled?'1':'0',REVIEW_WEB_ORIGIN:origin,REVIEW_API_ORIGIN:input.apiOrigin,REVIEW_OIDC_ISSUER:input.issuer,REVIEW_OIDC_CLIENT_ID:'fixture-review-web-v2',REVIEW_OIDC_CLIENT_SECRET:input.secret,REVIEW_SESSION_KEY:key,REVIEW_SESSION_DATABASE:database,REVIEW_FIXTURE_ID:input.id}});
    next.on('error',()=>{});next.stdout.on('data',audit);next.stderr.on('data',data=>{audit(data);for(const match of String(data).matchAll(/REVIEW_AUTH_CALLBACK_FAILURE: (transaction|exchange|profile|session)/g))console.error('REVIEW_V2_BFF_AUTH_DIAGNOSTIC: '+match[1]);});
    for(let i=0;i<120;i++){try{const response=await request(origin+'/health',{ca:input.ca,timeout:1000});if(response.status===(enabled?200:503))return;}catch{} await delay(100);}throw Error();
  }
  async function privatePost(path,body,requestOrigin=origin) {
    const cookies=await context.cookies(origin);return request(origin+path,{ca:input.ca,method:'POST',headers:{origin:requestOrigin,cookie:cookies.map(c=>c.name+'='+c.value).join('; '),'content-type':'application/x-www-form-urlencoded'},body});
  }
  async function login(key='business') {
    await page.goto(origin);await page.getByRole('button',{name:'Sign in with MFA',exact:true}).click();await page.locator('#username').fill(key==='business'?'reviewer':'fixture-completer');await page.locator('#password').fill(input.password);await page.locator('#kc-login').click();await page.locator('#otp').waitFor();
    console.log('REVIEW_V2_BFF_WAIT: fresh-otp-window');await delay(30000-Date.now()%30000+150);await page.locator('#otp').fill(totp(input.seeds[key]));await page.locator('#kc-login').click();await page.waitForURL(origin+'/workspace');await page.getByRole('heading',{name:'Your review workspace'}).waitFor();
  }
  async function inspect(kind,reference) {
    await page.goto(origin+'/workspace');const form=page.locator('form').filter({has:page.locator(`input[name="kind"][value="${kind}"]`)});
    await form.locator('[name="sellerId"]').fill(input.metadata.sellerId);await form.locator('[name="caseId"]').fill(input.metadata.caseId);if(reference)await form.locator('[name="reference"]').fill(reference);await form.locator('button').click();await page.waitForURL(url=>url.origin===origin&&url.pathname.startsWith('/cases/'));
  }
  const casePath=()=>`/cases/${input.metadata.sellerId}/${input.metadata.caseId}`;
  async function privacy() {
    const html=await page.content(), cookies=await context.cookies(origin), session=cookies.find(c=>c.name===cookieName);assert.ok(!/eyJ[A-Za-z0-9_-]+\.eyJ/.test(html));
    for(const text of [input.password,input.secret,...Object.values(input.seeds),'private-v2-marker',session?.value].filter(Boolean))assert.ok(!html.includes(text));
    const values=await page.evaluate(()=>JSON.stringify([Object.entries(localStorage),Object.entries(sessionStorage)]));assert.ok(!/eyJ[A-Za-z0-9_-]+\.eyJ/.test(values));
    if(session){assert.ok(session.secure&&session.httpOnly&&session.sameSite==='Lax');const bytes=readFileSync(database);for(const text of [session.value,input.password,input.secret,'private-v2-marker'])assert.ok(!bytes.includes(Buffer.from(text)));assert.ok(!/eyJ[A-Za-z0-9_-]+\.eyJ/.test(bytes.toString('utf8')));}
  }
  async function completionScenarios() {
    const writes=()=>input.observations.filter(x=>x.method==='POST'&&x.path.endsWith('/completions')).length;
    async function prepare(){await page.goto(origin+casePath());const form=page.locator('form').filter({has:page.locator('input[name="action"][value="prepare"]')});await form.locator('input[type="checkbox"]').check();await form.locator('button').click();await page.waitForURL(url=>url.origin===origin&&url.pathname.startsWith('/completions/'));await page.getByRole('heading',{name:'Completion prepared',exact:true}).waitFor();return page.url();}
    async function action(name){const form=page.locator('form').filter({has:page.locator('input[name="action"][value="'+name+'"]')});if(await form.locator('[name="confirm"]').count())await form.locator('[name="confirm"]').check();await form.locator('button').click();}
    phase='completion-explicit-prepare-confirm-csrf-restart';const initial=writes();const prepared=await prepare();assert.equal(writes(),initial);await page.reload();assert.equal(writes(),initial);
    const form=page.locator('form').filter({has:page.locator('input[name="action"][value="confirm"]')});const values=await form.locator('input[type="hidden"]').evaluateAll(xs=>Object.fromEntries(xs.map(x=>[x.name,x.value])));
    assert.equal((await privatePost('/completions/action',new URLSearchParams({...values,confirm:'yes'}).toString(),'https://wrong.invalid')).status,403);
    assert.equal((await privatePost('/completions/action',new URLSearchParams({...values,confirm:'yes',_csrf:'wrong'}).toString())).status,403);
    assert.equal((await privatePost('/completions/action',new URLSearchParams(values).toString())).status,400);assert.equal(writes(),initial);
    await start();await page.goto(prepared);await page.getByRole('heading',{name:'Completion prepared',exact:true}).waitFor();await action('confirm');await page.getByRole('heading',{name:'Completion recorded',exact:true}).waitFor();assert.equal(writes(),initial+1);await input.control('completion-1');
    await page.reload();await privacy();assert.equal(writes(),initial+1);pass(phase);
    phase='completion-original-receipt-without-complete';await input.control('remove-complete');await action('check');await page.getByRole('heading',{name:'Completion recorded',exact:true}).waitFor();assert.equal(writes(),initial+1);await input.control('restore');pass(phase);
    await action('discard');phase='completion-immutable-binding-conflict';await prepare();await input.control('selection-change');await action('confirm');await page.getByRole('heading',{name:'Completion conflict',exact:true}).waitFor();assert.equal(writes(),initial+1);await action('check');await page.getByText('No original receipt is currently visible.',{exact:false}).waitFor();await input.control('selection-restore');await action('discard');await input.control('verify');pass(phase);
    phase='completion-committed-response-loss-restart-receipt-first-recovery';const uncertain=await prepare();input.dropNextCompletion();await action('confirm');await page.getByRole('heading',{name:'Completion uncertain',exact:true}).waitFor();assert.equal(writes(),initial+2);await input.control('completion-2');await start();await page.goto(uncertain);await page.getByRole('heading',{name:'Completion uncertain',exact:true}).waitFor();assert.equal(writes(),initial+2);await action('retry');await page.getByRole('heading',{name:'Completion recorded',exact:true}).waitFor();assert.equal(writes(),initial+2);await privacy();await input.control('verify');pass(phase);
  }
  async function decisionScenarios() {
    const posts=()=>input.observations.filter(x=>x.method==='POST'&&x.path.endsWith('/decisions'));
    async function prepare(command){await page.goto(origin+casePath()+(command==='Approve'?'/completions/'+input.metadata.completionId:''));const form=page.locator('form').filter({has:page.locator('input[name="action"][value="prepare"]')}).filter({has:page.locator('input[name="command"][value="'+command+'"]')});await form.locator('[name="selection"]').check();await form.locator('button').click();await page.waitForURL(url=>url.origin===origin&&url.pathname.startsWith('/decisions/'));await page.getByRole('heading',{name:'Decision prepared',exact:true}).waitFor();return page.url();}
    async function action(name){const form=page.locator('form').filter({has:page.locator('input[name="action"][value="'+name+'"]')});if(await form.locator('[name="confirm"]').count())await form.locator('[name="confirm"]').check();await form.locator('button').click();}
    phase='decision-known-selection-csrf-preview-and-restart';const initial=posts().length;await inspect('review');assert.equal(await page.getByRole('button',{name:'Prepare Approve',exact:true}).count(),0);await inspect('completion',input.metadata.completionId);
    const approve=page.locator('form').filter({has:page.locator('input[name="command"][value="Approve"]')});const fields=await approve.locator('input[type="hidden"]').evaluateAll(xs=>Object.fromEntries(xs.map(x=>[x.name,x.value])));
    assert.equal((await privatePost('/decisions/action',new URLSearchParams(fields).toString())).status,400);
    assert.equal((await privatePost('/decisions/action',new URLSearchParams({...fields,selection:'yes'}).toString(),'https://wrong.invalid')).status,403);
    assert.equal((await privatePost('/decisions/action',new URLSearchParams({...fields,selection:'yes',_csrf:'wrong'}).toString())).status,403);
    assert.equal((await privatePost('/decisions/action',new URLSearchParams({...fields,selection:'yes',completionId:input.metadata.foreignCase}).toString())).status,403);
    const empty=new DatabaseSync(database);assert.equal(empty.prepare('SELECT count(*) n FROM review_v2_decision_intents').get().n,0);empty.close();const prepared=await prepare('Approve');assert.equal(await page.getByTestId('selected-completion').textContent(),input.metadata.completionId);assert.equal(posts().length,initial);await page.reload();await start();await page.goto(prepared);await page.getByRole('heading',{name:'Decision prepared',exact:true}).waitFor();assert.equal(posts().length,initial);
    for(const text of [input.metadata.sellerId,input.metadata.caseId,input.metadata.completionId])assert.ok(!readFileSync(database).includes(Buffer.from(text)));const confirm=page.locator('form').filter({has:page.locator('input[name="action"][value="confirm"]')});const confirmed=await confirm.locator('input[type="hidden"]').evaluateAll(xs=>Object.fromEntries(xs.map(x=>[x.name,x.value])));assert.equal((await privatePost('/decisions/action',new URLSearchParams(confirmed).toString())).status,400);
    await page.setViewportSize({width:375,height:812});assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));await privacy();await page.setViewportSize({width:1280,height:900});
    await action('confirm');await page.getByRole('heading',{name:'Decision recorded',exact:true}).waitFor();assert.equal(posts().length,initial+1);await input.control('decision-1');pass(phase);
    phase='decision-original-receipt-after-current-decide-removal';await input.control('remove-decide');await action('check');await page.getByRole('heading',{name:'Decision recorded',exact:true}).waitFor();assert.equal(posts().length,initial+1);await input.control('restore');await action('discard');pass(phase);
    phase='decision-immutable-conflict-and-explicit-discard';await prepare('Suspend');await input.control('selection-change');await action('confirm');await page.getByRole('heading',{name:'Decision conflict',exact:true}).waitFor();assert.equal(posts().length,initial+1);await action('check');await page.getByText('No original decision receipt is currently visible.',{exact:false}).waitFor();await input.control('selection-restore');await action('discard');await input.control('verify');pass(phase);
    phase='decision-committed-response-loss-and-receipt-first-recovery';const uncertain=await prepare('Suspend');input.dropNextDecision();await action('confirm');await page.getByRole('heading',{name:'Decision uncertain',exact:true}).waitFor();assert.equal(posts().length,initial+2);await input.control('decision-2');await start();await page.goto(uncertain);await page.getByRole('heading',{name:'Decision uncertain',exact:true}).waitFor();await action('retry');await page.getByRole('heading',{name:'Decision recorded',exact:true}).waitFor();assert.equal(posts().length,initial+2);await input.control('verify');pass(phase);
    console.log('REVIEW_V2_BFF_WAIT: independent-fixed-rate-window');await delay(30000);await delay(30000);phase='decision-five-edges-stale-completion-and-identical-missing-receipt-retry';await action('discard');await prepare('Reopen');await action('confirm');await page.getByRole('heading',{name:'Decision recorded',exact:true}).waitFor();await input.control('decision-3');await action('discard');await inspect('completion',input.metadata.completionId);await page.getByRole('heading',{name:'Completion stale',exact:true}).waitFor();assert.equal(await page.getByRole('button',{name:'Prepare Approve',exact:true}).count(),0);
    phase='decision-missing-receipt-prepare';await prepare('Reject');input.denyNextDecision();phase='decision-missing-receipt-send';await action('confirm');await page.getByRole('heading',{name:'Decision uncertain',exact:true}).waitFor();await input.control('verify');await action('check');await page.getByText('No original decision receipt is currently visible.',{exact:false}).waitFor();await action('retry');await page.getByRole('heading',{name:'Decision recorded',exact:true}).waitFor();await input.control('decision-4');phase='decision-duplicate-confirmation';assert.equal(posts().at(-1).bodyDigest,posts().at(-2).bodyDigest);await action('discard');
    await prepare('Reopen');const duplicate=page.locator('form').filter({has:page.locator('input[name="action"][value="confirm"]')});const duplicateFields=await duplicate.locator('input[type="hidden"]').evaluateAll(xs=>Object.fromEntries(xs.map(x=>[x.name,x.value])));const body=new URLSearchParams({...duplicateFields,confirm:'yes'}).toString();const saved=page.url();const results=await Promise.all([privatePost('/decisions/action',body),privatePost('/decisions/action',body)]);assert.ok(results.every(x=>x.status===303));await page.goto(saved);await page.getByRole('heading',{name:'Decision recorded',exact:true}).waitFor();await input.control('decision-5');assert.equal(posts().length,initial+6);await privacy();phase='decision-five-edges-stale-completion-and-identical-missing-receipt-retry';pass(phase);
    phase='decision-saved-intent-session-cleanup';await action('discard');const pending=await prepare('Reject');const pendingFields=await page.locator('form').filter({has:page.locator('input[name="action"][value="confirm"]')}).locator('input[type="hidden"]').evaluateAll(xs=>Object.fromEntries(xs.map(x=>[x.name,x.value])));pendingDecision={body:new URLSearchParams({...pendingFields,confirm:'yes'}).toString(),url:pending,cookie:(await context.cookies(origin)).find(x=>x.name===cookieName),posts:posts().length};
  }
  return {origin,
    async run(options) {
      input=options;try {
        phase='default-off-and-auth-csrf';await start({enabled:false});assert.equal((await request(origin,{ca:input.ca})).status,503);await start();
        context=await input.browser.newContext({viewport:{width:1280,height:900}});page=await context.newPage();page.setDefaultTimeout(20000);
        let leaked=0;context.on('request',req=>{if(new URL(req.url()).origin===input.apiOrigin||req.headers().authorization)leaked++;});
        await page.goto(origin);assert.equal((await privatePost('/auth/login','_csrf=wrong')).status,403);assert.equal((await privatePost('/auth/login','_csrf=wrong','https://wrong.invalid')).status,403);
        await page.goto(origin+'/auth/callback?state=wrong&code=wrong&iss='+encodeURIComponent(input.issuer));await page.waitForURL(url=>url.origin===origin&&url.searchParams.get('signin')==='failed');pass(phase);
        phase='genuine-mfa-and-private-encrypted-session';await login();await privacy();await input.control('verify');pass(phase);
        phase='three-reference-inspections-and-read-only-errors';const before=input.observations.length;
        await inspect('review');await page.getByRole('heading',{name:'Business review',exact:true}).waitFor();assert.equal(await page.getByTestId('current-revision').textContent(),input.metadata.inputRevision);await page.reload();await page.getByRole('heading',{name:'Business review',exact:true}).waitFor();
        await inspect('completion',input.metadata.completionId);await page.getByRole('heading',{name:'Completion effective',exact:true}).waitFor();
        await inspect('receipt',input.metadata.operationId);await page.getByRole('heading',{name:'Review data unavailable',exact:true}).waitFor();
        assert.ok(input.observations.slice(before).every(x=>x.method==='GET'&&/^\/api\/admin\/v2\/seller-verifications\/[a-f0-9-]+\/cases\/[a-f0-9-]+\/(review-context|completions\/[a-f0-9-]+\/context|operations\/[a-f0-9-]+)$/.test(x.path)));
        await input.control('verify');pass(phase);
        phase='lookup-csrf-responsive-and-no-token-browser';await page.goto(origin+'/workspace');const lookup=page.locator('form').filter({has:page.locator('input[name="kind"][value="review"]')});const csrf=await lookup.locator('[name="_csrf"]').inputValue();
        const form=new URLSearchParams({_csrf:csrf,kind:'review',sellerId:input.metadata.sellerId,caseId:input.metadata.caseId}).toString();assert.equal((await privatePost('/inspect',form,'https://wrong.invalid')).status,403);assert.equal((await privatePost('/inspect',form.replace(csrf,'wrong'))).status,403);
        assert.equal((await privatePost('/auth/logout','_csrf=wrong')).status,403);await inspect('review');await page.setViewportSize({width:375,height:812});assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));await privacy();await page.setViewportSize({width:1280,height:900});assert.equal(leaked,0);pass(phase);
        phase='restart-key-loss-and-purpose-cookie-isolation';const cookie=(await context.cookies(origin)).find(c=>c.name===cookieName);assert.ok(cookie);await start();await page.goto(origin+casePath());await page.getByRole('heading',{name:'Business review',exact:true}).waitFor();
        await start({key:randomBytes(32).toString('hex')});await page.goto(origin+casePath());await page.getByRole('button',{name:'Sign in with MFA',exact:true}).waitFor();assert.ok(!(await context.cookies(origin)).some(c=>c.name===cookieName));
        await context.addCookies([{name:'__Host-merchora-admin',value:cookie.value,url:origin,httpOnly:true,secure:true,sameSite:'Lax'}]);await page.goto(origin+'/workspace');await page.getByRole('button',{name:'Sign in with MFA',exact:true}).waitFor();await start();pass(phase);
        phase='current-authorization-loss-clears-session';await login();if(input.completions)await completionScenarios();if(input.decisions)await decisionScenarios();phase='current-authorization-loss-clears-session';await input.control('revoke');if(pendingDecision){const denied=await privatePost('/decisions/action',pendingDecision.body);assert.equal(denied.status,303);assert.equal(denied.headers.location,origin+'/?notice=access');}await page.goto(origin+casePath());await page.getByRole('button',{name:'Sign in with MFA',exact:true}).waitFor();assert.ok(!(await context.cookies(origin)).some(c=>c.name===cookieName));if(pendingDecision){await context.addCookies([{...pendingDecision.cookie,url:origin,domain:undefined,path:undefined}]);await page.goto(pendingDecision.url);await page.getByRole('button',{name:'Sign in with MFA',exact:true}).waitFor();const db=new DatabaseSync(database);assert.equal(db.prepare('SELECT count(*) n FROM review_v2_decision_intents').get().n,0);db.close();assert.equal(input.observations.filter(x=>x.method==='POST'&&x.path.endsWith('/decisions')).length,pendingDecision.posts);}await input.control('restore');pass(phase);
        phase='genuine-read-only-completer-receipt';await context.close();context=await input.browser.newContext({viewport:{width:1280,height:900}});page=await context.newPage();page.setDefaultTimeout(20000);
        context.on('request',req=>{if(new URL(req.url()).origin===input.apiOrigin||req.headers().authorization)leaked++;});
        await login('completer');if(input.decisions){await inspect('review');assert.equal(await page.getByRole('button',{name:'Prepare Reject',exact:true}).count(),0);}await inspect('receipt',input.metadata.operationId);await page.getByRole('heading',{name:'Completion recorded',exact:true}).waitFor();assert.equal(await page.getByTestId('original-revision').textContent(),input.metadata.inputRevision);await privacy();assert.equal(leaked,0);await input.control('verify');pass(phase);
      } catch(error){console.error('REVIEW_V2_BFF_FAILED_PHASE: '+phase);console.error('REVIEW_V2_BFF_API_STATUSES: '+JSON.stringify(input.observations.reduce((a,x)=>(a[x.statusCode??'pending']=(a[x.statusCode??'pending']??0)+1,a),{})));throw error;}
    },
    async staleAndLogout() {try{
      phase='stale-context-original-receipt';await page.goto(origin+casePath()+'/completions/'+input.metadata.completionId);await page.getByRole('heading',{name:'Completion stale',exact:true}).waitFor();await inspect('receipt',input.metadata.operationId);assert.equal(await page.getByTestId('original-revision').textContent(),input.metadata.inputRevision);await input.control('verify');pass(phase);
      phase='protected-provider-logout-and-session-replay';const saved=(await context.cookies(origin)).find(c=>c.name===cookieName);await page.getByRole('button',{name:'Sign out',exact:true}).click();await page.locator('#kc-logout').click();await page.waitForURL(url=>url.origin===origin&&url.searchParams.get('signedout')==='1');
      assert.ok(!(await context.cookies(origin)).some(c=>c.name===cookieName));await context.addCookies([{...saved,url:origin,domain:undefined,path:undefined}]);await page.goto(origin+'/workspace');await page.getByRole('button',{name:'Sign in with MFA',exact:true}).waitFor();assert.ok(!(await context.cookies(origin)).some(c=>c.name===cookieName));await input.control('verify');pass(phase);assert.equal(passed,input.decisions?14:input.completions?13:9);
    }catch(error){console.error('REVIEW_V2_BFF_FAILED_PHASE: '+phase);throw error;}},
    async close(){await context?.close();await stop(next);edge.closeAllConnections();await new Promise(res=>edge.close(res));}
  };
}
