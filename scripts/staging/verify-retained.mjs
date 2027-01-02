import {spawnSync} from 'node:child_process';
import {mkdirSync,renameSync,writeFileSync,closeSync,openSync,unlinkSync} from 'node:fs';
import {list} from './vault.mjs';

const root='.artifacts/operations';
const lock=root+'/backups/.retention.lock';
const report=root+'/recovery-status.json';
mkdirSync(root,{recursive:true});
const status={started:new Date().toISOString(),state:'running',verified:0};
function save(){
  const tmp=report+'.'+process.pid;
  writeFileSync(tmp,JSON.stringify(status));
  renameSync(tmp,report);
}
let fd;
try{
  fd=openSync(lock,'wx');
  save();
  const names=list();
  if(!names.length||names.length>3)throw Error('Retention inventory');
  for(const name of names){
    const result=spawnSync(process.execPath,['scripts/staging/cold-restore.mjs',name],
      {windowsHide:true,stdio:'ignore'});
    if(result.status!==0)throw Error('Recovery failed');
    status.verified++;
    save();
  }
  status.newest=names[0];
  status.state='passed';
}catch{
  status.state=fd===undefined?'unavailable':'failed';
  process.exitCode=1;
}finally{
  if(fd!==undefined){closeSync(fd);unlinkSync(lock);}
  status.finished=new Date().toISOString();
  save();
  console.log(JSON.stringify(status));
}
