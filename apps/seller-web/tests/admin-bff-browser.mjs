// Owned, disposable Admin BFF/Kestrel/YARP browser fixture. Never uses shared services.
import http from 'node:http';
import https from 'node:https';
import net from 'node:net';
import { spawn } from 'node:child_process';
import { createInterface } from 'node:readline';
import { randomBytes } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { DatabaseSync } from 'node:sqlite';
import assert from 'node:assert/strict';
import { root } from '../../../scripts/lib/development-tls.mjs';
import { request } from './ios-native-fixture.mjs';
import { totp } from './admin-mfa-contract.mjs';

const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
const cookieName = '__Host-merchora-admin';
async function listen(server) { await new Promise((res, rej) => { server.once('error', rej); server.listen(0, '127.0.0.1', res); }); return server.address().port; }
async function freePort() { const server = net.createServer(); const port = await listen(server); await new Promise(res => server.close(res)); return port; }
async function stop(child) {
  if (!child || child.exitCode !== null) return;
  child.kill(); await Promise.race([new Promise(res => child.once('exit', res)), delay(3000)]);
  if (child.exitCode === null) child.kill('SIGKILL');
}
function child(command, args, env) {
  const owned = spawn(command, args, { cwd: root, env, windowsHide: true, stdio: ['pipe', 'pipe', 'pipe'] });
  for (const pipe of [owned.stdout, owned.stderr]) {
    let buffer = ''; pipe.on('data', data => { buffer = (buffer + String(data)).slice(-8192); const lines = buffer.split(/\r?\n/); buffer = lines.pop();
      for (const line of lines) if (/^ADMIN_AUTH_(LOGIN_FAILURE: (identity|csrf|origin|challenge|form)|CALLBACK_FAILURE: (transaction|exchange|profile|current-access|session))$/.test(line)) console.log(line); });
  }
  owned.spawnEnv = env; owned.on('error', () => {}); return owned;
}

