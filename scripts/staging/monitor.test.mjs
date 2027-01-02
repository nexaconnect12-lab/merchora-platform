import test from 'node:test';
import assert from 'node:assert/strict';
import {sample,monitor} from './monitor.mjs';

test('health separates liveness, readiness and anonymous gateway failures without payloads',async()=>{
  for(const [codes,state] of [
    [[200,200,401],'healthy'],[[200,503,401],'unready'],[[503,503,401],'down'],
    [[200,200,502],'gateway'],[[200,200,200],'exposure']
  ]){
    const point=await sample(async()=>({status:codes.shift(),text:'sensitive'}));
    assert.equal(point.state,state);
    assert.ok(!JSON.stringify(point).includes('sensitive'));
  }
  assert.equal((await sample(async()=>{throw Error('transport');})).state,'down');
  await assert.rejects(monitor(async()=>({status:200}),()=>{}).probe());
});
