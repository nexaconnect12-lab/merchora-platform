// Production Next/Chromium workflow gate with a controlled HTTPS API and preseeded sessions.
// This does NOT claim real identity, .NET, gateway or PostgreSQL command integration.
import assert from 'node:assert/strict';
import http from 'node:http';
import https from 'node:https';
import net from 'node:net';
import { spawn } from 'node:child_process';
import { randomBytes, randomUUID, createHash, X509Certificate } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { chromium } from '@playwright/test';
import { SessionStore } from '../../../packages/web-session/session-store.ts';
import { protectArtifactDirectory, root } from '../../../scripts/lib/development-tls.mjs';
import { createFixturePki } from './ios-native-pki.mjs';
import { removeAdminArtifacts } from './admin-fixture-cleanup.mjs';
import { request } from './ios-native-fixture.mjs';

const suffix = randomUUID().replaceAll('-', ''), directory = join(root, '.artifacts/admin-mfa', suffix);
const key = randomBytes(32).toString('hex'), bearer = randomBytes(32).toString('hex'), subject = 'generated-' + randomUUID();
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
let api, web, next, browser, sessions, currentOrigin, origin, apiOrigin, issuer, ca, owner, nextEnv, nextPort;
let phase = 'owned-setup', check = 'setup', passed = 0, posts = 0, leaked = 0, diagnosticLeak = false, revoked = false, commitSignal;
const states = new Map(), receipts = new Map(), bodies = [], holds = new Set();
const cookie = '__Host-merchora-admin';
const state = name => { if (!states.has(name)) states.set(name, { sellerId: randomUUID(), caseId: randomUUID(), revision: '0', status: 'PendingVerification', mode: 'normal', ready: true }); return states.get(name); };
async function listen(server) { await new Promise((resolve, reject) => { server.once('error', reject); server.listen(0, '127.0.0.1', resolve); }); return server.address().port; }
async function port() { const server = net.createServer(); const value = await listen(server); await new Promise(resolve => server.close(resolve)); return value; }
async function stop(child) {
  if (!child || child.exitCode !== null || child.signalCode !== null) return;
  const exited = new Promise(resolve => child.once('exit', resolve));
  if (process.platform === 'win32') await new Promise((resolve, reject) => {
    const end = spawn('taskkill', ['/PID', String(child.pid), '/T', '/F'], { windowsHide: true, stdio: 'ignore' }); end.once('error', reject); end.once('exit', code => code === 0 || child.exitCode !== null ? resolve() : reject(Error('Owned tree cleanup failed.')));
  }); else child.kill();
  await Promise.race([exited, delay(3000)]);
  if (child.exitCode === null && child.signalCode === null) { child.kill('SIGKILL'); await Promise.race([exited, delay(3000)]); }
  if (child.exitCode === null && child.signalCode === null) throw Error('Owned cleanup failed.');
}
async function start(enabled = true) {
  await stop(next); nextPort = await port(); currentOrigin = 'http://127.0.0.1:' + nextPort;
  next = spawn(process.execPath, [join(root, 'apps/admin-web/node_modules/next/dist/bin/next'), 'start', join(root, 'apps/admin-web'), '--hostname', '127.0.0.1', '--port', String(nextPort)],
    { cwd: root, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'], env: { ...nextEnv, ADMIN_WEB_COMMANDS: enabled ? '1' : '0' } });
  for (const stream of [next.stdout, next.stderr]) {
    let buffer = ''; stream.on('data', chunk => { buffer = (buffer + chunk).slice(-65536);
      if ([key, bearer, subject].some(value => buffer.includes(value)) || /eyJ[A-Za-z0-9_-]+\.eyJ/.test(buffer)) diagnosticLeak = true; });
  }
  for (let i = 0; i < 120; i++) { try { if ((await request(origin + '/health', { ca, timeout: 1000 })).status === 200) return; } catch { /* Owned readiness. */ } await delay(100); }
  throw Error('Owned readiness failed.');
}
function newSession() {
  const now = Date.now(); return sessions.create('session', { accessToken: bearer, subject, issuer, client: 'fixture-admin-web', issuedAt: now,
    authenticatedAt: now, tokenExpires: now + 300000, startedAt: now, seenAt: now }, now + 300000);
}
const pass = () => { passed++; console.log('ADMIN_COMMAND_BFF_PASS: ' + phase); };
try {
  protectArtifactDirectory(directory); writeFileSync(join(directory, 'owner'), suffix, { mode: 0o600 });
  createFixturePki(directory, process.platform === 'win32' ? join(process.env.ProgramFiles || 'C:/Program Files', 'Git/usr/bin/openssl.exe') : 'openssl');
  ca = readFileSync(join(directory, 'ca.pem')); const tls = { key: readFileSync(join(directory, 'server.key')), cert: readFileSync(join(directory, 'server.pem')) };
  api = https.createServer(tls, async (incoming, response) => {
    const json = (status, value) => { if (!response.destroyed) response.writeHead(status, { 'content-type': 'application/json', 'cache-control': 'no-store' }).end(JSON.stringify(value)); };
    try {
      if (incoming.headers.host !== new URL(apiOrigin).host || incoming.headers.authorization !== 'Bearer ' + bearer) return json(401, { error: 'invalid_authentication' });
      if (revoked) return json(403, { error: 'access_denied' });
      const path = incoming.url.split('?')[0], match = /^\/api\/admin\/seller-verifications\/([a-f0-9-]{36})(?:\/(decision-context|decisions)(?:\/([a-f0-9-]{36}))?)?$/.exec(path);
      if (!match && incoming.method === 'GET' && path === '/api/admin/seller-verifications') return json(200, { items: [...states.values()].map(s => ({ sellerId: s.sellerId, caseId: s.caseId, businessName: 'Generated fixture', status: s.status, revision: Number(s.revision), createdAt: '2026-12-16T00:00:00Z' })), nextCursor: null });
      if (!match) return json(404, { error: 'case_unavailable' });
      const value = [...states.values()].find(s => s.sellerId === match[1]); if (!value) return json(404, { error: 'case_unavailable' });
      if (incoming.method === 'GET' && !match[2]) return json(200, { sellerId: value.sellerId, caseId: value.caseId, businessName: 'Generated fixture', status: value.status, revision: Number(value.revision), createdAt: '2026-12-16T00:00:00Z' });
      if (incoming.method === 'GET' && match[2] === 'decision-context') {
        const actions = value.status === 'PendingVerification' ? (value.ready ? ['Approve', 'Reject'] : ['Reject']) : value.status === 'Verified' ? ['Suspend'] : ['Reopen'];
        return json(200, { sellerId: value.sellerId, caseId: value.caseId, status: value.status, revision: value.revision,
          actions: actions.map(command => ({ command, reasonCodes: ['fixture_' + command.toLowerCase()] })) });
      }
      if (incoming.method === 'GET' && match[2] === 'decisions' && match[3]) {
        const result = receipts.get(match[3]); return result?.receipt.sellerId === value.sellerId ? json(200, { receipt: result.receipt }) : json(404, { error: 'case_unavailable' });
      }
      if (incoming.method !== 'POST' || match[2] !== 'decisions' || match[3]) return json(400, { error: 'invalid_decision' });
      const chunks = []; let size = 0; for await (const chunk of incoming) { size += chunk.length; if (size > 2048) return json(413, { error: 'request_too_large' }); chunks.push(chunk); }
      const body = JSON.parse(Buffer.concat(chunks)); posts++; bodies.push(structuredClone(body));
      assert.deepEqual(Object.keys(body).sort(), ['caseId', 'command', 'expectedRevision', 'operationId', 'reasonCode']);
      if (value.mode === 'before') { value.mode = 'normal'; return json(503, { error: 'decision_unavailable' }); }
      const fingerprint = JSON.stringify(body), existing = receipts.get(body.operationId);
      if (existing) return existing.fingerprint === fingerprint ? json(200, { receipt: existing.receipt, replayed: true }) : json(409, { error: 'operation_conflict' });
      if (body.expectedRevision !== value.revision || body.caseId !== value.caseId) return json(409, { error: 'decision_conflict' });
      const receipt = { eventId: randomUUID(), operationId: body.operationId, sellerId: value.sellerId, caseId: value.caseId,
        revision: (BigInt(value.revision) + 1n).toString(), decidedAt: new Date().toISOString().replace('Z', '000Z') };
      receipts.set(body.operationId, { receipt, fingerprint }); value.revision = receipt.revision; value.ready = false;
      value.status = { Approve: 'Verified', Reject: 'Rejected', Suspend: 'Suspended', Reopen: 'PendingVerification' }[body.command];
      if (value.mode === 'after') { value.mode = 'normal'; response.destroy(); return; }
      if (value.mode === 'hold') { holds.add(response); commitSignal?.(); return; }
      return json(200, { receipt, replayed: false });
    } catch { return json(503, { error: 'decision_unavailable' }); }
  });
  apiOrigin = 'https://localhost:' + await listen(api);
  web = https.createServer(tls, (incoming, response) => {
    if (incoming.headers.host !== new URL(origin).host || !currentOrigin) { response.writeHead(503).end(); return; }
    const upstream = http.request(currentOrigin + incoming.url, { method: incoming.method, headers: { ...incoming.headers, 'x-forwarded-proto': 'https' }, timeout: 15000 }, result => { response.writeHead(result.statusCode, result.headers); result.pipe(response); });
    upstream.on('error', () => { if (!response.headersSent) response.writeHead(502); response.end(); }); upstream.on('timeout', () => upstream.destroy()); incoming.on('aborted', () => upstream.destroy()); incoming.pipe(upstream);
  });
  origin = 'https://localhost:' + await listen(web); issuer = 'https://localhost:' + await port() + '/realms/merchora-mfa-admin-' + suffix;
  const path = join(directory, 'session.sqlite'); sessions = new SessionStore(path, key); owner = newSession();
  nextEnv = { ...process.env, NODE_ENV: 'production', NEXT_TELEMETRY_DISABLED: '1', NODE_EXTRA_CA_CERTS: join(directory, 'ca.pem'), ADMIN_WEB_ISOLATED_TESTING: '1',
    ADMIN_WEB_ORIGIN: origin, ADMIN_API_ORIGIN: apiOrigin, ADMIN_OIDC_ISSUER: issuer, ADMIN_OIDC_CLIENT_ID: 'fixture-admin-web', ADMIN_OIDC_CLIENT_SECRET: randomBytes(32).toString('hex'),
    ADMIN_SESSION_KEY: key, ADMIN_SESSION_DATABASE: path, ADMIN_COMMAND_FIXTURE_ID: suffix };
  const spki = createHash('sha256').update(new X509Certificate(tls.cert).publicKey.export({ type: 'spki', format: 'der' })).digest('base64');
  browser = await chromium.launch({ headless: true, args: [`--ignore-certificate-errors-spki-list=${spki}`, '--host-resolver-rules=MAP localhost 127.0.0.1'] });
  const context = await browser.newContext(), page = await context.newPage(); page.setDefaultTimeout(10000);
  page.on('response', result => { if (result.request().method() === 'POST' && new URL(result.url()).origin === origin) console.log('ADMIN_COMMAND_BFF_POST_STATUS: ' + result.status()); });
  context.on('request', incoming => { if (new URL(incoming.url()).origin === apiOrigin || incoming.headers().authorization) leaked++; });
  const setOwner = async handle => { owner = handle; await context.addCookies([{ name: cookie, value: owner, url: origin, httpOnly: true, secure: true, sameSite: 'Lax' }]); };
  await setOwner(owner);
  const raw = (url, method = 'GET', data, source = origin) => request(origin + url, { ca, method, body: data, headers: { cookie: cookie + '=' + owner,
    ...(method === 'POST' ? { origin: source, 'content-type': 'application/x-www-form-urlencoded' } : {}) } });
  const noSecrets = async () => { const html = await page.content(); for (const value of [bearer, subject, key, 'private-admin-marker']) assert.equal(html.includes(value), false);
    assert.equal(await page.evaluate(() => Object.keys(localStorage).length + Object.keys(sessionStorage).length), 0); assert.equal(await page.evaluate(() => document.cookie.includes('__Host-merchora-admin')), false); };
  const prepare = async name => { check = 'prepare-options'; const item = state(name); await page.goto(origin + '/reviews/' + item.sellerId + '/decision');
    check = 'prepare-select'; await page.getByLabel('Reason for approve', { exact: true }).selectOption('fixture_approve'); check = 'prepare-submit'; await page.getByRole('button', { name: 'Prepare approve', exact: true }).click();
    check = 'prepare-result'; await page.getByRole('heading', { name: 'Confirm this decision', exact: true }).waitFor(); return { item, url: page.url(), id: new URL(page.url()).pathname.split('/').at(-1), operation: await page.locator('.reference').first().innerText() }; };
  const confirm = async () => { await page.locator('form[action$="/confirm"] input[type="checkbox"]').check(); await page.getByRole('button', { name: 'Confirm decision', exact: true }).click(); };

  phase = 'default-off-and-explicit-gate'; await start(false); const initial = state('success');
  assert.equal((await raw('/reviews/' + initial.sellerId + '/decision')).status, 404);
  assert.equal((await raw('/reviews/' + initial.sellerId + '/decisions/prepare', 'POST', '_csrf=forged')).status, 404);
  assert.equal(posts, 0); await start(); pass();

  phase = 'prepare-csrf-and-one-confirmed-send';
  check = 'options';
  await page.goto(origin + '/reviews/' + initial.sellerId + '/decision');
  const csrf = await page.locator('form[action$="/prepare"] input[name="_csrf"]').first().inputValue();
  check = 'csrf-rejection';
  for (const [source, data] of [['https://unrelated.invalid', '_csrf=' + csrf + '&command=Approve&reasonCode=fixture_approve'], [origin, '_csrf=forged&command=Approve&reasonCode=fixture_approve'],
    [origin, '_csrf=' + csrf + '&command=Approve&reasonCode=fixture_approve&actor=forged'], [origin, '_csrf=' + csrf + '&_csrf=' + csrf + '&command=Approve&reasonCode=fixture_approve']]) assert.equal((await raw('/reviews/' + initial.sellerId + '/decisions/prepare', 'POST', data, source)).status, 403);
  assert.equal((await raw('/reviews/' + state('csrf-target').sellerId + '/decisions/prepare', 'POST', '_csrf=' + csrf + '&command=Approve&reasonCode=fixture_approve')).status, 403);
  assert.ok(sessions.get(owner, 'session')); const prepared = await prepare('success'); check = 'private-view'; assert.equal(posts, 0); await noSecrets();
  const confirmCsrf = await page.locator('form[action$="/confirm"] input[name="_csrf"]').inputValue();
  const form = new URLSearchParams({ _csrf: confirmCsrf, _intent: prepared.id, _confirm: 'confirm' }).toString();
  assert.equal((await raw('/reviews/' + initial.sellerId + '/decisions/check', 'POST', new URLSearchParams({ _csrf: confirmCsrf, _intent: prepared.id }).toString())).status, 403);
  check = 'concurrent-confirm'; const confirmed = await Promise.all([raw('/reviews/' + initial.sellerId + '/decisions/confirm', 'POST', form), raw('/reviews/' + initial.sellerId + '/decisions/confirm', 'POST', form)]);
  assert.ok(confirmed.every(result => result.status === 303)); await page.goto(prepared.url); await page.getByRole('heading', { name: 'Recorded operation', exact: true }).waitFor();
  await page.reload(); assert.equal(posts, 1); assert.equal(receipts.size, 1); await noSecrets(); pass();

  phase = 'lost-response-and-explicit-receipt'; const lost = await prepare('lost'); lost.item.mode = 'after'; await confirm();
  await page.getByRole('heading', { name: 'Outcome not yet confirmed', exact: true }).waitFor(); const lostPosts = posts; await page.reload(); assert.equal(posts, lostPosts);
  await page.getByRole('button', { name: 'Check recorded result', exact: true }).click(); await page.getByRole('heading', { name: 'Recorded operation', exact: true }).waitFor();
  assert.equal(posts, lostPosts); pass();

  phase = 'missing-receipt-and-deliberate-exact-retry'; const retry = await prepare('retry'); retry.item.mode = 'before'; await confirm();
  await page.getByRole('heading', { name: 'Outcome not yet confirmed', exact: true }).waitFor();
  await page.getByRole('button', { name: 'Check recorded result', exact: true }).click(); await page.getByText('No receipt is visible now.', { exact: false }).waitFor();
  const beforeRetry = posts; await page.locator('form[action$="/retry"] input[type="checkbox"]').check(); await page.getByRole('button', { name: 'Retry same decision', exact: true }).click();
  await page.getByRole('heading', { name: 'Recorded operation', exact: true }).waitFor(); assert.equal(posts, beforeRetry + 1);
  assert.deepEqual(bodies.filter(body => body.operationId === retry.operation)[0], bodies.filter(body => body.operationId === retry.operation)[1]); pass();

  phase = 'stale-comparison-and-deliberate-discard'; const stale = await prepare('stale'); stale.item.revision = '1'; const beforeConflict = posts;
  await confirm(); await page.getByRole('heading', { name: 'Review this draft', exact: true }).waitFor(); assert.equal(posts, beforeConflict);
  assert.equal(await page.locator('dd').filter({ hasText: /^0$/ }).count(), 1);
  await page.locator('form[action$="/cancel"] input[type="checkbox"]').check(); await page.getByRole('button', { name: 'Discard local draft', exact: true }).click();
  await page.getByRole('heading', { name: 'Decision options', exact: true }).waitFor(); pass();

  phase = 'process-loss-preserves-unknown-outcome'; const restart = await prepare('restart'); restart.item.mode = 'hold';
  const committed = new Promise(resolve => { commitSignal = resolve; });
  await page.locator('form[action$="/confirm"] input[type="checkbox"]').check(); const navigation = page.getByRole('button', { name: 'Confirm decision', exact: true }).click().catch(() => {});
  await Promise.race([committed, delay(10000).then(() => { throw Error('Owned commit deadline.'); })]); await stop(next); for (const response of holds) response.destroy(); holds.clear(); await navigation;
  const afterRestart = posts; await start(); await page.goto(restart.url); await page.getByRole('heading', { name: 'Outcome not yet confirmed', exact: true }).waitFor(); assert.equal(posts, afterRestart);
  await page.getByRole('button', { name: 'Check recorded result', exact: true }).click(); await page.getByRole('heading', { name: 'Recorded operation', exact: true }).waitFor(); assert.equal(posts, afterRestart); pass();

  phase = 'session-isolation-logout-and-known-reference'; const scoped = await prepare('scoped'); const scopedCsrf = await page.locator('form[action$="/confirm"] input[name="_csrf"]').inputValue(); const originalOwner = owner; const parallelOwner = newSession(); await setOwner(parallelOwner);
  assert.equal((await raw('/reviews/' + scoped.item.sellerId + '/decisions/confirm', 'POST', new URLSearchParams({ _csrf: scopedCsrf, _intent: scoped.id, _confirm: 'confirm' }).toString())).status, 403);
  assert.ok(sessions.get(parallelOwner, 'session'));
  await page.goto(scoped.url); await page.getByRole('heading', { name: 'Decision draft is unavailable.', exact: true }).waitFor(); assert.equal((await page.content()).includes(scoped.operation), false);
  await setOwner(originalOwner); await page.goto(scoped.url); await page.getByRole('heading', { name: 'Confirm this decision', exact: true }).waitFor();
  await page.goto(origin + '/reviews'); const logout = await page.locator('input[name="_csrf"]').inputValue();
  assert.equal((await raw('/auth/logout', 'POST', '_csrf=' + logout)).status, 303); assert.equal(sessions.get(originalOwner, 'session'), null);
  await setOwner(newSession()); await page.goto(origin + '/reviews/' + lost.item.sellerId + '/decision');
  await page.getByLabel('Operation reference', { exact: true }).fill(lost.operation); const beforeReadback = posts; await page.getByRole('button', { name: 'Find recorded result', exact: true }).click();
  await page.getByRole('heading', { name: 'Recorded operation', exact: true }).waitFor(); assert.equal(await page.getByRole('button', { name: 'Confirm decision', exact: true }).count(), 0); assert.equal(posts, beforeReadback); pass();

  phase = 'revocation-privacy-and-responsive-ui'; const revokedDraft = await prepare('revoked'); await page.setViewportSize({ width: 390, height: 844 });
  assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), true); await noSecrets(); revoked = true;
  const revokedOwner = owner; await page.reload(); await page.waitForURL(url => url.origin === origin && url.pathname === '/');
  assert.equal(sessions.get(revokedOwner, 'session'), null); assert.equal((await context.cookies(origin)).some(value => value.name === cookie), false);
  assert.equal(leaked, 0); assert.equal(diagnosticLeak, false); assert.equal(receipts.size, 4); assert.equal(bodies.filter(body => body.operationId === revokedDraft.operation).length, 0); pass();
  assert.equal(passed, 8); console.log('Production Admin BFF command workflow with controlled API: 8 passed.');
  await context.close();
} catch (error) { console.error('ADMIN_COMMAND_BFF_FAILED: ' + phase); console.error('ADMIN_COMMAND_BFF_CHECK: ' + check);
  console.error('ADMIN_COMMAND_BFF_FAILURE: ' + (error?.code === 'ERR_ASSERTION' ? 'assertion' : error?.name === 'TimeoutError' ? 'browser-timeout' : 'owned-operation')); process.exitCode = 1; }
finally {
  for (const action of [() => stop(next), () => browser?.close(), async () => { sessions?.close(); },
    ...[api, web].filter(Boolean).map(server => async () => { server.closeAllConnections(); await new Promise(resolve => server.close(resolve)); }),
    async () => removeAdminArtifacts(root, directory, suffix)]) {
    try { await action(); } catch { console.error('ADMIN_COMMAND_BFF_CLEANUP_FAILED'); process.exitCode = 1; }
  }
}
