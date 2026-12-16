import { test } from 'node:test';
import assert from 'node:assert/strict';
import { CompactSign, SignJWT, exportJWK, generateKeyPair } from 'jose';
import { assurance, adminClient, adminAudience, fixtureRealm, fixtureSigningKey, ownedRealm, allowsFixtureAdmin, totp, verifyFixtureToken, uniqueTokenJson } from './admin-mfa-contract.mjs';

const issuer = 'https://localhost:12345/realms/merchora-mfa-admin-' + '0'.repeat(32);
const now = Date.UTC(2026, 11, 16), seconds = now / 1000;
const { publicKey, privateKey } = await generateKeyPair('RS256');
const jwks = { keys: [{ ...await exportJWK(publicKey), kid: 'synthetic-unit-key', alg: 'RS256', use: 'sig' }] };
const claims = { iss: issuer, sub: 'synthetic-subject', aud: adminAudience, azp: adminClient, typ: 'Bearer',
  acr: assurance, auth_time: seconds - 1, iat: seconds, exp: seconds + 10 };
const signed = async payload => new SignJWT(payload).setProtectedHeader({ alg: 'RS256', typ: 'JWT', kid: 'synthetic-unit-key' }).sign(privateKey);
const verify = (token, extra = {}) => verifyFixtureToken(token, jwks, { issuer, now, ...extra });

test('MFA fixture: scoped realms and PKCE-only confidential browser clients', () => {
  const realm = fixtureRealm({ name: 'merchora-mfa-admin-' + '0'.repeat(32), callback: 'https://localhost:12345/callback',
    password: 'synthetic-test-input', seed: 'synthetic-test-input', secret: 'synthetic-test-input' });
  assert.equal(realm.registrationAllowed, false); assert.equal(realm.otpPolicyCodeReusable, false);
  assert.equal(realm.clients[0].attributes['minimum.acr.value'], assurance);
  for (const client of realm.clients.filter(client => !client.bearerOnly)) {
    assert.equal(client.publicClient, false); assert.equal(client.directAccessGrantsEnabled, false);
    assert.equal(client.serviceAccountsEnabled, false); assert.equal(client.implicitFlowEnabled, false);
    assert.equal(client.attributes['pkce.code.challenge.method'], 'S256'); assert.equal(client.attributes['use.refresh.tokens'], 'false');
    assert.deepEqual(client.optionalClientScopes, []);
  }
  assert.ok(realm.authenticationFlows.every(flow => !flow.authenticationExecutions.some(step => step.authenticator === 'auth-cookie')));
  assert.ok(realm.authenticatorConfig.every(config => config.config['loa-max-age'] === '0'));
  assert.equal(ownedRealm('merchora-admin'), false); assert.equal(ownedRealm('master'), false);
  assert.throws(() => fixtureRealm({ name: 'merchora', callback: 'https://localhost:12345/callback' }));
  const realms = ['merchora-mfa-admin-', 'merchora-mfa-public-'].map(prefix => prefix + '0'.repeat(32));
  assert.equal(allowsFixtureAdmin('POST', '/realms', { realm: realms[0] }, realms), true);
  assert.equal(allowsFixtureAdmin('GET', `/realms/${realms[0]}/clients`, null, realms), true);
  assert.equal(allowsFixtureAdmin('PUT', `/realms/${realms[0]}/clients/generated`, null, realms), true);
  for (const [method, path, body] of [['POST', '/realms', { realm: 'merchora-admin' }], ['GET', '/realms', null],
    ['PUT', '/realms/master', {}], ['GET', '/realms/merchora/clients', null], ['DELETE', `/realms/${realms[0]}`, null],
    ['PUT', `/realms/${realms[0]}-other/clients`, null], ['GET', `/realms/${realms[0]}/../master`, null],
    ['GET', `/realms/${realms[0]}/%2e%2e/master`, null], ['GET', `/realms/${realms[0]}/%252e%252e/master`, null],
    ['GET', `/realms/${realms[0]}/clients#fragment`, null], ['POST', '/serverinfo', {}]])
    assert.equal(allowsFixtureAdmin(method, path, body, realms), false);
});

