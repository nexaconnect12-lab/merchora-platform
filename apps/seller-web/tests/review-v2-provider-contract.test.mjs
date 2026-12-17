import { test } from 'node:test';
import assert from 'node:assert/strict';
import { reviewRealm, reviewProfiles, allowsReviewAdmin, ownedReviewRealm } from './review-v2-provider-contract.mjs';
const id = 'a'.repeat(32);
const settings = { id, callback: 'https://localhost:12345/callback', password: 'synthetic-password', secret: 'synthetic-secret',
  seeds: Object.fromEntries(Object.keys(reviewProfiles).map(key => [key, 'synthetic-seed'])) };
test('generated purpose clients have exact isolated audiences roles MFA PKCE and no service grants', () => {
  const realm = reviewRealm({ ...settings, privileged: true }); assert.ok(ownedReviewRealm(realm.realm));
  const clients = realm.clients.filter(c => !c.bearerOnly); assert.equal(clients.length, 4);
  for (const client of clients) { assert.equal(client.directAccessGrantsEnabled, false); assert.equal(client.serviceAccountsEnabled, false);
    assert.equal(client.attributes['pkce.code.challenge.method'], 'S256'); assert.equal(client.attributes['minimum.acr.value'], 'urn:merchora:admin:mfa'); }
  assert.equal(new Set(clients.map(c => c.protocolMappers[0].config['included.custom.audience'])).size, 4);
  assert.deepEqual(realm.users.find(u => u.username === 'fixture-candidate').clientRoles, {});
  assert.deepEqual(realm.users.find(u => u.username === 'fixture-completer').clientRoles['merchora-review-api-v2'], ['review.read']);
});
test('public realm cannot mint review privileges and mutation allowlist stays in exact owned realms', () => {
  const realm = reviewRealm({ ...settings, privileged: false }); assert.equal(realm.realm, 'merchora-review-public-' + id);
  assert.deepEqual(realm.roles.client['merchora-api'], []); assert.equal(realm.authenticationFlows, undefined);
  assert.equal(allowsReviewAdmin('POST', '/realms', realm, id), true);
  for (const [method, path, body] of [['POST', '/realms', { realm: 'master' }], ['GET', '/realms/master', null], ['DELETE', '/realms/' + realm.realm, null], ['PUT', '/realms/' + realm.realm, {}]])
    assert.equal(allowsReviewAdmin(method, path, body, id), false);
});
test('decision fixture adds only exact business case permissions and preserves independent read/completion purposes',()=>{
  const ordinary=reviewRealm({...settings,privileged:true}), decision=reviewRealm({...settings,privileged:true,decisions:true});
  const roles=realm=>realm.users.find(x=>x.username==='reviewer').clientRoles['merchora-review-api-v2'];
  assert.deepEqual(roles(ordinary),['review.read','review.decide']);assert.deepEqual(roles(decision),['review.read','review.decide','review.decision.suspend','review.decision.reopen']);
  assert.deepEqual(decision.users.find(x=>x.username==='fixture-completer').clientRoles['merchora-review-api-v2'],['review.read']);
  assert.deepEqual(decision.users.find(x=>x.username==='fixture-candidate').clientRoles,{});
  assert.ok(!decision.roles.client['merchora-review-security-api-v2'].some(x=>x.name.startsWith('review.decision.')));
  assert.deepEqual(reviewProfiles.business.roles,['review.read','review.decide']);
});
