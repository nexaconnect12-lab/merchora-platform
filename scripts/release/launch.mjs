import {execFileSync} from 'node:child_process';
import {readFileSync,mkdirSync,writeFileSync,renameSync,lstatSync} from 'node:fs';
import {isDeepStrictEqual} from 'node:util';
import {fileURLToPath} from 'node:url';
import {assess} from './assessment.mjs';
import {validate} from './plan.mjs';
import {digest,head} from './evidence.mjs';
import {frozenInputs,revision} from './freeze.mjs';
import {prepare as devices} from './devices.mjs';
import {prepareFrozen} from './qualification.mjs';
import {prepare as infrastructure} from './prepare-infrastructure.mjs';
import {prepare as distribution,worksheet} from './distribution.mjs';
import {prepare as beta,rehearse} from './beta-preparation.mjs';

const gaps={
  iphone:'Obtain both signed iPhone results including Keychain and callback checks.',
  android:'Obtain both signed Android results including Keystore and permission checks.',
  security:'Independent review and six current advisory groups remain outstanding.',
  production:'Verify deployment, identity, tenant isolation, migration, rollback, restore, failover and alert response.',
  performance:'Verify mixed traffic against C1 budgets and timings on both physical platforms.',
  testflight:'Obtain private distribution authorization and verified installations for both apps.',
  appStore:'Resolve shared icons, disclosures, support and reviewed Apple listings.',
  googlePlay:'Resolve branding, signed bundles, data safety and reviewed Play listings.',
  sellerBeta:'Obtain approved onboarding results and retests across mobile and private web.',
  feedback:'Qualify Customer shopping outside debug fixtures and obtain consented trial results.',
  launch:'Require independent signoff, explicit owner authorization, restriction changes and rollout verification.'
};

export function reconcile(run,prepared,read){
  const release=assess(revision,false);
  if(run.local!=='passed'||run.revision!==revision||run.decision!=='HOLD'||
    run.externalTransfers!==false||run.managedScopes!==false||!isDeepStrictEqual(run.release,release))
    throw Error('Frozen acceptance mismatch');
  const sources={};
  for(const [id,area,file] of [['devices','devices','template'],['security','qualification','preparation'],
    ['infrastructure','qualification','infrastructure'],['distribution','distribution','preparation'],
    ['worksheet','distribution','template'],['beta','beta','preparation']]){
    const raw=read(area,file);
    const saved=JSON.parse(raw);
    if(saved.revision!==revision||!isDeepStrictEqual(saved,prepared[id]))throw Error('Preparation mismatch: '+id);
    sources[id]=digest(raw);
  }
  const {devices:d,security:s,infrastructure:i,distribution:p,beta:b}=prepared;
  if([d,s,i,p,b].some(x=>x.decision!=='HOLD')||d.hardwareAuthorized!==false||i.productionAuthorized!==false||
    s.externalTransfers!==false||p.uploads!==false||p.invitations!==false||b.outreach!==false||
    p.publication!==false||b.publication!==false||p.paidAI!==false||b.paidAI!==false)
    throw Error('Unexpected activation');
  const checkpoints=validate().map(({id,owner,title,gates})=>({id,owner,title,status:'open',
    requirements:gates.map(key=>({id:key,status:'pending',gap:gaps[key]}))}));
  if(checkpoints.some(c=>c.requirements.some(r=>!r.gap)))throw Error('Unmapped gate');
  return {schema:1,revision,decision:'HOLD',candidate:null,ownerApproval:null,independentSignoff:null,
    restrictions:{externalTransfers:false,paidAI:false,publication:false,managedScopes:false,livePayments:false},
    next:'P9-C1',prerequisites:['Named release, support, incident, rollback and signing owners',
      'Signed Seller, Customer and backend builds with resolved inventory and signed manifest'],
    localAcceptance:run.local,sources,checkpoints,pending:release.pending.length,
    prepared:{devicePairs:d.rows.length,securityControls:s.controls.length,advisoryGroups:s.families.length,
      productionChecks:i.pending.length,minimumVolume:i.minimumVolume,smokeRequests:i.localOnly.smokeRequests,
      distributionPackets:p.packets.length,sharedIcons:p.sharedIcons,syntheticJourneys:b.guides.length}};
}

export function summary(report){
  return ['# Phase 9 · Launch decision preparation','',
    '**HOLD.** '+report.pending+' commercial requirements remain open. Owner decision pending.',
    '', 'Frozen source `'+report.revision+'`. Local preparation only. No distribution or launch authority.',
    '',...report.checkpoints.flatMap(c=>['## '+c.id+' · '+c.title,'','Proposed owner role — '+c.owner,'',
      ...(c.id==='P9-C1'?report.prerequisites:c.requirements.map(r=>r.id+' — '+r.gap)).map(t=>'- [ ] '+t),'']),
    '## Decision record to complete separately','',
    'Record the signed manifest digest, reviewer, decision time, unresolved risks and independent signoff. '+
    'Document the permitted rollout scope, incident contact, rollback owner, stop thresholds and post-rollout evidence. '+
    'Keep the hold in effect while any prerequisite, permission or verification is missing.',''].join('\n');
}

if(process.argv[1]===fileURLToPath(import.meta.url)){
  const [pin,mode]=process.argv.slice(2);
  if(mode&&mode!=='--report')throw Error('Only --report is supported');
  const tooling=head();
  const frozen=frozenInputs(pin);
  const source=path=>execFileSync('git',['--no-lazy-fetch','show',revision+':'+path],{windowsHide:true,maxBuffer:4194304});
  const stores=distribution(source),guides=beta(source);
  rehearse(guides);
  const prepared={devices:devices(),security:prepareFrozen(frozen).report,infrastructure:infrastructure(frozen),
    distribution:stores,worksheet:worksheet(stores),beta:guides};
  const result=reconcile(JSON.parse(frozen('phase9.json')),prepared,(area,file)=>{
    const path='.artifacts/'+area+'/'+revision+'/'+file+'.json';
    const stat=lstatSync(path);
    if(!stat.isFile()||stat.size>16777216)throw Error('Invalid preparation packet');
    return readFileSync(path);
  });
  if(head()!==tooling)throw Error('Tooling changed during assessment');
  const dir='.artifacts/launch/'+revision;
  mkdirSync(dir,{recursive:true});
  const markdown=summary(result);
  const report={...result,tooling,freezeSha256:pin,summarySha256:digest(markdown)};
  for(const [name,content] of [['decision.md',markdown],['readiness.json',JSON.stringify(report,null,2)+'\n']]){
    const tmp=dir+'/'+name+'.'+process.pid;
    writeFileSync(tmp,content,{flag:'wx',flush:true});
    renameSync(tmp,dir+'/'+name);
  }
  console.log(dir,'HOLD. Commercial requirements pending:',report.pending);
  if(!mode)process.exitCode=2;
}
