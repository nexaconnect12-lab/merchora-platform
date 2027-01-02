// Ephemeral iOS interoperability fixture: real Keycloak/TLS, synthetic read-only API data.
import http from 'node:http';
import https from 'node:https';
import { readFileSync } from 'node:fs';
import { randomUUID, randomBytes, createHash } from 'node:crypto';
import { acceptsFixtureToken, fixtureRead } from './ios-native-contract.mjs';

export function request(url, { method = 'GET', headers = {}, body, ca, timeout = 15000, maxBytes = 262144 } = {}) {
  return new Promise((resolve, reject) => {
    const endpoint = new URL(url);
    const client = endpoint.protocol === 'https:' ? https : http;
    const outgoing = client.request(endpoint, { method, headers, ca, timeout }, response => {
      const chunks = []; let size = 0;
      response.on('data', chunk => {
        size += chunk.length;
        if (size > maxBytes) outgoing.destroy(Error('Fixture response limit'));
        else chunks.push(chunk);
      });
      response.on('end', () => {
        const bytes = Buffer.concat(chunks);
        resolve({ status: response.statusCode, headers: response.headers, bytes, text: bytes.toString('utf8') });
      });
      response.on('error', reject);
    });
    outgoing.on('timeout', () => outgoing.destroy(Object.assign(Error('Fixture request timeout'), { code: 'OWNED_TIMEOUT' })));
    outgoing.on('error', reject);
    if (body !== undefined) outgoing.write(body);
    outgoing.end();
  });
}

// Reuse only the exact public static files fetched from the owned Keycloak during warmup.
// Never cache a form, credential, cookie, redirect, or endpoint under /realms.
export function warmAsset(path, resource) {
  const type = resource.headers['content-type'];
  if (!/^\/resources\/[a-zA-Z0-9_./-]+\.(css|js)$/.test(path) || path.includes('..') ||
      resource.status !== 200 || resource.headers['set-cookie'] || resource.headers['content-encoding'] ||
      /private|no-store/i.test(resource.headers['cache-control'] ?? '') ||
      !/^(text\/css|text\/javascript|application\/javascript)(;|$)/i.test(type ?? '')) return null;
  return { type, bytes:resource.bytes };
}

