import {execFileSync} from 'node:child_process';
import {existsSync,lstatSync,mkdirSync,mkdtempSync,readFileSync,renameSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {digest,local} from './evidence.mjs';
import {objectives} from './targets.mjs';

export const revision='554d08f660f87fc21378e7b08fadaeeb41ad2ea2';
const tree='67467d725eadfda28a0de2f40c711704634b92f9';
const root='.artifacts/freeze';
const destination=join(root,revision);
const reports=['phase9','internal','dependencies','coverage','infrastructure',revision].map(n=>n+'.json');
const files=[...reports,'health.json','source.tar','objectives.json'];
const git=(...args)=>execFileSync('git',['--no-lazy-fetch',...args],{windowsHide:true,maxBuffer:64*1024*1024});

export function manifest(read){
  const data=Object.fromEntries(files.map(name=>[name,read(name)]));
  const [run,internal,deps,coverage,infra,packet]=reports.map(n=>JSON.parse(data[n]));
  const health=JSON.parse(data['health.json']);
  if([run,run.release,internal,deps,coverage,infra,packet.release].some(item=>item.revision!==revision)||
    run.local!=='passed'||run.release.dirty!==false||run.release.pending.length!==11||
    run.decision!=='HOLD'||run.release.publication!==false||run.release.paidAI!==false||
    run.externalTransfers!==false||run.managedScopes!==false||internal.state!=='passed'||
    infra.localVerified!==true||deps.issues.length||health.success!==true||
    internal.healthSha256!==digest(data['health.json']).toUpperCase()||
    JSON.stringify(JSON.parse(data['objectives.json']))!==JSON.stringify(objectives))
    throw Error('Inconsistent source acceptance evidence');
  return Buffer.from(JSON.stringify({schema:1,revision,tree,kind:'private-source-only',decision:'HOLD',
    apps:['seller','customer'],syntheticOnly:true,simulatedCommerceOnly:true,
    disabled:['payments','settlement','externalIntegrations','externalTransfers','paidAI','managedScopes','publication'],
    pending:['releaseOwner','support','incidentOwner','rollbackOwner','signingCustody','signedBuilds','signedManifest'],
    sha256:Object.fromEntries(files.map(name=>[name,digest(data[name])]))},null,2)+'\n');
}

function verify(folder,source){
  const read=name=>{
    const path=join(folder,name);
    if(!lstatSync(path).isFile())throw Error('Invalid freeze file');
    return readFileSync(path);
  };
  if(!read('source.tar').equals(source))throw Error('Source archive mismatch');
  const expected=manifest(read);
  if(!read('manifest.json').equals(expected))throw Error('Frozen evidence changed');
  return digest(expected);
}

// Read a consistent pinned snapshot without relying on mutable latest reports.
export function frozenInputs(pin){
  if(!/^[a-f0-9]{64}$/.test(pin))throw Error('Expected trusted P9-C1 manifest digest');
  const bytes=readFileSync(join(destination,'manifest.json'));
  if(digest(bytes)!==pin)throw Error('Freeze pin mismatch');
  const hashes=JSON.parse(bytes).sha256;
  if(git('rev-parse',revision+'^{tree}').toString().trim()!==tree||
     verify(destination,git('archive','--format=tar',revision))!==pin)throw Error('Freeze changed');
  return name=>{
    if(!files.includes(name))throw Error('Unknown frozen input');
    const data=readFileSync(join(destination,name));
    if(digest(data)!==hashes[name])throw Error('Frozen evidence changed');
    return data;
  };
}

if(process.argv[1]===fileURLToPath(import.meta.url)){
  if(git('rev-parse',revision+'^{tree}').toString().trim()!==tree)throw Error('Source tree mismatch');
  const source=git('archive','--format=tar',revision);
  if(process.argv[2]==='--create'){
    if(existsSync(destination))throw Error('Refusing to replace the freeze');
    const inputs=Object.fromEntries(reports.map(name=>[name,local(name)]));
    inputs['source.tar']=source;
    inputs['health.json']=readFileSync('.artifacts/operations/health.json');
    inputs['objectives.json']=readFileSync(new URL('./objectives.json',import.meta.url));
    inputs['manifest.json']=manifest(name=>inputs[name]);
    mkdirSync(root,{recursive:true});
    const tmp=mkdtempSync(join(root,'pending-'));
    for(const [name,bytes] of Object.entries(inputs))
      writeFileSync(join(tmp,name),bytes,{flag:'wx',mode:0o600,flush:true});
    verify(tmp,source);
    renameSync(tmp,destination);
  }
  const hash=verify(destination,source);
  if(process.argv[2]==='--verify'&&process.argv[3]!==hash)throw Error('Expected freeze digest mismatch');
  console.log('Private source freeze SHA-256',hash,'Launch HOLD');
}
