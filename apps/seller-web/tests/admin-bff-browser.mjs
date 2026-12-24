// Owned, disposable Admin BFF/Kestrel/YARP browser fixture. Never uses shared services.
import http from 'node:http';
import https from 'node:https';
import net from 'node:net';
import { spawn } from 'node:child_process';
import { createInterface } from 'node:readline';
import { randomBytes, createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { DatabaseSync } from 'node:sqlite';
import assert from 'node:assert/strict';
import { root } from '../../../scripts/lib/development-tls.mjs';
import { request } from './ios-native-fixture.mjs';
import { totp } from './admin-mfa-contract.mjs';
import { startAdminPostgres } from './admin-postgres-fixture.mjs';
import { createLocalJWKSet, jwtVerify, decodeProtectedHeader } from 'jose';
import { runCommandBrowser, commandEdgeAllows } from './admin-command-browser.mjs';

const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
const cookieName = '__Host-merchora-admin';
async function listen(server) { await new Promise((res, rej) => { server.once('error', rej); server.listen(0, '127.0.0.1', res); }); return server.address().port; }
async function freePort() { const server = net.createServer(); const port = await listen(server); await new Promise(res => server.close(res)); return port; }
async function stop(child) {
  if (!child || child.exitCode !== null || child.signalCode !== null) return;
  if (process.platform === 'win32') {
    // This PID was spawned by this driver. Stop its owned process tree, including Next workers.
    await new Promise((resolve, reject) => {
      const end = spawn('taskkill', ['/PID', String(child.pid), '/T', '/F'], { windowsHide: true, stdio: 'ignore' });
      end.once('error', reject); end.once('exit', code => code === 0 || child.exitCode !== null ? resolve() : reject(Error('Owned tree cleanup failed.')));
    });
  } else child.kill();
  await Promise.race([new Promise(res => child.once('exit', res)), delay(3000)]);
  if (child.exitCode === null && child.signalCode === null) {
    child.kill('SIGKILL'); await Promise.race([new Promise(res => child.once('exit', res)), delay(3000)]);
    if (child.exitCode === null && child.signalCode === null) throw Error('Owned process cleanup failed.');
  }
}
function child(command, args, env, audit = () => {}) {
  const owned = spawn(command, args, { cwd: root, env, windowsHide: true, stdio: ['pipe', 'pipe', 'pipe'] });
  for (const pipe of [owned.stdout, owned.stderr]) {
    let buffer = ''; pipe.on('data', data => { audit(data); buffer = (buffer + String(data)).slice(-8192); const lines = buffer.split(/\r?\n/); buffer = lines.pop();
      for (const line of lines) if (/^ADMIN_AUTH_(LOGIN_FAILURE: (identity|csrf|origin|challenge|form)|CALLBACK_FAILURE: (transaction|exchange|profile|current-access|session))$/.test(line)) console.log(line); });
  }
  owned.spawnEnv = env; owned.on('error', () => {}); return owned;
}

export async function prepareAdminBff(directory, { postgres = false, commands = false } = {}) {
  if (commands && !postgres) throw Error('Command browser requires disposable PostgreSQL.');
  const tls = { key: readFileSync(join(directory, 'server.key')), cert: readFileSync(join(directory, 'server.pem')), minVersion: 'TLSv1.2' };
  let nextOrigin, gatewayOrigin, outage = false, apiRequests = 0, forbidden = 0, lastAuthorization;
  let fault = 'none', faultObserved, windowStart = 0, windowRequests = 0;
  function proxy(kind) {
    return https.createServer(tls, (incoming, response) => {
      const host = `localhost:${response.socket.localPort}`;
      if (incoming.headers.host !== host) { response.writeHead(404).end(); return; }
      if (kind === 'api') {
        apiRequests++;
        const allowed = commands ? commandEdgeAllows(incoming.method, incoming.url) : incoming.method === 'GET' && /^\/api\/admin\/seller-verifications(\?|\/[a-f0-9-]+$|$)/.test(incoming.url);
        if (!allowed ||
            !incoming.headers.authorization?.startsWith('Bearer ')) { forbidden++; response.writeHead(403).end(); return; }
        lastAuthorization = incoming.headers.authorization;
        if (!windowStart || Date.now() - windowStart >= 61000) { windowStart = Date.now(); windowRequests = 0; } windowRequests++;
        if (commands && incoming.method === 'POST' && fault === 'before') { fault = 'none'; response.writeHead(503, { 'content-type': 'application/json' }).end('{"error":"decision_unavailable"}'); return; }
        if (outage) { response.writeHead(503).end(); return; }
      }
      const destination = kind === 'web' ? nextOrigin : gatewayOrigin;
      if (!destination) { response.writeHead(503).end(); return; }
      const headers = { ...incoming.headers, host: kind === 'web' ? host : new URL(destination).host,
        'x-forwarded-host': host, 'x-forwarded-proto': 'https' };
      delete headers.forwarded;
      const upstream = http.request(destination + incoming.url, { method: incoming.method, headers, timeout: 15000 }, result => {
        if (kind === 'api' && commands && incoming.method === 'POST' && ['after', 'hold'].includes(fault)) {
          const injection = fault; fault = 'none'; let size = 0; result.on('data', chunk => { size += chunk.length; if (size > 16384) upstream.destroy(); });
          result.on('end', () => { if (result.statusCode !== 200) { response.writeHead(result.statusCode).end(); return; }
            faultObserved?.(); if (injection === 'after') response.destroy(); });
          return;
        }
        response.writeHead(result.statusCode, { ...result.headers, 'cache-control': 'no-store' }); result.pipe(response);
      });
      incoming.on('aborted', () => upstream.destroy()); upstream.on('timeout', () => upstream.destroy());
      upstream.on('error', () => { if (!response.headersSent) response.writeHead(502); response.end(); }); incoming.pipe(upstream);
    });
  }
  const web = proxy('web'), api = proxy('api');
  const origin = `https://localhost:${await listen(web)}`, apiOrigin = `https://localhost:${await listen(api)}`;
  let apiHost, gateway, next, database, lines, pending = [], waiters = [], hostEnded = false;
  async function receive(timeout = 15000) {
    if (pending.length) return pending.shift();
    if (hostEnded) throw Error('Owned API host ended.');
    return await new Promise((res, rej) => {
      const timer = setTimeout(() => rej(Error('Owned host deadline.')), timeout);
      waiters.push(value => { clearTimeout(timer); res(value); });
    });
  }
  const control = async (command, values = {}) => { apiHost.stdin.write(JSON.stringify({ command, ...values }) + '\n'); const response = await receive(); assert.equal(response.kind, 'ok'); };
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
    async run({ browser, issuer, publicIssuer, client, subject, readerSubject, secret, password, seed, ca, report, setIdentityAvailable, rotateIdentityKeys, jwks, publicJwks }) {
      let phase = 'start-owned-network-stack', check = 'setup'; const pass = name => { report(name); };
      try {
        if (postgres) database = await startAdminPostgres();
        let diagnostics = '', diagnosticLeak = false;
        const privateValues = [secret, password, seed, subject, readerSubject, 'private-admin-policy', 'private-admin-marker', database?.connection,
          database?.connection.match(/Password=([^;]+)/)?.[1]].filter(Boolean);
        const audit = data => {
          diagnostics = (diagnostics + String(data)).slice(-65536);
          if (/eyJ[A-Za-z0-9_-]+\.eyJ/.test(diagnostics) || privateValues.some(value => diagnostics.includes(value))) diagnosticLeak = true;
        };
        apiHost = spawn('dotnet', [join(root, 'tests/Merchora.AdminReadGate/bin/Release/net10.0/Merchora.AdminReadGate.dll'), commands ? '--serve-commands' : '--serve'],
          { cwd: root, windowsHide: true, stdio: ['pipe', 'pipe', 'pipe'] });
        apiHost.stdout.on('data', audit); apiHost.stderr.on('data', audit);
        apiHost.once('error', () => { hostEnded = true; }); apiHost.once('exit', () => { hostEnded = true; });
        lines = createInterface({ input: apiHost.stdout });
        lines.on('line', line => {
          // Values stay inside this driver; no IDs/private framework output are forwarded.
          if (/^ADMIN_READ_API_DIAGNOSTIC: (missing-host-artifact|host-io|argument|host-configuration|assertion|fixture-operation)$/.test(line)) console.log(line);
          try { const value = JSON.parse(line); const waiter = waiters.shift(); if (waiter) waiter(value); else pending.push(value); } catch { /* Suppress private diagnostics. */ }
        });
        apiHost.stdin.write(JSON.stringify({ issuer, publicIssuer, client, subject, readerSubject, ca: ca.toString('base64'), database: database?.connection }) + '\n');
        // PostgreSQL startup applies the full migration chain before announcing readiness.
        const host = await receive(postgres ? 60000 : 15000); assert.equal(host.kind, 'ready'); const address = new URL(host.origin);
        assert.equal(host.database, commands ? 'postgres-three-role-commands' : postgres ? 'postgres-select-only' : 'sqlite');
        assert.equal(address.protocol, 'http:'); assert.ok(['127.0.0.1', 'localhost'].includes(address.hostname)); assert.ok(Number(address.port) > 1024);
        const gatewayPort = await freePort(); gatewayOrigin = `http://127.0.0.1:${gatewayPort}`;
        gateway = child('dotnet', [join(root, 'services/api-gateway/Merchora.Gateway/bin/Release/net10.0/Merchora.Gateway.dll')], { ...process.env,
          ASPNETCORE_URLS: gatewayOrigin, ReverseProxy__Clusters__platform__Destinations__local__Address: host.origin,
          ReverseProxy__Routes__platform__ClusterId: 'platform', ReverseProxy__Routes__platform__Match__Path: '/api/{**catch-all}',
          Logging__LogLevel__Default: 'None' }, audit);
        await ready(gatewayOrigin + '/health/live');
        let webPort = await freePort(); nextOrigin = `http://127.0.0.1:${webPort}`;
        next = child(process.execPath, [join(root, 'apps/admin-web/node_modules/next/dist/bin/next'), 'start', join(root, 'apps/admin-web'),
          '--hostname', '127.0.0.1', '--port', String(webPort)], { ...process.env, NODE_ENV: 'production', NEXT_TELEMETRY_DISABLED: '1',
          NODE_EXTRA_CA_CERTS: join(directory, 'ca.pem'), ADMIN_WEB_ISOLATED_TESTING: '1', ADMIN_WEB_ORIGIN: origin, ADMIN_API_ORIGIN: apiOrigin,
          ADMIN_OIDC_ISSUER: issuer, ADMIN_OIDC_CLIENT_ID: client, ADMIN_OIDC_CLIENT_SECRET: secret, ADMIN_SESSION_KEY: randomBytes(32).toString('hex'),
          ADMIN_SESSION_DATABASE: sessionDatabase, ADMIN_TEST_PAGE_SIZE: '2', ADMIN_WEB_COMMANDS: commands ? '1' : '0',
          ...(commands ? { ADMIN_COMMAND_FIXTURE_ID: new URL(issuer).pathname.slice(-32) } : {}) }, audit);
        await ready(origin + '/health', ca); if (!commands) pass(phase);
        async function restartWeb(overrides = {}) {
          await stop(next);
          webPort = await freePort(); nextOrigin = `http://127.0.0.1:${webPort}`;
          next = child(process.execPath, [join(root, 'apps/admin-web/node_modules/next/dist/bin/next'), 'start', join(root, 'apps/admin-web'),
            '--hostname', '127.0.0.1', '--port', String(webPort)], { ...next.spawnEnv, ...overrides }, audit);
          await ready(origin + '/health', ca);
        }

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
        if (commands) {
          await runCommandBrowser({ browser, context, page, origin, apiOrigin, gatewayOrigin, host, issuer, publicIssuer, client, subject, readerSubject,
            secret, password, seed, ca, jwks, publicJwks, requests, control, restartWeb, report, getAuthorization: () => lastAuthorization,
            inject: mode => { fault = mode; return new Promise(resolve => { faultObserved = resolve; }); },
            budget: async () => { if (windowRequests >= 40) { console.log('ADMIN_COMMAND_BROWSER_WAIT: rate-window'); while (Date.now() - windowStart < 61500) await delay(500); windowStart = Date.now(); windowRequests = 0; } }
          });
          assert.equal(forbidden, 0); assert.equal(diagnosticLeak, false); await context.close(); return;
        }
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
        async function login({ allowDenied = false } = {}) {
          check = 'login-start';
          await delay(30000 - Date.now() % 30000 + 120); // A fresh reusable-window control, before the new login starts.
          await page.goto(origin + '/'); await page.getByRole('button', { name: 'Sign in with MFA', exact: true }).click();
          check = 'login-password';
          await page.locator('#username').fill('reviewer'); await page.locator('#password').fill(password); await page.locator('#kc-login').click();
          check = 'login-otp';
          await page.locator('#otp').fill(totp(seed)); await page.locator('#kc-login').click();
          check = 'login-return';
          await page.waitForURL(url => url.origin === origin && (url.pathname === '/reviews' || url.searchParams.get('signin') === 'failed'));
          if (new URL(page.url()).pathname !== '/reviews') { assert.ok(allowDenied); return false; }
          await page.getByRole('heading', { name: 'Verification cases', exact: true }).waitFor(); return true;
        }
        phase = 'anonymous-and-session-csrf';
        check = 'anonymous-redirect';
        // Corrupt ciphertext is equivalent to a lost-key read and must clear the opaque cookie.
        const corruptHandle = randomBytes(32).toString('base64url'), corrupt = new DatabaseSync(sessionDatabase);
        try {
          corrupt.exec('CREATE TABLE IF NOT EXISTS records (id TEXT PRIMARY KEY, kind TEXT NOT NULL, payload TEXT NOT NULL, expires INTEGER NOT NULL)');
          corrupt.prepare('INSERT INTO records VALUES (?,?,?,?)').run(createHash('sha256').update(corruptHandle).digest('hex'), 'session', 'invalid-ciphertext', Date.now() + 60000);
        } finally { corrupt.close(); }
        await context.addCookies([{ name: cookieName, value: corruptHandle, url: origin, secure: true, httpOnly: true, sameSite: 'Lax' }]);
        await page.goto(origin + '/reviews'); await page.waitForURL(url => url.origin === origin && url.pathname === '/');
        assert.equal((await context.cookies(origin)).some(cookie => cookie.name === cookieName), false);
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
        if (postgres) {
          const seller = await request(host.origin + '/api/account/profile', { headers: { authorization: lastAuthorization } });
          assert.equal(seller.status, 401);
          assert.equal((await request(host.origin + '/api/admin/seller-verifications')).status, 401);
        }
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
        await restartWeb(); await page.reload(); assert.equal(await page.locator('.case-card').count(), 2);
        await control('revoke'); await page.reload(); await page.waitForURL(url => url.origin === origin && url.pathname === '/');
        assert.equal((await context.cookies(origin)).some(cookie => cookie.name === cookieName), false);
        assert.equal((await requests.get(origin + '/reviews', { headers: { cookie: cookieName + '=' + session.value } })).status(), 307);
        await control('restore'); pass(phase);

        phase = 'expired-session-and-explicit-renewal';
        await login(); const prior = (await context.cookies(origin)).find(cookie => cookie.name === cookieName).value;
        const expiryStore = new DatabaseSync(sessionDatabase); expiryStore.exec("UPDATE records SET expires=0 WHERE kind='session'"); expiryStore.close();
        await page.reload(); await page.waitForURL(url => url.origin === origin && url.pathname === '/');
        await login(); const renewed = (await context.cookies(origin)).find(cookie => cookie.name === cookieName).value; assert.notEqual(renewed, prior);
        await noSecrets(); pass(phase);

        phase = 'protected-local-provider-logout';
        await page.getByRole('button', { name: 'Sign out', exact: true }).click(); await page.locator('#kc-logout').click();
        await page.waitForURL(url => url.origin === origin && url.searchParams.get('signedout') === '1');
        assert.equal((await context.cookies(origin)).some(cookie => cookie.name === cookieName), false);
        assert.equal((await requests.get(origin + '/reviews', { headers: { cookie: cookieName + '=' + renewed } })).status(), 307);
        assert.equal(leakedRequest, 0); assert.equal(forbidden, 0); assert.ok(apiRequests >= 10); await control('verify'); pass(phase);
        if (postgres) {
          phase = 'postgres-outage-and-recovery';
          await login();
          await database.unavailable();
          await page.reload(); await page.getByRole('heading', { name: 'Review data is temporarily unavailable.', exact: true }).waitFor();
          assert.equal(await page.locator('.case-card').count(), 0); await noSecrets();
          await database.recover(); await page.getByRole('link', { name: 'Try again', exact: true }).click();
          assert.equal(await page.locator('.case-card').count(), 2); await control('verify'); pass(phase);

          phase = 'postgres-privilege-loss-and-recovery';
          await control('deny-database-read'); await page.reload();
          await page.getByRole('heading', { name: 'Review data is temporarily unavailable.', exact: true }).waitFor();
          assert.equal(await page.locator('.case-card').count(), 0); await noSecrets();
          await control('restore-database-read'); await page.getByRole('link', { name: 'Try again', exact: true }).click();
          assert.equal(await page.locator('.case-card').count(), 2); await control('verify'); pass(phase);

          phase = 'session-key-loss-and-renewal';
          check = 'key-restart';
          const lost = (await context.cookies(origin)).find(cookie => cookie.name === cookieName).value;
          await restartWeb({ ADMIN_SESSION_KEY: randomBytes(32).toString('hex') });
          await page.goto(origin + '/reviews'); await page.waitForURL(url => url.origin === origin && url.pathname === '/');
          check = 'key-cookie';
          assert.equal((await context.cookies(origin)).some(cookie => cookie.name === cookieName), false);
          check = 'key-replay';
          assert.equal((await requests.get(origin + '/reviews', { headers: { cookie: cookieName + '=' + lost } })).status(), 307);
          await login(); assert.notEqual((await context.cookies(origin)).find(cookie => cookie.name === cookieName).value, lost); pass(phase);

          phase = 'identity-outage-and-local-logout';
          // A cold process has no cached discovery document. Existing access is read-only and
          // bounded by token/freshness; discovery is required only for new login/provider logout.
          const beforeLogout = (await context.cookies(origin)).find(cookie => cookie.name === cookieName).value;
          setIdentityAvailable(false); await restartWeb();
          await page.goto(origin + '/reviews'); assert.equal(await page.locator('.case-card').count(), 2);
          await page.getByRole('button', { name: 'Sign out', exact: true }).click();
          await page.waitForURL(url => url.origin === origin && url.searchParams.get('signedout') === '1');
          assert.equal((await requests.get(origin + '/reviews', { headers: { cookie: cookieName + '=' + beforeLogout } })).status(), 307);
          await page.getByRole('button', { name: 'Sign in with MFA', exact: true }).click();
          await page.getByText('Sign-in is temporarily unavailable. Please try again.', { exact: true }).waitFor();
          assert.equal(new URL(page.url()).pathname, '/auth/login');
          assert.equal((await context.cookies(origin)).some(cookie => cookie.name === cookieName), false); await noSecrets();
          setIdentityAvailable(true); await login(); pass(phase);

          phase = 'provider-signing-key-rollover';
          const oldKey = decodeProtectedHeader(lastAuthorization.slice(7)).kid;
          const changedKeys = await rotateIdentityKeys();
          // A first request may fail closed while the API refreshes its cached signing keys.
          // Retry is another deliberate browser sign-in, never a silent token/command retry.
          let accepted = false;
          for (let attempt = 0; attempt < 3 && !accepted; attempt++) {
            accepted = await login({ allowDenied: true });
            if (!accepted) assert.equal((await context.cookies(origin)).some(cookie => cookie.name === cookieName), false);
          }
          assert.equal(accepted, true);
          const rotatedToken = lastAuthorization.slice(7);
          assert.notEqual(decodeProtectedHeader(rotatedToken).kid, oldKey);
          const rotated = await jwtVerify(rotatedToken, createLocalJWKSet(changedKeys), { algorithms: ['RS256'], issuer, audience: 'merchora-admin-api' });
          assert.equal(rotated.payload.sub, subject); await noSecrets(); pass(phase);

          phase = 'bounded-invalid-request-flood';
          // Exercise both protected forms and the real API limiter through YARP. The bearer
          // remains in this server-side fixture and is never put into the browser or diagnostics.
          const store = new DatabaseSync(sessionDatabase);
          assert.ok(store.prepare("SELECT count(*) AS n FROM records WHERE kind='session'").get().n >= 1);
          const recordsBefore = store.prepare('SELECT count(*) AS n FROM records').get().n; store.close();
          const denied = await Promise.all(Array.from({ length: 24 }, () => requests.post(origin + '/auth/login', {
            headers: { origin, 'content-type': 'application/x-www-form-urlencoded' }, data: '_csrf=invalid' })));
          assert.ok(denied.every(response => response.status() === 403));
          const afterFlood = new DatabaseSync(sessionDatabase);
          assert.equal(afterFlood.prepare('SELECT count(*) AS n FROM records').get().n, recordsBefore); afterFlood.close();
          await page.goto(origin + '/reviews?after=' + 'x'.repeat(3000));
          await page.getByRole('heading', { name: 'Start a fresh view.', exact: true }).waitFor(); await noSecrets();
          await page.goto(origin + '/reviews'); assert.equal(await page.locator('.case-card').count(), 2);
          let limited = 0;
          for (let i = 0; i < 65; i++) {
            const result = await request(apiOrigin + '/api/admin/seller-verifications?invalid=1', { ca, headers: { authorization: lastAuthorization } });
            assert.ok([400, 429].includes(result.status)); if (result.status === 429) limited++;
            for (const value of privateValues) assert.equal(result.text.includes(value), false);
          }
          assert.ok(limited > 0); assert.equal(diagnosticLeak, false);
          await control('verify'); assert.equal(leakedRequest, 0); assert.equal(forbidden, 0); pass(phase);
        }
        await context.close();
      } catch (error) { if (commands && error?.commandPhase) throw error; throw Object.assign(Error('ADMIN_BFF_PHASE: ' + phase), { bffCheck: check,
        bffFailure: error?.code === 'ERR_ASSERTION' ? 'assertion' : error?.name === 'TimeoutError' ? 'browser-timeout' : 'owned-operation' }); }
    },
    async close() {
      let failed = false;
      // A failed process/edge cleanup must not prevent cleanup of the other owned resources.
      for (const action of [() => stop(next), () => stop(gateway), async () => {
        if (apiHost && apiHost.exitCode === null) { apiHost.stdin.end('{"command":"stop"}\n'); await Promise.race([new Promise(res => apiHost.once('exit', res)), delay(3000)]); await stop(apiHost); }
        lines?.close();
      }, ...[web, api].map(server => async () => { server.closeAllConnections(); await new Promise(res => server.close(res)); }), () => database?.close()]) {
        try { await action(); } catch { failed = true; }
      }
      if (failed) throw Error('Owned stack cleanup failed.');
    }
  };
}
