// Complete owned Keycloak -> Next BFF -> TLS/YARP/Kestrel -> PostgreSQL command gate.
import assert from 'node:assert/strict';
import { randomBytes, randomUUID, createHash } from 'node:crypto';
import { createLocalJWKSet, jwtVerify } from 'jose';
import { request } from './ios-native-fixture.mjs';
import { totp } from './admin-mfa-contract.mjs';

const id = '[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}';
export function commandEdgeAllows(method, path) {
  if (typeof path !== 'string' || path.length > 4096 || path.includes('00000000-0000-0000-0000-000000000000')) return false;
  if (method === 'GET' && /^\/api\/admin\/seller-verifications(?:\?pageSize=(?:[1-9]|1\d|20)(?:&after=[A-Za-z0-9_-]{1,2048})?)?$/.test(path)) return true;
  if (method === 'GET') return new RegExp('^/api/admin/seller-verifications/' + id + '(?:/decision-context|/decisions/' + id + ')?$').test(path);
  return method === 'POST' && new RegExp('^/api/admin/seller-verifications/' + id + '/decisions$').test(path);
}
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
export async function runCommandBrowser({ browser, context, page, origin, apiOrigin, gatewayOrigin, host, issuer, publicIssuer, client, subject, readerSubject,
  secret, password, seed, ca, jwks, publicJwks, requests, control, restartWeb, report, getAuthorization, inject, budget }) {
  let phase = 'real-mfa-and-three-role-stack', leaked = 0, lastLogin = 0, check = 'start';
  const operations = new Set(), posts = [];
  context.on('request', incoming => { if (new URL(incoming.url()).origin === apiOrigin || incoming.headers().authorization) leaked++; });
  const verify = () => control('verify', { operations: [...operations] });
  const target = seller => '/reviews/' + seller;
  const apiPath = seller => '/api/admin/seller-verifications/' + seller;
  const noSecrets = async () => {
    const html = await page.content(); for (const value of [secret, password, seed, subject, readerSubject, 'private-admin-marker', 'private-admin-policy']) assert.equal(html.includes(value), false);
    assert.equal(/eyJ[A-Za-z0-9_-]+\.eyJ/.test(html), false);
    assert.equal(await page.evaluate(() => Object.keys(localStorage).length + Object.keys(sessionStorage).length), 0);
    assert.equal(await page.evaluate(() => document.cookie.includes('__Host-merchora-admin')), false);
  };
  async function login(username = 'reviewer') {
    check = 'login-start';
    await budget(); await delay(30000 - Date.now() % 30000 + 150);
    await page.goto(origin + '/'); await page.getByRole('button', { name: 'Sign in with MFA', exact: true }).click();
    check = 'login-password'; await page.locator('#username').fill(username); await page.locator('#password').fill(password); await page.locator('#kc-login').click();
    check = 'login-otp';
    await page.locator('#otp').fill(totp(seed)); await page.locator('#kc-login').click();
    check = 'login-return'; await page.waitForURL(url => url.origin === origin && url.pathname === '/reviews'); await page.getByRole('heading', { name: 'Verification cases', exact: true }).waitFor(); lastLogin = Date.now();
    const token = getAuthorization().slice(7), verified = await jwtVerify(token, createLocalJWKSet(jwks), { issuer, audience: 'merchora-admin-api', algorithms: ['RS256'] });
    assert.equal(verified.payload.sub, username === 'reviewer' ? subject : readerSubject); assert.equal(verified.payload.azp, client); assert.equal(verified.payload.acr, 'urn:merchora:admin:mfa');
    const expected = username === 'reviewer' ? ['verification.decide', 'verification.read', 'verification.reopen', 'verification.suspend'] : ['verification.read'];
    assert.deepEqual([...verified.payload.resource_access['merchora-admin-api'].roles].sort(), expected); await noSecrets();
  }
  async function logout() {
    await budget(); await page.goto(origin + '/reviews'); await page.getByRole('button', { name: 'Sign out', exact: true }).click(); await page.locator('#kc-logout').click();
    await page.waitForURL(url => url.origin === origin && url.searchParams.get('signedout') === '1');
    assert.equal((await context.cookies(origin)).some(cookie => cookie.name === '__Host-merchora-admin'), false);
  }
  async function prepare(seller, command) {
    await budget(); await page.goto(origin + target(seller) + '/decision'); await page.getByLabel('Reason for ' + command.toLowerCase(), { exact: true }).selectOption('fixture_' + command.toLowerCase());
    await page.getByRole('button', { name: 'Prepare ' + command.toLowerCase(), exact: true }).click(); await page.getByRole('heading', { name: 'Confirm this decision', exact: true }).waitFor();
    const value = { seller, command, url: page.url(), id: new URL(page.url()).pathname.split('/').at(-1), operation: await page.locator('.reference').first().innerText() };
    assert.ok(!operations.has(value.operation)); return value;
  }
  async function confirm() { await budget(); await page.locator('form[action$="/confirm"] input[type="checkbox"]').check(); await page.getByRole('button', { name: 'Confirm decision', exact: true }).click(); }
  async function recorded(value) {
    await page.getByRole('heading', { name: 'Recorded operation', exact: true }).waitFor(); assert.equal(await page.locator('.reference').first().innerText(), value.operation);
    operations.add(value.operation); await noSecrets(); await verify();
  }
  async function raw(seller, body, authorization = getAuthorization(), destination = apiOrigin, expected = 200) {
    await budget(); const result = await request(destination + apiPath(seller) + '/decisions', { method: 'POST', ca,
      headers: { authorization, 'content-type': 'application/json' }, body: JSON.stringify(body) });
    assert.equal(result.status, expected); return result.text ? JSON.parse(result.text) : null;
  }
  function body(seller, caseId, command, expectedRevision, operationId = randomUUID()) {
    return { operationId, caseId, command, expectedRevision, reasonCode: 'fixture_' + command.toLowerCase() };
  }
  async function metadata(seller) {
    await budget(); const result = await request(apiOrigin + apiPath(seller) + '/decision-context', { ca, headers: { authorization: getAuthorization() } });
    assert.equal(result.status, 200); return JSON.parse(result.text);
  }
  const pass = () => report(phase);
  try {
    await login(); assert.equal(host.database, 'postgres-three-role-commands'); await verify(); pass();

    phase = 'private-preparation-csrf-and-hidden-targets';
    for (const seller of host.hidden) {
      await budget(); await page.goto(origin + target(seller) + '/decision'); await page.getByText('Decision information is unavailable.', { exact: true }).waitFor();
    }
    const first = await prepare(host.visible[0], 'Approve'); await verify();
    const form = await page.locator('form[action$="/confirm"] input[name="_csrf"]').inputValue();
    for (const [source, csrf] of [['https://unrelated.invalid', form], [origin, 'forged']]) {
      const rejected = await requests.post(origin + target(first.seller) + '/decisions/confirm', { headers: { origin: source, 'content-type': 'application/x-www-form-urlencoded' },
        data: new URLSearchParams({ _csrf: csrf, _intent: first.id, _confirm: 'confirm' }).toString() }); assert.equal(rejected.status(), 403);
    }
    assert.ok((await context.cookies(origin)).some(cookie => cookie.name === '__Host-merchora-admin')); await noSecrets(); pass();

    phase = 'five-edges-and-review-readiness';
    const csrf = await page.locator('form[action$="/confirm"] input[name="_csrf"]').inputValue();
    const confirmation = new URLSearchParams({ _csrf: csrf, _intent: first.id, _confirm: 'confirm' }).toString(); await budget();
    const responses = await Promise.all([0, 1].map(() => requests.post(origin + target(first.seller) + '/decisions/confirm', {
      headers: { origin, 'content-type': 'application/x-www-form-urlencoded' }, data: confirmation })));
    assert.ok(responses.every(response => response.status() === 303)); await page.goto(first.url); await recorded(first);
    for (const command of ['Suspend', 'Reopen', 'Reject', 'Reopen']) {
      const next = await prepare(first.seller, command); await confirm(); await recorded(next);
      if (command === 'Reopen') { await budget(); await page.goto(origin + target(first.seller) + '/decision'); assert.equal(await page.getByRole('button', { name: 'Prepare approve', exact: true }).count(), 0); }
    }
    assert.equal(operations.size, 5); pass();

    phase = 'committed-response-loss-and-receipt';
    const lost = await prepare(host.visible[1], 'Approve'); const before = await metadata(lost.seller);
    posts.push(body(lost.seller, before.caseId, 'Approve', before.revision, lost.operation)); inject('after'); await confirm();
    await page.getByRole('heading', { name: 'Outcome not yet confirmed', exact: true }).waitFor(); operations.add(lost.operation); await verify();
    await page.reload(); await page.getByRole('button', { name: 'Check recorded result', exact: true }).click(); await recorded(lost); pass();

    phase = 'precommit-failure-and-exact-retry';
    const retry = await prepare(host.visible[1], 'Suspend'); inject('before'); await confirm();
    await page.getByRole('heading', { name: 'Outcome not yet confirmed', exact: true }).waitFor(); await verify();
    await page.getByRole('button', { name: 'Check recorded result', exact: true }).click(); await page.getByText('No receipt is visible now.', { exact: false }).waitFor();
    await page.locator('form[action$="/retry"] input[type="checkbox"]').check(); await page.getByRole('button', { name: 'Retry same decision', exact: true }).click(); await recorded(retry); pass();

    phase = 'revision-concurrency-and-stale-draft';
    const stale = await prepare(host.visible[2], 'Approve'), current = await metadata(stale.seller);
    const contenders = [0, 1].map(() => body(stale.seller, current.caseId, 'Reject', current.revision)); await budget();
    const race = await Promise.all(contenders.map(command => request(apiOrigin + apiPath(stale.seller) + '/decisions', { ca, method: 'POST', headers: { authorization: getAuthorization(), 'content-type': 'application/json' }, body: JSON.stringify(command) })));
    assert.deepEqual(race.map(result => result.status).sort(), [200, 409]); operations.add(JSON.parse(race.find(result => result.status === 200).text).receipt.operationId); await verify();
    await page.goto(stale.url); await confirm(); await page.getByRole('heading', { name: 'Review this draft', exact: true }).waitFor();
    assert.equal(await page.locator('dd').filter({ hasText: /^0$/ }).count(), 1); assert.equal(operations.has(stale.operation), false); await verify(); pass();

    phase = 'process-loss-after-postgres-commit';
    const interrupted = await prepare(host.visible[1], 'Reopen'), committed = inject('hold');
    await page.locator('form[action$="/confirm"] input[type="checkbox"]').check(); const navigation = page.getByRole('button', { name: 'Confirm decision', exact: true }).click().catch(() => {});
    await Promise.race([committed, delay(15000).then(() => { throw Error('Owned commit deadline.'); })]);
    operations.add(interrupted.operation); await verify(); await restartWeb(); await navigation;
    await page.goto(interrupted.url); await page.getByRole('heading', { name: 'Outcome not yet confirmed', exact: true }).waitFor();
    await page.getByRole('button', { name: 'Check recorded result', exact: true }).click(); await recorded(interrupted); assert.equal(operations.size, 9); pass();

    phase = 'current-read-replay-and-revocation';
    if (Date.now() - lastLogin > 180000) { await logout(); await login(); }
    await control('read-only'); const replay = await raw(lost.seller, posts[0]); assert.equal(replay.replayed, true); assert.equal(replay.receipt.revision, '1'); await verify();
    const readContext = await metadata(first.seller); await raw(first.seller, body(first.seller, readContext.caseId, 'Reject', readContext.revision), getAuthorization(), apiOrigin, 403);
    await control('restore'); const revokedDraft = await prepare(host.visible[1], 'Reject');
    const old = (await context.cookies(origin)).find(cookie => cookie.name === '__Host-merchora-admin').value;
    await control('revoke'); await page.reload(); await page.waitForURL(url => url.origin === origin && url.pathname === '/');
    assert.equal((await context.cookies(origin)).some(cookie => cookie.name === '__Host-merchora-admin'), false);
    assert.equal((await requests.get(origin + '/reviews', { headers: { cookie: '__Host-merchora-admin=' + old } })).status(), 307);
    assert.equal(operations.has(revokedDraft.operation), false); await control('restore'); await verify(); pass();

    phase = 'real-reader-and-seller-scheme-denial';
    // Revocation removed the local session, but the provider still owns the prior actor's SSO.
    // Complete its genuine provider logout before signing in as a different generated actor.
    check = 'revoked-provider-logout';
    await page.goto(issuer + '/protocol/openid-connect/logout?' + new URLSearchParams({ client_id: client, post_logout_redirect_uri: origin + '/?signedout=1' }));
    await page.locator('#kc-logout').click(); await page.waitForURL(url => url.origin === origin && url.searchParams.get('signedout') === '1');
    await login('fixture-reader');
    check = 'reader-actions';
    const readerBearer = getAuthorization(); await budget(); await page.goto(origin + target(first.seller) + '/decision'); await page.getByText('No decision action is available.', { exact: true }).waitFor();
    const readerContext = await metadata(first.seller);
    for (const destination of [apiOrigin, host.origin]) await raw(first.seller, body(first.seller, readerContext.caseId, 'Reject', readerContext.revision), readerBearer, destination, 403);
    const foreignReceipt = await request(apiOrigin + apiPath(lost.seller) + '/decisions/' + lost.operation, { ca, headers: { authorization: readerBearer } }); assert.equal(foreignReceipt.status, 404);
    const alternate = await browser.newContext(); const publicPage = await alternate.newPage();
    try {
      const state = randomBytes(24).toString('base64url'), nonce = randomBytes(24).toString('base64url'), verifier = randomBytes(32).toString('base64url'), callback = new URL(publicIssuer).origin + '/callback';
      const url = new URL(publicIssuer + '/protocol/openid-connect/auth'); url.search = new URLSearchParams({ client_id: client, response_type: 'code', scope: 'openid', redirect_uri: callback, state, nonce,
        code_challenge: createHash('sha256').update(verifier).digest('base64url'), code_challenge_method: 'S256' }).toString();
      await publicPage.goto(url.href); await publicPage.locator('#username').fill('unenrolled'); await publicPage.locator('#password').fill(password); await publicPage.locator('#kc-login').click();
      check = 'public-callback';
      await publicPage.waitForURL(value => value.pathname === '/callback'); const result = new URL(publicPage.url()); assert.equal(result.searchParams.get('state'), state); assert.equal(result.searchParams.get('iss'), publicIssuer);
      const exchange = await request(publicIssuer + '/protocol/openid-connect/token', { ca, method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({ grant_type: 'authorization_code', client_id: client, client_secret: secret,
        redirect_uri: callback, code: result.searchParams.get('code'), code_verifier: verifier }).toString() }); assert.equal(exchange.status, 200);
      const tokens = JSON.parse(exchange.text); assert.equal(tokens.refresh_token, undefined);
      const publicToken = await jwtVerify(tokens.access_token, createLocalJWKSet(publicJwks), { issuer: publicIssuer, audience: 'merchora-api', algorithms: ['RS256'] });
      const publicId = await jwtVerify(tokens.id_token, createLocalJWKSet(publicJwks), { issuer: publicIssuer, audience: client, algorithms: ['RS256'] });
      assert.equal(publicId.payload.nonce, nonce); assert.equal(publicToken.payload.sub, publicId.payload.sub);
      for (const destination of [apiOrigin, host.origin]) await raw(first.seller, body(first.seller, readerContext.caseId, 'Reject', readerContext.revision), 'Bearer ' + tokens.access_token, destination, 401);
      const forged = readerBearer.split('.'); forged[2] = (forged[2][0] === 'A' ? 'B' : 'A') + forged[2].slice(1);
      await raw(first.seller, body(first.seller, readerContext.caseId, 'Reject', readerContext.revision), forged.join('.'), apiOrigin, 401);
    } finally { await alternate.close(); }
    for (const destination of [host.origin, gatewayOrigin]) assert.equal((await request(destination + '/api/account/profile', { headers: { authorization: readerBearer } })).status, 401);
    await verify(); pass();

    phase = 'fresh-mfa-known-reference-and-logout'; await logout(); await login(); await budget();
    await page.goto(origin + target(lost.seller) + '/decision'); await page.getByLabel('Operation reference', { exact: true }).fill(lost.operation);
    await page.getByRole('button', { name: 'Find recorded result', exact: true }).click(); await page.getByRole('heading', { name: 'Recorded operation', exact: true }).waitFor();
    assert.match(await page.getByLabel('Recorded receipt', { exact: true }).innerText(), /Recorded revision: 1/);
    assert.match(await page.locator('main').innerText(), /Current status: PendingVerification · Revision 3/);
    assert.equal(await page.getByRole('button', { name: 'Confirm decision', exact: true }).count(), 0);
    await page.setViewportSize({ width: 390, height: 844 }); assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true); await noSecrets();
    await verify(); await logout(); assert.equal(leaked, 0); pass();
  } catch (error) { console.error('ADMIN_COMMAND_BROWSER_CHECK: ' + check); throw Object.assign(Error('Owned command browser gate failed.'), { commandPhase: phase,
    commandFailure: error?.code === 'ERR_ASSERTION' ? 'assertion' : error?.name === 'TimeoutError' ? 'browser-timeout' : 'owned-operation' }); }
}
