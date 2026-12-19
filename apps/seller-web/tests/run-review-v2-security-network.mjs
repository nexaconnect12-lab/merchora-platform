// Owned genuine security operator MFA + private mTLS/session-bound lifecycle gate.
import http from 'node:http';
import https from 'node:https';
import { spawn } from 'node:child_process';
import { createInterface } from 'node:readline';
import { randomBytes, randomUUID, createHash, X509Certificate } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import assert from 'node:assert/strict';
import { chromium } from '@playwright/test';
import { createLocalJWKSet, jwtVerify } from 'jose';
import { createFixturePki } from './ios-native-pki.mjs';
import { request } from './ios-native-fixture.mjs';
import { startAdminPostgres, docker } from './admin-postgres-fixture.mjs';
import { protectArtifactDirectory, root } from '../../../scripts/lib/development-tls.mjs';
import { removeAdminArtifacts } from './admin-fixture-cleanup.mjs';
import { reviewSecurityProfiles as reviewProfiles, reviewRealm, allowsReviewAdmin } from './review-v2-provider-contract.mjs';
import { assurance, totp } from './admin-mfa-contract.mjs';
import { prepareCandidateBroker } from './candidate-broker-browser.mjs';
import { prepareSecurityBff } from './security-v2-bff-browser.mjs';


const id = randomUUID().replaceAll('-', ''), directory = join(root, '.artifacts/admin-mfa', id);
const name = 'merchora-security-v2-' + id, label = 'merchora.security-v2-provider-fixture';
const image = 'quay.io/keycloak/keycloak:26.4.7@sha256:9409c59bdfb65dbffa20b11e6f18b8abb9281d480c7ca402f51ed3d5977e6007';
const realm = 'merchora-review-admin-' + id, publicRealm = 'merchora-review-public-' + id;
const password = randomBytes(32).toString('hex'), secret = randomBytes(32).toString('hex'), bootstrapPassword = randomBytes(32).toString('hex');
const candidateSecret=randomBytes(32).toString('hex'),securitySecret=randomBytes(32).toString('hex');
const seeds = Object.fromEntries(Object.keys(reviewProfiles).map(key => [key, randomBytes(20).toString('hex')]));
const privateValues = [password, secret, candidateSecret, securitySecret, bootstrapPassword, ...Object.values(seeds), 'private-fixture-policy', 'synthetic-private-session-material'];
let phase = 'preflight', passed = 0, committed = 0, interrupted = false, providerAttempted = false, database, browser, candidateBrowser, identityEdge, host, backend, identityOrigin, candidateOrigin;
const webMode=process.argv.includes('--security-bff'),candidateMode=process.argv.includes('--candidate-broker')||webMode;
let securityBff;
let diagnostic = '', diagnosticLeak = false, unexpectedBrowser = 0, pending = [], waiters = [], hostEnded = false;

