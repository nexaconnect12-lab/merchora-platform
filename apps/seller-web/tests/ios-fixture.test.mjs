import { test } from 'node:test';
import assert from 'node:assert/strict';
import { generateKeyPairSync, sign } from 'node:crypto';
import { acceptsFixtureToken, fixtureRead, fixtureStores } from './ios-native-contract.mjs';
import { createIOSFixture, warmAsset } from './ios-native-fixture.mjs';

test('iOS warmup reuses only public Keycloak styles and scripts, byte for byte', () => {
  const path='/resources/abc/login/theme/main.css';
  const css={status:200,bytes:Buffer.from('body {}'),headers:{'content-type':'text/css;charset=UTF-8'}};
  assert.equal(warmAsset(path,css).bytes,css.bytes);
  for(const bad of ['/realms/demo/login.css','/resources/../login.css',path+'?session=1','/resources/form.html'])
    assert.equal(warmAsset(bad,css),null);
  for(const header of [{'set-cookie':['test']},{'cache-control':'private'},{'content-type':'text/html'},{'content-encoding':'gzip'}])
    assert.equal(warmAsset(path,{...css,headers:{...css.headers,...header}}),null);
  assert.equal(warmAsset(path,{...css,status:302}),null);
});

test('planned iOS fixture realms cannot address a real realm or arbitrary path', async () => {
  for (const realmName of ['merchora', 'master', '../merchora', 'merchora-ios-integration-', 'merchora-ios-integration-' + 'z'.repeat(32)]) {
    await assert.rejects(createIOSFixture({ realmName, adminPassword: 'fixture-only', password: 'fixture-only', directory: 'unused' }),
      /Invalid disposable realm name/);
  }
});

test('iOS read fixture accepts only an actual signed access token for its issuer, subject, client and API audience', () => {
  const { privateKey, publicKey } = generateKeyPairSync('rsa', { modulusLength: 2048 });
  const issuer = 'https://localhost:8443/realms/ios-fixture', subject = 'fixture-subject';
  const jwks = { keys: [{ ...publicKey.export({ format: 'jwk' }), kid: 'fixture-key' }] };
  const claims = { iss: issuer, sub: subject, aud: ['merchora-api'], azp: 'merchora-seller-mobile', iat: 1000, exp: 1100 };
  const token = (overrides = {}, header = {}) => {
    const head = Buffer.from(JSON.stringify({ alg: 'RS256', kid: 'fixture-key', ...header })).toString('base64url');
    const body = Buffer.from(JSON.stringify({ ...claims, ...overrides })).toString('base64url');
    return `${head}.${body}.${sign('RSA-SHA256', Buffer.from(`${head}.${body}`), privateKey).toString('base64url')}`;
  };
  const options = { issuer, subject, jwks, now: 1050 };
  assert.equal(acceptsFixtureToken(token(), options), true);
  for (const change of [{ iss: issuer + '-other' }, { sub: 'other' }, { aud: ['merchora-seller-mobile'] },
    { azp: 'other' }, { exp: 1000 }, { iat: 1200 }]) assert.equal(acceptsFixtureToken(token(change), options), false);
  assert.equal(acceptsFixtureToken(token({}, { alg: 'none' }), options), false);
  assert.equal(acceptsFixtureToken(token({}, { kid: 'unknown' }), options), false);
  assert.equal(acceptsFixtureToken(token().slice(0, -8) + 'tampered', options), false);
  assert.equal(acceptsFixtureToken('not-a-token', options), false);
});

test('iOS read fixture has bounded private pages and no command/publication surface', () => {
  const url = path => new URL(path, 'https://localhost:5443');
  const first = fixtureRead('GET', url('/api/seller/stores?pageSize=20'));
  assert.equal(first.status, 200); assert.equal(first.body.items.length, 20);
  const second = fixtureRead('GET', url('/api/seller/stores?pageSize=20&afterSlug=' + first.body.nextAfterSlug));
  assert.equal(second.body.items.length, 1); assert.equal(second.body.nextAfterSlug, null);
  assert.equal(new Set([...first.body.items, ...second.body.items].map(s => s.id)).size, 21);
  assert.ok(fixtureStores.every(s => s.publicationStatus === 'Unpublished'));
  const store = fixtureStores[0];
  assert.equal(fixtureRead('GET', url(`/api/tenants/${store.tenantId}/stores/${store.id}`)).status, 200);
  assert.equal(fixtureRead('GET', url(`/api/tenants/other/stores/${store.id}`)).status, 404);
  assert.equal(fixtureRead('POST', url('/api/seller/stores')).status, 405);
  assert.equal(fixtureRead('GET', url('/api/seller/stores?pageSize=100')).status, 400);
  assert.equal(fixtureRead('GET', url('/api/seller/stores?pageSize=20&afterSlug=x&afterSlug=y')).status, 400);
  assert.equal(fixtureRead('GET', url('/api/seller/stores?pageSize=20&tenantId=foreign')).status, 400);
});
