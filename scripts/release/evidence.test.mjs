import test from 'node:test';
import assert from 'node:assert/strict';
import {generateKeyPairSync,sign} from 'node:crypto';
import {authenticate,digest,reviewed} from './evidence.mjs';

test('independent evidence binds signer, purpose, time, revision and candidate',()=>{
  const {privateKey,publicKey}=generateKeyPairSync('ed25519');
  const pem=publicKey.export({type:'spki',format:'pem'});
  const pin=digest(publicKey.export({type:'spki',format:'der'}));
  const artifact=digest('build');
  const bytes=Buffer.from(JSON.stringify({schema:1,scope:'review',revision:'r',artifact,issued:10,expires:20}));
  const args=[bytes,sign(null,bytes,privateKey),pem,pin,'review','r',artifact,11];
  assert.equal(authenticate(...args).scope,'review');
  for(const [i,value] of [[0,Buffer.from('{}')],[3,digest('other')],[4,'production'],[5,'s'],[6,digest('new')],[7,9],[7,20]]){
    assert.throws(()=>authenticate(...args.with(i,value)));
  }
});
test('review fails closed on missing, incomplete, duplicate or unresolved controls',()=>{
  const packet=JSON.stringify({controls:[{id:'a'},{id:'b'}]});
  const ok={packet:digest(packet),report:digest('report'),independent:true,unresolved:0,passed:['b','a'],decision:'accepted'};
  assert.ok(reviewed(ok,packet));
  assert.ok(!reviewed(null,packet));
  for(const change of [{independent:false},{passed:['a']},{passed:['a','a']},{unresolved:1},{packet:digest('old')}]){
    assert.ok(!reviewed({...ok,...change},packet));
  }
});
