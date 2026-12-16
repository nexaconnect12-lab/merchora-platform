import { test } from 'node:test';
import assert from 'node:assert/strict';
import { mkdtempSync, readFileSync, rmSync, realpathSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, sep } from 'node:path';
import { generateKeyPair, exportJWK, SignJWT, CompactSign } from 'jose';
import { readSettings, sameOrigin, names, cookieOptions } from '../lib/config.ts';
import { csrf, matches, readCsrf, allowedApi } from '../lib/security.ts';
import { sessionDeadline, type AdminSession } from '../lib/store.ts';
import { tokenVerifier, uniqueJson, validateProfile } from '../lib/tokens.ts';
import { SessionStore } from '../../../packages/web-session/session-store.ts';

const env = { ADMIN_WEB_ISOLATED_TESTING: '1', ADMIN_WEB_ORIGIN: 'https://localhost:14443', ADMIN_API_ORIGIN: 'https://localhost:15443',
  ADMIN_OIDC_ISSUER: 'https://localhost:18443/realms/merchora-mfa-admin-' + '0'.repeat(32), ADMIN_OIDC_CLIENT_ID: 'fixture-admin-web',
  ADMIN_OIDC_CLIENT_SECRET: 'synthetic-unit-secret', ADMIN_SESSION_KEY: 'a'.repeat(64), ADMIN_SESSION_DATABASE: join(tmpdir(), 'synthetic-admin.sqlite') };
const config = readSettings(env);

test('Admin config defaults closed and refuses shared realms, non-HTTPS and unrelated clients', () => {
  assert.throws(() => readSettings({}));
  for (const change of [{ ADMIN_WEB_ISOLATED_TESTING: '0' }, { ADMIN_WEB_ORIGIN: 'http://localhost:14443' },
    { ADMIN_API_ORIGIN: 'https://remote.invalid' }, { ADMIN_OIDC_ISSUER: 'https://localhost:18443/realms/merchora-admin' },
    { ADMIN_OIDC_CLIENT_ID: 'merchora-seller-web' }, { ADMIN_WEB_ORIGIN: env.ADMIN_API_ORIGIN }, { ADMIN_SESSION_KEY: 'short' }])
    assert.throws(() => readSettings({ ...env, ...change }));
  assert.equal(config.pageSize, 20); assert.equal(cookieOptions(300).secure, true); assert.equal(cookieOptions(300).httpOnly, true);
  assert.notEqual(names.session, '__Host-merchora-seller');
});

test('Admin session actions require exact Origin and action/handle-bound HMAC', () => {
  const token = csrf(config.key, 'synthetic-handle', '/auth/login');
  assert.equal(matches(token, token), true); assert.equal(matches(token, undefined), false);
  assert.equal(matches(token, token + '\n'), false);
  assert.equal(matches(token, csrf(config.key, 'other-handle', '/auth/login')), false);
  assert.equal(matches(token, csrf(config.key, 'synthetic-handle', '/auth/logout')), false);
  assert.equal(sameOrigin(new Request(config.origin, { headers: { origin: config.origin } }), config), true);
  assert.equal(sameOrigin(new Request(config.origin, { headers: { origin: 'https://evil.invalid' } }), config), false);
  assert.equal(sameOrigin(new Request(config.origin, { headers: { origin: config.origin, 'sec-fetch-site': 'cross-site' } }), config), false);
});

test('Admin forms reject duplicate/unknown fields, JSON and oversized streams', async () => {
  const form = (data: string, type = 'application/x-www-form-urlencoded') => new Request(config.origin, { method: 'POST', headers: { 'content-type': type }, body: data });
  assert.equal(await readCsrf(form('_csrf=synthetic')), 'synthetic');
  for (const request of [form('_csrf=a&_csrf=b'), form('_csrf=a&subject=forged'), form('{}', 'application/json'), form('_csrf=' + 'a'.repeat(4097))])
    await assert.rejects(readCsrf(request));
});

test('Admin BFF only constructs bounded review queue/detail GET targets', () => {
  assert.equal(allowedApi('/api/admin/seller-verifications?pageSize=20'), true);
  assert.equal(allowedApi('/api/admin/seller-verifications?pageSize=2&after=opaque_cursor'), true);
  assert.equal(allowedApi('/api/admin/seller-verifications/00000000-0000-0000-0000-000000000001'), true);
  for (const path of ['https://evil.invalid/api', '/api/account/profile', '/api/admin/seller-verifications?pageSize=51',
    '/api/admin/seller-verifications?pageSize=2&after=a&subject=forged', '/api/admin/seller-verifications/../decisions',
    '/api/admin/seller-verifications/00000000-0000-0000-0000-000000000001\n',
    '/api/admin/seller-verifications/00000000-0000-0000-0000-000000000001/decisions']) assert.equal(allowedApi(path), false);
});

