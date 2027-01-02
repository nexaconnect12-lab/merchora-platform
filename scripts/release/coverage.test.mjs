import test from 'node:test';
import assert from 'node:assert/strict';
import {coverage,families} from './coverage.mjs';
import {digest} from './evidence.mjs';

test('coverage requires every family, current inventory, complete results and exact reports',()=>{
  const files={lock:'data'};
  const audit={revision:'r',feeds:[{},{}],components:{npm:{pkg:'1'},nuget:{pkg:'1'},pub:{pkg:'1'}},counts:{npm:1,pub:1,nuget:1},issues:[],inputs:{lock:digest(files.lock)}};
  const check=r=>coverage(audit,'r',r,k=>files[k]);
  const record={inventory:check(null).inventory,artifact:digest('artifact'),results:{}};
  assert.equal(check(null).complete,false);
  for(const family of families){
    const snapshot=digest('feed');
    const data=JSON.stringify({family,snapshot,artifact:record.artifact,transitive:true,components:[{id:'pkg',version:'1',status:'clear'}]});
    files['scan-'+family+'.json']=data;
    record.results[family]={snapshot,report:digest(data),current:true,unknown:0,unresolved:0};
  }
  assert.ok(check(record).complete);
  for(const change of [{unknown:1},{current:false},{unresolved:1},{report:digest('other')}]){
    assert.ok(!check({...record,results:{...record.results,ios:{...record.results.ios,...change}}}).complete);
  }
  assert.ok(!check({...record,inventory:digest('other')}).complete);
  audit.components.npm.pkg='2';
  assert.ok(!check(record).complete);
  files.lock='changed';
  assert.throws(()=>check(record));
});
