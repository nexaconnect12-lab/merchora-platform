import {setTimeout as wait} from 'node:timers/promises';
import {performance} from 'node:perf_hooks';
import {login,verify} from './identity.mjs';

export function summary(samples,elapsed){
  if(!samples.length || !(elapsed>0))throw Error('No load evidence');
  const times=samples.map(x=>x.ms).sort((a,b)=>a-b);
  const p=f=>Math.ceil(times[Math.ceil(times.length*f)-1]);
  return {requests:times.length,errors:samples.filter(x=>!x.ok).length,
    p50:p(.50),p95:p(.95),max:p(1),perSecond:Math.round(times.length*1000/elapsed)};
}

export function acceptable(result,expected=48){
  return result.requests===expected && result.errors===0 && result.p95<=2000 && result.max<=5000;
}

// Fixed workload against the owned HTTPS client only. No URL or load parameters.
export async function load(stack,sales,customer,subject,owner,extended=false,sustained=false){
  const session=await login(stack,customer);
  const samples=[];
  try{
    const start=performance.now();
    async function request(kind){
        const began=performance.now();
        let ok=false;
        try{
          if(kind>=4){
            ok=(await stack.http(kind%2?'/health/live':'/health/ready')).status===200;
          }else{
          const result=kind<2?await stack.http('/api/customer/account',{token:session.token}):
            await stack.http(sales.root+'/billing',{token:kind===2?owner:session.token});
          ok=result.headers['cache-control']==='no-store' && (kind===3?result.status===401:
            result.status===200 && (kind===2?result.text===sales.before:JSON.parse(result.text).subject===subject));
          }
        }catch{ /* Record only a failed sample. */ }
        samples.push({ms:performance.now()-began,ok});
    }
    if(extended||sustained){
      const ticks=sustained?15:12;
      const widths=sustained?[8,8,8,8,8]:[4,8,4];
      const phases=[];
      for(const width of widths){
        const before=samples.length;
        const began=performance.now();
        for(let tick=0;tick<ticks;tick++){
          const due=performance.now()+2000;
          await Promise.all(Array.from({length:width},(_,index)=>request(index+1)));
          await wait(Math.max(0,due-performance.now()));
        }
        const phase=summary(samples.slice(before),performance.now()-began);
        console.log('HTTPS phase '+JSON.stringify({width,...phase}));
        verify(acceptable(phase,width*ticks),'Extended phase budget failed');
        phases.push({width,...phase});
      }
      const result=summary(samples,performance.now()-start);
      verify(acceptable(result,sustained?600:192),'Extended workload failed');
      return {...result,phases};
    }
    await Promise.all(Array.from({length:4},async(_,worker)=>{
      for(let n=0;n<12;n++)await request((worker+n)%4);
    }));
    const result=summary(samples,performance.now()-start);
    console.log('HTTPS load '+JSON.stringify(result));
    verify(acceptable(result),'Local load budget failed');
    return result;
  }finally{await session.end();}
}

export async function sustain(stack,sales,customer,subject,seller){
  const start=performance.now();
  const rounds=[];
  for(let i=0;i<2;i++){
    const owner=await login(stack,seller);
    rounds.push(await load(stack,sales,customer,subject,owner,false,true));
  }
  const elapsedMs=Math.round(performance.now()-start);
  verify(elapsedMs>=299000&&elapsedMs<=360000,'Sustained duration outside budget');
  return {requests:rounds.reduce((n,r)=>n+r.requests,0),errors:rounds.reduce((n,r)=>n+r.errors,0),
    elapsedMs,rounds};
}
