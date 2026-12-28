import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {inventory} from './inventory.mjs';
const read=name=>readFileSync(new URL('../../docs/'+name,import.meta.url));
const matrix=read('PLATFORM_ACCEPTANCE.md').toString();
const run=(text=matrix,reader=read)=>inventory(text,reader,'a'.repeat(40),true);
test('all private records remain distinct from launch authority',()=>{
  const {records,release}=run();
  assert.equal(records.length,17);
  assert.equal(release.dirty,true);
  assert.equal(release.decision,'HOLD');
  assert.equal(new Set(records.map(r=>r.sha256)).size,17);
});
test('reject missing, duplicate, swapped and promoted records',()=>{
  assert.throws(()=>run(matrix.replace(/^\| \[17 .*$/m,'')));
  assert.throws(()=>run(matrix.replace('[2 ·','[1 ·')));
  assert.throws(()=>run(matrix,name=>read(name.replace('_8_','_7_'))));
  assert.throws(()=>run(matrix.replace('| HOLD |','| Ready |')));
  assert.throws(()=>run(matrix,name=>Buffer.from(read(name).toString().replace('Decision **HOLD**','Approved'))));
});
