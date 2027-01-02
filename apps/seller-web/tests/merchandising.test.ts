import assert from 'node:assert/strict';
import test from 'node:test';
import {allowedApiRequest} from '../lib/api-policy.ts';

test('The private catalog has no route for publishing, dispatching or ordering',()=>{
  const key='00000000-0000-4000-8000-000000000001';
  const root=`/api/tenants/${key}/stores/${key}/studio/drafts`;
  const workspace=root+'/'+key+'/merchandising';
  const commands=['variant','stock','promotion','supply','returns','price','quote','convert','listing'].map(a=>workspace+'/'+a);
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
test('test order routes have no guest, payment, or publication counterpart',()=>{
  const id='00000000-0000-4000-8000-000000000001';
  const route='/api/tenants/'+id+'/stores/'+id+'/studio/drafts/catalog/rehearsals';
  for(const method of ['GET','POST','PUT','DELETE']){
    assert.equal(allowedApiRequest(method,route),method==='GET'||method==='POST');
    for(const suffix of ['/pay','/publish','/guest','/../orders']) assert.equal(allowedApiRequest(method,route+suffix),false);
  }
});
