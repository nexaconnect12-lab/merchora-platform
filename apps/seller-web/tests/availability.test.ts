import test from 'node:test';
import assert from 'node:assert/strict';
import {allowedApiRequest} from '../lib/api-policy.ts';

test('Availability allows only draft-scoped reads and explicit saves',()=>{
  const id='aa000000-0000-0000-0000-000000000001';
  const path=`/api/tenants/${id}/stores/${id}/studio/drafts/${id}/sourcing/availability`;
  for(const method of ['GET','POST','PUT','DELETE','PATCH']){
    assert.equal(allowedApiRequest(method,path),method==='GET'||method==='POST');
    for(const suffix of ['/','?available=true','/inventory','/reserve','/publish'])
      assert.ok(!allowedApiRequest(method,path+suffix));
    assert.ok(!allowedApiRequest(method,path.replace('/'+id+'/sourcing','/sourcing')));
  }
});