export async function prepareAdminBff(directory) {
  const tls = { key: readFileSync(join(directory, 'server.key')), cert: readFileSync(join(directory, 'server.pem')), minVersion: 'TLSv1.2' };
  let nextOrigin, gatewayOrigin, outage = false, apiRequests = 0, forbidden = 0;
  function proxy(kind) {
    return https.createServer(tls, (incoming, response) => {
      const host = `localhost:${response.socket.localPort}`;
      if (incoming.headers.host !== host) { response.writeHead(404).end(); return; }
      if (kind === 'api') {
        apiRequests++;
        if (incoming.method !== 'GET' || !/^\/api\/admin\/seller-verifications(\?|\/[a-f0-9-]+$|$)/.test(incoming.url) ||
            !incoming.headers.authorization?.startsWith('Bearer ')) { forbidden++; response.writeHead(403).end(); return; }
        if (outage) { response.writeHead(503).end(); return; }
      }
      const destination = kind === 'web' ? nextOrigin : gatewayOrigin;
      if (!destination) { response.writeHead(503).end(); return; }
      const headers = { ...incoming.headers, host: kind === 'web' ? host : new URL(destination).host,
        'x-forwarded-host': host, 'x-forwarded-proto': 'https' };
      delete headers.forwarded;
      const upstream = http.request(destination + incoming.url, { method: incoming.method, headers, timeout: 15000 }, result => {
        response.writeHead(result.statusCode, { ...result.headers, 'cache-control': 'no-store' }); result.pipe(response);
      });
      incoming.on('aborted', () => upstream.destroy()); upstream.on('timeout', () => upstream.destroy());
      upstream.on('error', () => { if (!response.headersSent) response.writeHead(502); response.end(); }); incoming.pipe(upstream);
    });
  }
  const web = proxy('web'), api = proxy('api');
  const origin = `https://localhost:${await listen(web)}`, apiOrigin = `https://localhost:${await listen(api)}`;
  let apiHost, gateway, next, lines, pending = [], waiters = [], hostEnded = false;
  async function receive() {
    if (pending.length) return pending.shift();
    if (hostEnded) throw Error('Owned API host ended.');
    return await new Promise((res, rej) => {
      const timer = setTimeout(() => rej(Error('Owned host deadline.')), 15000);
      waiters.push(value => { clearTimeout(timer); res(value); });
    });
  }
  const control = async command => { apiHost.stdin.write(JSON.stringify({ command }) + '\n'); const response = await receive(); assert.equal(response.kind, 'ok'); };
  async function ready(url, ca) {
    for (let i = 0; i < 120; i++) {
      try { if ((await request(url, { ca, timeout: 1000 })).status === 200) return; } catch { /* Startup only. */ }
      await delay(100);
    }
    throw Error('Owned service readiness deadline.');
  }
  const sessionDatabase = join(directory, 'admin-session.sqlite');
  return {
    origin,
    async run({ browser, issuer, publicIssuer, client, subject, secret, password, seed, ca, report }) {
      let phase = 'start-owned-network-stack', check = 'setup'; const pass = name => { report(name); };
      try {
        apiHost = spawn('dotnet', [join(root, 'tests/Merchora.AdminReadGate/bin/Release/net10.0/Merchora.AdminReadGate.dll'), '--serve'],
          { cwd: root, windowsHide: true, stdio: ['pipe', 'pipe', 'ignore'] });
        apiHost.once('error', () => { hostEnded = true; }); apiHost.once('exit', () => { hostEnded = true; });
        lines = createInterface({ input: apiHost.stdout });
        lines.on('line', line => {
          // Values stay inside this driver; no IDs/private framework output are forwarded.
          try { const value = JSON.parse(line); const waiter = waiters.shift(); if (waiter) waiter(value); else pending.push(value); } catch { /* Suppress private diagnostics. */ }
        });
        apiHost.stdin.write(JSON.stringify({ issuer, publicIssuer, client, subject, ca: ca.toString('base64') }) + '\n');
        const host = await receive(); assert.equal(host.kind, 'ready'); const address = new URL(host.origin);
        assert.equal(address.protocol, 'http:'); assert.ok(['127.0.0.1', 'localhost'].includes(address.hostname)); assert.ok(Number(address.port) > 1024);
        const gatewayPort = await freePort(); gatewayOrigin = `http://127.0.0.1:${gatewayPort}`;
        gateway = child('dotnet', [join(root, 'services/api-gateway/Merchora.Gateway/bin/Release/net10.0/Merchora.Gateway.dll')], { ...process.env,
          ASPNETCORE_URLS: gatewayOrigin, ReverseProxy__Clusters__platform__Destinations__local__Address: host.origin,
          ReverseProxy__Routes__platform__ClusterId: 'platform', ReverseProxy__Routes__platform__Match__Path: '/api/{**catch-all}',
          Logging__LogLevel__Default: 'None' });
        await ready(gatewayOrigin + '/health/live');
        const webPort = await freePort(); nextOrigin = `http://127.0.0.1:${webPort}`;
        next = child(process.execPath, [join(root, 'apps/admin-web/node_modules/next/dist/bin/next'), 'start', join(root, 'apps/admin-web'),
          '--hostname', '127.0.0.1', '--port', String(webPort)], { ...process.env, NODE_ENV: 'production', NEXT_TELEMETRY_DISABLED: '1',
          NODE_EXTRA_CA_CERTS: join(directory, 'ca.pem'), ADMIN_WEB_ISOLATED_TESTING: '1', ADMIN_WEB_ORIGIN: origin, ADMIN_API_ORIGIN: apiOrigin,
          ADMIN_OIDC_ISSUER: issuer, ADMIN_OIDC_CLIENT_ID: client, ADMIN_OIDC_CLIENT_SECRET: secret, ADMIN_SESSION_KEY: randomBytes(32).toString('hex'),
          ADMIN_SESSION_DATABASE: sessionDatabase, ADMIN_TEST_PAGE_SIZE: '2' });
        await ready(origin + '/health', ca); pass(phase);

        const context = await browser.newContext({ viewport: { width: 1280, height: 900 } }), page = await context.newPage(); page.setDefaultTimeout(15000);
        async function browserRequest(url, options = {}) {
          assert.equal(new URL(url).origin, origin);
          const cookies = await context.cookies(url), headers = { cookie: cookies.map(c => c.name + '=' + c.value).join('; '), ...options.headers };
          const response = await request(url, { ca, method: options.method ?? 'GET', headers, body: options.data });
          for (const raw of response.headers['set-cookie'] ?? []) {
            const parts = raw.split(';').map(s => s.trim()), split = parts[0].indexOf('='), name = parts[0].slice(0, split), value = parts[0].slice(split + 1);
            if (!name.startsWith('__Host-merchora-admin')) continue;
            const age = parts.find(p => /^max-age=/i.test(p));
            if (age && Number(age.split('=')[1]) <= 0) await context.clearCookies({ name });
            else await context.addCookies([{ name, value, url: origin, secure: true, httpOnly: true, sameSite: 'Lax',
              ...(age ? { expires: Date.now() / 1000 + Number(age.split('=')[1]) } : {}) }]);
          }
          return { status: () => response.status };
        }
        const requests = { get: (url, options) => browserRequest(url, options), post: (url, options) => browserRequest(url, { ...options, method: 'POST' }) };
        let leakedRequest = 0, lastCallback;
        context.on('request', req => {
          const url = new URL(req.url()); if (url.origin === apiOrigin || req.headers().authorization) leakedRequest++;
          if (url.origin === origin && url.pathname === '/auth/callback') lastCallback = url.href;
        });
        page.on('response', response => {
          const url = new URL(response.url()); if (url.origin === origin && url.pathname === '/auth/login') console.log('ADMIN_BFF_LOGIN_STATUS: ' + response.status());
        });
        page.on('console', message => { if (message.type() === 'error' && /Content Security Policy/.test(message.text())) console.log('ADMIN_BFF_CSP_BLOCK'); });
        const noSecrets = async () => {
          check = 'private-html';
          const html = await page.content(); assert.equal(/eyJ[A-Za-z0-9_-]+\.eyJ/.test(html), false);
          for (const value of ['private-admin-policy', 'private-admin-marker', secret, seed, password, subject]) assert.equal(html.includes(value), false);
          check = 'browser-storage'; assert.equal(await page.evaluate(() => Object.keys(localStorage).length + Object.keys(sessionStorage).length), 0);
          check = 'http-only';
          assert.equal(await page.evaluate(() => document.cookie.includes('__Host-merchora-admin')), false);
        };
        async function login() {
          check = 'login-start';
          await delay(30000 - Date.now() % 30000 + 120); // A fresh reusable-window control, before the new login starts.
          await page.goto(origin + '/'); await page.getByRole('button', { name: 'Sign in with MFA', exact: true }).click();
          check = 'login-password';
          await page.locator('#username').fill('reviewer'); await page.locator('#password').fill(password); await page.locator('#kc-login').click();
          check = 'login-otp';
          await page.locator('#otp').fill(totp(seed)); await page.locator('#kc-login').click();
          check = 'login-return';
          await page.waitForURL(url => url.origin === origin && url.pathname === '/reviews'); await page.getByRole('heading', { name: 'Verification cases', exact: true }).waitFor();
        }
        phase = 'anonymous-and-session-csrf';
        check = 'anonymous-redirect';
        await page.goto(origin + '/reviews'); await page.waitForURL(url => url.origin === origin && url.pathname === '/');
        check = 'method-denial';
        assert.equal((await requests.get(origin + '/auth/login')).status(), 405);
        check = 'csrf-form';
        const token = await page.locator('input[name="_csrf"]').inputValue();
        check = 'csrf-denial';
        for (const [source, data] of [['https://evil.invalid', '_csrf=' + token], [origin, '_csrf=forged'], [origin, '_csrf=' + token + '&_csrf=duplicate']])
          assert.equal((await requests.post(origin + '/auth/login', { headers: { origin: source, 'content-type': 'application/x-www-form-urlencoded' }, data })).status(), 403);
        await noSecrets(); pass(phase);

        phase = 'invalid-callback';
        await requests.post(origin + '/auth/login', { headers: { origin, 'content-type': 'application/x-www-form-urlencoded' }, data: '_csrf=' + token });
        await page.goto(origin + '/auth/callback?state=wrong&iss=' + encodeURIComponent(issuer) + '&code=invalid');
        assert.equal(new URL(page.url()).searchParams.get('signin'), 'failed');
        assert.equal((await context.cookies(origin)).some(cookie => cookie.name === cookieName), false); pass(phase);

        phase = 'real-bff-mfa-and-private-queue';
        await login(); const session = (await context.cookies(origin)).find(cookie => cookie.name === cookieName);
        assert.ok(session?.secure && session.httpOnly && session.sameSite === 'Lax' && /^[A-Za-z0-9_-]{43}$/.test(session.value));
        assert.equal(await page.locator('.case-card').count(), 2); await noSecrets();
        assert.equal((await requests.get(lastCallback)).status(), 303); await page.goto(origin + '/reviews');
        const logoutCsrf = await page.locator('input[name="_csrf"]').inputValue();
        assert.equal((await requests.post(origin + '/auth/logout', { headers: { origin, 'content-type': 'application/x-www-form-urlencoded' }, data: '_csrf=wrong' })).status(), 403);
        assert.equal((await requests.get(origin + '/auth/logout')).status(), 405); pass(phase);

        phase = 'pagination-detail-conflict-and-escaping';
        await page.getByRole('link', { name: 'More cases →', exact: true }).click(); assert.equal(await page.locator('.case-card').count(), 1);
        await page.getByRole('link', { name: 'Back to first page', exact: true }).click();
        await page.goto(origin + '/reviews/' + host.visible[0]); await page.getByRole('heading', { name: '<img src=x onerror=alert(1)>', exact: true }).waitFor();
        assert.equal(await page.locator('img').count(), 0); await noSecrets();
        for (const id of [host.hidden[0], host.hidden[1], host.hidden[2], host.hidden[3]]) {
          await page.goto(origin + '/reviews/' + id); await page.getByRole('heading', { name: 'Case unavailable.', exact: true }).waitFor();
        }
        await page.goto(origin + '/reviews?after=invalid'); await page.getByRole('heading', { name: 'Start a fresh view.', exact: true }).waitFor(); pass(phase);

        phase = 'responsive-ui-and-outage';
        await page.goto(origin + '/reviews'); await page.setViewportSize({ width: 390, height: 844 });
        assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), true);
        outage = true; await page.reload(); await page.getByRole('heading', { name: 'Review data is temporarily unavailable.', exact: true }).waitFor();
        assert.equal(await page.locator('.case-card').count(), 0); outage = false;
        await page.getByRole('link', { name: 'Try again', exact: true }).click(); assert.equal(await page.locator('.case-card').count(), 2); pass(phase);

        phase = 'server-restart-and-revocation';
        await stop(next);
        // Restart the same process configuration: encrypted sessions must survive without rotating the key.
        // The restart env is supplied below from the first process spawn.
        next = child(process.execPath, [join(root, 'apps/admin-web/node_modules/next/dist/bin/next'), 'start', join(root, 'apps/admin-web'), '--hostname', '127.0.0.1', '--port', String(webPort)], next.spawnEnv);
        await ready(origin + '/health', ca); await page.reload(); assert.equal(await page.locator('.case-card').count(), 2);
        await control('revoke'); await page.reload(); await page.waitForURL(url => url.origin === origin && url.pathname === '/');
        assert.equal((await context.cookies(origin)).some(cookie => cookie.name === cookieName), false);
        assert.equal((await requests.get(origin + '/reviews', { headers: { cookie: cookieName + '=' + session.value } })).status(), 307);
        await control('restore'); pass(phase);

        phase = 'expired-session-and-explicit-renewal';
        await login(); const prior = (await context.cookies(origin)).find(cookie => cookie.name === cookieName).value;
        const database = new DatabaseSync(sessionDatabase); database.exec("UPDATE records SET expires=0 WHERE kind='session'"); database.close();
        await page.reload(); await page.waitForURL(url => url.origin === origin && url.pathname === '/');
        await login(); const renewed = (await context.cookies(origin)).find(cookie => cookie.name === cookieName).value; assert.notEqual(renewed, prior);
        await noSecrets(); pass(phase);

        phase = 'protected-local-provider-logout';
        await page.getByRole('button', { name: 'Sign out', exact: true }).click(); await page.locator('#kc-logout').click();
        await page.waitForURL(url => url.origin === origin && url.searchParams.get('signedout') === '1');
        assert.equal((await context.cookies(origin)).some(cookie => cookie.name === cookieName), false);
        assert.equal((await requests.get(origin + '/reviews', { headers: { cookie: cookieName + '=' + renewed } })).status(), 307);
        assert.equal(leakedRequest, 0); assert.equal(forbidden, 0); assert.ok(apiRequests >= 10); await control('verify'); pass(phase);
        await context.close();
      } catch (error) { throw Object.assign(Error('ADMIN_BFF_PHASE: ' + phase), { bffCheck: check,
        bffFailure: error?.code === 'ERR_ASSERTION' ? 'assertion' : error?.name === 'TimeoutError' ? 'browser-timeout' : 'owned-operation' }); }
    },
    async close() {
      await stop(next); await stop(gateway);
      if (apiHost && apiHost.exitCode === null) { apiHost.stdin.end('{"command":"stop"}\n'); await Promise.race([new Promise(res => apiHost.once('exit', res)), delay(3000)]); await stop(apiHost); }
      lines?.close();
      for (const server of [web, api]) { server.closeAllConnections(); await new Promise(res => server.close(res)); }
    }
  };
}
