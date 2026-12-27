import {objectives as limits} from './targets.mjs';
import test from 'node:test';
import assert from 'node:assert/strict';
import {digest} from './evidence.mjs';
import {qualifies,checks,layers} from './infrastructure.mjs';

test('production requires exact topology, approved objectives, recovery and load evidence',()=>{
  const devices=['seller','customer'].flatMap(app=>['ios','android'].map(os=>({
    app,os,major:limits.minimumOS[os],physical:true,coldStartMs:3000,screenResponseMs:1000
  })));
  const artifact=digest('build');
  const layout=JSON.stringify({environment:'production',artifact,
    configurationDigests:Object.fromEntries(layers.map(k=>[k,digest(k)]))});
  const topology=digest(layout);
  const evidenceDigests=Object.fromEntries(checks.map(k=>[k,digest(k)]));
  const files={'objectives.json':JSON.stringify(limits),'topology.json':layout};
  const record={environment:'production',topology,artifact,objectives:digest(files['objectives.json']),approved:true};
  function check(change={},override={}){
    const report={...limits,evidenceDigests,devices,reads:72000,writes:18000,errors:0,unresolved:0,artifact,topology,checks:Object.fromEntries(checks.map(c=>[c,true])),...change};
    files['production-report.json']=JSON.stringify(report);
    return qualifies({...record,report:digest(files['production-report.json']),...override},k=>files[k]);
  }
  assert.ok(check());
  assert.ok(!qualifies(null));
  for(const change of [{seconds:1799},{reads:71999},{writes:17999},{requestsPerSecond:49},{concurrentUsers:63},
    {devices:devices.slice(1)},...[{major:15},{physical:false},{screenResponseMs:1001},{coldStartMs:3001}]
      .map(patch=>({devices:devices.with(0,{...devices[0],...patch})}))]){
    assert.ok(!check(change));
  }
  files['objectives.json']=JSON.stringify({...limits,p95Ms:600});
  assert.ok(!check({},{objectives:digest(files['objectives.json'])}));
  files['objectives.json']=JSON.stringify(limits);
  assert.ok(!check({},{environment:'desktop-linux'}));
  for(const change of [{evidenceDigests:{}},{seconds:599},{restoreSeconds:1801},{p95Ms:501},{errors:1},{checks:{}},{dataLossSeconds:301},{concurrentUsers:null}]){
    assert.ok(!check(change));
  }
  for(const invalid of ['{}',layout.replace('production','desktop-linux'),layout.replace('privateMedia','other')]){
    files['topology.json']=invalid;
    assert.ok(!check({topology:digest(invalid)},{topology:digest(invalid)}));
  }
  files['topology.json']='changed';
  assert.ok(!check());
});
