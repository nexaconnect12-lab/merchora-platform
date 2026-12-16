// Disposable provider/browser gate only. No shared service, business DB or Admin host.
import http from 'node:http';
import https from 'node:https';
import { spawn } from 'node:child_process';
import { randomBytes, randomUUID, createHash, X509Certificate } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import assert from 'node:assert/strict';
import { chromium } from '@playwright/test';
import { createLocalJWKSet, jwtVerify } from 'jose';
import { createFixturePki } from './ios-native-pki.mjs';
import { protectArtifactDirectory, root } from '../../../scripts/lib/development-tls.mjs';
import { request } from './ios-native-fixture.mjs';
import { assurance, adminClient, adminAudience, fixtureRealm, fixtureSigningKey, ownedRealm, allowsFixtureAdmin, totp, verifyFixtureToken } from './admin-mfa-contract.mjs';
import { prepareAdminBff } from './admin-bff-browser.mjs';
import { removeAdminArtifacts } from './admin-fixture-cleanup.mjs';

const suffix = randomUUID().replaceAll('-', '');
const name = `merchora-mfa-${suffix}`, label = 'merchora.admin-mfa-fixture';
const image = 'quay.io/keycloak/keycloak:26.4.7@sha256:9409c59bdfb65dbffa20b11e6f18b8abb9281d480c7ca402f51ed3d5977e6007';
const directory = join(root, '.artifacts/admin-mfa', suffix);
const realm = `merchora-mfa-admin-${suffix}`, publicRealm = `merchora-mfa-public-${suffix}`;
const password = randomBytes(32).toString('hex'), seed = randomBytes(20).toString('hex');
const bootstrapPassword = randomBytes(32).toString('hex'), secret = randomBytes(32).toString('hex');
let phase = 'preflight', browser, proxy, backend, origin, adminToken, adminExpiresAt = 0, creationAttempted = false, passed = 0, interrupted = false;
let active;
let bff;
let identityOutage = false;
const postgres = process.argv.includes('--postgres');
const commands = process.argv.includes('--commands');
const completed = title => { passed++; console.log(`ADMIN_MFA_PASS: ${title}`); };
async function command(args, env = process.env, cleanup = false) {
  if (interrupted && !cleanup) throw Error('Interrupted.');
  return new Promise((resolvePromise, reject) => {
    const child = spawn('docker', args, { cwd: root, env, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'] }); active = child;
    let text = ''; const timer = setTimeout(() => child.kill(), 120000);
    for (const pipe of [child.stdout, child.stderr]) pipe.on('data', chunk => { if (text.length < 262144) text += chunk; });
    child.on('error', () => { clearTimeout(timer); reject(Error('Owned command failed.')); });
    child.on('close', code => { clearTimeout(timer); active = undefined; resolvePromise({ code, text }); });
  });
}
for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => { interrupted = true; active?.kill(); process.exitCode = 1; });
const sleep = ms => new Promise((res, rej) => setTimeout(() => interrupted ? rej(Error('Interrupted.')) : res(), ms));
async function json(url, options = {}) {
  if (backend && url.startsWith(backend + '/')) options = { ...options, headers: { ...options.headers,
    host: new URL(origin).host, 'x-forwarded-host': new URL(origin).host, 'x-forwarded-proto': 'https', 'x-forwarded-port': new URL(origin).port } };
  const response = await request(url, { ...options, maxBytes: url === backend + '/admin/serverinfo' ? 2097152 : 262144 });
  if (response.status < 200 || response.status >= 300) { console.error(`ADMIN_MFA_HTTP_STATUS: ${response.status}`); throw Error('Fixture HTTP failure.'); }
  return response.text ? JSON.parse(response.text) : null;
}
async function admin(method, path, body) {
  if (!allowsFixtureAdmin(method, path, body, [realm, publicRealm]))
    throw Error('Fixture mutation scope denied.');
  if (!adminToken || Date.now() + 5000 >= adminExpiresAt) await bootstrapLogin();
  return json(backend + '/admin' + path, { method, headers: { authorization: `Bearer ${adminToken}`, 'content-type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body) });
}
async function bootstrapLogin() {
  const bootstrap = await json(backend + '/realms/master/protocol/openid-connect/token', { method: 'POST',
    headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({ grant_type: 'password', client_id: 'admin-cli',
      username: 'fixture-bootstrap', password: bootstrapPassword }).toString() });
  assert.equal(typeof bootstrap.access_token, 'string'); assert.ok(Number.isInteger(bootstrap.expires_in) && bootstrap.expires_in > 0);
  adminToken = bootstrap.access_token; adminExpiresAt = Date.now() + bootstrap.expires_in * 1000;
}
async function readApiGate(input) {
  const result = await new Promise((resolvePromise, reject) => {
    const child = spawn('dotnet', [join(root, 'tests/Merchora.AdminReadGate/bin/Release/net10.0/Merchora.AdminReadGate.dll')],
      { cwd: root, windowsHide: true, stdio: ['pipe', 'pipe', 'pipe'] });
    active = child; let output = ''; const timeout = setTimeout(() => child.kill(), 60000);
    for (const pipe of [child.stdout, child.stderr]) pipe.on('data', chunk => { if (output.length < 65536) output += chunk; });
    child.on('error', () => { clearTimeout(timeout); reject(Error('Owned API gate failed.')); });
    child.on('close', code => { clearTimeout(timeout); active = undefined; resolvePromise({ code, output }); });
    child.stdin.end(JSON.stringify(input) + '\n');
  });
  // Framework failures may contain private HTTP/token data; only a fixed pass marker is forwarded.
  const allowedCodes = new Set(['queue', 'details-and-validation', 'public-scheme', 'revocation', 'no-writes', 'certificate-denied', 'claims-accepted',
    'claims-denied', 'token-expired', 'token-validation', 'missing-host-artifact', 'host-io', 'argument', 'host-configuration', 'assertion', 'fixture-operation', 'status-401', 'status-403', 'status-500']);
  for (const match of result.output.matchAll(/^ADMIN_READ_API_(?:STAGE|DIAGNOSTIC): ([a-z0-9-]+)\r?$/gm))
    if (allowedCodes.has(match[1])) console.log('ADMIN_READ_API_CHECK: ' + match[1]);
  assert.equal(result.code, 0); assert.match(result.output, /^ADMIN_READ_API_PASS\r?$/m);
  console.log('ADMIN_READ_API_PASS');
}
try {
  if (postgres && !process.argv.includes('--bff')) throw Error('PostgreSQL requires the BFF gate.');
  if (commands && (!postgres || !process.argv.includes('--bff'))) throw Error('Commands require the full owned PostgreSQL BFF gate.');
  protectArtifactDirectory(directory); writeFileSync(join(directory, 'owner'), suffix, { mode: 0o600 });
  createFixturePki(directory, process.platform === 'win32' ? join(process.env.ProgramFiles || 'C:/Program Files', 'Git/usr/bin/openssl.exe') : 'openssl');
  const ca = readFileSync(join(directory, 'ca.pem'));
  proxy = https.createServer({ key: readFileSync(join(directory, 'server.key')), cert: readFileSync(join(directory, 'server.pem')), minVersion: 'TLSv1.2' }, (incoming, response) => {
    const port = proxy.address().port;
    if (incoming.headers.host !== `localhost:${port}`) { response.writeHead(404).end(); return; }
    if (incoming.url?.startsWith('/callback?')) {
      response.writeHead(200, { 'content-type': 'text/plain', 'cache-control': 'no-store', 'referrer-policy': 'no-referrer',
        'content-security-policy': "default-src 'none'; frame-ancestors 'none'" }).end('Disposable authentication callback.'); return;
    }
    const path = incoming.url;
    if (identityOutage) { response.writeHead(503, { 'cache-control': 'no-store' }).end(); return; }
    if (!backend || typeof path !== 'string' || path.length > 8192 || ![`/realms/${realm}/`, `/realms/${publicRealm}/`, '/resources/'].some(p => path.startsWith(p)) ||
        /%2e|%2f|%5c|\\|\/\.\.?\//i.test(path.split('?')[0])) { response.writeHead(404).end(); return; }
    const headers = { ...incoming.headers, host: `localhost:${port}`, 'x-forwarded-host': `localhost:${port}`,
      'x-forwarded-proto': 'https', 'x-forwarded-port': String(port), 'x-forwarded-for': '127.0.0.1' };
    delete headers.forwarded;
    const upstream = http.request(backend + path, { method: incoming.method, headers, timeout: 15000 }, result => {
      response.writeHead(result.statusCode, { ...result.headers, 'cache-control': 'no-store' }); result.pipe(response);
    });
    let size = 0;
    incoming.on('data', chunk => { size += chunk.length; if (size > 65536) upstream.destroy(); });
    incoming.on('aborted', () => upstream.destroy()); upstream.on('timeout', () => upstream.destroy());
    upstream.on('error', () => { if (!response.headersSent) response.writeHead(502); response.end(); }); incoming.pipe(upstream);
  });
  await new Promise((res, rej) => { proxy.once('error', rej); proxy.listen(0, '127.0.0.1', res); });
  origin = `https://localhost:${proxy.address().port}`;
  const callback = origin + '/callback';
  if (process.argv.includes('--bff')) bff = await prepareAdminBff(directory, { postgres, commands });
  phase = 'owned-provider-start';
  creationAttempted = true;
  const start = await command(['run', '--detach', '--name', name, '--label', `${label}=${suffix}`, '--publish', '127.0.0.1::8080',
    ...['KC_BOOTSTRAP_ADMIN_PASSWORD', 'KC_BOOTSTRAP_ADMIN_USERNAME', 'KC_HOSTNAME', 'KC_PROXY_HEADERS', 'KC_LOG_LEVEL', 'JAVA_OPTS_APPEND'].flatMap(k => ['--env', k]),
    image, 'start-dev', '--http-port=8080', '--hostname-strict=true'],
    { ...process.env, KC_BOOTSTRAP_ADMIN_PASSWORD: bootstrapPassword, KC_BOOTSTRAP_ADMIN_USERNAME: 'fixture-bootstrap', KC_HOSTNAME: origin,
      KC_PROXY_HEADERS: 'xforwarded', KC_LOG_LEVEL: 'warn', JAVA_OPTS_APPEND: '-Xms64m -Xmx512m' });
  assert.equal(start.code, 0);
  phase = 'owned-provider-port';
  const port = await command(['port', name, '8080/tcp']); const match = /^127\.0\.0\.1:(\d+)\s*$/.exec(port.text); assert.ok(match);
  backend = `http://127.0.0.1:${match[1]}`;
  phase = 'owned-provider-readiness';
  for (let i = 0; ; i++) {
    try { if ((await request(backend + '/realms/master', { timeout: 2000, headers: { 'x-forwarded-proto': 'https', host: new URL(origin).host } })).status === 200) break; } catch { /* Startup only. */ }
    if (i >= 120) throw Error('Readiness timeout.'); await sleep(500);
  }
  phase = 'owned-bootstrap-authentication';
  await bootstrapLogin();
  phase = 'owned-provider-version';
  const version = await admin('GET', '/serverinfo');
  if (/^\d+\.\d+\.\d+$/.test(version?.systemInfo?.version)) console.log(`ADMIN_MFA_PROVIDER_VERSION: ${version.systemInfo.version}`);
  assert.equal(version.systemInfo.version, '26.4.7');
  phase = 'owned-realms';
  for (const [name, privileged] of [[realm, true], [publicRealm, false]]) {
    assert.ok(ownedRealm(name)); await admin('POST', '/realms', fixtureRealm({ name, callback, password, seed, secret, privileged, bffOrigin: bff?.origin, commands: commands && privileged }));
  }
  const issuer = `${origin}/realms/${realm}`, publicIssuer = `${origin}/realms/${publicRealm}`;
  const discovery = await json(issuer + '/.well-known/openid-configuration', { ca }); assert.equal(discovery.issuer, issuer);
  for (const key of ['authorization_endpoint', 'token_endpoint', 'jwks_uri', 'end_session_endpoint']) {
    const url = new URL(discovery[key]); assert.equal(url.origin, origin); assert.ok(url.pathname.startsWith(`/realms/${realm}/`));
  }
  const jwks = await json(discovery.jwks_uri, { ca });
  const publicJwks = await json(publicIssuer + '/protocol/openid-connect/certs', { ca });
  const reviewers = await admin('GET', `/realms/${realm}/users?username=reviewer&exact=true`);
  assert.equal(reviewers.length, 1); const reviewerSubject = reviewers[0].id;
  const readers = commands ? await admin('GET', `/realms/${realm}/users?username=fixture-reader&exact=true`) : [];
  if (commands) assert.equal(readers.length, 1);
  const spki = createHash('sha256').update(new X509Certificate(readFileSync(join(directory, 'server.pem'))).publicKey.export({ type: 'spki', format: 'der' })).digest('base64');
  phase = 'owned-browser';
  browser = await chromium.launch({ headless: true, args: [`--ignore-certificate-errors-spki-list=${spki}`, '--host-resolver-rules=MAP localhost 127.0.0.1'] });
  const browserVersion = browser.version();
  if (/^\d+(\.\d+){1,3}$/.test(browserVersion)) console.log(`ADMIN_MFA_BROWSER_VERSION: ${browserVersion}`);
  if (bff) {
    phase = 'admin-bff';
    await bff.run({ browser, issuer, publicIssuer, client: adminClient, subject: reviewerSubject, readerSubject: readers[0]?.id, secret, password, seed, ca, jwks, publicJwks,
      setIdentityAvailable: available => { identityOutage = !available; },
      rotateIdentityKeys: async () => {
        await admin('POST', `/realms/${realm}/components`, fixtureSigningKey(realm));
        const changed = await json(discovery.jwks_uri, { ca });
        assert.ok(changed.keys.some(key => !jwks.keys.some(old => old.kid === key.kid))); return changed;
      },
      report: name => { passed++; console.log((commands ? 'ADMIN_COMMAND_BROWSER_PASS: ' : 'ADMIN_BFF_PASS: ') + name); } });
    assert.equal(passed, commands ? 10 : postgres ? 15 : 9); console.log(`Disposable Admin ${commands ? 'command' : 'read'} BFF gateway/browser gate: ${passed} passed.`);
  } else {
  const context = await browser.newContext(); const page = await context.newPage(); page.setDefaultTimeout(15000);
  // No tracing, HAR, screenshots, console forwarding or request/body diagnostics.
  let unexpected = 0;
  await context.route('**/*', route => {
    const url = new URL(route.request().url());
    if (url.origin !== origin) { unexpected++; return route.abort(); } return route.continue();
  });
  async function begin({ targetIssuer = issuer, client = adminClient, acr = assurance, prompt, maxAge } = {}) {
    const state = randomBytes(24).toString('base64url'), nonce = randomBytes(24).toString('base64url'), verifier = randomBytes(32).toString('base64url');
    const url = new URL(targetIssuer + '/protocol/openid-connect/auth');
    url.search = new URLSearchParams({ client_id: client, redirect_uri: callback, response_type: 'code', scope: 'openid', state, nonce,
      code_challenge: createHash('sha256').update(verifier).digest('base64url'), code_challenge_method: 'S256', ...(acr ? { acr_values: acr } : {}),
      ...(prompt ? { prompt } : {}), ...(maxAge !== undefined ? { max_age: String(maxAge) } : {}) }).toString();
    const started = Math.floor(Date.now() / 1000); await page.goto(url.href); return { state, nonce, verifier, started, targetIssuer, client };
  }
  async function passwordForm(username = 'reviewer') {
    await page.locator('#username').fill(username); await page.locator('#password').fill(password); await page.locator('#kc-login').click();
  }
  async function otpForm(value) { await page.locator('#otp').fill(value); await page.locator('#kc-login').click(); }
  async function nextOtp() { const remaining = 30000 - Date.now() % 30000; await sleep(remaining + 150); return totp(seed); }
  async function exchange(transaction, keySet = jwks, privileged = true) {
    await page.waitForURL(url => url.origin === origin && url.pathname === '/callback'); const url = new URL(page.url());
    assert.equal(url.searchParams.get('state'), transaction.state); assert.equal(url.searchParams.get('iss'), transaction.targetIssuer);
    assert.equal(url.searchParams.has('error'), false); assert.ok(url.searchParams.get('code'));
    const body = new URLSearchParams({ grant_type: 'authorization_code', client_id: transaction.client, client_secret: secret,
      redirect_uri: callback, code_verifier: transaction.verifier, code: url.searchParams.get('code') }).toString();
    const tokens = await json(transaction.targetIssuer + '/protocol/openid-connect/token', { method: 'POST', ca,
      headers: { 'content-type': 'application/x-www-form-urlencoded' }, body });
    assert.equal(tokens.refresh_token, undefined);
    assert.equal(typeof tokens.access_token, 'string'); assert.equal(typeof tokens.id_token, 'string');
    // Negative controls must themselves have valid signatures, issuer/audience and nonce.
    const basicAccess = await jwtVerify(tokens.access_token, createLocalJWKSet(keySet), {
      algorithms: ['RS256'], issuer: transaction.targetIssuer, audience: transaction.targetIssuer === publicIssuer ? 'merchora-api' : adminAudience });
    const basicId = await jwtVerify(tokens.id_token, createLocalJWKSet(keySet), {
      algorithms: ['RS256'], issuer: transaction.targetIssuer, audience: transaction.client });
    assert.equal(basicAccess.payload.sub, basicId.payload.sub); assert.equal(basicId.payload.nonce, transaction.nonce);
    if (privileged) {
      const access = await verifyFixtureToken(tokens.access_token, keySet, { issuer: transaction.targetIssuer, client: transaction.client });
      const id = await verifyFixtureToken(tokens.id_token, keySet, { issuer: transaction.targetIssuer, client: transaction.client, nonce: transaction.nonce, idToken: true });
      assert.equal(access.sub, id.sub); assert.ok(access.auth_time >= transaction.started && access.auth_time <= Math.floor(Date.now() / 1000));
      assert.equal(access.sub, reviewerSubject);
    }
    return tokens;
  }

  phase = 'unenrolled-cannot-finish';
  await begin(); await passwordForm('unenrolled'); await page.locator('#kc-totp-settings').waitFor();
  assert.notEqual(new URL(page.url()).pathname, '/callback'); completed(phase);
  await context.clearCookies();
  phase = 'wrong-otp-and-real-mfa';
  let transaction = await begin({ maxAge: 0 }); await passwordForm(); await page.locator('#otp').waitFor();
  const validWindowCodes = new Set([-1, 0, 1, 2].map(period => totp(seed, Date.now() + period * 30000)));
  let wrongOtp = 0; while (validWindowCodes.has(String(wrongOtp).padStart(6, '0'))) wrongOtp++;
  await otpForm(String(wrongOtp).padStart(6, '0'));
  await page.locator('#otp').waitFor(); assert.notEqual(new URL(page.url()).pathname, '/callback');
  const firstOtp = totp(seed); await otpForm(firstOtp); const first = await exchange(transaction); completed(phase);

  phase = 'sso-and-acr-downgrade-replay';
  transaction = await begin({ acr: 'urn:merchora:password' }); await page.locator('#username').waitFor(); await passwordForm();
  await page.locator('#otp').waitFor(); await otpForm(firstOtp); await page.locator('#otp').waitFor();
  assert.notEqual(new URL(page.url()).pathname, '/callback'); await otpForm(await nextOtp()); await exchange(transaction); completed(phase);

  phase = 'silent-sso-denied';
  await begin({ prompt: 'none' }); await page.waitForURL(url => url.pathname === '/callback');
  const silent = new URL(page.url()); assert.ok(['login_required', 'interaction_required'].includes(silent.searchParams.get('error')));
  assert.equal(silent.searchParams.has('code'), false); completed(phase);

  phase = 'fresh-full-reauthentication';
  transaction = await begin({ prompt: 'login', maxAge: 0, acr: null });
  await passwordForm(); await page.locator('#otp').waitFor(); await otpForm(await nextOtp()); const renewed = await exchange(transaction);
  assert.notEqual(renewed.access_token, first.access_token); completed(phase);

  phase = 'wrong-issuer-client-id-token-and-forgery';
  await assert.rejects(verifyFixtureToken(renewed.id_token, jwks, { issuer }));
  const parts = renewed.access_token.split('.'); const payload = JSON.parse(Buffer.from(parts[1], 'base64url'));
  parts[1] = Buffer.from(JSON.stringify({ ...payload, acr: assurance, auth_time: Math.floor(Date.now() / 1000) + 1000 })).toString('base64url');
  await assert.rejects(verifyFixtureToken(parts.join('.'), jwks, { issuer }));
  await assert.rejects(verifyFixtureToken(renewed.access_token, jwks, { issuer: publicIssuer }));
  await assert.rejects(verifyFixtureToken(renewed.access_token, jwks, { issuer, client: 'fixture-alternate' }));
  await assert.rejects(verifyFixtureToken(renewed.id_token, jwks, { issuer, nonce: 'wrong', idToken: true })); completed(phase);

  phase = 'password-only-sso-upgrade';
  adminExpiresAt = 0; // Exercise safe bootstrap renewal; no decision/user-token retry is introduced.
  // Controlled alternate client uses the default password-only browser flow in this GENERATED realm.
  const flows = await admin('GET', `/realms/${realm}/authentication/flows`);
  const clients = await admin('GET', `/realms/${realm}/clients?clientId=fixture-alternate`);
  const alternate = await admin('GET', `/realms/${realm}/clients/${clients[0].id}`);
  await admin('PUT', `/realms/${realm}/clients/${alternate.id}`, { ...alternate,
    authenticationFlowBindingOverrides: { browser: flows.find(f => f.alias === 'fixture-password-only').id } });
  await context.clearCookies(); transaction = await begin({ client: 'fixture-alternate', acr: 'urn:merchora:password' });
  await passwordForm('unenrolled'); const low = await exchange(transaction, jwks, false);
  await assert.rejects(verifyFixtureToken(low.access_token, jwks, { issuer }));
  await begin(); await page.locator('#username').waitFor(); await passwordForm('unenrolled');
  await page.locator('#kc-totp-settings').waitFor(); assert.notEqual(new URL(page.url()).pathname, '/callback'); completed(phase);

  phase = 'public-realm-and-disabled-grants';
  await context.clearCookies(); transaction = await begin({ targetIssuer: publicIssuer, acr: null });
  await passwordForm('unenrolled'); const publicTokens = await exchange(transaction, publicJwks, false);
  await assert.rejects(verifyFixtureToken(publicTokens.access_token, jwks, { issuer }));
  phase = 'disabled-password-and-service-grants';
  for (const grant_type of ['password', 'client_credentials']) {
    const denied = await request(issuer + '/protocol/openid-connect/token', { method: 'POST', ca,
      headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({ grant_type,
        client_id: adminClient, client_secret: secret, username: 'reviewer', password }).toString() });
    assert.ok([400, 401].includes(denied.status));
    const error = JSON.parse(denied.text); assert.ok(['unauthorized_client', 'invalid_client', 'unsupported_grant_type'].includes(error.error));
    assert.equal(error.access_token, undefined);
  }
  completed('public-realm-and-disabled-grants');

  if (process.argv.includes('--api')) {
    phase = 'isolated-dotnet-admin-read-api';
    await context.clearCookies(); transaction = await begin({ prompt: 'login', maxAge: 0 });
    await passwordForm(); await page.locator('#otp').waitFor(); await otpForm(await nextOtp());
    const fresh = await exchange(transaction);
    await readApiGate({ issuer, publicIssuer, client: adminClient, subject: reviewerSubject, ca: ca.toString('base64'),
      accessToken: fresh.access_token, idToken: fresh.id_token, publicToken: publicTokens.access_token });
  }

  phase = 'actual-token-expiry';
  const verified = await verifyFixtureToken(renewed.access_token, jwks, { issuer, now: payload.iat * 1000 });
  const wait = Math.max(0, (verified.exp + 31) * 1000 - Date.now());
  if (wait > 60000) throw Error('Unexpected fixture lifetime.');
  console.log('ADMIN_MFA_PHASE: waiting-for-short-lived-token-expiry'); await sleep(wait);
  await assert.rejects(verifyFixtureToken(renewed.access_token, jwks, { issuer }));
  assert.equal(unexpected, 0); completed(phase);
  assert.equal(passed, 9); console.log('Disposable administrator MFA gate: 9 passed.');
  }
} catch (error) {
  // Provider/browser errors may contain URLs, credential fields or tokens. Never forward them.
  console.error(`Disposable administrator MFA gate failed at fixed phase: ${phase}`); process.exitCode = 1;
  console.error('ADMIN_MFA_FAILURE_CATEGORY: ' + (error?.code === 'ERR_ASSERTION' ? 'assertion' : error?.name === 'TimeoutError' ? 'browser-timeout' :
    error?.message === 'Fixture response limit' ? 'response-bound' : 'fixture-operation'));
  if (['real-mfa-and-three-role-stack', 'private-preparation-csrf-and-hidden-targets', 'five-edges-and-review-readiness', 'committed-response-loss-and-receipt', 'precommit-failure-and-exact-retry',
    'revision-concurrency-and-stale-draft', 'process-loss-after-postgres-commit', 'current-read-replay-and-revocation', 'real-reader-and-seller-scheme-denial', 'fresh-mfa-known-reference-and-logout'].includes(error?.commandPhase)) console.error('ADMIN_COMMAND_BROWSER_PHASE: ' + error.commandPhase);
  if (['assertion', 'browser-timeout', 'owned-operation'].includes(error?.commandFailure)) console.error('ADMIN_COMMAND_BROWSER_FAILURE: ' + error.commandFailure);
  if (/^ADMIN_BFF_PHASE: (start-owned-network-stack|anonymous-and-session-csrf|invalid-callback|real-bff-mfa-and-private-queue|pagination-detail-conflict-and-escaping|responsive-ui-and-outage|server-restart-and-revocation|expired-session-and-explicit-renewal|protected-local-provider-logout|postgres-outage-and-recovery|postgres-privilege-loss-and-recovery|session-key-loss-and-renewal|identity-outage-and-local-logout|provider-signing-key-rollover|bounded-invalid-request-flood)$/.test(error?.message ?? '')) console.error(error.message);
  if (['setup', 'private-html', 'browser-storage', 'http-only', 'anonymous-redirect', 'method-denial', 'csrf-form', 'csrf-denial', 'login-start', 'login-password', 'login-otp', 'login-return', 'key-restart', 'key-cookie', 'key-replay'].includes(error?.bffCheck)) console.error('ADMIN_BFF_CHECK: ' + error.bffCheck);
  if (['assertion', 'browser-timeout', 'owned-operation'].includes(error?.bffFailure)) console.error('ADMIN_BFF_FAILURE: ' + error.bffFailure);
} finally {
  try { await bff?.close(); } catch { console.error('Owned BFF stack cleanup failed.'); process.exitCode = 1; }
  try { await browser?.close(); } catch { console.error('Owned browser cleanup failed.'); process.exitCode = 1; }
  if (proxy) { proxy.closeAllConnections(); await new Promise(res => proxy.close(res)); }
  if (creationAttempted) {
    try {
      const owner = await command(['inspect', '--format', `{{index .Config.Labels "${label}"}}`, name], process.env, true);
      if (owner.code !== 0 && /no such object|no such container/i.test(owner.text)) {
        console.log('No owned MFA container remained after failed creation.');
      } else {
        if (owner.code !== 0 || owner.text.trim() !== suffix) throw Error('Ownership mismatch.');
        assert.equal((await command(['rm', '--force', name], process.env, true)).code, 0);
        console.log('Removed owned MFA provider container.');
      }
    } catch { console.error('Owned provider cleanup failed or refused.'); process.exitCode = 1; }
  }
  try {
    removeAdminArtifacts(root, directory, suffix);
  } catch { console.error('Owned MFA private artifact cleanup failed or refused.'); process.exitCode = 1; }
}
