import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {validate,stages} from '../release/plan.mjs';
import {gates} from '../release/assessment.mjs';

const read=file=>readFileSync(new URL(file,import.meta.url),'utf8');
function verify(text){
  const rows=text.split(/\r?\n/).filter(r=>r.startsWith('| P9-'));
  const plan=validate();
  assert.equal(rows.length,plan.length);
  plan.forEach(({id,owner},i)=>assert.ok(rows[i].startsWith('| '+id+' | '+owner+' | ')));
  assert.deepEqual(plan.flatMap(s=>s.gates).sort(),Object.keys(gates).sort());
  assert.match(text,/\*\*HOLD\.\*\*/);
}
const report=read('../../docs/PRODUCTION_READINESS.md');
test('production plan follows approved sequence and maps all blockers',()=>verify(report));
test('reject missing owners, duplicate checkpoints and missing release requirements',()=>{
  assert.throws(()=>verify(report.replace('| Mobile QA |','| |')));
  assert.throws(()=>verify(report.replace('| P9-C6 |','| P9-C5 |')));
  assert.throws(()=>validate(stages.map(s=>({...s,gates:s.gates.filter(g=>g!=='security')}))));
});
