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
