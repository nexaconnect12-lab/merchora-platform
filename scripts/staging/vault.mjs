import {spawnSync} from 'node:child_process';
import {createCipheriv,createDecipheriv,randomBytes,randomUUID} from 'node:crypto';
import {closeSync,existsSync,fsyncSync,lstatSync,mkdirSync,openSync,readFileSync,readdirSync,
  renameSync,unlinkSync,writeFileSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {fileURLToPath} from 'node:url';

const root=resolve('.artifacts/operations/backups');
const pattern=/^stage-\d{13}-[0-9a-f-]{36}\.mcb$/;
const limit=192*1024*1024;
export function wrap(bytes,opening=false){
  if(process.platform!=='win32')throw Error('Windows user protection required');
  const op=opening?'Unprotect':'Protect';
  const result=spawnSync('pwsh',['-NoProfile','-NonInteractive','-Command',`
    $ErrorActionPreference='Stop'
    $stream=[IO.MemoryStream]::new()
    [Console]::OpenStandardInput().CopyTo($stream)
    $value=[Security.Cryptography.ProtectedData]::${op}($stream.ToArray(),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
    [Console]::OpenStandardOutput().Write($value,0,$value.Length)`],
    {input:bytes,windowsHide:true,timeout:15000,maxBuffer:8192});
  if(result.status!==0 || !result.stdout.length)throw Error('Backup key unavailable');
  return result.stdout;
}
function protect(name,parts){
  const key=randomBytes(32);
  const plain=Buffer.from(JSON.stringify(Object.fromEntries(Object.entries(parts).map(([k,v])=>[k,v.toString('base64')]))));
  try{
    if(plain.length>limit-16384)throw Error('Staging backup too large');
    const wrapped=wrap(key);
    const header=Buffer.alloc(18);
    header.write('MCB1');
    header.writeUInt16BE(wrapped.length,4);
    randomBytes(12).copy(header,6);
    const cipher=createCipheriv('aes-256-gcm',key,header.subarray(6));
    cipher.setAAD(Buffer.from(name));
    return Buffer.concat([header,wrapped,cipher.update(plain),cipher.final(),cipher.getAuthTag()]);
  }finally{key.fill(0);plain.fill(0);}
}

export function openBackup(path,name){
  const info=lstatSync(path);
  if(!info.isFile()||info.size>limit||!pattern.test(name))throw Error('Invalid backup file');
  const data=readFileSync(path);
  if(data.subarray(0,4).toString()!=='MCB1')throw Error('Invalid backup format');
  const offset=18+data.readUInt16BE(4);
  if(offset>=data.length-16)throw Error('Incomplete backup');
  const key=wrap(data.subarray(18,offset),true);
  let plain;
  try{
    const cipher=createDecipheriv('aes-256-gcm',key,data.subarray(6,18));
    cipher.setAAD(Buffer.from(name));
    cipher.setAuthTag(data.subarray(-16));
    plain=cipher.update(data.subarray(offset,-16));
    cipher.final();
    const parts=JSON.parse(plain);
    return Object.fromEntries(Object.entries(parts).map(([k,v])=>[k,Buffer.from(v,'base64')]));
  }finally{key.fill(0);plain?.fill(0);}
}

function clear(parts){for(const data of Object.values(parts))data.fill(0);}
export function list(dir=root){
  return readdirSync(dir).filter(name=>pattern.test(name)&&lstatSync(join(dir,name)).isFile()).sort().reverse();
}

export async function retain(parts,restore,dir=root){
  mkdirSync(dir,{recursive:true,mode:0o700});
  if(lstatSync(dir).isSymbolicLink())throw Error('Invalid backup directory');
  const name='stage-'+Date.now()+'-'+randomUUID()+'.mcb';
  const pending=join(dir,name+'.pending');
  const lock=join(dir,'.retention.lock');
  const handle=openSync(lock,'wx',0o600);
  try{
    const fd=openSync(pending,'wx',0o600);
    try{writeFileSync(fd,protect(name,parts));fsyncSync(fd);}finally{closeSync(fd);}
    const recovered=openBackup(pending,name);
    try{await restore(recovered);}finally{clear(recovered);}
    renameSync(pending,join(dir,name));
    const entries=list(dir);
    // Rotate only authenticated files belonging to this Windows account.
    if(entries.length>3){
      for(const file of entries)clear(openBackup(join(dir,file),file));
      for(const file of entries.slice(3))unlinkSync(join(dir,file));
    }
    console.log('Verified local encrypted backups: '+list(dir).length);
  }finally{
    closeSync(handle);
    unlinkSync(lock);
    if(existsSync(pending))unlinkSync(pending);
  }
}

if(process.argv[1]===fileURLToPath(import.meta.url)){
  const names=list();
  if(!names.length)throw Error('No retained backup');
  for(const name of names){
    const parts=openBackup(join(root,name),name);
    try{
      if(parts.archive?.subarray(0,5).toString()!=='PGDMP'||!parts.media?.length)throw Error('Missing restore data');
      console.log(name+' verified');
    }finally{clear(parts);}
  }
}
