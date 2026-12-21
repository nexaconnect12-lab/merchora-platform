import test from 'node:test';
import assert from 'node:assert/strict';
import { copyFileSync, mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { DatabaseSync } from 'node:sqlite';
import { destinations, Delivery, hash, planFor, proof } from './source-delivery.mjs';

const source={kind:'ok',digest:hash('withdrawal'),binding:hash('candidate'),epoch:2,
  generation:4,recoveryBlocked:true,managed:false};
const profile={binding:source.binding,dedicated:true,client:'merchora-source-candidate-client',
  session:hash('session'),purpose:'Candidate',instances:['east','west']};
const plan=planFor(source,profile);
const keys=Object.fromEntries(destinations.map(d=>[d,hash(['synthetic',d])]));
const witness=()=>({});
function fixture(t){
  const directory=mkdtempSync(join(tmpdir(),'merchora-s6-'));
  const file=join(directory,'ledger.sqlite');
  const anchor=witness();
  let db=new Delivery(file,plan,keys,anchor);
  t.after(()=>{db.close();rmSync(directory,{recursive:true,force:true});});
  return {file,anchor,db,restart(){db.close();db=new Delivery(file,plan,keys,anchor);return db;}};
}
function verify(db,d){
  const claim=db.claim(d,100);
  db.settle(proof(keys[d],claim,true,true),101);
  return claim;
}

test('containment refuses shared subjects, foreign purposes, missing scopes and roster drift',()=>{
  for(const change of [{dedicated:false},{purpose:'Seller'},{client:'other'},{binding:hash('other')},
    {instances:['east']},{instances:['west','west']},{instances:['east','west','unexpected']}])
    assert.throws(()=>planFor(source,{...profile,...change}));
  for(const change of [{managed:true},{recoveryBlocked:false},{digest:null},{generation:0},{epoch:0}])
    assert.throws(()=>planFor({...source,...change},profile));
});
test('only a complete current roster with independent receipts confirms and recovery stays fenced',t=>{
  const {db}=fixture(t);
  for(const d of destinations) {
    assert.equal(db.status(plan,destinations).reconciliation,'Pending');
    verify(db,d);
  }
  assert.deepEqual(db.status(plan,destinations),{reconciliation:'Confirmed',managedEnabled:false,recoveryBlocked:true});
  for(const roster of [[],['east','west'],['provider','east','east'],[...destinations,'unlisted'],null])
    assert.equal(db.status(plan,roster).reconciliation,'Blocked');
  for(const other of [null,{...plan,generation:5},{...plan,epoch:1},planFor(source,{...profile,session:hash('new')})])
    assert.equal(db.status(other,destinations).reconciliation,'Blocked');
});
test('lease expiry, favorable probes and late provider results cannot clear unknown delivery',t=>{
  const f=fixture(t);
  const claim=f.db.claim('provider',100);
  for(const [post,quiet] of [[true,false],[false,true],[false,false]])
    assert.throws(()=>f.db.settle(proof(keys.provider,claim,post,quiet),101));
  assert.equal(f.db.status(plan,destinations,claim.deadline).reconciliation,'Blocked');
  assert.throws(()=>f.db.settle(proof(keys.provider,claim,true,true),claim.deadline));
  f.db.unknown(claim);
  const db=f.restart();
  assert.throws(()=>db.claim('provider'));
  assert.throws(()=>db.probe('provider'));
  assert.throws(()=>db.settle(proof(keys.provider,claim,true,true),110));
  assert.equal(db.status(plan,destinations).reconciliation,'Blocked');
});
test('wrong credentials, ticket, target and stale result cannot overwrite a claim',t=>{
  const {db}=fixture(t);
  const claim=db.claim('east',100);
  assert.throws(()=>db.claim('east',101));
  assert.throws(()=>db.settle(proof(keys.west,claim,true,true),101));
  for(const other of [{...claim,ticket:'foreign'},{...claim,plan:{...plan,epoch:3}},{...claim,destination:'west'}])
    assert.throws(()=>db.settle(proof(keys.east,other,true,true),101));
  const result=proof(keys.east,claim,true,true);
  db.settle(result,102);
  assert.throws(()=>db.settle(result,103));
  assert.throws(()=>db.unknown(claim));
});
test('lost reply needs the matching bounded, fresh persisted receipt probe',t=>{
  const f=fixture(t);
  const sent=f.db.claim('west',10);
  f.db.unknown(sent);
  const first=f.db.probe('west',20);
  assert.throws(()=>f.db.settle(proof(keys.west,first,true,true),5020));
  const db=f.restart();
  const next=db.probe('west',5021);
  assert.throws(()=>db.settle(proof(keys.west,first,true,true),5022));
  assert.throws(()=>db.settle(proof(keys.west,sent,true,true),5022));
  db.settle(proof(keys.west,next,true,true),5022);
  assert.throws(()=>db.probe('west'));
});
test('restart never replenishes the five probe limit',t=>{
  const f=fixture(t);
  f.db.unknown(f.db.claim('east'));
  for(let i=0;i<5;i++) f.db.probe('east');
  const db=f.restart();
  assert.throws(()=>db.probe('east'));
  assert.equal(db.status(plan,destinations).reconciliation,'Blocked');
});
test('stale backup, missing witness, generation reuse and key substitution fail closed',t=>{
  const f=fixture(t);
  const backup=f.file+'.backup';
  copyFileSync(f.file,backup);
  verify(f.db,'provider');
  assert.throws(()=>new Delivery(backup,plan,keys,f.anchor));
  assert.throws(()=>new Delivery(f.file,plan,keys,{}));
  assert.throws(()=>new Delivery(f.file,planFor({...source,generation:5},profile),keys,f.anchor));
  assert.throws(()=>new Delivery(f.file,plan,{...keys,west:hash('rotated')},f.anchor));
  assert.throws(()=>new Delivery(f.file,plan,{...keys,east:keys.west},f.anchor));
});
test('audit insert failure rolls back settlement and retained history cannot be rewritten',t=>{
  const {db,file}=fixture(t);
  const claim=db.claim('east',10);
  const result=proof(keys.east,claim,true,true);
  const fault=new DatabaseSync(file);
  try {
    fault.exec("CREATE TRIGGER fail BEFORE INSERT ON audit BEGIN SELECT RAISE(ABORT,'test'); END;");
    assert.throws(()=>db.settle(result,11));
    fault.exec('DROP TRIGGER fail');
    db.settle(result,12);
    assert.throws(()=>fault.exec('DELETE FROM audit'));
    assert.throws(()=>fault.exec("UPDATE audit SET state='verified'"));
    fault.exec("DELETE FROM effect WHERE destination='west'");
    assert.throws(()=>db.status(plan,destinations));
  } finally { fault.close(); }
});
