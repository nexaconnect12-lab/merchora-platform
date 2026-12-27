import {randomUUID} from 'node:crypto';
import {docker,sql} from './stack.mjs';
import {login,verify} from './identity.mjs';

export async function commerce(stack,seller,token){
  const other=await login(stack,seller,1);
  const get=(path,bearer=token)=>stack.http(path,{token:bearer});
  const post=(path,input,bearer=token)=>stack.http(path,{token:bearer,method:'POST',body:JSON.stringify(input)});
  const ok=(response,name)=>{
    verify(response.status===200,name+' '+response.status);
    return JSON.parse(response.text);
  };
  ok(await post('/api/account/profile'),'Profile');
  const {tenantId}=ok(await post('/api/seller/onboarding',{businessName:'Staging Seller'}),'Onboarding');
  verify(tenantId,'No tenant');
  const storePath='/api/tenants/'+tenantId+'/stores';
  const store=ok(await post(storePath,{name:'Private rehearsal',slug:'stage-sample'}),'Store');
  verify(store.publicationStatus==='Unpublished','Store status');
  const root='/api/commerce/simulation/'+tenantId;
  const history=root+'/stores/'+store.id+'/history';
  const action=input=>({operation:randomUUID(),confirmed:true,input});
  const trial=action(0);
  verify((await post(root+'/trial',trial,other)).status===404,'Foreign invoice');
  verify((await post(root+'/trial',{...trial,confirmed:false})).status===400,'Missing confirmation');
  const invoice=ok(await post(root+'/trial',trial),'Trial');
  verify(invoice.operation===trial.operation && invoice.sequence===1,'Trial sequence');
  verify((await post(root+'/trial',{...trial,input:1})).status===404,'Changed replay');
  const attempts=await Promise.all(Array.from({length:12},()=>post(root+'/hold',action(trial.operation))));
  const holds=attempts.filter(r=>r.status===200).map(r=>JSON.parse(r.text));
  verify(holds.length===10 && attempts.filter(r=>r.status===404).length===2,'Overdraw protection');
  ok(await post(root+'/consume',action(holds[0].operation)),'Consume');
  ok(await post(root+'/release',action(holds[1].operation)),'Release');
  const read=async(prefix='')=>{
    const view=ok(await get(prefix+root+'/billing'),'Billing');
    verify(view.invoices.length===1 && view.usage.length===10 && view.available===1 &&
      view.usage.filter(e=>e.status==='Consumed').length===1 &&
      view.usage.filter(e=>e.status==='Released').length===1,'Credit projection');
    verify((await get(prefix+root+'/billing',other)).status===404,'Foreign billing');
    verify((await get(prefix+history,other)).status===404,'Foreign history');
    ok(await get(prefix+history),'Owner history');
    verify(ok(await get(prefix+storePath+'/'+store.id),'Store read').publicationStatus==='Unpublished','Publication fence');
    const replay=ok(await post(prefix+root+'/trial',trial),'Invoice replay');
    verify(JSON.stringify(replay)===JSON.stringify(invoice),'Receipt mismatch');
    return JSON.stringify(view);
  };
  const draft=storePath+'/'+store.id+'/studio/drafts/'+randomUUID();
  ok(await stack.http(draft,{token,method:'PUT',body:JSON.stringify({expectedRevision:0,name:'Staging sample',confirmName:true})}),'Draft');
  const image=Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=','base64');
  const original=draft+'/original';
  const attached=await stack.http(original,{token,method:'PUT',body:image,type:'image/png',revision:1});
  verify(attached.status===204,'Original upload '+attached.status);
  const checkMedia=async(prefix='')=>{
    const response=await get(prefix+original);
    verify(response.status===200 && response.bytes.equals(image),'Original bytes '+response.status);
    verify((await get(prefix+original,other)).status===404,'Foreign media');
  };
  await checkMedia();
  const before=await read();
  docker(['restart',stack.api]);
  await stack.ready();
  verify(await read()===before,'API restart drift');
  verify(sql(stack.db,'SELECT count(*) FROM "CommercialEvents"')==='13','Journal count');
  console.log('Unpublished store, scoped commerce, 12 concurrent holds and restart replay passed');
  return {read,checkMedia,image,before,root,post,action,invoice:trial.operation};
}
