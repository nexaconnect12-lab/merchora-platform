import {mkdirSync,renameSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {isDeepStrictEqual} from 'node:util';
import {revision,frozenInputs} from './freeze.mjs';
import {objectives} from './targets.mjs';
import {checks,layers,qualifies} from './infrastructure.mjs';
import {digest,evidence,local} from './evidence.mjs';

const tasks={
  privateIngress:'Verify private routing, TLS, guest denial and no public media exposure.',
  identity:'Recheck role isolation, logout, expiry and fresh sign-in after provider recovery.',
  tenantIsolation:'Verify private object access and cross-tenant denial before and after recovery.',
  migration:'Rehearse schema changes on an isolated copy and reconcile data and permissions.',
  rollback:'Restore the previous build and compatible schema without losing acknowledged writes.',
  restore:'Time independent off-host recovery of identity, database and media. Measure data loss.',
  failover:'Exercise loss of a serving instance and verify traffic draining and reconciliation.',
  alerts:'Verify alert delivery, acknowledgement, escalation, recovery and owner response.',
  mixedLoad:'Measure authorized synthetic traffic under existing quotas and reconcile writes.'
};
const blank=keys=>Object.fromEntries(keys.map(key=>[key,null]));

export function prepare(read){
  const json=name=>JSON.parse(read(name+'.json'));
  const infra=json('infrastructure'),internal=json('internal'),limits=json('objectives');
  const raw=read('health.json'),health=JSON.parse(raw);
  if(infra.revision!==revision||internal.revision!==revision||infra.launch!=='HOLD'||
    infra.staging.environment!=='desktop-linux'||infra.localVerified!==true||infra.productionVerified!==false||
    internal.state!=='passed'||internal.independent!==false||internal.healthSha256!==digest(raw).toUpperCase()||
    !isDeepStrictEqual(limits,objectives))throw Error('Wrong frozen staging scope');
  const events=health.events;
  const ready=e=>e.state==='healthy'&&e.live===200&&e.ready===200&&e.guest===401;
  const outage=events.findIndex(e=>e.state==='unready'&&e.live===200&&e.ready===503&&e.guest===401);
  if(health.success!==true||health.load.requests!==48||health.load.errors!==0||
     outage<1||!events.slice(0,outage).some(ready)||!ready(events.at(-1))||
     events.some((e,i)=>!Number.isFinite(Date.parse(e.at))||
       (i>0&&Date.parse(e.at)<Date.parse(events[i-1].at))||
       !(ready(e)||(e.state==='unready'&&e.live===200&&e.ready===503&&e.guest===401)||
         (e.state==='down'&&e.live===502&&e.ready===502&&e.guest===502))))
    throw Error('Incomplete staging outage or recovery evidence');
  const total=limits.seconds*limits.requestsPerSecond;
  const devices=['seller','customer'].flatMap(app=>['ios','android'].map(os=>({
    app,os,physical:null,major:null,coldStartMs:null,screenResponseMs:null
  })));
  return {
    schema:1,revision,decision:'HOLD',productionAuthorized:false,externalTransfers:false,
    localOnly:{...infra.staging,healthSha256:digest(raw),smokeRequests:health.load.requests,
      smokeErrors:health.load.errors,smokeP95Ms:health.load.p95,
      samples:Object.fromEntries(['healthy','unready','down'].map(k=>[k,events.filter(e=>e.state===k).length]))},
    objectives:limits,minimumVolume:{total,reads:total*limits.readPercent/100,writes:total*limits.writePercent/100},
    pending:checks.map(id=>({id,task:tasks[id]})),
    templates:{
      topology:{environment:null,artifact:null,configurationDigests:blank(layers)},
      report:{artifact:null,topology:null,checks:blank(checks),evidenceDigests:blank(checks),
        ...blank(['seconds','requestsPerSecond','concurrentUsers','reads','writes','errors','unresolved',
          'p95Ms','restoreSeconds','dataLossSeconds']),devices}
    }
  };
}

if(process.argv[1]===fileURLToPath(import.meta.url)){
  const [pin,mode]=process.argv.slice(2);
  if(mode&&mode!=='--check')throw Error('Expected optional --check');
  const packet=prepare(frozenInputs(pin));
  const dir='.artifacts/qualification/'+revision;
  mkdirSync(dir,{recursive:true});
  const tmp=dir+'/infrastructure-'+process.pid+'.tmp';
  writeFileSync(tmp,JSON.stringify(packet,null,2)+'\n',{flag:'wx',flush:true});
  renameSync(tmp,dir+'/infrastructure.json');
  console.log(dir+'/infrastructure.json',packet.pending.length,'production checks pending. HOLD');
  if(mode==='--check'){
    const ok=qualifies(evidence('production',revision),local);
    console.log('Signed production evidence verified:',ok,'HOLD');
    if(!ok)process.exitCode=2;
  }
}
