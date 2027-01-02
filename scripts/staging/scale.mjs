import {setTimeout as wait} from 'node:timers/promises';
import {login,verify} from './identity.mjs';
import {secret} from './stack.mjs';
import {summary,acceptable} from './load.mjs';

export const stages=[[16,20],[64,80],[16,20]];
export function populate(customer){
  for(let i=0;i<64;i++){
    const username='shopper'+i;
    customer.users.push({...customer.users[0],username,email:username+'@example.invalid',
      credentials:[{type:'password',value:secret(),temporary:false}]});
  }
}

export function checkAccount(response,subject,issuer){
  if(response.status!==200||response.headers['cache-control']!=='no-store')return false;
  const value=JSON.parse(response.text);
  return Object.keys(value).length===2&&value.subject===subject&&value.issuer===issuer;
}

// Only the generated staging realm and loopback transport are used.
export async function scale(stack,customer,seller,sales){
  const sessions=[];
  try{
    for(let i=0;i<64;i+=4){
      const batch=await Promise.allSettled(Array.from({length:4},(_,j)=>login(stack,customer,2+i+j)));
      for(const entry of batch)if(entry.status==='fulfilled')sessions.push(entry.value);
      verify(sessions.length===i+4,'Incomplete browser cohort');
    }
    const subjects=sessions.map(s=>JSON.parse(Buffer.from(s.token.split('.')[1],'base64url')).sub);
    verify(subjects.every(Boolean)&&new Set(subjects).size===64,'Invalid subject cohort');
    const owner=await login(stack,seller);
    const windows=[];
    const started=performance.now();
    for(const [width,ticks] of stages){
      const samples=[];
      const start=performance.now();
      for(let tick=0;tick<ticks;tick++){
        const due=performance.now()+1250;
        const jobs=sessions.slice(0,width).map(({token},i)=>async()=>
          checkAccount(await stack.http('/api/customer/account',{token}),subjects[i],stack.issuer+'customer'));
        if(tick%2===0)jobs.push(async()=>{
          const r=await stack.http(sales.root+'/billing',{token:owner});
          return r.status===200&&r.text===sales.before&&r.headers['cache-control']==='no-store';
        });
        await Promise.all(jobs.map(async job=>{
          const began=performance.now();
          let ok=false;
          try{ok=await job();}catch{/* Only counts leave the test process. */}
          samples.push({ok,ms:performance.now()-began});
        }));
        verify(samples.slice(-jobs.length).every(s=>s.ok),'Scale response mismatch');
        await wait(Math.max(0,due-performance.now()));
      }
      const elapsed=performance.now()-start;
      const window={width,elapsedMs:Math.round(elapsed),...summary(samples,elapsed)};
      console.log('Scale '+JSON.stringify(window));
      verify(acceptable(window,width*ticks+ticks/2)&&elapsed<=ticks*1500,'Scale budget exceeded');
      windows.push(window);
    }
    return {requests:windows.reduce((n,w)=>n+w.requests,0),errors:0,elapsedMs:Math.round(performance.now()-started),windows};
  }finally{
    let failed=false;
    while(sessions.length){
      const ended=await Promise.allSettled(sessions.splice(0,4).map(s=>s.end()));
      if(ended.some(s=>s.status==='rejected'))failed=true;
    }
    verify(!failed,'Scale session cleanup failed');
  }
}
