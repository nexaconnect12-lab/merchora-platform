import {execFileSync} from 'node:child_process';
import {createHash} from 'node:crypto';
import {mkdirSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {assess} from './assessment.mjs';

const required=[
  'global.json',
  ...['admin','review','security','seller'].map(app=>'apps/'+app+'-web/package-lock.json'),
  ...['customer','seller'].map(app=>'apps/'+app+'-mobile/pubspec.lock'),
  'services/api-gateway/Merchora.Gateway/Merchora.Gateway.csproj',
  'services/platform/Merchora.Api/Merchora.Api.csproj',
  'services/platform/Merchora.Infrastructure/Merchora.Infrastructure.csproj'
];
const controls=[
  ['identity','Separate Customer, Seller and Admin purposes, session termination and MFA','scripts/staging/identity.mjs'],
  ['authorization','Tenant ownership and current authority on original media and billing','scripts/staging/commerce.mjs'],
  ['recovery','Private object integrity and separate restore targets','scripts/staging/recovery.mjs'],
  ['custody','Independent operators, secret handling and receipt custody','scripts/staging/custody.mjs'],
  ['ingress','Private TLS, dependency readiness and guest denial','scripts/staging/monitor.mjs'],
  ['privacy','Data classification, retention, consent and redaction','docs/security/data-protection.md'],
  ['mobile','Platform keystores, callback handling and signed builds','docs/PHASE_9_ACCEPTANCE.md'],
  ['supply-chain','Resolved dependencies, provenance and artifact digests','global.json'],
  ['release','Disabled external effects and explicit launch hold','scripts/release/assessment.mjs']
];
export function packet(revision,dirty,paths,read){
  if(dirty!==false)throw Error('Clean checkout required');
  const release=assess(revision,dirty);
  const manifests=paths.filter(p=>/^(?:global\.json|(?:apps|services|tests|tools)\/[\w./-]+\/(?:package(?:-lock)?\.json|pubspec\.(?:yaml|lock)|[\w.-]+\.csproj))$/.test(p));
  if(required.some(p=>!manifests.includes(p)))throw Error('Missing dependency input');
  const inputs=[...new Set([...manifests,...controls.map(c=>c[2])])].sort().map(path=>{
    if(!paths.includes(path))throw Error('Missing review input');
    return {path,sha256:createHash('sha256').update(read(path)).digest('hex')};
  });
  return {schema:1,release,inputs,externalTransfer:false,independentReview:'pending',
    signedArtifact:null,controls:controls.map(([id,objective,source])=>({id,objective,source,status:'unreviewed'}))};
}

if(process.argv[1]===fileURLToPath(import.meta.url)){
  const git=(...args)=>execFileSync('git',args,{windowsHide:true,maxBuffer:16777216});
  const revision=git('rev-parse','HEAD').toString().trim();
  const paths=git('ls-tree','-r','--name-only','-z',revision).toString().split('\0');
  const result=packet(revision,!!git('status','--porcelain').length,paths,p=>git('show',revision+':'+p));
  const dir='.artifacts/security';
  mkdirSync(dir,{recursive:true});
  const file=dir+'/'+revision+'.json';
  writeFileSync(file,JSON.stringify(result,null,2)+'\n');
  console.log(file,result.inputs.length+' pinned inputs, '+result.controls.length+' open controls, HOLD');
}
