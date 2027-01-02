// Protocol preflight only; this does not substitute for the native iOS browser test.
import { spawnSync } from 'node:child_process';
import { randomBytes, randomUUID, createHash } from 'node:crypto';
import { mkdtempSync, mkdirSync, readFileSync, rmSync } from 'node:fs';
import { resolve, join, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import assert from 'node:assert/strict';
import { createIOSFixture, request } from './ios-native-fixture.mjs';
import { createFixturePki } from './ios-native-pki.mjs';

const root = resolve(fileURLToPath(new URL('../../../', import.meta.url)));
const name = 'merchora-ios-fixture-' + randomUUID();
let directory, fixture, started = false, phase = 'owned-container';
function docker(args, env = process.env) {
  const result = spawnSync('docker', args, { env, stdio: 'ignore', timeout: 120000 });
  if (result.status !== 0) throw Error('Owned Docker operation failed');
}
try {
  mkdirSync(join(root, '.artifacts'), { recursive: true });
  directory = mkdtempSync(join(root, '.artifacts/ios-fixture-'));
  createFixturePki(directory, process.env.MERCHORA_TEST_OPENSSL || 'openssl');
  const adminPassword = randomBytes(32).toString('hex'), password = randomBytes(32).toString('hex');
  docker(['run', '--detach', '--rm', '--name', name, '--label', 'merchora.test=ios-fixture',
    '-p', '127.0.0.1:18880:8080', '-e', 'KC_BOOTSTRAP_ADMIN_USERNAME', '-e', 'KC_BOOTSTRAP_ADMIN_PASSWORD',
    'quay.io/keycloak/keycloak:26.4.7', 'start-dev', '--hostname=https://localhost:18444', '--proxy-headers=xforwarded'],
  { ...process.env, KC_BOOTSTRAP_ADMIN_USERNAME: 'ios-fixture-admin', KC_BOOTSTRAP_ADMIN_PASSWORD: adminPassword });
  started = true;
  const deadline = Date.now() + 120000;
  let ready = false;
  while (Date.now() < deadline) {
    try { ready = (await request('http://127.0.0.1:18880/realms/master/.well-known/openid-configuration')).status === 200; } catch {}
    if (ready) break;
    await new Promise(r => setTimeout(r, 500));
  }
  assert.ok(ready);
  phase = 'strict-https';
  fixture = await createIOSFixture({ identityPort: 18444, apiPort: 15444, backend: 'http://127.0.0.1:18880', directory, adminPassword, password });
  const ca = readFileSync(join(directory, 'ca.pem'));
  await assert.rejects(request(fixture.issuer + '/.well-known/openid-configuration'));
  const discovery = JSON.parse((await request(fixture.issuer + '/.well-known/openid-configuration', { ca })).text);
  assert.equal(discovery.issuer, fixture.issuer);
  await fixture.warmAuthorizationPage();
  assert.equal(fixture.stats.authorizations, 0);
  const jar = new Map();
  async function browser(url, body) {
    assert.equal(new URL(url).origin, 'https://localhost:18444');
    const result = await request(url, { ca, method: body ? 'POST' : 'GET', body,
      headers: { cookie: [...jar].map(([k, v]) => k + '=' + v).join('; '),
        'user-agent': 'Mozilla/5.0 (iPhone; CPU iPhone OS 26_2 like Mac OS X) AppleWebKit/605.1.15 Version/26.2 Mobile/15E148 Safari/604.1',
        ...(body ? { 'content-type': 'application/x-www-form-urlencoded', origin: 'https://localhost:18444' } : {}) } });
    for (const cookie of result.headers['set-cookie'] || []) {
      const pair = cookie.split(';')[0], index = pair.indexOf('='); jar.set(pair.slice(0, index), pair.slice(index + 1));
    }
    return result;
  }
  phase = 'real-keycloak-pkce';
  const verifier = randomBytes(32).toString('base64url'), state = randomBytes(32).toString('hex');
  const auth = new URL(discovery.authorization_endpoint);
  auth.search = new URLSearchParams({ client_id: 'merchora-seller-mobile', response_type: 'code', scope: 'openid profile', prompt: 'select_account',
    redirect_uri: 'dev.merchora.seller:/oauthredirect', state, nonce: randomBytes(32).toString('hex'),
    code_challenge_method: 'S256', code_challenge: createHash('sha256').update(verifier).digest('base64url') }).toString();
  const page = await browser(auth.href);
  assert.equal(page.status, 200);
  const action = page.text.match(/<form[^>]*\baction="([^"]+)"/i)?.[1]?.replaceAll('&amp;', '&');
  assert.ok(action);
  const login = await browser(action, new URLSearchParams({ username: 'mobile-owner', password, credentialId: '' }).toString());
  assert.equal(login.status, 302);
  const callback = new URL(login.headers.location);
  assert.equal(callback.protocol, 'dev.merchora.seller:'); assert.equal(callback.pathname, '/oauthredirect');
  assert.equal(callback.searchParams.get('state'), state); assert.ok(callback.searchParams.get('code'));
  const tokenResult = await request(discovery.token_endpoint, { ca, method: 'POST',
    headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({
      grant_type: 'authorization_code', client_id: 'merchora-seller-mobile', code: callback.searchParams.get('code'),
      redirect_uri: 'dev.merchora.seller:/oauthredirect', code_verifier: verifier }).toString() });
  assert.equal(tokenResult.status, 200);
  const token = JSON.parse(tokenResult.text).access_token;
  phase = 'signed-private-reads';
  const headers = { authorization: 'Bearer ' + token };
  const stores = await request(fixture.api + '/api/seller/stores?pageSize=20', { ca, headers });
  assert.equal(stores.status, 200); assert.equal(JSON.parse(stores.text).items.length, 20);
  assert.equal((await request(fixture.api + '/api/seller/dashboard', { ca, headers })).status, 200);
  assert.equal((await request(fixture.api + '/api/seller/stores?pageSize=20', { ca,
    headers: { authorization: 'Bearer ' + token.slice(0, -10) + 'invalid' } })).status, 401);
  assert.equal((await request(fixture.api + '/api/seller/stores', { ca, headers, method: 'POST' })).status, 405);
  phase = 'provider-logout';
  const logout = new URL(discovery.end_session_endpoint);
  logout.search = new URLSearchParams({ client_id: 'merchora-seller-mobile', post_logout_redirect_uri: 'dev.merchora.seller:/logout' }).toString();
  const confirmation = await browser(logout.href);
  phase = 'logout-confirmation-status-' + confirmation.status;
  assert.equal(confirmation.status, 200);
  assert.match(confirmation.text, /<input\b(?=[^>]*\bname="confirmLogout")(?=[^>]*\bvalue="Logout")[^>]*>/i);
  // The native browser may spend up to 240s waiting for the logout button.
  assert.match(confirmation.headers['keep-alive'] ?? '', /timeout=360\b/);
  const logoutAction = confirmation.text.match(/<form[^>]*\baction="([^"]+)"/i)?.[1]?.replaceAll('&amp;', '&');
  const session = confirmation.text.match(/name="session_code"\s+value="([^"]+)"/i)?.[1];
  phase = 'logout-form-' + Boolean(logoutAction) + '-session-' + Boolean(session);
  assert.ok(logoutAction && session);
  const done = await browser(new URL(logoutAction, logout).href, new URLSearchParams({ session_code: session, confirmLogout: '' }).toString());
  phase = 'logout-result-status-' + done.status;
  assert.equal(done.status, 302); assert.equal(done.headers.location, 'dev.merchora.seller:/logout');
  phase = 'logout-statistics';
  assert.equal(fixture.stats.validAuthorizations, 1); assert.equal(fixture.stats.validLogoutRequests, 1);
  assert.equal(fixture.stats.loginFormResponses, 1); assert.equal(fixture.stats.authorizationStatus, 200);
  assert.equal(fixture.stats.matchingFixtureCredentials, 1); assert.equal(fixture.stats.codeCallbacks, 1);
  assert.equal(fixture.stats.validTokenRequests, 1); assert.equal(fixture.stats.tokenStatus, 200);
  assert.equal(fixture.stats.logoutSubmissions, 1); assert.equal(fixture.stats.logoutStatus, 302); assert.equal(fixture.stats.logoutCallbacks, 1);
  console.log('iOS fixture preflight passed: strict TLS, real Keycloak S256/code exchange, signed read-only API, denial and provider logout.');
} catch {
  console.error('iOS fixture preflight failed at: ' + phase + '. Private diagnostics suppressed.'); process.exitCode = 1;
} finally {
  try { await fixture?.close(); } catch { console.error('Fixture realm cleanup failed.'); process.exitCode = 1; }
  if (started) { try { docker(['stop', name]); } catch { console.error('Owned container cleanup failed.'); process.exitCode = 1; } }
  if (directory && resolve(directory).startsWith(join(root, '.artifacts') + sep) && directory.includes('ios-fixture-')) rmSync(directory, { recursive: true, force: true });
}