test('Admin encrypted sessions survive restart without retaining plaintext handles/tokens and cannot resurrect removed rows', () => {
  const directory = mkdtempSync(join(tmpdir(), 'merchora-admin-unit-')), path = join(directory, 'session.sqlite');
  try {
    let store = new SessionStore(path, config.key);
    const handle = store.create('session', { accessToken: 'synthetic-private-token', subject: 'synthetic-subject' }, Date.now() + 60000);
    const file = readFileSync(path); assert.equal(file.includes(Buffer.from(handle)), false); assert.equal(file.includes(Buffer.from('synthetic-private-token')), false);
    store.close(); store = new SessionStore(path, config.key); assert.equal(store.get<{subject:string}>(handle, 'session')?.subject, 'synthetic-subject');
    store.remove(handle); assert.equal(store.replace(handle, { accessToken: 'do-not-restore', subject: 'synthetic-subject' }, Date.now() + 60000), false);
    store.close();
  } finally { const target = realpathSync(directory); assert.ok(target.startsWith(realpathSync(tmpdir()) + sep + 'merchora-admin-unit-')); rmSync(target, { recursive: true, force: true }); }
});

test('Admin session lifetime uses earliest token, assurance, idle and absolute limits', () => {
  const value: AdminSession = { accessToken: 'synthetic', subject: 'synthetic', issuer: config.issuer, client: config.clientId,
    issuedAt: 0, authenticatedAt: 0, tokenExpires: 1000000, startedAt: 0, seenAt: 0 };
  assert.equal(sessionDeadline(value), 300000);
  assert.equal(sessionDeadline({ ...value, tokenExpires: 200000 }), 200000);
  assert.equal(sessionDeadline({ ...value, authenticatedAt: 2000000, tokenExpires: 3000000 }), 600000);
  assert.equal(sessionDeadline({ ...value, authenticatedAt: 2000000, tokenExpires: 3000000, seenAt: 2000000 }), 1800000);
});

const pair = await generateKeyPair('RS256'), jwk = { ...await exportJWK(pair.publicKey), kid: 'synthetic', alg: 'RS256', use: 'sig' };
const now = Math.floor(Date.now() / 1000);
const claims = { iss: config.issuer, aud: 'merchora-admin-api', sub: 'synthetic-subject', azp: config.clientId, typ: 'Bearer', acr: 'urn:merchora:admin:mfa',
  sid: 'synthetic-session', scope: 'openid', iat: now, exp: now + 180, auth_time: now - 1, resource_access: { 'merchora-admin-api': { roles: ['verification.read'] } } };
const transport: typeof fetch = async input => {
  assert.equal(String(input), config.issuer + '/protocol/openid-connect/certs');
  return Response.json({ keys: [jwk] });
};
const verify = tokenVerifier(config, transport);
const sign = async (value: Record<string, unknown>) => new SignJWT(value).setProtectedHeader({ alg: 'RS256', kid: 'synthetic', typ: 'JWT' }).sign(pair.privateKey);

test('Admin validates actual synthetic test signatures and binds separate ID nonce/subject profile', async () => {
  assert.equal((await verify(await sign(claims), false, 'nonce')).subject, claims.sub);
  const id = await sign({ ...claims, typ: 'ID', aud: config.clientId, nonce: 'nonce' });
  assert.equal((await verify(id, true, 'nonce')).subject, claims.sub);
  await assert.rejects(verify(id, true, 'wrong')); await assert.rejects(verify(id, false, 'nonce'));
  const token = await sign(claims); await assert.rejects(verify(token.slice(0, -4) + 'aaaa', false, 'nonce'));
});

test('Admin assurance/claim/role bounds reject stale, future, downgraded and malformed profiles', () => {
  for (const change of [{ iss: config.issuer + '-other' }, { azp: 'seller-web' }, { acr: '1' }, { sub: '' }, { typ: 'ID' },
    { auth_time: now - 301 }, { auth_time: now + 60 }, { exp: now - 1 }, { exp: now + 301 }, { auth_time: String(now) },
    { resource_access: {} }, { sid: '' }]) assert.throws(() => validateProfile({ ...claims, ...change }, config, false, 'nonce', now * 1000));
});

test('Admin rejects duplicate escaped claim names even when correctly signed', async () => {
  const raw = JSON.stringify(claims).slice(0, -1) + ',"a\\u0063r":"urn:merchora:admin:mfa"}';
  const token = await new CompactSign(Buffer.from(raw)).setProtectedHeader({ alg: 'RS256', kid: 'synthetic', typ: 'JWT' }).sign(pair.privateKey);
  assert.throws(() => uniqueJson(token)); await assert.rejects(verify(token, false, 'nonce'));
});
