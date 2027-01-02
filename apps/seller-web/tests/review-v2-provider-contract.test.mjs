import { test } from 'node:test';
import assert from 'node:assert/strict';
import { reviewRealm, reviewProfiles, reviewSecurityProfiles, allowsReviewAdmin, ownedReviewRealm } from './review-v2-provider-contract.mjs';
const id = 'a'.repeat(32);
const settings = { id, callback: 'https://localhost:12345/callback', password: 'synthetic-password', secret: 'synthetic-secret',
  seeds: Object.fromEntries(Object.keys(reviewProfiles).map(key => [key, 'synthetic-seed'])) };

test('security workspace callbacks logout and secret remain independent of candidate and business clients',()=>{
  const options={...settings,privileged:true,securityLifecycle:true,securityOrigin:'https://localhost:12347',securitySecret:'c'.repeat(64),candidateOrigin:'https://localhost:12346',candidateSecret:'b'.repeat(64)};
  const realm=reviewRealm(options);for(const client of realm.clients.filter(x=>!x.bearerOnly)){
    const security=client.clientId===reviewProfiles.security.client;assert.equal(client.redirectUris.includes(options.securityOrigin+'/auth/callback'),security);
    if(security){assert.equal(client.secret,options.securitySecret);assert.equal(client.attributes['post.logout.redirect.uris'],options.securityOrigin+'/?signedout=1');}
    else assert.notEqual(client.secret,options.securitySecret);
  }
  for(const patch of [{securityOrigin:'https://foreign.invalid'},{securityOrigin:options.securityOrigin+'/path'},{securitySecret:settings.secret},{securitySecret:options.candidateSecret},{securityLifecycle:false}])assert.throws(()=>reviewRealm({...options,...patch}));
});

test('optional security lifecycle fixture has independent MFA operators and unique purpose clients', () => {
  const realm=reviewRealm({...settings,privileged:true,securityLifecycle:true,seeds:{...settings.seeds,securityPeer:'synthetic-peer-seed'}});
  assert.equal(realm.accessTokenLifespan, 295);
  assert.equal(new Set(realm.clients.map(x=>x.clientId)).size,realm.clients.length);
  for(const key of ['security','securityPeer']) {
    const profile=reviewSecurityProfiles[key],user=realm.users.find(x=>x.username===profile.username);
    assert.deepEqual(user.clientRoles,{[profile.audience]:['review.enrollment.manage','review.enrollment.approve','review.authority.deny']});
    assert.equal(user.credentials.filter(x=>x.type==='otp').length,1);
  }
  assert.deepEqual(reviewProfiles.security.roles,['review.enrollment.manage']);
  assert.equal(reviewRealm({...settings,privileged:true}).users.some(x=>x.username==='fixture-security-peer'),false);
});

test('candidate callback is exact and isolated to the generated candidate client',()=>{
  const options={...settings,privileged:true,securityLifecycle:true,seeds:{...settings.seeds,securityPeer:'synthetic-peer-seed'},candidateOrigin:'https://localhost:12346',candidateSecret:'b'.repeat(64)};
  const realm=reviewRealm(options);
  for(const client of realm.clients.filter(c=>!c.bearerOnly))assert.equal(client.redirectUris.includes(options.candidateOrigin+'/candidate/callback'),client.clientId===reviewProfiles.candidate.client);
  for(const origin of ['https://foreign.invalid','http://localhost:12346','https://localhost:12346/path'])assert.throws(()=>reviewRealm({...options,candidateOrigin:origin}));
  assert.throws(()=>reviewRealm({...options,securityLifecycle:false}));
  assert.notEqual(realm.clients.find(x=>x.clientId===reviewProfiles.candidate.client).secret,realm.clients.find(x=>x.clientId===reviewProfiles.security.client).secret);
  assert.throws(()=>reviewRealm({...options,candidateSecret:settings.secret}));
});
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
