import { defaults, galleryQuery } from '../lib/gallery.ts';
import test from 'node:test';
import assert from 'node:assert/strict';
import { allowedApiRequest } from '../lib/api-policy.ts';

test('Studio permits only scoped summary and individual draft reads and explicit single saves', () => {
  const id = 'aa000000-0000-0000-0000-000000000001';
  const list = `/api/tenants/${id}/stores/${id}/studio/drafts`;
  const item = list + '/' + id;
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
  const filters = {...defaults,search:'  Cup ',confirmed:false,hasPreview:true,order:'nameDesc' as const};
  assert.deepEqual(galleryQuery(2,filters),{...filters,page:2,search:'Cup'});
  assert.deepEqual(galleryQuery(1,defaults),{...defaults,page:1});
  for (const page of [0, -1, 1.5, Infinity, 2147483647]) assert.throws(()=>galleryQuery(page,defaults));
  for (const invalid of [{order:'date'}, {confirmed:'false'}, {hasPreview:1}, {search:'a\nb'}, {search:'x'.repeat(121)}])
    assert.throws(()=>galleryQuery(1,{...defaults,...invalid} as typeof defaults));
});
