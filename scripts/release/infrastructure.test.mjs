import test from 'node:test';
import assert from 'node:assert/strict';
import {digest} from './evidence.mjs';
import {qualifies,checks} from './infrastructure.mjs';

test('production requires exact topology, approved objectives, recovery and load evidence',()=>{
  const limits={seconds:600,concurrentUsers:100,requestsPerSecond:150,p95Ms:100,restoreSeconds:60,dataLossSeconds:0};
  const topology=digest('{}'),artifact=digest('build');
  const files={'objectives.json':JSON.stringify(limits),'topology.json':'{}'};
  const record={environment:'production',topology,artifact,objectives:digest(files['objectives.json']),approved:true};
  function check(change={},override={}){
    const report={...limits,errors:0,unresolved:0,artifact,topology,checks:Object.fromEntries(checks.map(c=>[c,true])),...change};
    files['production-report.json']=JSON.stringify(report);
    return qualifies({...record,report:digest(files['production-report.json']),...override},k=>files[k]);
  }
  assert.ok(check());
  assert.ok(!qualifies(null));
  assert.ok(!check({},{environment:'desktop-linux'}));
  for(const change of [{seconds:599},{restoreSeconds:61},{p95Ms:101},{errors:1},{checks:{}},{dataLossSeconds:1},{concurrentUsers:null}]){
    assert.ok(!check(change));
  }
  files['topology.json']='changed';
  assert.ok(!check());
});
