import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {trial,sequence} from './beta.mjs';
import {prepare,rehearse} from './beta-preparation.mjs';

test('local packet rehearses both guides and never contains trial results',()=>{
  const plan=prepare(readFileSync);
  const initial=JSON.stringify(plan);
  rehearse(plan);
  assert.equal(JSON.stringify(plan),initial);
  assert.equal(plan.decision,'HOLD');
  assert.deepEqual(plan.guides.map(g=>g.scope),['seller-mobile-and-private-web','debug-fixture-only']);
  for(const field of ['outreach','recording','externalTransfers','paidAI','publication','managedScopes','livePayments'])
    assert.equal(plan[field],false);
  for(const g of plan.guides){
    assert.equal(g.humanTrial,'deferred');
    assert.equal(g.releaseEvidence,false);
    assert.deepEqual(g.tasks.map(t=>t.step),sequence(g.role));
  }
  plan.guides[0].tasks.pop();
  assert.throws(()=>rehearse(plan));
  assert.throws(()=>prepare(()=>Buffer.alloc(0)));
});

for(const role of ['seller','customer']){
  test(role+' requires consent, finite choices and clean withdrawal at every step',()=>{
    const steps=sequence(role);
    for(let n=0;n<=steps.length;n++){
      const s=trial(role);
      for(const step of steps.slice(0,n))s.step(step);
      if(n===0)assert.throws(()=>s.help());
      if(n<steps.length)assert.throws(()=>s.answer('none'));
      if(n===steps.length)s.answer('none');
      if(n)s.report('accuracy','minor');
      s.withdraw();
      assert.equal(s.next(),'withdrawn');
      assert.equal(s.summary(),null);
      assert.equal(s.debrief(),null);
      for(const op of [()=>s.step('consent'),()=>s.help(),()=>s.answer('none'),()=>s.report('privacy','minor')])
        assert.throws(op);
    }
  });
  test(role+' records first assistance, honors optional feedback and stops on incidents',()=>{
    const s=trial(role);
    const steps=sequence(role);
    s.step('consent');
    for(const step of steps.slice(1)){s.help();s.step(step);}
    assert.equal(s.debrief().firstHelp,'sign-in');
    assert.throws(()=>s.answer('free text'));
    assert.throws(()=>s.answer(role==='seller'?'tracking':'draft'));
    s.answer(steps[2]);
    assert.equal(s.debrief().response,steps[2]);
    assert.throws(()=>s.answer('none'));
    s.report('reliability','major');
    assert.equal(s.debrief().next,'retest-before-next-cohort');
    assert.equal(s.debrief().issues[0].owner,role+'-team');
    s.report('privacy','minor');
    assert.equal(s.debrief().next,'stop');
    assert.equal(s.debrief().issues[1].owner,'incident-review');
    assert.throws(()=>s.report('accuracy','minor'));
    s.withdraw();
    assert.equal(s.debrief(),null);
  });
}
