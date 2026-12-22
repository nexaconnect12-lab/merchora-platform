import test from 'node:test';
import assert from 'node:assert/strict';
import {quickScope} from '../lib/quick-scope.ts';
import {derive,seal,unseal,maxBytes} from '../public/quick/vault.js';

test('Local workspaces use issuer, subject, tenant and store independently',()=>{
  const scope=quickScope('iss','sub','tenant','store');
  assert.match(scope,/^[a-f0-9]{64}$/);
  assert.equal(scope,quickScope('iss','sub','tenant','store'));
  for (const other of [['iss2','sub','tenant','store'],['iss','sub2','tenant','store'],
    ['iss','sub','tenant2','store'],['iss','sub','tenant','store2']]) {
    assert.notEqual(scope,quickScope(...other));
  }
});

test('Vault authenticates scope, product names, order and exact photo bytes',async()=>{
  const scope='synthetic-store';
  const salt=crypto.getRandomValues(new Uint8Array(16));
  const key=await derive(crypto.randomUUID(),salt,scope);
  assert.equal(key.extractable,false);
  const drafts=[{id:'A',name:'synthetic private product',photos:[new Blob(['photo contents'],{type:'image/png'})]},
    {id:'B',name:'second',photos:[]}];
  const packet=await seal(key,scope,drafts);
  assert.notDeepEqual(packet.iv,(await seal(key,scope,drafts)).iv);
  const serialized=new TextDecoder().decode(packet.data);
  assert.ok(!serialized.includes(drafts[0].name) && !serialized.includes('photo contents'));
  const restored=await unseal(key,scope,packet);
  assert.deepEqual(restored.map(d=>d.name),drafts.map(d=>d.name));
  assert.equal(await restored[0].photos[0].text(),'photo contents');
  assert.equal(restored[0].photos[0].type,'image/png');
  await assert.rejects(unseal(key,'another-store',packet));
  new Uint8Array(packet.data)[1]^=1;
  await assert.rejects(unseal(key,scope,packet));
});

test('Vault refuses oversized snapshots before committing',async()=>{
  await assert.rejects(seal(null,'store',Array(51).fill({photos:[]})),{name:'QuotaExceededError'});
  await assert.rejects(seal(null,'store',[{photos:[new Blob([new Uint8Array(maxBytes)])]}]),{name:'QuotaExceededError'});
});
