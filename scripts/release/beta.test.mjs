import {trial} from './beta.mjs';
import assert from 'node:assert/strict';
import test from 'node:test';

test('Seller onboarding requires consent and private review in sequence',()=>{
  const seller=trial('seller');
  assert.throws(()=>seller.step('private-store'));
  assert.throws(()=>seller.report('privacy','major'));
  for(const step of ['consent','sign-in','private-store','draft','review','sign-out']){
    assert.equal(seller.next(),step);
    seller.step(step);
  }
  assert.equal(seller.summary().completed,true);
  assert.equal(seller.next(),'finished');
});
test('Customer feedback drops identifiers and clears on withdrawal',()=>{
  const customer=trial('customer');
  customer.step('consent');
  assert.throws(()=>customer.report('free text','minor'));
  for(const step of ['sign-in','discover','test-order','tracking','sign-out'])customer.step(step);
  customer.report('usability','minor');
  customer.report('usability','minor');
  customer.report('privacy','minor');
  assert.deepEqual(customer.summary(),{role:'customer',completed:true,halt:true,
    counts:{'usability-minor':2,'privacy-blocker':1}});
  customer.withdraw();
  assert.equal(customer.summary(),null);
  assert.throws(()=>customer.step('consent'));
  assert.throws(()=>customer.report('privacy','major'));
});
test('access findings stop a trial immediately',()=>{
  const session=trial('seller');
  session.step('consent');
  session.report('access','minor');
  assert.equal(session.next(),'stop');
  assert.throws(()=>session.step('sign-in'));
  assert.equal(session.summary().completed,false);
});
