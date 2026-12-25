import assert from 'node:assert/strict';
import test from 'node:test';
import {allowedApiRequest} from '../lib/api-policy.ts';

test('Document metadata and archive routes do not allow arbitrary file or publication requests',()=>{
  const id='aa000000-0000-0000-0000-000000000001';
  const path=`/api/tenants/${id}/stores/${id}/studio/drafts/${id}/sourcing/documents`;
  for(const method of ['GET','POST','PUT','DELETE','PATCH']){
    assert.equal(allowedApiRequest(method,path),method==='GET');
    assert.equal(allowedApiRequest(method,path+'/archive'),method==='POST');
    for(const suffix of ['/'+id,'?shop=other','/approve','/archive/','/publish'])
      assert.ok(!allowedApiRequest(method,path+suffix));
  }
});
