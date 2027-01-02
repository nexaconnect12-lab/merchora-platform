import {spawnSync} from 'node:child_process';
import {createHash,createPublicKey,randomBytes} from 'node:crypto';
import {mkdtempSync,rmSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {list,openBackup} from './vault.mjs';
import {seal} from './replica.mjs';

const dir=mkdtempSync('.artifacts/operations/custody-');
const secret=randomBytes(32);
function agent(action,input){
  const result=spawnSync(process.execPath,['scripts/staging/custodian.mjs',action,dir],
    {input,windowsHide:true,stdio:['pipe','pipe','ignore']});
  if(result.error||result.signal)throw Error('Custodian process unavailable');
  return result;
}
try{
  const enrolled=agent('enroll',secret);
  if(enrolled.status!==0)throw Error('Enrollment failed');
  const pin=createHash('sha256').update(enrolled.stdout).digest('hex');
  const recipient=createPublicKey({key:enrolled.stdout,format:'der',type:'spki'});
  const name=list()[0];
  const parts=openBackup(join('.artifacts/operations/backups',name),name);
  try{
    const {data,receipt}=seal(parts,name,recipient);
    writeFileSync(join(dir,'replica.mcr'),data,{flag:'wx'});
    writeFileSync(join(dir,'trusted.json'),JSON.stringify({...receipt,pin}),{flag:'wx'});
  }finally{Object.values(parts).forEach(b=>b.fill(0));}
  if(agent('recover',randomBytes(32)).status!==1)throw Error('Expected wrong-secret denial');
  if(agent('recover',secret).status!==0)throw Error('Custody restore failed');
  console.log('Encrypted custody restart, wrong-secret denial and full restore passed');
}finally{
  secret.fill(0);
  rmSync(dir,{recursive:true});
}
