import {performance} from 'node:perf_hooks';
import {login,verify} from './identity.mjs';

export function summary(samples,elapsed){
  if(!samples.length || !(elapsed>0))throw Error('No load evidence');
  const times=samples.map(x=>x.ms).sort((a,b)=>a-b);
  const p=f=>Math.ceil(times[Math.ceil(times.length*f)-1]);
  return {requests:times.length,errors:samples.filter(x=>!x.ok).length,
    p50:p(.50),p95:p(.95),max:p(1),perSecond:Math.round(times.length*1000/elapsed)};
}

export function acceptable(result){
  return result.requests===48 && result.errors===0 && result.p95<=2000 && result.max<=5000;
}

// Fixed workload against the owned HTTPS client only. No URL or load parameters.
export async function load(stack,sales,customer,subject,owner){
  const session=await login(stack,customer);
  const samples=[];
  try{
    const start=performance.now();
    await Promise.all(Array.from({length:4},async(_,worker)=>{
      for(let n=0;n<12;n++){
        const kind=(worker+n)%4;
        const began=performance.now();
        let ok=false;
        try{
          const result=kind<2?await stack.http('/api/customer/account',{token:session.token}):
            await stack.http(sales.root+'/billing',{token:kind===2?owner:session.token});
          ok=result.headers['cache-control']==='no-store' && (kind===3?result.status===401:
            result.status===200 && (kind===2?result.text===sales.before:JSON.parse(result.text).subject===subject));
        }catch{ /* Record only a failed sample. */ }
        samples.push({ms:performance.now()-began,ok});
      }
    }));
    const result=summary(samples,performance.now()-start);
    console.log('HTTPS load '+JSON.stringify(result));
    verify(acceptable(result),'Local load budget failed');
    return result;
  }finally{await session.end();}
}
