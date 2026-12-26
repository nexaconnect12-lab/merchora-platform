import assert from 'node:assert/strict';
import test from 'node:test';
import {allowedApiRequest} from '../lib/api-policy.ts';

test('The private catalog has no route for publishing, dispatching or ordering',()=>{
  const key='00000000-0000-4000-8000-000000000001';
  const root=`/api/tenants/${key}/stores/${key}/studio/drafts`;
  const workspace=root+'/'+key+'/merchandising';
  const commands=['variant','stock','price','quote','convert','listing'].map(a=>workspace+'/'+a);
  commands.push(root+'/catalog/preview',root+'/catalog/search',root+'/catalog/batch');
  for(const method of ['GET','POST','PUT','DELETE','PATCH']){
    assert.equal(allowedApiRequest(method,workspace),method==='GET');
    for(const url of commands) assert.equal(allowedApiRequest(method,url),method==='POST');
    for(const path of [workspace,root+'/catalog',...commands]){
      for(const suffix of ['/publish','/dispatch','/order','?publish=true','/../publish'])
        assert.equal(allowedApiRequest(method,path+suffix),false);
    }
  }
});
