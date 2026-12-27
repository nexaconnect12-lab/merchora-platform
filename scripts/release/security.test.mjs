import test from 'node:test';
import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {packet} from './security.mjs';

const paths=execFileSync('git',['ls-files','-z']).toString().split('\0');
const revision='a'.repeat(40);
test('security packet refuses incomplete or dirty scope',()=>{
  assert.throws(()=>packet(revision,true,paths,()=>''),/Clean/);
  assert.throws(()=>packet(revision,false,paths.filter(p=>!p.endsWith('pubspec.lock')),()=>''),/dependency/);
  assert.throws(()=>packet(revision,false,paths.filter(p=>!p.endsWith('/custody.mjs')),()=>''),/review input/);
});
test('deterministic review scope emits no input contents or approval',()=>{
  const read=path=>{
    assert.ok(!path.includes('.env'));
    return 'synthetic private value';
  };
  const result=packet(revision,false,[...paths,'apps/customer-mobile/.env'],read);
  assert.deepEqual(result,packet(revision,false,[...paths].reverse(),read));
  assert.ok(!JSON.stringify(result).includes('synthetic private value'));
  assert.equal(result.release.decision,'HOLD');
  assert.equal(result.externalTransfer,false);
  assert.ok(result.controls.every(c=>c.status==='unreviewed'));
  assert.equal(result.independentReview,'pending');
  assert.notDeepEqual(packet(revision,false,paths,()=> 'changed').inputs,result.inputs);
});