export async function createIOSFixture({ backend = 'http://127.0.0.1:8080', adminPassword, password, directory, realmName,
  realApiBackend, identityPort = 8443, apiPort = 5443, adminUsername = 'ios-fixture-admin' }) {
  if (!/^http:\/\/127\.0\.0\.1:(8080|18880)$/.test(backend) || !password || !adminPassword) throw Error('Invalid fixture setup');
  if (![identityPort, apiPort].every(p => Number.isInteger(p) && p >= 1024 && p <= 65535) || identityPort === apiPort) throw Error('Invalid fixture ports');
  if (realApiBackend !== undefined && !/^http:\/\/127\.0\.0\.1:[0-9]{4,5}$/.test(realApiBackend)) throw Error('Invalid owned API origin');
  const realm = realmName ?? 'merchora-ios-integration-' + randomUUID().replaceAll('-', '');
  if (!/^merchora-ios-integration-[a-f0-9]{32}$/.test(realm)) throw Error('Invalid disposable realm name');
  const issuer = `https://localhost:${identityPort}/realms/${realm}`, api = `https://localhost:${apiPort}`;
  const tls = { key: readFileSync(directory + '/server.key'), cert: readFileSync(directory + '/server.pem'), minVersion: 'TLSv1.2' };
  const stats = { authorizations: 0, validAuthorizations: 0, logoutRequests: 0, validLogoutRequests: 0, apiReads: 0, deniedApi: 0,
    providerErrors: 0, loginFormResponses: 0, authorizationResponses: 0, authorizationStatus: 0,
    discoveryRequests: 0, discoveryResponses: 0, discoveryStatus: 0, transportErrors: 0,
    credentialSubmissions: 0, matchingFixtureCredentials: 0, credentialStatus: 0, codeCallbacks: 0,
    tokenRequests: 0, validTokenRequests: 0, tokenStatus: 0, upstreamTimeouts: 0, upstreamError: 'none',
    warmupStatus: 0, warmupForm: 0, warmupResources: 0, upstreamTimeoutKind: 'none',
    logoutSubmissions: 0, logoutStatus: 0, logoutCallbacks: 0,
    timeoutConnected: 0, timeoutRequestFinished: 0, timeoutResponseStarted: 0 };
  const authorizationStates = new Set();
  let adminToken, adminExpires = 0, subject, foreignSubject, jwks, realmCreated = false;
  let proxy, apiServer;
  const admin = async (method, path, data) => {
    if (Date.now() >= adminExpires) await authenticateAdmin();
    const result = await request(backend + '/admin/realms' + path, { method,
      headers: { authorization: 'Bearer ' + adminToken, ...(data ? { 'content-type': 'application/json' } : {}) },
      body: data ? JSON.stringify(data) : undefined });
    if (result.status < 200 || result.status >= 300) throw Error('Fixture administration failed');
    return result.text ? JSON.parse(result.text) : null;
  };
  async function authenticateAdmin() {
    const auth = await request(backend + '/realms/master/protocol/openid-connect/token', { method: 'POST',
      headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({
        grant_type: 'password', client_id: 'admin-cli', username: adminUsername, password: adminPassword,
      }).toString() });
    if (auth.status !== 200) throw Error('Fixture bootstrap failed');
    const tokens = JSON.parse(auth.text); adminToken = tokens.access_token;
    adminExpires = Date.now() + (tokens.expires_in - 5) * 1000;
  }
  async function close() {
    for (const server of [proxy, apiServer]) if (server) {
      server.closeAllConnections(); await new Promise(resolve => server.close(resolve));
    }
    if (realmCreated) await admin('DELETE', '/' + realm);
  }
  try {
    await authenticateAdmin();
    const document = JSON.parse(readFileSync(new URL('../../../infrastructure/keycloak/merchora-realm.json', import.meta.url), 'utf8'));
    document.realm = realm; document.registrationAllowed = false;
    document.users = [{ username: 'mobile-owner', enabled: true, emailVerified: true,
      email: 'mobile-owner@fixture.invalid', firstName: 'iOS', lastName: 'Fixture',
      credentials: [{ type: 'password', value: password, temporary: false }] }];
    if (realApiBackend) {
      // Keycloak appends /realms/{realm}; this setting is the frontend origin, not its issuer URL.
      document.attributes = { ...document.attributes, frontendUrl: new URL(issuer).origin };
      document.users.push({ ...document.users[0], username: 'mobile-other', email: 'mobile-other@fixture.invalid' });
    }
    const client = document.clients.find(c => c.clientId === 'merchora-seller-mobile');
    client.enabled = true; client.redirectUris = ['dev.merchora.seller:/oauthredirect'];
    client.attributes['post.logout.redirect.uris'] = 'dev.merchora.seller:/logout';
    if (realApiBackend) client.attributes['access.token.lifespan'] = '1800';
    await admin('POST', '', document); realmCreated = true;
    subject = (await admin('GET', `/${realm}/users?username=mobile-owner&exact=true`))[0].id;
    if (realApiBackend) foreignSubject = (await admin('GET', `/${realm}/users?username=mobile-other&exact=true`))[0].id;
    const keys = await request(backend + `/realms/${realm}/protocol/openid-connect/certs`);
    if (keys.status !== 200) throw Error('Fixture signing keys unavailable');
    jwks = JSON.parse(keys.text);
    const assets = new Map();
    proxy = https.createServer(tls, (incoming, response) => {
      if (!incoming.url?.startsWith('/') || incoming.url.startsWith('//') || incoming.url.length > 8192 || incoming.headers.host !== `localhost:${identityPort}`) {
        response.writeHead(400); response.end(); return;
      }
      const url = new URL(incoming.url, `https://localhost:${identityPort}`);
      if (![ `/realms/${realm}/`, '/resources/', '/js/' ].some(prefix => url.pathname.startsWith(prefix))) {
        response.writeHead(404); response.end(); return;
      }
      const asset = incoming.method === 'GET' && assets.get(incoming.url);
      if (asset) {
        response.writeHead(200, { 'content-type':asset.type, 'content-length':asset.bytes.length,
          'x-content-type-options':'nosniff', 'cache-control':'no-store' });
        response.end(asset.bytes);
        return;
      }
      const discovery = url.pathname.endsWith('/.well-known/openid-configuration');
      if (discovery) ++stats.discoveryRequests;
      if (url.pathname.endsWith('/protocol/openid-connect/auth')) {
        ++stats.authorizations;
        const p = url.searchParams;
        if (p.get('client_id') === 'merchora-seller-mobile' && p.get('redirect_uri') === 'dev.merchora.seller:/oauthredirect' &&
            p.get('code_challenge_method') === 'S256' && p.get('code_challenge') && p.get('state') && p.get('nonce')) {
          ++stats.validAuthorizations; authorizationStates.add(p.get('state'));
        }
      }
      if (url.pathname.endsWith('/protocol/openid-connect/logout')) {
        ++stats.logoutRequests;
        const p = url.searchParams;
        if (p.get('client_id') === 'merchora-seller-mobile' && p.get('post_logout_redirect_uri') === 'dev.merchora.seller:/logout' &&
            !p.has('id_token_hint') && !p.has('access_token')) ++stats.validLogoutRequests;
      }
      const credentials = incoming.method === 'POST' && url.pathname === `/realms/${realm}/login-actions/authenticate`;
      const token = incoming.method === 'POST' && url.pathname.endsWith('/protocol/openid-connect/token');
      const logout = incoming.method === 'POST' && url.pathname.endsWith('/protocol/openid-connect/logout/logout-confirm');
      if (logout) ++stats.logoutSubmissions;
      if (credentials || token) {
        const pieces = []; let bytes = 0;
        incoming.on('data', piece => { bytes += piece.length; if (bytes <= 65536) pieces.push(piece); });
        incoming.on('end', () => {
          if (credentials) ++stats.credentialSubmissions;
          if (token) ++stats.tokenRequests;
          if (bytes > 65536) return;
          // Compare generated fixture inputs only in memory; never retain or emit form values.
          const form = new URLSearchParams(Buffer.concat(pieces).toString('utf8'));
          if (credentials && form.get('username') === 'mobile-owner' && form.get('password') === password) ++stats.matchingFixtureCredentials;
          if (token && form.get('client_id') === 'merchora-seller-mobile' && form.get('grant_type') === 'authorization_code' &&
              form.get('code') && form.get('code_verifier') && !form.has('client_secret') && !form.has('password')) ++stats.validTokenRequests;
        });
      }
      let upstreamStarted = false;
      const outgoing = http.request(backend + incoming.url, { method: incoming.method, agent: false, timeout: 180000, headers: {
        ...incoming.headers, host: `localhost:${identityPort}`, 'x-forwarded-proto': 'https', 'x-forwarded-host': `localhost:${identityPort}`,
        'x-forwarded-port': String(identityPort), 'x-forwarded-for': '127.0.0.1', 'accept-encoding': 'identity', connection: 'close',
      } }, upstream => {
        upstreamStarted = true;
        if (upstream.statusCode >= 400) ++stats.providerErrors;
        if (discovery) { ++stats.discoveryResponses; stats.discoveryStatus = upstream.statusCode; }
        if (credentials) stats.credentialStatus = upstream.statusCode;
        if (token) stats.tokenStatus = upstream.statusCode;
        if (logout) stats.logoutStatus = upstream.statusCode;
        if (upstream.statusCode === 302 && upstream.headers.location) {
          const callback = new URL(upstream.headers.location, issuer);
          if (callback.protocol === 'dev.merchora.seller:' && !callback.host && callback.pathname === '/oauthredirect' &&
              callback.searchParams.get('code') && authorizationStates.has(callback.searchParams.get('state'))) ++stats.codeCallbacks;
          if (logout && callback.protocol === 'dev.merchora.seller:' && !callback.host && callback.pathname === '/logout') ++stats.logoutCallbacks;
        }
        if (url.pathname.endsWith('/protocol/openid-connect/auth')) {
          ++stats.authorizationResponses; stats.authorizationStatus = upstream.statusCode;
          const pieces = []; let bytes = 0;
          upstream.on('data', piece => { bytes += piece.length; if (bytes <= 262144) pieces.push(piece); });
          upstream.on('end', () => {
            const html = Buffer.concat(pieces).toString('utf8');
            if (bytes <= 262144 && /name="username"/.test(html) && /name="password"/.test(html)) ++stats.loginFormResponses;
          });
        }
        const headers = { ...upstream.headers };
        delete headers.connection; delete headers['keep-alive']; delete headers['transfer-encoding'];
        response.writeHead(upstream.statusCode, headers); upstream.pipe(response);
        upstream.on('error', () => { ++stats.transportErrors; response.destroy(); });
      });
      outgoing.on('timeout', () => {
        ++stats.upstreamTimeouts;
        stats.timeoutConnected = outgoing.socket && !outgoing.socket.connecting && !outgoing.socket.destroyed ? 1 : 0;
        stats.timeoutRequestFinished = outgoing.writableFinished ? 1 : 0;
        stats.timeoutResponseStarted = upstreamStarted ? 1 : 0;
        stats.upstreamTimeoutKind = /^\/(resources|js)\//.test(url.pathname) ? 'resource' : discovery ? 'discovery' : credentials ? 'credentials' : token ? 'token' : url.pathname.endsWith('/auth') ? 'authorization' : url.pathname.includes('/login-actions/') ? 'login-action' : 'other';
        outgoing.destroy(Error('Owned provider response timeout'));
      });
      outgoing.on('error', error => {
        ++stats.transportErrors;
        stats.upstreamError = ['ECONNRESET', 'ECONNREFUSED', 'EPIPE', 'HPE_HEADER_OVERFLOW', 'HPE_INVALID_HEADER_TOKEN'].includes(error.code) ? error.code : 'other';
        if (!response.headersSent) response.writeHead(502); response.end();
      });
      incoming.pipe(outgoing);
    });
    // Keep WebKit's TLS connection alive while XCTest finds and taps the
    // Keycloak confirmation. An idle close can lose a non-replayable form POST.
    proxy.keepAliveTimeout = 360_000;
    apiServer = https.createServer(tls, (incoming, response) => {
      response.setHeader('content-type', 'application/json'); response.setHeader('cache-control', 'no-store');
      if (incoming.headers.host !== `localhost:${apiPort}` || !incoming.url?.startsWith('/') || incoming.url.startsWith('//') || incoming.url.length > 4096) {
        response.writeHead(400); response.end('{}'); return;
      }
      if (realApiBackend) {
        // The real API validates identity and ownership. No synthetic business responses in setup mode.
        if (!incoming.url.startsWith('/api/')) { response.writeHead(404); response.end('{}'); return; }
        const chunks = []; let size = 0;
        incoming.on('data', chunk => { size += chunk.length; if (size <= 65536) chunks.push(chunk); });
        incoming.on('end', async () => {
          if (size > 65536) { response.writeHead(413); response.end('{}'); return; }
          try {
            const result = await request(realApiBackend + incoming.url, { method: incoming.method,
              headers: { ...(incoming.headers.authorization ? { authorization: incoming.headers.authorization } : {}),
                ...(incoming.headers['content-type'] ? { 'content-type': incoming.headers['content-type'] } : {}) },
              body: size ? Buffer.concat(chunks) : undefined, timeout: 30000 });
            if (incoming.method === 'GET') ++stats.apiReads;
            response.writeHead(result.status);
            response.end(result.text);
          } catch { ++stats.transportErrors; response.writeHead(502); response.end('{}'); }
        });
        return;
      }
      const bearer = incoming.headers.authorization;
      if (!bearer?.startsWith('Bearer ') || !acceptsFixtureToken(bearer.slice(7), { issuer, subject, jwks })) {
        ++stats.deniedApi; response.writeHead(401); response.end('{}'); return;
      }
      ++stats.apiReads;
      const result = fixtureRead(incoming.method, new URL(incoming.url, api));
      response.writeHead(result.status); response.end(JSON.stringify(result.body ?? {}));
    });
    await Promise.all([new Promise((resolve, reject) => { proxy.once('error', reject); proxy.listen(identityPort, '127.0.0.1', resolve); }),
      new Promise((resolve, reject) => { apiServer.once('error', reject); apiServer.listen(apiPort, '127.0.0.1', resolve); })]);
    async function warmAuthorizationPage() {
      const params = new URLSearchParams({ client_id: 'merchora-seller-mobile', response_type: 'code', scope: 'openid profile',
        prompt: 'select_account', redirect_uri: 'dev.merchora.seller:/oauthredirect',
        state: randomBytes(32).toString('base64url'), nonce: randomBytes(32).toString('base64url'), code_challenge_method: 'S256',
        code_challenge: createHash('sha256').update(randomBytes(32).toString('base64url')).digest('base64url') });
      // Anonymous setup only, directly to the owned backend: excluded from native authorization counters.
      const result = await request(backend + `/realms/${realm}/protocol/openid-connect/auth?` + params, {
        timeout: 120000, headers: { host: `localhost:${identityPort}`, 'x-forwarded-proto': 'https',
          'x-forwarded-host': `localhost:${identityPort}`, 'x-forwarded-port': String(identityPort), 'x-forwarded-for': '127.0.0.1',
          'accept-encoding': 'identity', connection: 'close' },
      });
      stats.warmupStatus = result.status;
      stats.warmupForm = /name="username"/.test(result.text) && /name="password"/.test(result.text) ? 1 : 0;
      if (stats.warmupStatus !== 200 || stats.warmupForm !== 1) throw Error('Owned login form warmup failed');
      const resources = new Set();
      for (const match of result.text.matchAll(/\b(?:src|href)=["']([^"'<>\s]+)["']/g)) {
        const resource = new URL(match[1].replaceAll('&amp;', '&'), issuer);
        if (resource.origin === new URL(issuer).origin && /^\/(resources|js)\//.test(resource.pathname)) resources.add(resource.pathname + resource.search);
      }
      if (resources.size === 0 || resources.size > 32) throw Error('Owned resource warmup limit');
      for (const path of resources) {
        const resource = await request(backend + path, { timeout: 120000, maxBytes: 8388608,
          headers: { host: `localhost:${identityPort}`, 'x-forwarded-proto': 'https', 'x-forwarded-host': `localhost:${identityPort}`,
            'x-forwarded-port': String(identityPort), 'accept-encoding': 'identity', connection: 'close' } });
        if (resource.status !== 200) throw Error('Owned login resource warmup failed');
        const asset = warmAsset(path, resource);
        if (asset) assets.set(path, asset);
        ++stats.warmupResources;
      }
    }
    return { issuer, api, realm, subject, foreignSubject, stats, close, warmAuthorizationPage };
  } catch (error) {
    try { await close(); } catch {}
    throw error;
  }
}
