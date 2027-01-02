import {existsSync,mkdirSync,readFileSync,renameSync,unlinkSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {setTimeout as wait} from 'node:timers/promises';
import {sample} from './monitor.mjs';
import {transport} from './stack.mjs';
import {list} from './vault.mjs';

const dir='.artifacts/operations/';
const active=dir+'active.json';
const report=dir+'watch.json';
const read=file=>JSON.parse(readFileSync(file,'utf8'));
export function announce({port,ca}){
  mkdirSync(dir,{recursive:true});
  writeFileSync(active,JSON.stringify({port,ca,pid:process.pid}),{flag:'wx'});
  return ()=>{if(read(active).pid===process.pid)unlinkSync(active);};
}

export function alerts(names,result,now=Date.now()){
  const flags=[];
  const age=now-Number(names[0]?.split('-')[1]);
  if(names.length!==3)flags.push('retention-count');
  if(!(age>=0&&age<48*3600000))flags.push('backup-age');
  const elapsed=now-Date.parse(result?.finished);
  if(result?.state==='running'&&now-Date.parse(result.started)<1200000)flags.push('verifying');
  else if(result?.state!=='passed'||result.verified!==names.length||!(elapsed>=0&&elapsed<26*3600000))
    flags.push('recovery-overdue-or-failed');
  else if(result.newest!==names[0])flags.push('new-generation-pending');
  return flags;
}

async function tick(){
  const point={at:new Date().toISOString(),state:'idle'};
  let names=[],result;
  try{names=list();result=read(dir+'recovery-status.json');}catch{/* Missing evidence raises alerts. */}
  point.alerts=alerts(names,result);
  if(existsSync(active)){
    try{
      const {port,ca,pid}=read(active);
      if(!Number.isInteger(port)||port<1024||port>65535||!Number.isInteger(pid)||pid<1||
        typeof ca!=='string'||!ca.startsWith('-----BEGIN CERTIFICATE-----'))throw Error();
      process.kill(pid,0);
      Object.assign(point,await sample(transport(port,ca)));
    }catch{point.state='invalid-or-orphaned';}
    if(point.state!=='healthy')point.alerts.push(point.state);
  }
  return point;
}
if(process.argv[1]===fileURLToPath(import.meta.url)){
  mkdirSync(dir,{recursive:true});
  const history=[];
  do{
    const current=await tick();
    history.push(current);
    if(history.length>120)history.shift();
    const tmp=report+'.'+process.pid;
    writeFileSync(tmp,JSON.stringify({current,history}));
    renameSync(tmp,report);
    if(process.argv.includes('--once'))break;
    await wait(current.state==='idle'?15000:5000);
  }while(true);
}
