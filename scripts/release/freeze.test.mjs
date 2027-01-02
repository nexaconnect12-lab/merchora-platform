import test from 'node:test';
import assert from 'node:assert/strict';
import {manifest,revision} from './freeze.mjs';
import {objectives} from './targets.mjs';
import {digest} from './evidence.mjs';

test('freeze requires matching private acceptance and binds every evidence byte',()=>{
  const health={success:true};
  const release={revision,dirty:false,pending:Array(11).fill(null),paidAI:false,publication:false};
  const inputs={
    'phase9.json':{revision,release,local:'passed',decision:'HOLD',externalTransfers:false,managedScopes:false},
    'internal.json':{revision,state:'passed',healthSha256:digest(JSON.stringify(health)).toUpperCase()},
    'dependencies.json':{revision,issues:[]},'coverage.json':{revision},
    'infrastructure.json':{revision,localVerified:true},[revision+'.json']:{release},
    'objectives.json':objectives,'health.json':health,'source.tar':'fixture'
  };
  const make=()=>manifest(name=>Buffer.from(JSON.stringify(inputs[name])));
  const baseline=make();
  assert.equal(JSON.parse(baseline).kind,'private-source-only');
  inputs['source.tar']='changed';
  assert.notDeepEqual(make(),baseline);
  for(const [item,key,value] of [[health,'extra',1],[release,'dirty',true],[release,'paidAI',true],
    [release,'publication',true],[inputs['coverage.json'],'revision','old'],[inputs['phase9.json'],'local','failed']]){
    const old=item[key];
    item[key]=value;
    assert.throws(make);
    item[key]=old;
  }
});
