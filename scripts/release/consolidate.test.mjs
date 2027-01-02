import test from 'node:test';
import assert from 'node:assert/strict';
import {consolidate} from './consolidate.mjs';

test('local acceptance cannot promote commercial gates or reuse inconsistent evidence',()=>{
  const revision='a'.repeat(40),decision='HOLD',launch=decision;
  const started='2026-01-01T00:00:00Z',finished='2026-01-01T00:05:00Z';
  const args=[revision,{revision,decision,started,finished,local:'passed',evidence:{coverage:false,infrastructure:false,evidence:false}},
    {revision,decision,started,finished,state:'passed'},{revision,launch,complete:false,rows:[{family:'ios',verified:false}]},
    {revision,launch,productionVerified:false,localVerified:true}];
  const result=consolidate(...args);
  assert.equal(result.release.pending.length,11);
  assert.equal(result.release.publication,false);
  assert.deepEqual(result.missingScans,['ios']);
  for(const [i,change] of [[1,{local:'failed'}],[2,{revision:'old'}],[2,{started:'2025-01-01'}],
    [3,{complete:true}],[4,{localVerified:false}],[4,{launch:'approved'}]]){
    assert.throws(()=>consolidate(...args.with(i,{...args[i],...change})));
  }
});
