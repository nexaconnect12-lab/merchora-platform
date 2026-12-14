// Isolated desktop-CDP check of the fixture companion, not native/browser PKCE evidence.
import { chromium } from '@playwright/test';
import { createServer } from 'node:http';
import { createServer as createSocketServer } from 'node:net';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { randomBytes } from 'node:crypto';
import assert from 'node:assert/strict';

const password = randomBytes(32).toString('hex');
let browser, child, posted = 0, loggedOut = 0, invalidPost = false;
let expectedUsername = 'mobile-owner';
const server = createServer(async (request, response) => {
  try {
    const url = new URL(request.url, 'http://127.0.0.1');
    if (request.method === 'POST') {
      let body = '';
      for await (const chunk of request) { body += chunk; if (body.length > 2000) throw Error(); }
      if (url.pathname.endsWith('/authenticate')) {
        ++posted;
        const form = new URLSearchParams(body);
        invalidPost ||= form.get('username') !== expectedUsername || form.get('password') !== password;
        // Hold the real navigation pending across multiple companion polls.
        // A single authorization must never resubmit credentials during this wait.
        await new Promise(resolve => setTimeout(resolve, 900));
        response.writeHead(303, { location: '/realms/check/protocol/openid-connect/logout?' + new URLSearchParams({
          client_id: 'merchora-seller-mobile', post_logout_redirect_uri: 'dev.merchora.seller:/logout',
        }) }); response.end(); return;
      }
      ++loggedOut; response.end('Done'); return;
    }
    response.setHeader('content-type', 'text/html');
    if (url.pathname.endsWith('/logout')) {
      response.end('<form method="post" action="/realms/check/login-actions/logout"><button id="kc-logout">Log out</button></form>');
    } else {
      response.end('<form method="post" action="/realms/check/login-actions/authenticate"><input id="username" name="username"><input id="password" name="password" type="password"><button id="kc-login">Sign in</button></form>');
    }
  } catch { response.statusCode = 500; response.end('Fixture failure'); }
});
try {
  server.listen(0, '127.0.0.1'); await once(server, 'listening');
  const issuer = `http://127.0.0.1:${server.address().port}/realms/check`;
  const reservation = createSocketServer().listen(0, '127.0.0.1');
  await once(reservation, 'listening'); const debugPort = reservation.address().port;
  await new Promise(resolve => reservation.close(resolve));
  browser = await chromium.launch({ headless: true, args: [`--remote-debugging-port=${debugPort}`] });
  const context = await browser.newContext(); const page = await context.newPage();
  const requestUrl = nonce => issuer + '/protocol/openid-connect/auth?' + new URLSearchParams({
    client_id: 'merchora-seller-mobile', redirect_uri: 'dev.merchora.seller:/oauthredirect',
    code_challenge_method: 'S256', code_challenge: 'fixture-challenge', state: 'fixture-state', ...(nonce ? { nonce } : {}),
  });
  async function companion(scenario = 'discovery') {
    child = spawn(process.execPath, ['tests/mobile-browser.mjs'], { cwd: process.cwd(), windowsHide: true,
      env: { ...process.env, MERCHORA_MOBILE_ISSUER: issuer, MERCHORA_MOBILE_PASSWORD: password,
        MERCHORA_MOBILE_CDP_PORT: `${debugPort}`, MERCHORA_MOBILE_SCENARIO: scenario }, stdio: ['ignore', 'pipe', 'pipe'] });
    let output = ''; child.stdout.on('data', chunk => { output += chunk; });
    child.stderr.resume();
    const [code] = await Promise.race([once(child, 'exit'), new Promise((_, reject) => {
      const timer = setTimeout(() => reject(Error('Companion timeout')), 15000); timer.unref();
    })]);
    return { code, output };
  }
  await page.goto(requestUrl('fixture-nonce'));
  const valid = await companion();
  assert.equal(valid.code, 0); assert.equal(posted, 1); assert.equal(loggedOut, 1); assert.equal(invalidPost, false);
  assert.ok(valid.output.includes('credentials-submitted') && valid.output.includes('logout-submitted'));
  assert.equal(valid.output.split('\n').filter(line => line === 'MOBILE_BROWSER_PHASE: credentials-submitted').length, 1);
  assert.equal(valid.output.split('\n').filter(line => line === 'MOBILE_BROWSER_PHASE: logout-submitted').length, 1);
  await page.goto(requestUrl());
  const invalid = await companion();
  assert.equal(invalid.code, 1); assert.ok(invalid.output.includes('request-nonce-invalid'));
  assert.equal(posted, 1); // No credential-bearing POST after failed request validation.
  expectedUsername = 'mobile-setup';
  await page.goto(requestUrl('fixture-nonce'));
  const setup = await companion('setup');
  assert.equal(setup.code, 0);
  assert.equal(setup.output.split('\n').filter(line => line === 'MOBILE_BROWSER_PHASE: credentials-submitted').length, 1);
  assert.equal(setup.output.split('\n').filter(line => line === 'MOBILE_BROWSER_PHASE: logout-submitted').length, 1);
  assert.equal(posted, 2); assert.equal(loggedOut, 2); assert.equal(invalidPost, false);
  await page.goto(requestUrl('fixture-nonce'));
  assert.equal((await companion('unreviewed')).code, 1);
  assert.equal(posted, 2);
  console.log('Mobile browser companion checks passed: both fixture identities, DOM login/logout, nonce and scenario denial.');
} catch {
  console.error('Mobile browser companion checks failed; raw browser/credential diagnostics suppressed.');
  process.exitCode = 1;
} finally {
  if (child && child.exitCode === null) child.kill();
  await browser?.close();
  server.closeAllConnections(); await new Promise(resolve => server.close(resolve));
}
