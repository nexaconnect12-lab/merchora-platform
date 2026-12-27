import test from 'node:test';
import assert from 'node:assert/strict';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {mkdtempSync,rmSync,readFileSync,writeFileSync} from 'node:fs';
import {digest} from './evidence.mjs';
import {prepare,worksheet,inspect,writePreparation} from './distribution.mjs';

const read=path=>readFileSync(path);
const plan=prepare(read);
const pins=Object.fromEntries(plan.packets.map(p=>[p.app+'-'+p.os,digest(p.app+p.os)]));
test('private preparation separates both apps and all three channels',()=>{
  assert.equal(plan.packets.length,6);
  assert.equal(new Set(plan.packets.map(p=>p.app+p.channel)).size,6);
  assert.equal(plan.decision,'HOLD');
  for(const name of ['uploads','invitations','publication','paidAI'])assert.equal(plan[name],false);
  for(const p of plan.packets){
    assert.equal(p.signedArtifactVerified,false);
    assert.equal(p.distribution,'HOLD');
    assert.ok(Object.values(p.evidence).every(v=>v===null));
    assert.ok(p.disclosureReview.every(c=>c.sharing===null));
    assert.equal(p.draft.supportUrl,null);
    if(p.channel==='testflight')assert.ok('installationReceipt' in p.evidence);
    if(p.channel==='appStore')assert.ok('applePrivacy' in p.evidence);
    if(p.channel==='googlePlay')assert.ok('dataSafety' in p.evidence);
  }
  assert.ok(inspect(plan,worksheet(plan),pins).gaps.length>90);
});
test('source drift in keychain, callbacks or icon inputs blocks preparation',()=>{
  for(const [file,from] of [['Runner.entitlements','AppIdentifierPrefix'],['config.dart','oauthredirect'],
    ['Contents.json','ios-marketing'],['build.gradle.kts','appAuthRedirectScheme']]){
    assert.throws(()=>prepare(path=>path.endsWith(file)?Buffer.from(read(path).toString().replaceAll(from,'missing')):read(path)));
  }
  assert.throws(()=>prepare(path=>path.endsWith('ic_launcher.png')?Buffer.alloc(24):read(path)));
});
test('structural evidence requires precise pins and scope and never grants release',()=>{
  const filled=worksheet(plan);
  for(const [i,r] of filled.rows.entries()){
    r.artifact=pins[r.app+'-'+plan.packets[i].os];
    for(const field of Object.keys(r.evidence))r.evidence[field]=digest(field);
  }
  assert.deepEqual(inspect(plan,filled,pins),{decision:'HOLD',gaps:[]});
  assert.throws(()=>inspect(plan,filled,{...pins,'customer-ios':pins['seller-ios']}));
  for(const change of [r=>r.revision='old',r=>r.planSha256=digest('other'),r=>r.rows.pop(),
    r=>r.rows[0]=r.rows[1],r=>r.rows[1].evidence.email='forbidden']){
    const copy=structuredClone(filled);
    change(copy);
    assert.throws(()=>inspect(plan,copy,pins));
  }
  filled.rows[0].artifact=pins['customer-ios'];
  filled.rows[1].evidence.applePrivacy=null;
  assert.deepEqual(inspect(plan,filled,pins).gaps,['seller.testflight.artifact','seller.appStore.applePrivacy']);
});

test('regeneration preserves operator evidence and produces reproducible drafts',()=>{
  const dir=mkdtempSync(join(tmpdir(),'merchora-distribution-'));
  try{
    writePreparation(dir,plan);
    const original=readFileSync(join(dir,'preparation.json'));
    for(const file of ['results.json','build-pins.json'])writeFileSync(join(dir,file),'fixture');
    writePreparation(dir,plan);
    assert.deepEqual(readFileSync(join(dir,'preparation.json')),original);
    for(const file of ['results.json','build-pins.json'])assert.equal(readFileSync(join(dir,file),'utf8'),'fixture');
  }finally{rmSync(dir,{recursive:true});}
});
