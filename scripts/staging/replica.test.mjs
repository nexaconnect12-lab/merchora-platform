import {test} from 'node:test';
import assert from 'node:assert/strict';
import {generateKeyPairSync} from 'node:crypto';
import {seal,unseal} from './replica.mjs';

test('replica requires trusted receipt, exact generation and recipient',()=>{
  const pair=()=>generateKeyPairSync('rsa',{modulusLength:3072});
  const {publicKey,privateKey}=pair();
  const parts={archive:Buffer.from('private archive'),media:Buffer.from('original'),realms:Buffer.from('private identities')};
  const {data,receipt}=seal(parts,'one',publicKey);
  assert.deepEqual(unseal(data,receipt,privateKey),parts);
  assert.ok(!data.includes(parts.archive));
  assert.throws(()=>unseal(data,receipt,pair().privateKey));
  assert.throws(()=>unseal(data,{...receipt,name:'two'},privateKey));
  data[413]^=1;
  assert.throws(()=>unseal(data,receipt,privateKey));
});
