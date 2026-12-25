import { reviewQuery, selectionLimit, defaults, galleryQuery } from '../lib/gallery.ts';
import test from 'node:test';
import assert from 'node:assert/strict';
import { allowedApiRequest } from '../lib/api-policy.ts';

test('Sourcing permits only scoped reads, assignment and explicit shop saves',()=>{
  const id='aa000000-0000-0000-0000-000000000001';
  const path=`/api/tenants/${id}/stores/${id}/studio/drafts/${id}/sourcing`;
  for(const method of ['GET','POST','PUT','PATCH','DELETE']){
    assert.equal(allowedApiRequest(method,path),method==='GET'||method==='POST');
    assert.equal(allowedApiRequest(method,path+'/shops'),method==='POST');
    for(const extra of ['/','/shops/1','?store=other','/publish','/../sourcing'])
      assert.ok(!allowedApiRequest(method,path+extra));
  }
});

test('Studio permits only scoped summary and individual draft reads and explicit single saves', () => {
  const id = 'aa000000-0000-0000-0000-000000000001';
  const list = `/api/tenants/${id}/stores/${id}/studio/drafts`;
  const item = list + '/' + id;
  for (const method of ['GET','POST']) assert.ok(allowedApiRequest(method,item+'/photo-approvals'));
  for (const method of ['PUT','DELETE','PATCH']) assert.ok(!allowedApiRequest(method,item+'/photo-approvals'));
  assert.ok(!allowedApiRequest('POST',item+'/photo-approvals/1'));
  assert.ok(allowedApiRequest('POST',item+'/versions/restore'));
  for(const method of ['GET','PUT','DELETE']) assert.ok(!allowedApiRequest(method,item+'/versions/restore'));
  assert.ok(!allowedApiRequest('POST',item+'/versions/restore/1'));
  for (const method of ['GET','POST']) assert.ok(allowedApiRequest(method,item+'/versions'));
  assert.ok(allowedApiRequest('GET',item+'/versions/50'));
  assert.ok(allowedApiRequest('GET',item+'/versions/50/thumbnail'));
  assert.ok(!allowedApiRequest('POST',item+'/versions/1/thumbnail'));
  for(const suffix of ['0/thumbnail','51/thumbnail','1/thumbnail/','1/thumbnail?size=500','1/original'])
    assert.ok(!allowedApiRequest('GET',item+'/versions/'+suffix));
  assert.ok(!allowedApiRequest('POST',item+'/versions/1'));
  assert.ok(!allowedApiRequest('PUT',item+'/versions'));
  for (const suffix of ['/0','/01','/51','?all=true','/1/approve','/../','/1.png'])
    assert.ok(!allowedApiRequest('GET',item+'/versions'+suffix));
  assert.ok(allowedApiRequest('POST',list+'/retry-transfer'));
  assert.ok(!allowedApiRequest('GET',list+'/retry-transfer'));
  assert.ok(!allowedApiRequest('POST',list+'/retry-transfer?all=1'));
  assert.ok(allowedApiRequest('GET',list));
  assert.ok(allowedApiRequest('POST',list+'/gallery'));
  for (const method of ['GET','PUT','DELETE']) assert.ok(!allowedApiRequest(method,list+'/gallery'));
  for (const suffix of ['?term=x','/../','/publish']) assert.ok(!allowedApiRequest('POST',list+'/gallery'+suffix));
  assert.ok(allowedApiRequest('GET',item));
  assert.ok(allowedApiRequest('PUT',item));
  assert.ok(!allowedApiRequest('PUT',list));
  for (const method of ['POST','DELETE','PATCH']) assert.ok(!allowedApiRequest(method,item));
  for (const suffix of ['/publish','/approve','?all=true','/../','%2f']) {
    for (const method of ['GET','PUT']) assert.ok(!allowedApiRequest(method,item+suffix));
  }
});

test('Gallery query preserves false, trims names and accepts only supported filter types', () => {
  const filters = {...defaults,search:'  Cup ',confirmed:false,ready:false,hasPreview:true,order:'nameDesc' as const};
  assert.deepEqual(galleryQuery(2,filters),{...filters,page:2,search:'Cup'});
  assert.deepEqual(galleryQuery(1,defaults),{...defaults,page:1});
  const photos={...filters,processingStatus:'enhanced',approvalStatus:'prior'};
  assert.deepEqual(galleryQuery(2,photos),{...photos,page:2,search:'Cup'});
  for(const invalid of [{processingStatus:'queued'},{approvalStatus:'published'},{processingStatus:'constructor'},{approvalStatus:1}])
    assert.throws(()=>galleryQuery(1,{...defaults,...invalid} as typeof defaults));
  for (const page of [0, -1, 1.5, Infinity, 2147483647]) assert.throws(()=>galleryQuery(page,defaults));
  for (const invalid of [{mediaStatus:'bad'},{transferStatus:1},{recognitionStatus:'verified'},{reviewStatus:'toString'},{order:'date'}, {confirmed:'false'}, {hasPreview:1}, {ready:'no'}, {ready:0}, {search:'a\nb'}, {search:'x'.repeat(121)}])
    assert.throws(()=>galleryQuery(1,{...defaults,...invalid} as typeof defaults));
});

test('Review forwards only unique draft references on the scoped read-only route', () => {
  const id = 'aa000000-0000-0000-0000-000000000001';
  const path = `/api/tenants/${id}/stores/${id}/studio/drafts/gallery/review`;
  assert.ok(allowedApiRequest('POST',path));
  for (const method of ['GET','PUT','DELETE']) assert.ok(!allowedApiRequest(method,path));
  for (const suffix of ['?all=true','/save','/publish']) assert.ok(!allowedApiRequest('POST',path+suffix));
  const row = {id,revision:1,confirmed:false,name:'Untrusted'};
  assert.deepEqual(reviewQuery([row]),{items:[{id,revision:1}]});
  const max = Array.from({length:selectionLimit},()=>({id:crypto.randomUUID(),revision:1}));
  assert.equal(reviewQuery(max).items.length,selectionLimit);
  for (const invalid of [[],[row,{...row,revision:2}],[{...row,revision:0}],[{...row,id:'bad'}],[...max,row]])
    assert.throws(()=>reviewQuery(invalid));
});
