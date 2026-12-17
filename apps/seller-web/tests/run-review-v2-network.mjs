// Owned genuine Keycloak/browser + TLS/YARP/Kestrel/SELECT-only PostgreSQL gate.
import http from 'node:http';
import https from 'node:https';
import net from 'node:net';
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
import { reviewProfiles, reviewRealm, allowsReviewAdmin } from './review-v2-provider-contract.mjs';
import { assurance, totp } from './admin-mfa-contract.mjs';
import { prepareReviewBff } from './review-v2-bff-browser.mjs';

const id = randomUUID().replaceAll('-', ''), directory = join(root, '.artifacts/admin-mfa', id);
const name = 'merchora-review-v2-' + id, label = 'merchora.review-v2-provider-fixture';
const image = 'quay.io/keycloak/keycloak:26.4.7@sha256:9409c59bdfb65dbffa20b11e6f18b8abb9281d480c7ca402f51ed3d5977e6007';
const realm = 'merchora-review-admin-' + id, publicRealm = 'merchora-review-public-' + id;
const password = randomBytes(32).toString('hex'), secret = randomBytes(32).toString('hex'), bootstrapPassword = randomBytes(32).toString('hex');
const seeds = Object.fromEntries(Object.keys(reviewProfiles).map(key => [key, randomBytes(20).toString('hex')]));
const privateValues = [password, secret, bootstrapPassword, ...Object.values(seeds), 'private-v2-marker'];
let phase = 'preflight', passed = 0, interrupted = false, providerAttempted = false, database, browser, identityEdge, apiEdge, host, gateway, backend, identityOrigin, apiOrigin;
let diagnostic = '', diagnosticLeak = false, unexpectedBrowser = 0, pending = [], waiters = [], hostEnded = false;
let bff; const decisionBffMode = process.argv.includes('--decision-bff'), decisionMode = process.argv.includes('--decisions') || decisionBffMode, completionMode = process.argv.includes('--completions'), bffMode = process.argv.includes('--bff') || completionMode || decisionBffMode, observations = []; let dropCompletion = false, dropDecision = false, denyNextDecision = false;
const children = new Set();
const audit = data => { diagnostic = (diagnostic + String(data)).slice(-65536); if (/eyJ[A-Za-z0-9_-]+\.eyJ/.test(diagnostic) || privateValues.some(value => diagnostic.includes(value))) diagnosticLeak = true; };
const delay = ms => new Promise((resolve, reject) => setTimeout(() => interrupted ? reject(Error()) : resolve(), ms));
for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => { interrupted = true; for (const child of children) child.kill(); process.exitCode = 1; });
const pass = title => { passed++; console.log('REVIEW_V2_NETWORK_PASS: ' + title); };
async function listen(server) { await new Promise((res, rej) => { server.once('error', rej); server.listen(0, '127.0.0.1', res); }); return server.address().port; }
async function freePort() { const server = net.createServer(); const port = await listen(server); await new Promise(res => server.close(res)); return port; }
function child(command, args, env = process.env) {
  const result = spawn(command, args, { cwd: root, env, windowsHide: true, stdio: ['pipe', 'pipe', 'pipe'] }); children.add(result);
  result.on('error', () => {}); result.once('exit', () => children.delete(result)); result.stdout.on('data', audit); result.stderr.on('data', audit); return result;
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
async function control(command) { host.stdin.write(JSON.stringify({ command }) + '\n'); assert.equal((await receive()).kind, 'ok'); }
async function ready(url) { for (let i = 0; i < 120; i++) { try { if ((await request(url, { timeout: 1000 })).status === 200) return; } catch {} await delay(100); } throw Error(); }
function proxy(tls, destination, identity = false) {
  return https.createServer(tls, (incoming, response) => {
    const ownHost = 'localhost:' + response.socket.localPort;
    if (incoming.headers.host !== ownHost || typeof incoming.url !== 'string' || incoming.url.length > 8192) { response.writeHead(404).end(); return; }
    if (identity && incoming.url.startsWith('/callback?')) { response.writeHead(200, { 'content-type': 'text/plain', 'cache-control': 'no-store', 'referrer-policy': 'no-referrer', 'content-security-policy': "default-src 'none'; frame-ancestors 'none'" }).end('Disposable callback.'); return; }
    if (identity ? ![`/realms/${realm}/`, `/realms/${publicRealm}/`, '/resources/'].some(prefix => incoming.url.startsWith(prefix)) : !incoming.url.startsWith('/api/')) { response.writeHead(404).end(); return; }
    const observation = {method:incoming.method,path:incoming.url};
    if (!identity) observations.push(observation);
    if (!identity && incoming.method==='POST' && incoming.url.endsWith('/decisions')) {
      const hash=createHash('sha256');incoming.on('data',chunk=>hash.update(chunk));incoming.on('end',()=>{observation.bodyDigest=hash.digest('hex');});
      if(denyNextDecision){observation.statusCode=503;denyNextDecision=false;incoming.resume();incoming.on('end',()=>response.writeHead(503,{'content-type':'application/json','cache-control':'no-store'}).end('{"error":"operation_unavailable"}'));return;}
    }
    const upstream = destination(); if (!upstream) { response.writeHead(503).end(); return; }
    const headers = { ...incoming.headers, host: ownHost, 'x-forwarded-host': ownHost, 'x-forwarded-proto': 'https', 'x-forwarded-port': String(response.socket.localPort), 'x-forwarded-for': '127.0.0.1' }; delete headers.forwarded;
    const outgoing = http.request(upstream + incoming.url, { method: incoming.method, headers, timeout: 15000 }, result => { observation.statusCode=result.statusCode; if(!identity && incoming.method === 'POST' && ((dropCompletion && incoming.url.endsWith('/completions')) || (dropDecision && incoming.url.endsWith('/decisions'))) && result.statusCode === 200) {dropCompletion=false;dropDecision=false;result.resume();result.on('end',()=>response.destroy());return;} response.writeHead(result.statusCode, { ...result.headers, 'cache-control': 'no-store' }); result.pipe(response); });
    let size = 0; incoming.on('data', chunk => { size += chunk.length; if (size > 65536) outgoing.destroy(); }); incoming.on('aborted', () => outgoing.destroy());
    outgoing.on('timeout', () => outgoing.destroy()); outgoing.on('error', () => { if (!response.headersSent) response.writeHead(502); response.end(); }); incoming.pipe(outgoing);
  });
}
try {
  protectArtifactDirectory(directory); writeFileSync(join(directory, 'owner'), id, { mode: 0o600 });
  createFixturePki(directory, process.platform === 'win32' ? join(process.env.ProgramFiles || 'C:/Program Files', 'Git/usr/bin/openssl.exe') : 'openssl');
  const ca = readFileSync(join(directory, 'ca.pem')), tls = { key: readFileSync(join(directory, 'server.key')), cert: readFileSync(join(directory, 'server.pem')), minVersion: 'TLSv1.2' };
  identityEdge = proxy(tls, () => backend, true); identityOrigin = 'https://localhost:' + await listen(identityEdge);
  if (bffMode) bff = await prepareReviewBff(directory, tls, audit, value => privateValues.push(value));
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
  for (const privileged of [true, false]) await admin('POST', '/realms', reviewRealm({ id, privileged, callback: identityOrigin + '/callback', password, secret, seeds, bffOrigin:bff?.origin, completions:completionMode, decisions:decisionMode }));
  phase = 'owned-review-subjects'; const subjects = {};
  for (const [key, profile] of Object.entries(reviewProfiles)) { const users = await admin('GET', `/realms/${key === 'public' ? publicRealm : realm}/users?username=${profile.username}&exact=true`); assert.equal(users.length, 1); subjects[key] = users[0].id; privateValues.push(users[0].id); }
  phase = 'owned-review-discovery'; const discovery = await json(issuer + '/.well-known/openid-configuration', { ca }); assert.equal(discovery.issuer, issuer);
  for (const key of ['authorization_endpoint', 'token_endpoint', 'jwks_uri', 'end_session_endpoint']) { const uri = new URL(discovery[key]); assert.equal(uri.origin, identityOrigin); assert.ok(uri.pathname.startsWith('/realms/' + realm + '/')); }
  const jwks = await json(discovery.jwks_uri, { ca }), publicJwks = await json(publicIssuer + '/protocol/openid-connect/certs', { ca });
  await assert.rejects(request(discovery.jwks_uri)); pass('genuine-owned-provider-and-scoped-ca');
  phase = 'genuine-business-browser-mfa';
  const spki = createHash('sha256').update(new X509Certificate(tls.cert).publicKey.export({ type: 'spki', format: 'der' })).digest('base64');
  browser = await chromium.launch({ headless: true, args: [`--ignore-certificate-errors-spki-list=${spki}`, '--host-resolver-rules=MAP localhost 127.0.0.1'] });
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
        await page.locator('#otp').fill(totp(seeds[key])); await page.locator('#kc-login').click();
      }
      await page.waitForURL(url => url.origin === identityOrigin && url.pathname === '/callback'); const returned = new URL(page.url()); assert.equal(returned.searchParams.get('state'), state); assert.equal(returned.searchParams.get('iss'), targetIssuer); assert.ok(returned.searchParams.get('code')); assert.equal(returned.searchParams.has('error'), false);
      const body = new URLSearchParams({ grant_type: 'authorization_code', client_id: profile.client, client_secret: secret, redirect_uri: identityOrigin + '/callback', code_verifier: verifier, code: returned.searchParams.get('code') }).toString();
      const tokens = await json(targetIssuer + '/protocol/openid-connect/token', { ca, method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' }, body }); assert.equal(tokens.refresh_token, undefined);
      const keys = createLocalJWKSet(key === 'public' ? publicJwks : jwks);
      const access = await jwtVerify(tokens.access_token, keys, { issuer: targetIssuer, audience: profile.audience, algorithms: ['RS256'] }); const identity = await jwtVerify(tokens.id_token, keys, { issuer: targetIssuer, audience: profile.client, algorithms: ['RS256'] });
      assert.equal(access.payload.sub, subjects[key]); assert.equal(identity.payload.sub, access.payload.sub); assert.equal(identity.payload.nonce, nonce); assert.equal(access.payload.azp, profile.client); assert.equal(access.payload.typ, 'Bearer'); assert.equal(identity.payload.typ, 'ID');
      assert.deepEqual([access.payload.aud].flat(), [profile.audience]); if (key !== 'public') { assert.equal(access.payload.acr, assurance); assert.ok(access.payload.auth_time >= started); }
      assert.deepEqual((access.payload.resource_access?.[profile.audience]?.roles ?? []).sort(), [...profile.roles, ...(completionMode && key === "business" ? ["review.complete"] : []), ...(decisionMode && key === "business" ? ["review.decision.suspend","review.decision.reopen"] : [])].sort());
      privateValues.push(tokens.access_token, tokens.id_token); const stateValues = await page.evaluate(() => JSON.stringify([Object.entries(localStorage), Object.entries(sessionStorage)]));
      assert.ok(!/eyJ[A-Za-z0-9_-]+\.eyJ/.test(stateValues)); assert.ok(!privateValues.some(value => stateValues.includes(value))); assert.ok(!(await page.content()).includes(tokens.access_token));
      const replay = await request(targetIssuer + '/protocol/openid-connect/token', { ca, method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' }, body }); assert.equal(replay.status, 400); assert.equal(JSON.parse(replay.text).access_token, undefined);
      return tokens;
    } finally { await context.close(); }
  }
  const tokens = {}; for (const key of Object.keys(reviewProfiles)) tokens[key] = await login(key, key === 'business');
  pass('real-password-totp-pkce-nonce-replay-and-purpose-tokens');
  phase = 'owned-postgres-kestrel-yarp'; database = await startAdminPostgres(); privateValues.push(database.connection, database.connection.match(/Password=([^;]+)/)?.[1] ?? 'never-match-placeholder');
  host = child('dotnet', [join(root, 'tests/Merchora.AdminReadGate/bin/Release/net10.0/Merchora.AdminReadGate.dll'), '--serve-review-v2']);
  const lines = createInterface({ input: host.stdout }); lines.on('line', line => { if (/^ADMIN_READ_API_DIAGNOSTIC: (missing-host-artifact|host-io|argument|host-configuration|assertion|fixture-operation)$/.test(line)) console.error('REVIEW_V2_HOST_CATEGORY: ' + line.split(': ')[1]); try { const value = JSON.parse(line); if (waiters.length) waiters.shift()(value); else pending.push(value); } catch {} });
  host.once('exit', () => { hostEnded = true; for (const waiter of waiters.splice(0)) waiter(null); });
  host.stdin.write(JSON.stringify({ issuer, publicIssuer, subject: subjects.business, completerSubject: subjects.completer, ca: ca.toString('base64'), database: database.connection, completions:completionMode, decisions:decisionMode }) + '\n');
  const metadata = await receive(); assert.equal(metadata.kind, 'ready'); assert.equal(metadata.database, 'postgres-select-only'); const address = new URL(metadata.origin); assert.ok(address.protocol === 'http:' && ['localhost', '127.0.0.1'].includes(address.hostname));
  const gatewayOrigin = 'http://127.0.0.1:' + await freePort(); gateway = child('dotnet', [join(root, 'services/api-gateway/Merchora.Gateway/bin/Release/net10.0/Merchora.Gateway.dll')], { ...process.env, ASPNETCORE_URLS: gatewayOrigin,
    ReverseProxy__Routes__platform__ClusterId: 'platform', ReverseProxy__Routes__platform__Match__Path: '/api/{**catch-all}', ReverseProxy__Clusters__platform__Destinations__local__Address: metadata.origin, Logging__LogLevel__Default: 'None' });
  await ready(gatewayOrigin + '/health/live'); apiEdge = proxy(tls, () => gatewayOrigin); apiOrigin = 'https://localhost:' + await listen(apiEdge);
  const base = `/api/admin/v2/seller-verifications/${metadata.sellerId}/cases/${metadata.caseId}`;
  async function get(path = base + '/review-context', token = tokens.business.access_token, status = 200, direct = false, method = 'GET') {
    const response = await request((direct ? metadata.origin : apiOrigin) + path, { ca, method, headers: { authorization: 'Bearer ' + token }, maxBytes: 16384 }); if (response.status !== status) { console.error('REVIEW_V2_API_HTTP_STATUS: ' + response.status + ' expected ' + status); throw Error(); } assert.equal(response.headers['cache-control'], 'no-store');
    assert.ok(!/eyJ[A-Za-z0-9_-]+\.eyJ/.test(response.text)); assert.ok(!privateValues.some(value => response.text.includes(value)));
    const body = JSON.parse(response.text); if (status !== 200) { assert.deepEqual(Object.keys(body), ['error']); assert.equal(body.error, status === 401 ? 'invalid_authentication' : status === 403 ? 'access_denied' : status === 503 ? 'operation_unavailable' : status === 400 ? 'invalid_request' : status === 415 ? 'unsupported_media' : 'resource_unavailable'); }
    else assert.equal(body.contractVersion, '2'); return body;
  }
  await assert.rejects(request(apiOrigin + base + '/review-context')); const context = await get(); assert.deepEqual(Object.keys(context).sort(), ['binding', 'caseId', 'completionRequired', 'contractVersion', 'criteria', 'decisionOptions', 'sellerId', 'status']);
  assert.equal(context.binding.inputRevision, '9007199254740993'); assert.equal(metadata.inputRevision, context.binding.inputRevision); assert.deepEqual(Object.keys(context.binding).sort(), ['bundleDigest', 'inputRevision', 'policyDigest', 'policyId', 'policyVersion', 'selectionRevision', 'sellerRevision']);
  assert.deepEqual(Object.keys(context.criteria[0]).sort(), ['allowedOutcomes', 'criterionCode', 'evidenceRef']); assert.deepEqual(context.criteria[0].allowedOutcomes, ['Satisfied']);
  assert.deepEqual(await get(undefined, undefined, 200, true), context); await control('verify'); pass('scoped-tls-real-kestrel-yarp-select-only-context');
  phase = 'purpose-isolation';
  for (const key of ['security', 'candidate', 'legacy', 'public']) for (const direct of [false, true]) await get(undefined, tokens[key].access_token, 401, direct);
  for (const direct of [false, true]) { await get(undefined, tokens.business.id_token, 401, direct); const parts = tokens.business.access_token.split('.'); parts[1] = Buffer.from(JSON.stringify({ ...JSON.parse(Buffer.from(parts[1], 'base64url')), injected: true })).toString('base64url'); await get(undefined, parts.join('.'), 401, direct);
    await get('/api/account/profile', undefined, 404, direct); await get(base + '/completions', undefined, completionMode ? 415 : 404, direct, 'POST'); await get('/api/admin/seller-verifications', undefined, 404, direct); }
  for (const grant_type of ['password', 'client_credentials']) { const denied = await request(issuer + '/protocol/openid-connect/token', { ca, method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({ grant_type, client_id: reviewProfiles.business.client, client_secret: secret, username: 'reviewer', password }).toString() }); assert.ok([400, 401].includes(denied.status)); assert.equal(JSON.parse(denied.text).access_token, undefined); }
  await control('verify'); pass('genuine-security-candidate-legacy-public-id-and-forgery-isolation');
  phase = 'known-completion-and-original-receipt';
  const completionPath = base + '/completions/' + metadata.completionId + '/context', receiptPath = base + '/operations/' + metadata.operationId;
  const completed = await get(completionPath); assert.equal(completed.state, 'Effective'); assert.equal(completed.decisionOptions[0].command, 'Approve'); await get(receiptPath, undefined, 404);
  const receipt = await get(receiptPath, tokens.completer.access_token); assert.equal(receipt.kind, 'Completion'); assert.equal(receipt.receipt.inputRevision, metadata.inputRevision); assert.equal(receipt.receipt.completionId, metadata.completionId);
  assert.deepEqual(Object.keys(receipt.receipt).sort(), ['caseId', 'completionId', 'eventId', 'inputRevision', 'operationId', 'recordedAt', 'sellerId']);
  const foreign = `/api/admin/v2/seller-verifications/${metadata.foreignSeller}/cases/${metadata.foreignCase}/review-context`; await get(foreign, undefined, 404); await get(base + '/completions/' + randomUUID() + '/context', undefined, 404);
  await control('verify'); pass('known-reference-state-distinct-human-and-original-actor-receipt');
  if (decisionMode && !decisionBffMode) {
    phase='genuine-v2-decisions-and-original-replay';
    async function decision(body,token=tokens.business.access_token,status=200,direct=false) {
      const response=await request((direct?metadata.origin:apiOrigin)+base+'/decisions',{ca,method:'POST',headers:{authorization:'Bearer '+token,'content-type':'application/json'},body:JSON.stringify(body),maxBytes:2048});
      assert.equal(response.status,status);assert.equal(response.headers['cache-control'],'no-store');assert.ok(!privateValues.some(x=>response.text.includes(x)));const value=JSON.parse(response.text);
      if(status===200){assert.equal(value.kind,'Decision');assert.equal(value.contractVersion,'2');assert.equal(value.receipt.operationId,body.operationId);assert.equal(value.receipt.sellerId,metadata.sellerId);assert.equal(value.receipt.caseId,metadata.caseId);assert.equal(value.receipt.revision,(BigInt(body.binding.sellerRevision)+1n).toString());}
      else assert.deepEqual(Object.keys(value),['error']);return value;
    }
    const original={contractVersion:'2',operationId:randomUUID(),binding:context.binding,command:'Approve',reasonCode:'fixture_approve',completionId:metadata.completionId};
    for(const key of ['security','candidate','legacy','public'])await decision(original,tokens[key].access_token,401);
    await decision(original,tokens.business.id_token,401);await decision(original,tokens.completer.access_token,403);
    const pair=await Promise.all([decision(original),decision(original)]);assert.equal(pair.filter(x=>!x.replayed).length,1);await control('decision-1');
    await decision({...original,completionId:randomUUID()},undefined,409);await control('remove-decide');assert.equal((await decision(original)).replayed,true);await control('restore');
    assert.equal((await get(base+'/operations/'+original.operationId)).kind,'Decision');
    let index=1;for(const command of ['Suspend','Reopen','Reject','Reopen']) {const current=await get();const body={contractVersion:'2',operationId:randomUUID(),binding:current.binding,command,reasonCode:'fixture_'+command.toLowerCase(),completionId:null};if(command==='Suspend'){dropDecision=true;await assert.rejects(decision(body));}else await decision(body);await control('decision-'+(++index));assert.equal((await decision(body,undefined,200,true)).replayed,true);}
    assert.equal((await decision(original)).replayed,true);const current=await get();await decision({...original,operationId:randomUUID(),binding:current.binding},undefined,409);await control('verify');
    pass('genuine-five-v2-decision-edges-effective-independent-completion-and-exact-original-replay');
  }
  if (bff) { phase = 'review-bff'; await bff.run({id,browser,apiOrigin,issuer,secret,password,seeds,ca,metadata,control,observations,completions:completionMode,decisions:decisionBffMode,dropNextDecision:()=>{dropDecision=true;},denyNextDecision:()=>{denyNextDecision=true;},dropNextCompletion:()=>{dropCompletion=true;}}); }
  if (decisionBffMode) pass('genuine-bff-five-decision-edges-confirmation-and-original-operation-recovery');
  phase = 'current-revocation-and-dependency-denial';
  await control('revoke'); await get(undefined, undefined, 403); await control('restore'); await get(); await control('deny-read'); await get(undefined, undefined, 503); await control('restore-read'); await get();
  await control('verify'); pass('current-authority-and-actual-reader-privilege-loss-recovery');
  phase = 'stale-bindings-and-privacy';
  await control('stale'); await get(undefined, undefined, 404); const stale = await get(completionPath); assert.equal(stale.state, 'Stale'); assert.deepEqual(stale.decisionOptions, []); assert.deepEqual(await get(receiptPath, tokens.completer.access_token), receipt);
  await get(base + '/review-context?scope=foreign', undefined, 400); await get(base + '/%72eview-context', undefined, 400);
  await get(base + '/%72eview-context', undefined, 400, true); await control('verify');
  assert.equal(unexpectedBrowser, 0); assert.equal(diagnosticLeak, false); pass('stale-context-original-receipt-privacy-and-no-write-snapshots');
  if (bff) { phase = 'review-bff-stale-logout'; await bff.staleAndLogout(); assert.equal(diagnosticLeak, false); }
  console.log('REVIEW_V2_NETWORK_VERSIONS: Keycloak=26.4.7 PostgreSQL=17.7 Chromium=' + browser.version());
  assert.equal(passed, decisionMode ? 8 : 7);
} catch (error) {
  console.error('REVIEW_V2_NETWORK_FAILED_PHASE: ' + phase); console.error('REVIEW_V2_NETWORK_FAILURE: ' + (error?.code === 'ERR_ASSERTION' ? 'assertion' : error?.name === 'TimeoutError' ? 'browser-timeout' : 'owned-operation')); process.exitCode = 1;
} finally {
  try { await bff?.close(); } catch { console.error('REVIEW_V2_BFF_CLEANUP_FAILED'); process.exitCode = 1; }
  try { await browser?.close(); } catch { console.error('REVIEW_V2_BROWSER_CLEANUP_FAILED'); process.exitCode = 1; }
  try { if (host && host.exitCode === null && host.signalCode === null) { host.stdin.end('{"command":"stop"}\n'); await Promise.race([new Promise(res => host.once('exit', res)), new Promise(res => setTimeout(res, 10000))]); if (host.exitCode !== 0) throw Error(); } } catch { console.error('REVIEW_V2_HOST_CLEANUP_FAILED'); process.exitCode = 1; }
  for (const process of [gateway, host]) { try { await stop(process); } catch { console.error('REVIEW_V2_PROCESS_CLEANUP_FAILED'); process.exitCode = 1; } }
  for (const server of [apiEdge, identityEdge]) if (server) { server.closeAllConnections(); await new Promise(res => server.close(res)); }
  try { await database?.close(); } catch { console.error('REVIEW_V2_DATABASE_CLEANUP_FAILED'); process.exitCode = 1; }
  if (providerAttempted) try {
    const owner = await docker(['inspect', '--format', `{{index .Config.Labels "${label}"}}`, name]);
    if (owner.code === 0) { assert.equal(owner.text.trim(), id); assert.equal((await docker(['rm', '--force', name])).code, 0); }
    else assert.match(owner.text, /no such (object|container)/i);
  } catch { console.error('REVIEW_V2_PROVIDER_CLEANUP_FAILED'); process.exitCode = 1; }
  try { removeAdminArtifacts(root, directory, id); } catch { console.error('REVIEW_V2_ARTIFACT_CLEANUP_FAILED'); process.exitCode = 1; }
  if (process.exitCode !== 1 && passed === (decisionMode ? 8 : 7)) console.log('REVIEW_V2_NETWORK_CLEANUP_PASS: owned processes containers and private artifacts removed');
}
