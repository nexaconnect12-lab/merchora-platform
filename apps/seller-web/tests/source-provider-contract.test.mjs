import test from 'node:test';
import assert from 'node:assert/strict';
import { sourcePurposes,sourceClient,sourceAudience,sourceRealmName,sourceProviderRealm,allowsSourceProviderAdmin } from './source-provider-contract.mjs';
const id='a'.repeat(32);
const make=purpose=>sourceProviderRealm({id,purpose,callback:'https://localhost:12345/callback',password:'generated-password',seed:'generated-seed',secret:'b'.repeat(64),certificate:'c'.repeat(64)});
for(const purpose of sourcePurposes)test('owned source provider purpose '+purpose,()=>{
  const r=make(purpose),c=r.clients[0];assert.equal(r.realm,sourceRealmName(id,purpose));assert.ok(r.id.length<=36);assert.ok(('merchora-source-peer-'+purpose.toLowerCase()+'-'+id).length<=64);assert.equal(c.clientId,sourceClient(purpose));
  assert.equal(c.standardFlowEnabled,purpose!=='Source');assert.equal(c.serviceAccountsEnabled,purpose==='Source');assert.equal(c.directAccessGrantsEnabled,false);assert.equal(c.implicitFlowEnabled,false);
  assert.deepEqual(r.roles.client[sourceAudience(purpose)],[{name:'source.'+purpose.toLowerCase()}]);assert.equal(c.attributes['access.token.lifespan'],'120');assert.equal(c.attributes['use.refresh.tokens'],'false');
  if(purpose!=='Source'){assert.equal(c.attributes['minimum.acr.value'],'urn:merchora:admin:mfa');assert.equal(c.attributes['pkce.code.challenge.method'],'S256');assert.equal(r.users[0].credentials[1].type,'otp');}
  else{assert.equal(c.attributes['minimum.acr.value'],undefined);assert.deepEqual(c.redirectUris,[]);assert.equal(r.users[0].serviceAccountClientId,c.clientId);}
});
test('source fixture administration is finite and owned',()=>{
  for(const p of sourcePurposes){const r=make(p);assert.ok(allowsSourceProviderAdmin('POST','/realms',r,id));assert.ok(allowsSourceProviderAdmin('GET',`/realms/${r.realm}/users?username=generated-operator&exact=true`,null,id));assert.equal(allowsSourceProviderAdmin('DELETE',`/realms/${r.realm}`,null,id),false);}
  assert.equal(allowsSourceProviderAdmin('POST','/realms',{realm:'shared'},id),false);assert.equal(allowsSourceProviderAdmin('GET','/realms/master/users',null,id),false);
});
test('source profiles cannot select unsafe identity or missing pins',()=>{
  assert.throws(()=>sourceRealmName('shared','Operator'));assert.throws(()=>sourceRealmName(id,'Business'));
  assert.throws(()=>sourceProviderRealm({id,purpose:'Operator',callback:'https://localhost:12345/callback',password:'x',seed:'x',secret:'x',certificate:'not-a-pin'}));
});
test('source purpose mappings and recipient ceilings remain separate',()=>{
  const realms=sourcePurposes.map(make);assert.equal(new Set(realms.map(r=>r.realm)).size,4);assert.equal(new Set(realms.map(r=>r.clients[0].clientId)).size,4);
  for(const r of realms){const m=r.clients[0].protocolMappers;assert.equal(m.find(x=>x.name==='fixture-cnf').config['jsonType.label'],'JSON');assert.equal(m.find(x=>x.name==='fixture-role').config['id.token.claim'],'false');}
});
test('realm assembly does not mutate another generated profile',()=>{
  const operator=make('Operator');operator.clients[0].redirectUris.push('https://unapproved.invalid');assert.deepEqual(make('Candidate').clients[0].redirectUris,['https://localhost:12345/callback']);
});
