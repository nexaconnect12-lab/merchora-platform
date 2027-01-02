import {mkdirSync,writeFileSync,renameSync} from 'node:fs';
import {randomUUID} from 'node:crypto';
import {performance} from 'node:perf_hooks';
import {setTimeout as wait} from 'node:timers/promises';

export async function sample(http){
  const routes=['/health/live','/health/ready','/api/customer/account'];
  const start=performance.now();
  const [live,ready,guest]=await Promise.all(routes.map(async path=>{
    try{return (await http(path)).status;}catch{return 0;}
  }));
  const state=guest>=200&&guest<300?'exposure':live!==200?'down':ready!==200?'unready':guest!==401?'gateway':'healthy';
  return {at:new Date().toISOString(),state,live,ready,guest,ms:Math.ceil(performance.now()-start)};
}

export function monitor(http,log=console.log){
  const events=[];
  let stopped=false,task;
  async function probe(){
    const point=await sample(http);
    if(events.at(-1)?.state!==point.state)log('Staging health '+point.state);
    if(events.length>=300)throw Error('Monitoring duration exceeded');
    events.push(point);
    if(point.state==='exposure')throw Error('Anonymous account access detected');
    return point;
  }
  return {
    probe,
    start(){
      if(task)throw Error('Already monitoring');
      task=(async()=>{
        while(!stopped){
          await probe();
          await wait(1500);
        }
      })();
      task.catch(()=>{stopped=true;});
    },
    async finish(success,load){
      stopped=true;
      try{
        await task;
        if(success){
          const final=await probe();
          if(final.state!=='healthy'||!events.some(e=>e.state==='unready' && e.live===200))
            throw Error('Missing outage or recovery signal');
        }
      }catch(error){success=false;throw error;}
      finally{
        mkdirSync('.artifacts/operations',{recursive:true});
        const report='.artifacts/operations/health.json';
        const temp=report+'.'+randomUUID();
        writeFileSync(temp,JSON.stringify({success,events,load},null,2),{flag:'wx'});
        renameSync(temp,report);
      }
    }
  };
}
