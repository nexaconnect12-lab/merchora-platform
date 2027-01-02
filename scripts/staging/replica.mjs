import {createCipheriv,createDecipheriv,createHash,generateKeyPairSync,privateDecrypt,publicEncrypt,randomBytes} from 'node:crypto';
import {mkdtempSync,readFileSync,rmSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {list,openBackup} from './vault.mjs';
import {verifyRecovery} from './cold-restore.mjs';

const digest=data=>createHash('sha256').update(data).digest('hex');
const fields=['archive','realms','media'];
function recipient(key){
  if(key.asymmetricKeyType!=='rsa'||key.asymmetricKeyDetails.modulusLength!==3072)
    throw Error('Expected RSA-3072 recipient');
  return {key,oaepHash:'sha256'};
}
export function seal(parts,name,publicKey){
  const key=randomBytes(32);
  try{
    const header=Buffer.alloc(28);
    header.write('MCR1');
    randomBytes(12).copy(header,4);
    fields.forEach((field,i)=>header.writeUInt32BE(parts[field].length,16+i*4));
    const cipher=createCipheriv('aes-256-gcm',key,header.subarray(4,16));
    cipher.setAAD(Buffer.concat([header,Buffer.from(name)]));
    const data=Buffer.concat([header,publicEncrypt(recipient(publicKey),key),
      ...fields.map(k=>cipher.update(parts[k])),cipher.final(),cipher.getAuthTag()]);
    return {data,receipt:{name,sha256:digest(data)}};
  }finally{key.fill(0);}
}

// The receipt must come from the trusted sender, independently of replica storage.
export function unseal(data,receipt,privateKey){
  if(data.length>192*1024*1024||data.length<429||data.toString('latin1',0,4)!=='MCR1'||
    digest(data)!==receipt.sha256)throw Error('Replica receipt mismatch');
  const key=privateDecrypt(recipient(privateKey),data.subarray(28,412));
  let plain;
  try{
    const cipher=createDecipheriv('aes-256-gcm',key,data.subarray(4,16));
    cipher.setAAD(Buffer.concat([data.subarray(0,28),Buffer.from(receipt.name)]));
    cipher.setAuthTag(data.subarray(-16));
    plain=cipher.update(data.subarray(412,-16));
    cipher.final();
    let offset=0;
    const parts={};
    for(const [i,field] of fields.entries()){
      const size=data.readUInt32BE(16+i*4);
      if(!size||offset+size>plain.length)throw Error('Invalid replica field');
      parts[field]=plain.subarray(offset,offset+=size);
    }
    if(offset!==plain.length)throw Error('Unexpected replica length');
    return parts;
  }catch(error){plain?.fill(0);throw error;}
  finally{key.fill(0);}
}

if(process.argv[1]===fileURLToPath(import.meta.url)){
  const name=list()[0];
  const {publicKey,privateKey}=generateKeyPairSync('rsa',{modulusLength:3072});
  const parts=openBackup(join('.artifacts/operations/backups',name),name);
  const dir=mkdtempSync('.artifacts/operations/replica-');
  try{
    const {data,receipt}=seal(parts,name,publicKey);
    Object.values(parts).forEach(b=>b.fill(0));
    const path=join(dir,'package.mcr');
    writeFileSync(path,data,{flag:'wx',mode:0o600,flush:true});
    await verifyRecovery(unseal(readFileSync(path),receipt,privateKey));
    console.log('Local replica restore passed');
  }finally{
    Object.values(parts).forEach(b=>b.fill(0));
    rmSync(dir,{recursive:true});
  }
}
