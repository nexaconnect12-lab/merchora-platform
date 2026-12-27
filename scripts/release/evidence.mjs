import {createHash,createPublicKey,verify} from 'node:crypto';
import {existsSync,readFileSync,lstatSync} from 'node:fs';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';

export const digest=bytes=>createHash('sha256').update(bytes).digest('hex');
export const hex=value=>typeof value==='string'&&/^[a-f0-9]{64}$/.test(value);
const root='.artifacts/security/';
export function local(name){
  const path=root+name;
  const file=lstatSync(path);
  if(!file.isFile()||file.size>16777216)throw Error('Invalid evidence file');
  return readFileSync(path);
}
export function head(){
  const git=(...args)=>execFileSync('git',args,{encoding:'utf8',windowsHide:true}).trim();
  if(git('status','--porcelain'))throw Error('Clean checkout required');
  return git('rev-parse','HEAD');
}

// The operator obtains the public key fingerprint independently of the packet.
export function authenticate(bytes,signature,pem,pin,scope,revision,artifact,now=Date.now()){
  const key=createPublicKey(pem);
  if(!hex(pin)||key.asymmetricKeyType!=='ed25519'||
    digest(key.export({type:'spki',format:'der'}))!==pin||!verify(null,bytes,key,signature))
    throw Error('Untrusted evidence');
  const record=JSON.parse(bytes);
  if(record.schema!==1||record.scope!==scope||record.revision!==revision||
    !hex(artifact)||record.artifact!==artifact||!Number.isSafeInteger(record.issued)||
    !Number.isSafeInteger(record.expires)||record.issued>now||record.expires<=now)
    throw Error('Evidence binding or validity failed');
  return record;
}
export function evidence(scope,revision){
  if(!existsSync(root+scope+'.json'))return null;
  return authenticate(local(scope+'.json'),local(scope+'.sig'),local(scope+'.pem'),
    process.env['MERCHORA_'+scope.toUpperCase()+'_PIN'],scope,revision,process.env.MERCHORA_CANDIDATE_SHA256);
}
export function reviewed(record,packet){
  const expected=JSON.parse(packet).controls.map(c=>c.id).sort();
  return !!record&&record.independent===true&&record.packet===digest(packet)&&
    hex(record.report)&&record.unresolved===0&&record.decision==='accepted'&&
    Array.isArray(record.passed)&&JSON.stringify([...record.passed].sort())===JSON.stringify(expected);
}
if(process.argv[1]===fileURLToPath(import.meta.url)){
  const revision=head();
  execFileSync(process.execPath,['scripts/release/security.mjs'],{windowsHide:true});
  const packet=local(revision+'.json');
  const record=evidence('review',revision);
  const passed=reviewed(record,packet)&&record.report===digest(local('review-report.pdf'));
  console.log('Independent review evidence',passed?'verified':'pending','Launch HOLD');
  if(!passed)process.exitCode=2;
}
