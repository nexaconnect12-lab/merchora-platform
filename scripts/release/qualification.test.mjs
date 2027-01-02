import test from 'node:test';
import assert from 'node:assert/strict';
import {revision} from './freeze.mjs';
import {digest} from './evidence.mjs';
import {prepare} from './qualification.mjs';

function fixture(){
  const inputs=[{path:'proof',sha256:digest('proof')}];
  const controls='identity authorization recovery custody ingress privacy mobile supply-chain release'.split(' ')
    .map(id=>({id,source:'proof',status:'unreviewed'}));
  const packet=JSON.stringify({release:{revision,dirty:false,decision:'HOLD'},controls,inputs});
  const internal={revision,state:'passed',independent:false,observed:controls.map(c=>c.id)};
  const audit={revision,inputs:{lock:digest('bytes')},components:{npm:{pkg:'1'},nuget:{pkg:'1'},pub:{pkg:'1'}},
    counts:{nuget:1,npm:1,pub:1},issues:[],feeds:[{},{}],distinctNuGet:1};
  return {packet,internal,audit,current:structuredClone(audit),inventory:digest(JSON.stringify(Object.entries(audit.inputs))),images:{}};
}
test('later preparation tooling preserves frozen revision and internal-only status',()=>{
  const f=fixture();
  f.current.revision='later';
  const result=prepare(f,()=> 'bytes');
  assert.equal(result.revision,revision);
  assert.equal(result.packet,digest(f.packet));
  assert.equal(result.controls.length,9);
  assert.equal(result.families.length,6);
  assert.ok(result.controls.every(r=>r.internalObservation&&r.independentResult==='pending'));
  assert.ok(result.families.every(r=>r.status==='pending'));
  assert.equal(result.candidate,null);
  assert.equal(result.externalTransfers,false);
  assert.equal(result.decision,'HOLD');
});
test('reconciliation rejects missing controls, changed evidence, local drift and open findings',()=>{
  for(const change of [f=>f.internal.revision='other',f=>f.internal.independent=true,
    f=>f.packet=f.packet.replace('"mobile"','"identity"'),f=>f.packet=f.packet.replace('unreviewed','approved'),
    f=>f.inventory=digest('other'),f=>f.current.components.pub.pkg='2',f=>f.current.issues.push('open'),
    f=>f.current.feeds.pop(),f=>f.current.inputs.lock=digest('other'),f=>f.current.counts.npm=2]){
    const f=fixture();
    change(f);
    assert.throws(()=>prepare(f,()=> 'bytes'));
  }
  assert.throws(()=>prepare(fixture(),()=> 'changed'));
});
