import test from 'node:test';
import assert from 'node:assert/strict';
import {calculate} from '../lib/purchase.ts';
import {allowedApiRequest} from '../lib/api-policy.ts';

const example={retail:'32',discounted:'31.99',cost:'30.08',currency:'THB'};
test('Exact discount preview including half-cent percentage ties and maximum amounts',()=>{
  assert.deepEqual(calculate({...example,retail:'8'}).error,'Discounted price cannot exceed retail price.');
  assert.deepEqual(calculate({...example,retail:'8',discounted:'7.99'}),{amount:'0.01',percent:'0.13',error:''});
  assert.deepEqual(calculate({...example,retail:'999999999999.99',discounted:'0',cost:'0'}),
    {amount:'999999999999.99',percent:'100.00',error:''});
  assert.deepEqual(calculate({...example,discounted:'32'}),{amount:'0.00',percent:'0.00',error:''});
  assert.deepEqual(calculate({...example,retail:'0.30',discounted:'0.10'}),{amount:'0.20',percent:'66.67',error:''});
});

test('Whole currency and strict decimal inputs never silently round or convert',()=>{
  for(const currency of ['JPY','VND']){
    assert.ok(calculate({...example,currency}).error);
    assert.deepEqual(calculate({retail:'1000',discounted:'900',cost:'895',currency}),
      {amount:'100',percent:'10.00',error:''});
  }
  for(const cost of ['-1','+3','1e2',' 5','1,000','0.001','3.','1000000000000','']) assert.ok(calculate({...example,cost}).error);
  assert.ok(calculate({...example,retail:'0',discounted:'0'}).error);
});

test('Private purchase route only allows a single scoped GET and POST',()=>{
  const id='aa000000-0000-0000-0000-000000000001';
  const path=`/api/tenants/${id}/stores/${id}/studio/drafts/${id}/sourcing/purchase`;
  for(const method of ['GET','POST','PUT','PATCH','DELETE']){
    assert.equal(allowedApiRequest(method,path),['GET','POST'].includes(method));
    for(const suffix of ['/', '?price=1','/shops','/publish']) assert.ok(!allowedApiRequest(method,path+suffix));
  }
});