const children = new Set();
const audit = data => { diagnostic = (diagnostic + String(data)).slice(-65536); if (/eyJ[A-Za-z0-9_-]+\.eyJ/.test(diagnostic) || privateValues.some(value => diagnostic.includes(value))) diagnosticLeak = true; };
const delay = ms => new Promise((resolve, reject) => setTimeout(() => interrupted ? reject(Error()) : resolve(), ms));
for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => { interrupted = true; for (const child of children) child.kill(); process.exitCode = 1; });
const pass = title => { passed++; console.log('SECURITY_V2_NETWORK_PASS: ' + title); };
async function listen(server) { await new Promise((res, rej) => { server.once('error', rej); server.listen(0, '127.0.0.1', res); }); return server.address().port; }
function child(command, args, env = process.env) {
  const result = spawn(command, args, { cwd: root, env, windowsHide: true, stdio: ['pipe', 'pipe', 'pipe'] }); children.add(result);
  result.on('error', () => {}); result.once('exit', () => children.delete(result)); if (command !== 'dotnet') result.stdout.on('data', audit); result.stderr.on('data', audit); return result;
}
async function stop(process) {
  if (!process || process.exitCode !== null || process.signalCode !== null) return;
  process.kill(); await Promise.race([new Promise(res => process.once('exit', res)), new Promise(res => setTimeout(res, 3000))]);
  if (process.exitCode === null && process.signalCode === null) { process.kill('SIGKILL'); await new Promise(res => process.once('exit', res)); }
  if (process.exitCode === null && process.signalCode === null) throw Error();
}
async function json(url, options = {}) {
  const response = await request(url, options); if (response.status < 200 || response.status >= 300) { console.error('REVIEW_V2_FIXTURE_HTTP_STATUS: ' + response.status); throw Error(); } return response.text ? JSON.parse(response.text) : null;
}
function receive() {
  if (pending.length) return Promise.resolve(pending.shift());
  return new Promise((resolve, reject) => { const timer = setTimeout(() => reject(Error()), 30000); waiters.push(value => { clearTimeout(timer); if (value === null) reject(Error()); else resolve(value); }); if (hostEnded) { clearTimeout(timer); reject(Error()); } });
}
async function control(command) { host.stdin.write(JSON.stringify({ command, ...(command==='verify'?{action:String(committed)}:{}) }) + '\n'); assert.equal((await receive()).kind, 'ok'); }
function proxy(tls,destination) {
  return https.createServer(tls,(incoming,response)=>{
    const ownHost='localhost:'+response.socket.localPort;
    if(incoming.headers.host!==ownHost || typeof incoming.url!=='string' || incoming.url.length>8192){response.writeHead(404).end();return;}
    if(incoming.url.startsWith('/callback?')){response.writeHead(200,{'content-type':'text/plain','cache-control':'no-store','referrer-policy':'no-referrer','content-security-policy':"default-src 'none'; frame-ancestors 'none'"}).end('Disposable callback.');return;}
    if(![`/realms/${realm}/`,`/realms/${publicRealm}/`,'/resources/'].some(prefix=>incoming.url.startsWith(prefix))){response.writeHead(404).end();return;}
    const upstream=destination();if(!upstream){response.writeHead(503).end();return;}
    const headers={...incoming.headers,host:ownHost,'x-forwarded-host':ownHost,'x-forwarded-proto':'https','x-forwarded-port':String(response.socket.localPort),'x-forwarded-for':'127.0.0.1'};delete headers.forwarded;
    const outgoing=http.request(upstream+incoming.url,{method:incoming.method,headers,timeout:15000},result=>{response.writeHead(result.statusCode,{...result.headers,'cache-control':'no-store'});result.pipe(response);});
    let size=0;incoming.on('data',chunk=>{size+=chunk.length;if(size>65536)outgoing.destroy();});incoming.on('aborted',()=>outgoing.destroy());outgoing.on('timeout',()=>outgoing.destroy());outgoing.on('error',()=>{if(!response.headersSent)response.writeHead(502);response.end();});incoming.pipe(outgoing);
  });
}
try {
  protectArtifactDirectory(directory); writeFileSync(join(directory, 'owner'), id, { mode: 0o600 });
  createFixturePki(directory, process.platform === 'win32' ? join(process.env.ProgramFiles || 'C:/Program Files', 'Git/usr/bin/openssl.exe') : 'openssl');
  const ca = readFileSync(join(directory, 'ca.pem')), tls = { key: readFileSync(join(directory, 'server.key')), cert: readFileSync(join(directory, 'server.pem')), minVersion: 'TLSv1.2' };
  identityEdge = proxy(tls, () => backend); identityOrigin = 'https://localhost:' + await listen(identityEdge);
  if(webMode)securityBff=await prepareSecurityBff(directory,tls,audit,value=>privateValues.push(value));
  if(candidateMode){const reservation=http.createServer();candidateOrigin='https://localhost:'+await listen(reservation);await new Promise(resolve=>reservation.close(resolve));}
  const issuer = identityOrigin + '/realms/' + realm, publicIssuer = identityOrigin + '/realms/' + publicRealm;
  phase = 'owned-keycloak-start'; providerAttempted = true;
  const start = await docker(['run', '--detach', '--name', name, '--label', label + '=' + id, '--publish', '127.0.0.1::8080',
    ...['KC_BOOTSTRAP_ADMIN_USERNAME', 'KC_BOOTSTRAP_ADMIN_PASSWORD', 'KC_HOSTNAME', 'KC_PROXY_HEADERS', 'KC_LOG_LEVEL', 'JAVA_OPTS_APPEND'].flatMap(key => ['--env', key]), image, 'start-dev', '--hostname-strict=true'],
    { ...process.env, KC_BOOTSTRAP_ADMIN_USERNAME: 'fixture-bootstrap', KC_BOOTSTRAP_ADMIN_PASSWORD: bootstrapPassword, KC_HOSTNAME: identityOrigin, KC_PROXY_HEADERS: 'xforwarded', KC_LOG_LEVEL: 'warn', JAVA_OPTS_APPEND: '-Xms64m -Xmx512m' });
  assert.equal(start.code, 0); phase = 'owned-keycloak-port'; const port = await docker(['port', name, '8080/tcp']); const match = /^127\.0\.0\.1:(\d+)\s*$/.exec(port.text); assert.ok(match); backend = 'http://127.0.0.1:' + match[1];
  phase = 'owned-keycloak-readiness';
  for (let i = 0; ; i++) { try { if ((await request(backend + '/realms/master', { timeout: 2000, headers: { host: new URL(identityOrigin).host, 'x-forwarded-proto': 'https' } })).status === 200) break; } catch {} if (i >= 120) throw Error(); await delay(500); }
  phase = 'owned-keycloak-bootstrap';
  const bootstrap = await json(backend + '/realms/master/protocol/openid-connect/token', { method: 'POST', headers: { host: new URL(identityOrigin).host, 'x-forwarded-proto': 'https', 'content-type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams({ grant_type: 'password', client_id: 'admin-cli', username: 'fixture-bootstrap', password: bootstrapPassword }).toString() });
  privateValues.push(bootstrap.access_token);
  async function admin(method, path, body) {
    assert.ok(allowsReviewAdmin(method, path, body, id)); return json(backend + '/admin' + path, { method, maxBytes: path === '/serverinfo' ? 2097152 : 262144,
      headers: { host: new URL(identityOrigin).host, 'x-forwarded-proto': 'https', authorization: 'Bearer ' + bootstrap.access_token, 'content-type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) });
  }
  phase = 'owned-keycloak-version'; assert.equal((await admin('GET', '/serverinfo')).systemInfo.version, '26.4.7');
  phase = 'owned-review-realm-import';
  for (const privileged of [true, false]) await admin('POST', '/realms', reviewRealm({ id, privileged, callback: identityOrigin + '/callback', password, secret, seeds, securityLifecycle:true, candidateOrigin, candidateSecret:candidateMode?candidateSecret:undefined,securityOrigin:securityBff?.origin,securitySecret:webMode?securitySecret:undefined }));
  phase = 'owned-review-subjects'; const subjects = {};
  for (const [key, profile] of Object.entries(reviewProfiles)) { const users = await admin('GET', `/realms/${key === 'public' ? publicRealm : realm}/users?username=${profile.username}&exact=true`); assert.equal(users.length, 1); subjects[key] = users[0].id; privateValues.push(users[0].id); }
  phase = 'owned-review-discovery'; const discovery = await json(issuer + '/.well-known/openid-configuration', { ca }); assert.equal(discovery.issuer, issuer);
  for (const key of ['authorization_endpoint', 'token_endpoint', 'jwks_uri', 'end_session_endpoint']) { const uri = new URL(discovery[key]); assert.equal(uri.origin, identityOrigin); assert.ok(uri.pathname.startsWith('/realms/' + realm + '/')); }
  const jwks = await json(discovery.jwks_uri, { ca }), publicJwks = await json(publicIssuer + '/protocol/openid-connect/certs', { ca });
  await assert.rejects(request(discovery.jwks_uri)); pass('genuine-owned-provider-and-scoped-ca');
  phase = 'genuine-business-browser-mfa';
  const spki = createHash('sha256').update(new X509Certificate(tls.cert).publicKey.export({ type: 'spki', format: 'der' })).digest('base64');
  browser = await chromium.launch({ headless: true, args: [`--ignore-certificate-errors-spki-list=${spki}`, '--host-resolver-rules=MAP localhost 127.0.0.1'] });
  const lastOtp = new Map();
  async function login(key, wrongOtp = false) {
    const profile = reviewProfiles[key], targetIssuer = key === 'public' ? publicIssuer : issuer, nonce = randomBytes(24).toString('base64url'), state = randomBytes(24).toString('base64url'), verifier = randomBytes(32).toString('base64url');
    const context = await browser.newContext(), page = await context.newPage(); page.setDefaultTimeout(15000);
    await context.route('**/*', route => { const url = new URL(route.request().url()); if (url.origin !== identityOrigin || route.request().headers().authorization) { unexpectedBrowser++; return route.abort(); } return route.continue(); });
    try {
      const url = new URL(targetIssuer + '/protocol/openid-connect/auth'); url.search = new URLSearchParams({ client_id: profile.client, redirect_uri: identityOrigin + '/callback', response_type: 'code', scope: 'openid', nonce, state,
        code_challenge: createHash('sha256').update(verifier).digest('base64url'), code_challenge_method: 'S256', prompt: 'login', max_age: '0', ...(key === 'public' ? {} : { acr_values: wrongOtp ? 'urn:merchora:password' : assurance }) }).toString();
      const started = Math.floor(Date.now() / 1000); await page.goto(url.href); await page.locator('#username').fill(profile.username); await page.locator('#password').fill(password); await page.locator('#kc-login').click();
      if (key !== 'public') {
        await page.locator('#otp').waitFor();
        if (wrongOtp) { const valid = new Set([-1, 0, 1, 2].map(period => totp(seeds[key], Date.now() + period * 30000))); let wrong = '000000'; while (valid.has(wrong)) wrong = String(Number(wrong) + 1).padStart(6, '0');
          await page.locator('#otp').fill(wrong); await page.locator('#kc-login').click(); await page.locator('#otp').waitFor(); assert.notEqual(new URL(page.url()).pathname, '/callback'); }
        // Keycloak rejects reuse of the same accepted TOTP time step on fresh login.
        if(lastOtp.get(key)===totp(seeds[key])) await delay(30250-Date.now()%30000);
        const code=totp(seeds[key]);lastOtp.set(key,code);
        await page.locator('#otp').fill(code); await page.locator('#kc-login').click();
      }
      await page.waitForURL(url => url.origin === identityOrigin && url.pathname === '/callback'); const returned = new URL(page.url()); assert.equal(returned.searchParams.get('state'), state); assert.equal(returned.searchParams.get('iss'), targetIssuer); assert.ok(returned.searchParams.get('code')); assert.equal(returned.searchParams.has('error'), false);
      const body = new URLSearchParams({ grant_type: 'authorization_code', client_id: profile.client, client_secret: webMode&&['security','securityPeer'].includes(key)?securitySecret:candidateMode&&key==='candidate'?candidateSecret:secret, redirect_uri: identityOrigin + '/callback', code_verifier: verifier, code: returned.searchParams.get('code') }).toString();
      const tokens = await json(targetIssuer + '/protocol/openid-connect/token', { ca, method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' }, body }); assert.equal(tokens.refresh_token, undefined);
      const keys = createLocalJWKSet(key === 'public' ? publicJwks : jwks);
      const access = await jwtVerify(tokens.access_token, keys, { issuer: targetIssuer, audience: profile.audience, algorithms: ['RS256'] }); const identity = await jwtVerify(tokens.id_token, keys, { issuer: targetIssuer, audience: profile.client, algorithms: ['RS256'] });
      assert.equal(access.payload.sub, subjects[key]); assert.equal(identity.payload.sub, access.payload.sub); assert.equal(identity.payload.nonce, nonce); assert.equal(access.payload.azp, profile.client); assert.equal(access.payload.typ, 'Bearer'); assert.equal(identity.payload.typ, 'ID');
      assert.deepEqual([access.payload.aud].flat(), [profile.audience]); if (key !== 'public') { assert.equal(access.payload.acr, assurance); assert.ok(access.payload.auth_time >= started); }
      assert.deepEqual((access.payload.resource_access?.[profile.audience]?.roles ?? []).sort(), [...profile.roles].sort());
      privateValues.push(tokens.access_token, tokens.id_token, access.payload.sid); const stateValues = await page.evaluate(() => JSON.stringify([Object.entries(localStorage), Object.entries(sessionStorage)]));
      assert.ok(!/eyJ[A-Za-z0-9_-]+\.eyJ/.test(stateValues)); assert.ok(!privateValues.some(value => stateValues.includes(value))); assert.ok(!(await page.content()).includes(tokens.access_token));
      const replay = await request(targetIssuer + '/protocol/openid-connect/token', { ca, method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' }, body }); assert.equal(replay.status, 400); assert.equal(JSON.parse(replay.text).access_token, undefined);
      return {...tokens, claims:access.payload};
    } finally { await context.close(); }
  }
  const tokens = {}; for (const key of Object.keys(reviewProfiles)) tokens[key] = await login(key, key === 'security');
  pass('real-password-totp-pkce-nonce-replay-and-purpose-tokens');
  phase = 'private-security-postgres-host';
  database=await startAdminPostgres(); privateValues.push(database.connection,database.connection.match(/Password=([^;]+)/)[1]);
  const servicePassword=randomBytes(32).toString('hex');privateValues.push(servicePassword);
  host=child('dotnet',[join(root,'tests/Merchora.AdminReadGate/bin/Release/net10.0/Merchora.AdminReadGate.dll'),'--serve-review-security']);
  host.stderr.on('data',data=>{for(const category of ['missing-host-artifact','host-io','argument','host-configuration','assertion','fixture-operation'])if(String(data).includes('ADMIN_READ_API_DIAGNOSTIC: '+category))console.error('SECURITY_V2_HOST_CATEGORY: '+category);});
  // Dedicated private IPC: replies contain fixture proof references, never diagnostics.
  createInterface({input:host.stdout}).on('line',line=>{try{const value=JSON.parse(line);if(waiters.length)waiters.shift()(value);else pending.push(value);}catch{audit(line);}});
  host.once('exit',()=>{hostEnded=true;for(const waiter of waiters.splice(0))waiter(null);});
  host.stdin.write(JSON.stringify({issuer,publicIssuer,ca:ca.toString('base64'),database:database.connection,servicePassword,candidateBroker:candidateMode,candidateOrigin,candidateSecret:candidateMode?candidateSecret:undefined,securityBff:webMode,
    identities:Object.fromEntries(Object.entries(tokens).map(([key,{claims:c}])=>[key,{subject:c.sub,session:c.sid,authenticatedAt:c.auth_time??c.iat,issuedAt:c.iat,expiresAt:c.exp}]))})+'\n');
  const metadata=await receive();assert.equal(metadata.kind,'ready');assert.equal(metadata.database,'postgres-private-security');
  privateValues.push(...Object.values(metadata.sessions));
  const address=new URL(metadata.origin);assert.equal(address.protocol,'https:');assert.ok(['localhost','127.0.0.1'].includes(address.hostname));
  const service=readFileSync(metadata.servicePfx),serverCa=new X509Certificate(Buffer.from(metadata.serverCertificate,'base64')).toString();
  if(candidateMode&&!webMode)candidateBrowser=await prepareCandidateBroker({metadata,candidateOrigin,identityOrigin,tls,serverCa,service,servicePassword,tokens,password,seeds,lastOtp,delay,control,
    register:value=>privateValues.push(value)});
  let enrollment=metadata.enrollmentId;
  const path=suffix=>`/api/admin/v2/reviewer-enrollments/${enrollment}${suffix}`;
  const privateControl=async(command,action)=>{host.stdin.write(JSON.stringify({command,action})+'\n');const result=await receive();
    for(const field of ['identityAttestationRef','mfaAttestationRef'])if(result.body?.[field])privateValues.push(result.body[field]);return result;};
  async function api(suffix='/transition-context',{key='security',token=tokens[key].access_token,session=metadata.sessions[key],body,method=body?'POST':'GET',certificate=true,drop=false}={}) {
    return await new Promise((resolve,reject)=>{
      const outgoing=https.request(metadata.origin+path(suffix),{method,ca:serverCa,...(certificate?{pfx:service,passphrase:servicePassword}:{}),agent:false,timeout:15000,
        headers:{...(token?{authorization:'Bearer '+token}:{}),...(session?{'X-Merchora-Private-Session':session}:{}),...(body?{'content-type':'application/json'}:{})}},incoming=>{
        if(drop){incoming.destroy();outgoing.destroy();resolve({status:incoming.statusCode,dropped:true});return;}
        let text='';incoming.setEncoding('utf8');incoming.on('data',part=>{text+=part;if(text.length>65536)incoming.destroy(Error());});incoming.on('error',reject);
        incoming.on('end',()=>resolve({status:incoming.statusCode,headers:incoming.headers,text}));
      });outgoing.on('timeout',()=>outgoing.destroy(Error()));outgoing.on('error',reject);outgoing.end(body);
    });
  }
  async function check(suffix,options,status=200) {
    const response=await api(suffix,options);if(response.status!==status)console.error('SECURITY_V2_HTTP_STATUS: actual='+response.status+' expected='+status);assert.equal(response.status,status);assert.equal(response.headers['cache-control'],'no-store');
    assert.ok(!privateValues.some(value=>response.text.includes(value)));assert.ok(!/attestationRef|ciphertext|SessionHash|providerSid|access_token|humanReference/i.test(response.text));
    return response.text?JSON.parse(response.text):null;
  }
  await assert.rejects(api(undefined,{certificate:false}));await check();await control('verify');
  pass('genuine-discovery-jwks-private-mtls-and-select-only-context');
  phase='purpose-and-private-session-isolation';
  for(const key of ['business','completer','candidate','legacy','public']) await check(undefined,{key,session:metadata.sessions.security},401);
  await check(undefined,{token:tokens.security.id_token},401);
  const parts=tokens.security.access_token.split('.');parts[2]=(parts[2][0]==='A'?'B':'A')+parts[2].slice(1);await check(undefined,{token:parts.join('.')},401);
  await check(undefined,{token:null},401);await check(undefined,{session:null},401);
  await check(undefined,{session:metadata.sessions.securityPeer},403);await check(undefined,{key:'securityPeer'});
  phase='provider-reauthentication-session-binding';
  const relogin=await login('security');assert.notEqual(relogin.claims.sid,tokens.security.claims.sid);await check(undefined,{token:relogin.access_token},403);
  phase='forbidden-provider-service-grants';
  for(const grant_type of ['client_credentials','password']) {
    const denied=await request(issuer+'/protocol/openid-connect/token',{ca,method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},
      body:new URLSearchParams({grant_type,client_id:reviewProfiles.security.client,client_secret:webMode?securitySecret:secret,username:reviewProfiles.security.username,password}).toString()});assert.ok([400,401].includes(denied.status));assert.equal(JSON.parse(denied.text).access_token,undefined);
  }
  await control('verify');pass('purpose-id-token-signature-service-grants-and-provider-session-denials');
  if(webMode){
    phase='genuine-security-bff';const initial=await privateControl('prepare','BindIdentity');await check('/transitions',{body:JSON.stringify(initial.body)});committed++;await control('verify');
    await securityBff.run({id,issuer,metadata,identityOrigin,candidateOrigin,secret:securitySecret,password,seeds,lastOtp,ca,serverCa,service,servicePassword,
      control,verify:()=>control('verify'),committed:()=>committed++,self:()=>privateControl('self-denial')});
    assert.equal(unexpectedBrowser,0);assert.equal(diagnosticLeak,false);
  }else{
  phase='lifecycle-four-step-activation';
  let originalBody,originalOperation;
  for(const action of ['BindIdentity','ValidateMfa','Review','Activate']) {
    const prepared=await privateControl('prepare',action);assert.equal(prepared.kind,'prepared');const key=action==='Review'?'securityPeer':'security';
    if(candidateMode&&action!=='BindIdentity')prepared.body.mfaAttestationRef=await candidateBrowser.acquire(prepared.body,key,action==='ValidateMfa');
    const body=JSON.stringify(prepared.body);
    if(action==='BindIdentity') {
      const results=await Promise.all([check('/transitions',{body,key}),check('/transitions',{body,key})]);assert.equal(results.filter(x=>x.replayed).length,1);
      originalBody=body;originalOperation=prepared.body.operationId;
      await check('/operations/'+originalOperation,{key:'securityPeer'},404);
      await check('/transitions',{body:JSON.stringify({...prepared.body,authorityBindingDigest:'a'.repeat(64)})},409);
      await control('remove-manage');assert.equal((await check('/transitions',{body})).replayed,true);await check('/operations/'+originalOperation);await control('restore-manage');
    } else await check('/transitions',{body,key});
    committed++;await control('verify');
  }
  assert.equal((await check()).state,'Active');pass('four-step-independent-activation-concurrency-replay-conflict-and-owned-receipts');
  if(candidateMode){await control('verify-broker');pass('genuine-candidate-consent-pkce-nonce-private-derivation-replacement-and-callback-no-dispatch');}
  phase='denial-uncertainty-recovery';
  const suspend=await privateControl('prepare','Suspend'),suspendBody=JSON.stringify(suspend.body);
  assert.equal((await api('/transitions',{body:suspendBody,drop:true})).status,200);
  const suspendReceipt=await check('/operations/'+suspend.body.operationId);assert.ok(suspendReceipt);
  assert.equal((await check('/transitions',{body:suspendBody})).replayed,true);
  const revoke=await privateControl('prepare','Revoke');await check('/transitions',{body:JSON.stringify(revoke.body)});
  committed+=2;const deniedContext=await check();assert.equal(deniedContext.state,'Revoked');assert.equal(deniedContext.reconciliation,'Pending');assert.deepEqual(deniedContext.actions,[]);
  await control('verify');pass('lost-reply-known-operation-recovery-and-atomic-local-denial-outbox');
  phase='current-authority-and-reader-failure';
  await control('revoke-caller');await check(undefined,{},403);await check('/transitions',{body:originalBody},403);await control('restore-caller');
  await control('deny-read');await check(undefined,{},503);await control('restore-read');await check();await control('verify');
  pass('current-authority-denial-and-actual-reader-privilege-loss-recovery');
  phase='self-denial-and-source-session-invalidation';
  const self=await privateControl('self-denial');enrollment=self.enrollmentId;const selfBody=JSON.stringify(self.body);
  await check('/transitions',{body:selfBody});await check('/transitions',{body:selfBody},403);await check('/operations/'+self.body.operationId,{},403);
  await check(undefined,{key:'securityPeer'});await check('/operations/'+self.body.operationId,{key:'securityPeer'},404);
  committed++;await control('verify');assert.equal(unexpectedBrowser,0);assert.equal(diagnosticLeak,false);
  pass('self-denial-stops-old-session-and-private-receipt-disclosure');
  }
  console.log('SECURITY_V2_NETWORK_VERSIONS: Keycloak=26.4.7 PostgreSQL=17.7 Chromium='+browser.version());assert.equal(passed,webMode?4:candidateMode?9:8);
} catch(error) {
  if(candidateMode)console.error('CANDIDATE_V2_FAILURE_CATEGORY: '+(['TypeError','ReferenceError','SyntaxError','TimeoutError','AssertionError'].includes(error?.name)?error.name:'owned-operation'));
  console.error('SECURITY_V2_NETWORK_FAILED_PHASE: '+phase);console.error('SECURITY_V2_NETWORK_FAILURE: '+(error?.code==='ERR_ASSERTION'?'assertion':error?.name==='TimeoutError'?'browser-timeout':'owned-operation'));process.exitCode=1;
} finally {
  try{await securityBff?.close();}catch{console.error('SECURITY_BFF_CLEANUP_FAILED');process.exitCode=1;}
  try{await candidateBrowser?.close();}catch{console.error('CANDIDATE_V2_BROWSER_CLEANUP_FAILED');process.exitCode=1;}
  try{await browser?.close();}catch{console.error('SECURITY_V2_BROWSER_CLEANUP_FAILED');process.exitCode=1;}
  try{if(host&&host.exitCode===null&&host.signalCode===null){host.stdin.end('{"command":"stop"}\n');await Promise.race([new Promise(res=>host.once('exit',res)),new Promise(res=>setTimeout(res,10000))]);if(host.exitCode!==0)throw Error();}else if(host&&host.exitCode!==0)throw Error();}catch{console.error('SECURITY_V2_HOST_CLEANUP_FAILED');process.exitCode=1;}
  try{await stop(host);}catch{console.error('SECURITY_V2_PROCESS_CLEANUP_FAILED');process.exitCode=1;}
  if(identityEdge){identityEdge.closeAllConnections();await new Promise(res=>identityEdge.close(res));}
  try{await database?.close();}catch{console.error('SECURITY_V2_DATABASE_CLEANUP_FAILED');process.exitCode=1;}
  if(providerAttempted)try{
    const owner=await docker(['inspect','--format',`{{index .Config.Labels "${label}"}}`,name]);
    if(owner.code===0){assert.equal(owner.text.trim(),id);assert.equal((await docker(['rm','--force',name])).code,0);}else assert.match(owner.text,/no such (object|container)/i);
  }catch{console.error('SECURITY_V2_PROVIDER_CLEANUP_FAILED');process.exitCode=1;}
  try{removeAdminArtifacts(root,directory,id);}catch{console.error('SECURITY_V2_ARTIFACT_CLEANUP_FAILED');process.exitCode=1;}
  if(diagnosticLeak){console.error('SECURITY_V2_DIAGNOSTIC_PRIVACY_FAILED');process.exitCode=1;}
  if(process.exitCode!==1&&passed===(webMode?4:candidateMode?9:8))console.log('SECURITY_V2_NETWORK_CLEANUP_PASS: owned processes containers and private artifacts removed');
}
