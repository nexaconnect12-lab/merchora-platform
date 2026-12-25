import { test } from 'node:test';
import assert from 'node:assert/strict';
import { randomBytes } from 'node:crypto';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { readSettings, sameOrigin, cookieNames, cookieOptions } from '../lib/config.ts';
import { SessionStore } from '../lib/session-store.ts';

const env = () => ({ SELLER_WEB_ORIGIN: 'http://127.0.0.1:3000', SELLER_API_ORIGIN: 'http://127.0.0.1:5000', SELLER_OIDC_ISSUER: 'http://localhost:8080/realms/test', SELLER_OIDC_CLIENT_ID: 'test-web', SELLER_OIDC_CLIENT_SECRET: 'fixture-only', SELLER_SESSION_KEY: randomBytes(32).toString('hex'), SELLER_SESSION_DATABASE: ':memory:' });
test('URLs fail closed outside HTTPS or explicit HTTP loopback and secrets are required', () => {
  assert.equal(readSettings(env()).secure, false);
  for (const patch of [{SELLER_WEB_ORIGIN:'http://example.invalid'}, {SELLER_API_ORIGIN:'http://127.0.0.1:5000/path'}, {SELLER_OIDC_ISSUER:'http://user:password@localhost:8080/realm'}, {SELLER_SESSION_KEY:'short'}, {SELLER_OIDC_CLIENT_SECRET:'replace-with-secret'}, {SELLER_WEB_ORIGIN:'https://seller.example.invalid'}]) assert.throws(() => readSettings({...env(), ...patch}));
  const config = readSettings({...env(), SELLER_WEB_ORIGIN:'https://seller.example.invalid', SELLER_API_ORIGIN:'https://api.example.invalid', SELLER_OIDC_ISSUER:'https://id.example.invalid/realms/merchora'});
  assert.equal(config.secure, true); assert.equal(cookieNames(config).session, '__Host-merchora-seller');
  assert.deepEqual(cookieOptions(config, 0), {httpOnly:true, secure:true, sameSite:'lax', path:'/', maxAge:0});
});
test('state-changing requests require the exact configured origin', () => {
  const config = readSettings(env());
  for (const origin of [undefined,'http://evil.invalid','http://localhost:3000','null']) assert.equal(sameOrigin(new Request(config.origin, {method:'POST', headers:origin ? {origin} : {}}), config), false);
  assert.equal(sameOrigin(new Request(config.origin, {method:'POST', headers:{origin:config.origin}}), config), true);
  assert.equal(sameOrigin(new Request(config.origin, {method:'POST', headers:{origin:config.origin,'sec-fetch-site':'cross-site'}}), config), false);
});
test('login transactions are single-use, bounded by expiry, and separate from sessions', () => {
  const store = new SessionStore(':memory:', randomBytes(32).toString('hex'));
  try {
    const id = store.create('login', {state:'state',nonce:'nonce',verifier:'verifier'}, Date.now()+1000);
    assert.match(id, /^[A-Za-z0-9_-]{43}$/); assert.equal(store.get(id,'session'), null);
    assert.deepEqual(store.get(id,'login',true), {state:'state',nonce:'nonce',verifier:'verifier'}); assert.equal(store.get(id,'login',true), null);
    const expired = store.create('session', {accessToken:'secret',subject:'subject'}, Date.now()-1);
    assert.equal(store.get(expired,'session'), null); assert.equal(store.get('forged','session'), null);
  } finally { store.close(); }
});
test('tokens and cookie values are encrypted/hashed on disk, survive restart, and logout revokes them', () => {
  const path = mkdtempSync(join(tmpdir(), 'merchora-session-test-')), db = join(path,'session.sqlite'), key = randomBytes(32).toString('hex');
  try {
    let store = new SessionStore(db,key);
    const id = store.create('session', {accessToken:'private-access-token-marker',subject:'private-subject-marker'}, Date.now()+10000); store.close();
    const bytes = readFileSync(db); assert.equal(bytes.includes(Buffer.from(id)),false); assert.equal(bytes.includes(Buffer.from('private-access-token-marker')),false); assert.equal(bytes.includes(Buffer.from('private-subject-marker')),false);
    store = new SessionStore(db,key); assert.deepEqual(store.get(id,'session'), {accessToken:'private-access-token-marker',subject:'private-subject-marker'}); store.remove(id); assert.equal(store.get(id,'session'),null); store.close();
  } finally { rmSync(path,{recursive:true,force:true}); }
});
test('a changed encryption key cannot decrypt an existing session', () => {
  const path = mkdtempSync(join(tmpdir(), 'merchora-session-key-test-')), db = join(path,'session.sqlite');
  try {
    let store = new SessionStore(db,randomBytes(32).toString('hex')); const id = store.create('session',{accessToken:'secret',subject:'subject'},Date.now()+10000); store.close();
    store = new SessionStore(db,randomBytes(32).toString('hex')); assert.equal(store.get(id,'session'),null); store.close();
  } finally { rmSync(path,{recursive:true,force:true}); }
});
