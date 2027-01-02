import {test} from 'node:test';
import assert from 'node:assert/strict';
import {assess,gates} from './assessment.mjs';
import {revision} from './freeze.mjs';
import {reconcile,summary} from './launch.mjs';

function fixture(){
  const decision='HOLD';
  const run={revision,decision,release:assess(revision,false),local:'passed',managedScopes:false,externalTransfers:false};
  const prepared={
    devices:{revision,decision,hardwareAuthorized:false,rows:[]},
    security:{revision,decision,externalTransfers:false,controls:[],families:[]},
    infrastructure:{revision,decision,productionAuthorized:false,pending:[],localOnly:{smokeRequests:48}},
    distribution:{revision,decision,uploads:false,invitations:false,publication:false,paidAI:false,packets:[]},
    worksheet:{revision},
    beta:{revision,decision,outreach:false,publication:false,paidAI:false,guides:[]}
  };
  const saved=structuredClone(prepared);
  const read=(area,file)=>JSON.stringify(saved[area==='qualification'?(file==='preparation'?'security':'infrastructure'):
    area==='distribution'&&file==='template'?'worksheet':area]);
  return {run,prepared,saved,check:()=>reconcile(run,prepared,read)};
}

test('commercial launch remains blocked after local preparation',()=>{
  const result=fixture().check();
  assert.equal(result.decision,'HOLD');
  assert.equal(result.ownerApproval,null);
  assert.equal(result.next,'P9-C1');
  assert.equal(result.pending,11);
  assert.ok(Object.values(result.restrictions).every(v=>v===false));
  assert.equal(result.checkpoints.length,7);
  const rows=result.checkpoints.flatMap(c=>c.requirements);
  assert.deepEqual(rows.map(r=>r.id).sort(),Object.keys(gates).sort());
  assert.ok(rows.every(r=>r.status==='pending'&&summary(result).includes(r.gap)));
});
test('every local preparation record is required and must match regeneration',()=>{
  for(const key of Object.keys(fixture().saved)){
    const {saved,check}=fixture();
    saved[key].unexpected='approval';
    assert.throws(check);
    delete saved[key];
    assert.throws(check);
  }
});
test('failed, stale or promoted evidence cannot bypass hold',()=>{
  for(const change of [f=>f.run.local='failed',f=>f.run.revision='other',
    f=>f.run.release.pending.pop(),f=>f.run.externalTransfers=true,
    f=>f.run.release.publication=true,f=>f.run.release.paidAI=true,
    f=>f.saved.distribution.uploads=f.prepared.distribution.uploads=true,
    f=>f.saved.beta.outreach=f.prepared.beta.outreach=true]){
    const f=fixture();
    change(f);
    assert.throws(f.check);
  }
});
