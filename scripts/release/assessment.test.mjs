import test from 'node:test';
import assert from 'node:assert/strict';
import {assess} from './assessment.mjs';

test('assessment cannot confer release authority even on a clean checkout',()=>{
  for(const dirty of [true,false]){
    const report=assess('a'.repeat(40),dirty);
    assert.equal(report.decision,'HOLD');
    assert.equal(report.pending.length,11);
    assert.equal(report.publication,false);
    assert.equal(report.paidAI,false);
    assert.equal(report.dirty,dirty);
  }
  assert.throws(()=>assess('main',false));
});
