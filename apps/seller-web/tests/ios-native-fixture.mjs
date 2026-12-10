// Ephemeral iOS interoperability fixture: real Keycloak/TLS, synthetic read-only API data.
import http from 'node:http';
import https from 'node:https';
import { readFileSync } from 'node:fs';
import { randomUUID } from 'node:crypto';
import { acceptsFixtureToken, fixtureRead } from './ios-native-contract.mjs';

export function request(url, { method = 'GET', headers = {}, body, ca } = {}) {
  return new Promise((resolve, reject) => {
    const endpoint = new URL(url);
    const client = endpoint.protocol === 'https:' ? https : http;
    const outgoing = client.request(endpoint, { method, headers, ca, timeout: 15000 }, response => {
      const chunks = []; let size = 0;
      response.on('data', chunk => {
        size += chunk.length;
        if (size > 262144) outgoing.destroy(Error('Fixture response limit'));
        else chunks.push(chunk);
      });
      response.on('end', () => resolve({ status: response.statusCode, headers: response.headers,
        text: Buffer.concat(chunks).toString('utf8') }));
      response.on('error', reject);
    });
    outgoing.on('timeout', () => outgoing.destroy(Error('Fixture request timeout')));
    outgoing.on('error', reject);
    if (body !== undefined) outgoing.write(body);
    outgoing.end();
  });
}

export async function createIOSFixture({ backend = 'http://127.0.0.1:8080', adminPassword, password, directory }) {
  if (!/^http:\/\/127\.0\.0\.1:(8080|18880)$/.test(backend) || !password || !adminPassword) throw Error('Invalid fixture setup');
  const realm = 'merchora-ios-integration-' + randomUUID().replaceAll('-', '');
  const issuer = `https://localhost:8443/realms/${realm}`, api = 'https://localhost:5443';
  const tls = { key: readFileSync(directory + '/server.key'), cert: readFileSync(directory + '/server.pem'), minVersion: 'TLSv1.2' };
  const stats = { authorizations: 0, validAuthorizations: 0, logoutRequests: 0, validLogoutRequests: 0, apiReads: 0, deniedApi: 0,
    providerErrors: 0, loginFormResponses: 0, authorizationResponses: 0, authorizationStatus: 0 };
  let adminToken, adminExpires = 0, subject, jwks, realmCreated = false;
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
        grant_type: 'password', client_id: 'admin-cli', username: 'ios-fixture-admin', password: adminPassword,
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
    const client = document.clients.find(c => c.clientId === 'merchora-seller-mobile');
    client.enabled = true; client.redirectUris = ['dev.merchora.seller:/oauthredirect'];
    client.attributes['post.logout.redirect.uris'] = 'dev.merchora.seller:/logout';
    await admin('POST', '', document); realmCreated = true;
    subject = (await admin('GET', `/${realm}/users?username=mobile-owner&exact=true`))[0].id;
    const keys = await request(backend + `/realms/${realm}/protocol/openid-connect/certs`);
    if (keys.status !== 200) throw Error('Fixture signing keys unavailable');
    jwks = JSON.parse(keys.text);
    proxy = https.createServer(tls, (incoming, response) => {
      if (!incoming.url?.startsWith('/') || incoming.url.startsWith('//') || incoming.url.length > 8192 || incoming.headers.host !== 'localhost:8443') {
        response.writeHead(400); response.end(); return;
      }
      const url = new URL(incoming.url, 'https://localhost:8443');
      if (![ `/realms/${realm}/`, '/resources/', '/js/' ].some(prefix => url.pathname.startsWith(prefix))) {
        response.writeHead(404); response.end(); return;
      }
      if (url.pathname.endsWith('/protocol/openid-connect/auth')) {
        ++stats.authorizations;
        const p = url.searchParams;
        if (p.get('client_id') === 'merchora-seller-mobile' && p.get('redirect_uri') === 'dev.merchora.seller:/oauthredirect' &&
            p.get('code_challenge_method') === 'S256' && p.get('code_challenge') && p.get('state') && p.get('nonce')) ++stats.validAuthorizations;
      }
      if (url.pathname.endsWith('/protocol/openid-connect/logout')) {
        ++stats.logoutRequests;
        const p = url.searchParams;
        if (p.get('client_id') === 'merchora-seller-mobile' && p.get('post_logout_redirect_uri') === 'dev.merchora.seller:/logout' &&
            !p.has('id_token_hint') && !p.has('access_token')) ++stats.validLogoutRequests;
      }
      const outgoing = http.request(backend + incoming.url, { method: incoming.method, headers: {
        ...incoming.headers, host: 'localhost:8443', 'x-forwarded-proto': 'https', 'x-forwarded-host': 'localhost:8443',
        'x-forwarded-port': '8443', 'x-forwarded-for': '127.0.0.1', 'accept-encoding': 'identity',
      } }, upstream => {
        if (upstream.statusCode >= 400) ++stats.providerErrors;
        if (url.pathname.endsWith('/protocol/openid-connect/auth')) {
          ++stats.authorizationResponses; stats.authorizationStatus = upstream.statusCode;
          const pieces = []; let bytes = 0;
          upstream.on('data', piece => { bytes += piece.length; if (bytes <= 262144) pieces.push(piece); });
          upstream.on('end', () => {
            const html = Buffer.concat(pieces).toString('utf8');
            if (bytes <= 262144 && /name="username"/.test(html) && /name="password"/.test(html)) ++stats.loginFormResponses;
          });
        }
        response.writeHead(upstream.statusCode, upstream.headers); upstream.pipe(response);
      });
      outgoing.on('error', () => { if (!response.headersSent) response.writeHead(502); response.end(); });
      incoming.pipe(outgoing);
    });
    apiServer = https.createServer(tls, (incoming, response) => {
      response.setHeader('content-type', 'application/json'); response.setHeader('cache-control', 'no-store');
      if (incoming.headers.host !== 'localhost:5443' || !incoming.url?.startsWith('/') || incoming.url.startsWith('//') || incoming.url.length > 4096) {
        response.writeHead(400); response.end('{}'); return;
      }
      const bearer = incoming.headers.authorization;
      if (!bearer?.startsWith('Bearer ') || !acceptsFixtureToken(bearer.slice(7), { issuer, subject, jwks })) {
        ++stats.deniedApi; response.writeHead(401); response.end('{}'); return;
      }
      ++stats.apiReads;
      const result = fixtureRead(incoming.method, new URL(incoming.url, api));
      response.writeHead(result.status); response.end(JSON.stringify(result.body ?? {}));
    });
    await Promise.all([new Promise((resolve, reject) => { proxy.once('error', reject); proxy.listen(8443, '127.0.0.1', resolve); }),
      new Promise((resolve, reject) => { apiServer.once('error', reject); apiServer.listen(5443, '127.0.0.1', resolve); })]);
    return { issuer, api, realm, subject, stats, close };
  } catch (error) {
    try { await close(); } catch {}
    throw error;
  }
}
