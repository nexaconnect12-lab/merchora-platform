import { test } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { mkdtempSync, readFileSync, rmSync, mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { validateMobile } from '../../../scripts/mobile-development.mjs';
import { root, prepareCertificates, createDevelopmentProxy, request } from '../../../scripts/lib/development-tls.mjs';

test('mobile activation keeps the shipped public S256/grant/scope restrictions and exact callbacks', () => {
  const template = JSON.parse(readFileSync(new URL('../../../infrastructure/keycloak/merchora-realm.json', import.meta.url))).clients.find(c => c.clientId === 'merchora-seller-mobile');
  assert.doesNotThrow(() => validateMobile(template));
  const configured = structuredClone(template);
  configured.redirectUris = ['dev.merchora.seller:/oauthredirect'];
  configured.attributes['post.logout.redirect.uris'] = 'dev.merchora.seller:/logout';
  configured.enabled = true;
  assert.doesNotThrow(() => validateMobile(configured));
  for (const change of [{ publicClient: false }, { directAccessGrantsEnabled: true }, { implicitFlowEnabled: true },
    { serviceAccountsEnabled: true }, { webOrigins: ['*'] }, { redirectUris: ['dev.merchora.seller:/*'] }, { redirectUris: [] }])
    assert.throws(() => validateMobile({ ...configured, ...change }));
  assert.throws(() => validateMobile({ ...configured, attributes: { ...configured.attributes, 'post.logout.redirect.uris': '+' } }));
  assert.throws(() => validateMobile({ ...configured, attributes: { ...configured.attributes, 'pkce.code.challenge.method': 'plain' } }));
});

test('development proxy enforces TLS, loopback, public routes and authoritative forwarded headers', async () => {
  mkdirSync(join(root, '.artifacts'), { recursive: true });
  const directory = mkdtempSync(join(root, '.artifacts/dev-tls-test-'));
  let proxy;
  let writes = 0;
  const upstream = http.createServer((incoming, response) => {
    if (incoming.method !== 'GET') {
      writes++;
      let bytes = 0;
      incoming.on('data', chunk => { bytes += chunk.length; });
      incoming.on('end', () => response.end(String(bytes)));
      return;
    }
    if (incoming.url === '/api/redirect') { response.writeHead(302, { location: 'https://external.invalid' }); response.end(); return; }
    response.setHeader('content-type', 'application/json');
    response.end(JSON.stringify({ host: incoming.headers.host, scheme: incoming.headers['x-forwarded-proto'],
      forwarded: incoming.headers.forwarded, authorization: incoming.headers.authorization }));
  });
  await new Promise(resolve => upstream.listen(0, '127.0.0.1', resolve));
  try {
    prepareCertificates(directory);
    const backend = 'http://127.0.0.1:' + upstream.address().port;
    proxy = await createDevelopmentProxy({ directory, identityPort: 0, apiPort: 0, identityBackend: backend, apiBackend: backend });
    const ca = readFileSync(join(directory, 'ca.pem'));
    await assert.rejects(request(proxy.identity + '/realms/merchora/test'));
    const result = await request(proxy.identity + '/realms/merchora/test', { ca, headers: { 'x-forwarded-proto': 'http', forwarded: 'host=evil.invalid' } });
    assert.equal(result.status, 200);
    assert.equal(JSON.parse(result.text).scheme, 'https');
    assert.equal(JSON.parse(result.text).forwarded, undefined);
    assert.equal(JSON.parse(result.text).host, new URL(proxy.identity).host);
    assert.equal((await request(proxy.identity + '/admin/realms/merchora', { ca })).status, 404);
    assert.equal((await request(proxy.identity + '/realms/master/test', { ca })).status, 404);
    assert.equal((await request(proxy.identity + '/realms/merchora/%252e%252e%252fmaster/test', { ca })).status, 404);
    assert.equal((await request(proxy.identity + '/realms/merchora/test', { ca, headers: { host: 'evil.invalid' } })).status, 404);
    const api = await request(proxy.api + '/api/test', { ca, headers: { authorization: 'Bearer fixture-invalid-only' } });
    assert.equal(JSON.parse(api.text).authorization, 'Bearer fixture-invalid-only');
    assert.equal((await request(proxy.api + '/api/redirect', { ca })).status, 502);
    const id = '00000000-0000-4000-8000-000000000001';
    const draft = proxy.api + `/api/tenants/${id}/stores/${id}/studio/drafts/${id}`;
    for (const [url, method, limit] of [
      [draft, 'PUT', 330000], [draft + '/original', 'PUT', 10000000],
      [draft + '/sync', 'POST', 1410000], [draft + '/original', 'POST', 262144],
      [draft + '/original/extra', 'PUT', 262144], [draft.replace(id, 'invalid'), 'PUT', 262144],
      [proxy.identity + '/realms/merchora/test', 'POST', 262144]
    ]) {
      const accepted = await request(url, { ca, method, body: Buffer.alloc(limit) });
      assert.equal(accepted.text, String(limit));
      const before = writes;
      assert.equal((await request(url, { ca, method, body: Buffer.alloc(limit + 1) })).status, 413);
      assert.equal(writes, before);
    }
    assert.equal((await request(draft, { ca, method: 'PUT', headers: { 'transfer-encoding': 'chunked' },
      body: Buffer.alloc(330001) })).status, 413);
    await assert.rejects(createDevelopmentProxy({ directory, identityBackend: 'http://external.invalid' }));
  } finally {
    await proxy?.close();
    upstream.closeAllConnections(); await new Promise(resolve => upstream.close(resolve));
    // mkdtemp is constrained to this workspace's ignored artifacts above.
    rmSync(directory, { recursive: true });
  }
});