test('MFA fixture: TOTP agrees with the RFC 6238 SHA1 test vector', () => {
  assert.equal(totp('12345678901234567890', 59000), '287082');
});

test('MFA fixture: signing rollover permits only the exact generated Admin key component', () => {
  const realms = ['merchora-mfa-admin-', 'merchora-mfa-public-'].map(prefix => prefix + '0'.repeat(32));
  const key = fixtureSigningKey(realms[0]), path = `/realms/${realms[0]}/components`;
  assert.equal(allowsFixtureAdmin('POST', path, key, realms), true);
  for (const changed of [{ ...key, parentId: realms[1] }, { ...key, providerId: 'java-keystore' }, { ...key, id: 'existing' },
    { ...key, config: { ...key.config, priority: ['999'] } }]) assert.equal(allowsFixtureAdmin('POST', path, changed, realms), false);
  assert.equal(allowsFixtureAdmin('POST', '/realms/merchora-admin/components', key, realms), false);
  assert.throws(() => fixtureSigningKey(realms[1]));
});

test('MFA verifier: valid synthetic unit signature and separate ID nonce contract', async () => {
  assert.equal((await verify(await signed(claims))).sub, claims.sub);
  const id = await signed({ ...claims, aud: adminClient, typ: 'ID', nonce: 'synthetic-nonce' });
  assert.equal((await verify(id, { idToken: true, nonce: 'synthetic-nonce' })).sub, claims.sub);
  await assert.rejects(verify(id)); await assert.rejects(verify(id, { idToken: true, nonce: 'wrong' }));
});

test('MFA verifier: signed wrong issuer/client/audience/assurance and missing claims deny', async () => {
  for (const change of [{ iss: issuer + '-other' }, { azp: 'public-client' }, { aud: 'merchora-api' }, { acr: '1' },
    { acr: [assurance, '1'] }, { typ: 'ID' }, { sub: '' }, { auth_time: undefined }, { auth_time: String(seconds) },
    { iat: undefined }, { exp: undefined }, { iat: seconds + 31 }, { auth_time: seconds + 31 },
    { auth_time: seconds - 331 }, { exp: seconds + 301 }, { exp: seconds }, { auth_time: seconds - 100, iat: seconds - 131 }])
    await assert.rejects(verify(await signed({ ...claims, ...change })));
});

test('MFA verifier: exact authentication freshness and clock-tolerance boundaries', async () => {
  assert.ok(await verify(await signed({ ...claims, auth_time: seconds - 330 })));
  assert.ok(await verify(await signed({ ...claims, auth_time: seconds + 30 })));
  const expiry = await signed({ ...claims, iat: seconds - 40, exp: seconds - 29, auth_time: seconds - 40 });
  assert.ok(await verify(expiry));
  await assert.rejects(verify(expiry, { now: now + 2000 }));
});

test('MFA verifier: forged signatures and untrusted keys deny', async () => {
  const token = await signed(claims); const parts = token.split('.');
  parts[1] = Buffer.from(JSON.stringify({ ...claims, auth_time: seconds + 1 })).toString('base64url');
  await assert.rejects(verify(parts.join('.')));
  const other = await generateKeyPair('RS256');
  const forged = await new SignJWT(claims).setProtectedHeader({ alg: 'RS256', typ: 'JWT', kid: 'synthetic-unit-key' }).sign(other.privateKey);
  await assert.rejects(verify(forged));
});

test('MFA verifier: duplicate and escaped-alias claims reject even valid signatures', async () => {
  for (const duplicate of ['"acr":"1","acr":"' + assurance + '"', '"acr":"1","a\\u0063r":"' + assurance + '"']) {
    const body = JSON.stringify(claims).slice(0, -1) + ',' + duplicate + '}';
    const token = await new CompactSign(Buffer.from(body)).setProtectedHeader({ alg: 'RS256', typ: 'JWT', kid: 'synthetic-unit-key' }).sign(privateKey);
    await assert.rejects(verify(token));
  }
  assert.throws(() => uniqueTokenJson('a'.repeat(32769))); assert.throws(() => uniqueTokenJson('bad'));
});
