import {readFileSync} from 'node:fs';
import test from 'node:test';
import assert from 'node:assert/strict';
import {prepare,inspect} from './devices.mjs';
import {digest} from './evidence.mjs';

const read=path=>readFileSync(path,'utf8');
const expected=prepare(read);
test('a changed callback registration stops preparation',()=>{
  for(const suffix of ['build.gradle.kts','Info.plist']){
    assert.throws(()=>prepare(path=>path.endsWith(suffix)?read(path).replace(/appAuthRedirectScheme|CFBundleURLSchemes/g,'missing'):read(path)),/Callback/);
  }
});
test('physical worksheets start deferred and cover both apps, platforms and vaults',()=>{
  assert.equal(expected.rows.length,4);
  assert.equal(expected.hardwareAuthorized,false);
  assert.equal(expected.distribution,false);
  for(const row of expected.rows){
    assert.equal(row.checks[row.os==='ios'?'keychain':'keystore'],'deferred');
    assert.equal(row.checks[row.app==='seller'?'privateStoreSettings':'duplicateSafeCheckout'],'deferred');
    assert.ok(Object.values(row.checks).every(x=>x==='deferred'));
  }
  assert.ok(inspect(expected,expected,{}).gaps.length>90);
});

test('only complete matching physical rows clear structural checks and HOLD remains',()=>{
  const record=structuredClone(expected),pins={};
  for(const r of record.rows){
    const key=r.app+'-'+r.os;
    pins[key]=digest(key);
    Object.assign(r,{buildSha256:pins[key],model:'Synthetic',physical:true,osVersion:String(r.minimumMajor),
      testedUtc:'2020-01-01T00:00:00Z',testerRole:'mobile-qa',coldStartMs:3000,screenResponseMs:1000});
    for(const name of Object.keys(r.checks))r.checks[name]='pass';
  }
  const check=r=>inspect(r,expected,pins);
  assert.deepEqual(check(record),{decision:'HOLD',gaps:[]});
  for(const patch of [{physical:false},{model:'iOS Simulator'},{osVersion:'15.9'},{model:null},{buildSha256:digest('other')},
    {coldStartMs:3001},{screenResponseMs:1001},{testedUtc:null},{checks:{logout:'blocked'}}]){
    const r=structuredClone(record);
    Object.assign(r.rows[0],patch);
    assert.ok(check(r).gaps.length);
  }
  for(const change of [r=>r.rows.pop(),r=>r.rows[1]=r.rows[0],r=>r.revision='old',r=>r.decision='pass',r=>r.rows[0].serial='forbidden']){
    const r=structuredClone(record);
    change(r);
    assert.throws(()=>check(r));
  }
});
