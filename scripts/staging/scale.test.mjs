import test from 'node:test';
import assert from 'node:assert/strict';
import {populate,checkAccount,stages} from './scale.mjs';
import {profile} from './identity.mjs';

test('fixed cohort, expected volume and private subject checks',()=>{
  const customer=profile('customer');
  populate(customer);
  assert.equal(new Set(customer.users.map(u=>u.username)).size,66);
  assert.equal(stages.reduce((n,[w,t])=>n+w*t+t/2,0),5820);
  const response={status:200,headers:{'cache-control':'no-store'},text:JSON.stringify({subject:'s',issuer:'i'})};
  assert.ok(checkAccount(response,'s','i'));
  assert.ok(!checkAccount(response,'other','i'));
  assert.ok(!checkAccount(response,'s','other'));
  assert.ok(!checkAccount({...response,status:429},'s','i'));
  assert.ok(!checkAccount({...response,headers:{}},'s','i'));
});
