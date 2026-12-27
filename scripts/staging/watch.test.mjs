import test from 'node:test';
import assert from 'node:assert/strict';
import {alerts} from './watch.mjs';
import {sample} from './monitor.mjs';

test('monitor distinguishes pending, stale, failed and missing evidence',async()=>{
  const now=Date.now(),names=['stage-'+now+'-a','b','c'];
  const ok={state:'passed',newest:names[0],verified:3,finished:new Date(now).toISOString()};
  assert.deepEqual(alerts(names,ok,now),[]);
  assert.deepEqual(alerts(names,{...ok,newest:'b'},now),['new-generation-pending']);
  assert.equal(alerts(names,ok,now+49*3600000).length,2);
  assert.ok(alerts(names,{...ok,state:'failed'},now).length);
  assert.equal(alerts([],null).length,3);
  assert.equal((await sample(async()=>({status:204}))).state,'exposure');
});
