import test from 'node:test';
import assert from 'node:assert/strict';
import {summary,acceptable} from './load.mjs';

test('load gate checks count, failures, nearest-rank p95 and maximum',()=>{
  const samples=Array.from({length:48},(_,i)=>({ok:true,ms:48-i}));
  const result=summary(samples,1000);
  assert.deepEqual(result,{requests:48,errors:0,p50:24,p95:46,max:48,perSecond:48});
  assert.ok(acceptable(result));
  for(const change of [{requests:47},{errors:1},{p95:2001},{max:5001}])
    assert.ok(!acceptable({...result,...change}));
  assert.throws(()=>summary([],10));
});

test('extended and sustained windows and totals require complete evidence and independent latency budgets',()=>{
  for(const count of [96,120,192,600]){
    const result={requests:count,errors:0,p95:2000,max:5000};
    assert.ok(acceptable(result,count));
    assert.ok(!acceptable(result,count+1));
    assert.ok(!acceptable({...result,errors:1},count));
    assert.ok(!acceptable({...result,p95:2001},count));
  }
});
