import test from 'node:test';
import assert from 'node:assert/strict';
import {digest} from './evidence.mjs';
import {revision} from './freeze.mjs';
import {objectives} from './targets.mjs';
import {checks,layers} from './infrastructure.mjs';
import {prepare} from './prepare-infrastructure.mjs';

function fixture(){
  const ready={state:'healthy',live:200,ready:200,guest:401};
  const health={success:true,load:{requests:48,errors:0,p95:15},events:[
    {...ready,at:'2026-01-01T00:00:00Z'},
    {...ready,at:'2026-01-01T00:00:01Z',state:'unready',ready:503},
    {...ready,at:'2026-01-01T00:00:02Z'}]};
  return {health,objectives,infrastructure:{revision,launch:'HOLD',localVerified:true,productionVerified:false,
    staging:{environment:'desktop-linux'}},internal:{revision,state:'passed',independent:false}};
}
function build(f){
  f.internal.healthSha256??=digest(JSON.stringify(f.health)).toUpperCase();
  return prepare(name=>JSON.stringify(f[name.slice(0,-5)]));
}
test('preparation isolates local measurements and leaves every production field unconfirmed',()=>{
  const result=build(fixture());
  assert.deepEqual(result.minimumVolume,{total:90000,reads:72000,writes:18000});
  assert.equal(result.productionAuthorized,false);
  assert.equal(result.decision,'HOLD');
  assert.deepEqual(result.pending.map(r=>r.id),checks);
  assert.ok(result.pending.every(r=>r.task));
  assert.deepEqual(Object.keys(result.templates.topology.configurationDigests),layers);
  assert.ok(Object.values(result.templates.report.checks).every(v=>v===null));
  assert.equal(result.templates.report.devices.length,4);
  assert.equal(result.templates.report.p95Ms,null);
});
test('reject stale, substituted, mixed-environment and incomplete recovery records',()=>{
  for(const change of [f=>f.internal.revision='old',f=>f.internal.healthSha256='bad',
    f=>f.infrastructure.productionVerified=true,f=>f.infrastructure.staging.environment='production',
    f=>f.objectives={...objectives,seconds:1},f=>f.health.load.errors=1,
    f=>f.health.events[1].guest=200,f=>f.health.events.reverse(),f=>f.health.events.pop(),
    f=>f.health.events.splice(1,1)]){
    const f=fixture();
    change(f);
    assert.throws(()=>build(f));
  }
});
