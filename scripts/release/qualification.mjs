import {execFileSync} from 'node:child_process';
import {mkdirSync,readFileSync,renameSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {isDeepStrictEqual} from 'node:util';
import {coverage} from './coverage.mjs';
import {revision} from './freeze.mjs';
import {digest,evidence,hex,local,reviewed} from './evidence.mjs';

const controls=['identity','authorization','recovery','custody','ingress','privacy','mobile','supply-chain','release'];
const familyTasks={
  nuget:'Reconcile all resolved projects with current transitive advisory results',
  npm:'Reconcile every locked web dependency with current transitive advisory results',
  pub:'Reconcile both hosted package graphs with current transitive advisory results',
  android:'Obtain both signed builds and their resolved Gradle and native inventories',
  ios:'Obtain both signed builds and their resolved Apple and native inventories',
  images:'Obtain production image digests and OS and runtime component inventories'
};

export function prepare({packet,internal,audit,current,inventory,images},read){
  const source=JSON.parse(packet);
  const ids=source.controls.map(c=>c.id);
  if(source.release.revision!==revision||source.release.dirty!==false||source.release.decision!=='HOLD'||
    internal.revision!==revision||internal.independent!==false||internal.state!=='passed'||
    !isDeepStrictEqual([...ids].sort(),[...controls].sort())||
    source.controls.some(c=>c.status!=='unreviewed'||!source.inputs.some(i=>i.path===c.source&&hex(i.sha256))))
    throw Error('Invalid frozen control packet');
  if(!isDeepStrictEqual(current.components,audit.components)||!isDeepStrictEqual(current.inputs,audit.inputs)||
    !isDeepStrictEqual(current.counts,audit.counts)||current.issues.length||current.feeds.length!==2)
    throw Error('Resolve local dependency drift or findings');
  const baseline=coverage(audit,revision,null,read);
  if(baseline.inventory!==inventory)throw Error('Frozen inventory mismatch');
  return {
    schema:1,revision,packet:digest(packet),inventory,decision:'HOLD',externalTransfers:false,
    candidate:null,independentReview:'pending',dependencyQualification:'pending',
    controls:source.controls.map(({id,objective,source})=>({id,objective,source,
      internalObservation:internal.observed.includes(id),independentResult:'pending'})),
    families:baseline.rows.map(({family,localEntries})=>({family,localEntries,task:familyTasks[family],
      status:'pending',components:audit.components[family]??null})),
    localOnly:{stagingImages:images,cache:current.feeds,distinctNuGet:current.distinctNuGet,
      note:'Cache freshness unconfirmed. Staging images do not identify production builds.'}
  };
}

if(process.argv[1]===fileURLToPath(import.meta.url)){
  const [pin,mode]=process.argv.slice(2);
  if(!hex(pin)||(mode&&mode!=='--check'))throw Error('Supply trusted P9-C1 manifest SHA-256 and optional --check');
  const options={windowsHide:true,maxBuffer:16777216,env:{...process.env,GIT_NO_LAZY_FETCH:'1'}};
  execFileSync(process.execPath,['scripts/release/freeze.mjs','--verify',pin],options);
  const frozen=name=>readFileSync('.artifacts/freeze/'+revision+'/'+name);
  const manifest=frozen('manifest.json');
  if(digest(manifest)!==pin)throw Error('Freeze pin mismatch');
  const hashes=JSON.parse(manifest).sha256;
  function verified(name){
    const bytes=frozen(name);
    if(digest(bytes)!==hashes[name])throw Error('Evidence changed');
    return bytes;
  }
  const packet=verified(revision+'.json');
  const audit=JSON.parse(verified('dependencies.json'));
  const current=JSON.parse(execFileSync('pwsh',['-NoProfile','-NonInteractive','-File','scripts/audit-dependencies.ps1','-AsJson'],options));
  const report=prepare({packet,audit,current,internal:JSON.parse(verified('internal.json')),
    inventory:JSON.parse(verified('coverage.json')).inventory,
    images:JSON.parse(verified('infrastructure.json')).staging.images},readFileSync);
  const dir='.artifacts/qualification/'+revision;
  mkdirSync(dir,{recursive:true});
  const tmp=dir+'/preparation-'+process.pid+'.tmp';
  writeFileSync(tmp,JSON.stringify(report,null,2)+'\n',{flag:'wx',flush:true});
  renameSync(tmp,dir+'/preparation.json');
  console.log(dir+'/preparation.json',report.controls.length,'controls',report.families.length,'families. HOLD');
  if(mode==='--check'){
    const signed=evidence('review',revision);
    const review=reviewed(signed,packet)&&signed.report===digest(local('review-report.pdf'));
    const scans=coverage(audit,revision,evidence('advisories',revision),p=>
      p.startsWith('scan-')?local(p):readFileSync(p));
    console.log('Signed review verified:',review,'Pending scans:',scans.rows.filter(r=>!r.verified).map(r=>r.family),'HOLD');
    if(!review||!scans.complete)process.exitCode=2;
  }
}
