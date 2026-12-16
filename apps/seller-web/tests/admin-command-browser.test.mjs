import test from 'node:test';
import assert from 'node:assert/strict';
import { fixtureRealm, adminAudience, adminClient } from './admin-mfa-contract.mjs';
import { commandEdgeAllows } from './admin-command-browser.mjs';

const input = { name: 'merchora-mfa-admin-' + 'a'.repeat(32), callback: 'https://localhost:12345/callback', bffOrigin: 'https://localhost:14443',
  password: 'synthetic', seed: 'synthetic', secret: 'synthetic' };
test('Command fixture grants exact command roles only to the generated reviewer/client', () => {
  const realm = fixtureRealm({ ...input, commands: true });
  assert.deepEqual(realm.users.find(user => user.username === 'reviewer').clientRoles[adminAudience], ['verification.read', 'verification.decide', 'verification.suspend', 'verification.reopen']);
  const reader = realm.users.find(user => user.username === 'fixture-reader'); assert.deepEqual(reader.clientRoles[adminAudience], ['verification.read']);
  assert.ok(reader.credentials.some(credential => credential.type === 'otp'));
  assert.deepEqual(realm.users.find(user => user.username === 'unenrolled').clientRoles[adminAudience], ['verification.read']);
  assert.deepEqual(realm.clientScopeMappings[adminAudience].find(mapping => mapping.client !== adminClient).roles, ['verification.read']);
  assert.equal(realm.browserFlow, 'fixture-full-mfa'); assert.equal(realm.registrationAllowed, false);
});
test('Read fixtures retain only read roles and command fixtures reject incomplete/public scope', () => {
  const realm = fixtureRealm(input); assert.equal(realm.users.length, 2);
  assert.ok(realm.users.every(user => user.clientRoles[adminAudience].join(',') === 'verification.read'));
  assert.throws(() => fixtureRealm({ ...input, commands: true, bffOrigin: undefined }));
  assert.throws(() => fixtureRealm({ ...input, commands: true, privileged: false }));
  assert.throws(() => fixtureRealm({ ...input, commands: true, name: 'merchora-mfa-public-' + 'a'.repeat(32) }));
});
test('Real command edge permits only bounded private read and decision paths', () => {
  const seller = '11111111-1111-1111-1111-111111111111', operation = '22222222-2222-2222-2222-222222222222', path = '/api/admin/seller-verifications/' + seller;
  for (const route of ['/api/admin/seller-verifications?pageSize=2', path, path + '/decision-context', path + '/decisions/' + operation]) assert.equal(commandEdgeAllows('GET', route), true);
  assert.equal(commandEdgeAllows('POST', path + '/decisions'), true);
});
test('Real command edge refuses arbitrary hosts, methods, paths, aliases and command paths on read routes', () => {
  const path = '/api/admin/seller-verifications/11111111-1111-1111-1111-111111111111';
  for (const [method, route] of [['DELETE', path + '/decisions'], ['POST', path], ['POST', path + '/decision-context'], ['GET', path + '/decisions'],
    ['GET', 'https://unrelated.invalid' + path], ['GET', path + '/%2e%2e/decisions'], ['GET', path + '/decision-context?actor=forged'],
    ['GET', '/api/account/profile'], ['GET', path + '/decisions/00000000-0000-0000-0000-000000000000']]) assert.equal(commandEdgeAllows(method, route), false);
});
