import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {stages,validate} from './plan.mjs';

test('each launch requirement has one accountable stage and documented exit',()=>{
  const doc=readFileSync('docs/PHASE_9_CLOSEOUT.md','utf8');
  assert.equal(validate().flatMap(s=>s.requirements).length,11);
  for(const stage of stages)assert.ok(doc.includes('## '+stage.id+' · '+stage.title));
  for(const change of [p=>p.pop(),p=>p[1].gates.pop(),p=>p[2].gates.push('iphone'),
    p=>p[1].gates[0]='unknown',p=>p[5].owner='',p=>p.reverse()]){
    const p=structuredClone(stages);
    change(p);
    assert.throws(()=>validate(p));
  }
});
