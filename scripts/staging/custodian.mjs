// One-shot test custodian. Only the public key leaves enrollment.
import {createPrivateKey,generateKeyPairSync,createPublicKey,createHash} from 'node:crypto';
import {readFileSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {unseal} from './replica.mjs';
import {verifyRecovery} from './cold-restore.mjs';

const [action,dir]=process.argv.slice(2);
const secret=readFileSync(0);
try{
  if(secret.length!==32)throw Error();
  const path=join(dir,'custodian.p8');
  if(action==='enroll'){
    const pair=generateKeyPairSync('rsa',{modulusLength:3072});
    writeFileSync(path,pair.privateKey.export({type:'pkcs8',format:'der',cipher:'aes-256-cbc',passphrase:secret}),
      {mode:0o600,flag:'wx',flush:true});
    process.stdout.write(pair.publicKey.export({format:'der',type:'spki'}));
  }else if(action==='recover'){
    const key=createPrivateKey({key:readFileSync(path),type:'pkcs8',format:'der',passphrase:secret});
    const receipt=JSON.parse(readFileSync(join(dir,'trusted.json')));
    const pub=createPublicKey(key).export({format:'der',type:'spki'});
    if(createHash('sha256').update(pub).digest('hex')!==receipt.pin)throw Error();
    await verifyRecovery(unseal(readFileSync(join(dir,'replica.mcr')),receipt,key));
  }else throw Error();
}catch{process.exitCode=1;}
finally{secret.fill(0);}
