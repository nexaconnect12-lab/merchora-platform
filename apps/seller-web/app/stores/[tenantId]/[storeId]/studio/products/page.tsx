import {headers} from 'next/headers';
import {notFound,redirect} from 'next/navigation';
import {formContext} from '../../../../../../lib/setup-server.ts';
import {isId,matchesToken,currencies} from '../../../../../../lib/setup-validation.ts';
import {ApiFailure,sellerApi,sellerCommand,settings} from '../../../../../../lib/server.ts';
import Products,{type Workspace,type Save} from './products';

export const dynamic='force-dynamic';
const actions=['variant','stock','promotion','supply','returns','price','quote','convert','listing'] as const;

export default async function ProductPage({params,searchParams}:{
  params:Promise<{tenantId:string;storeId:string}>;searchParams:Promise<{draft?:string}>;
}){
  const {tenantId,storeId}=await params;
  const {draft}=await searchParams;
  if(typeof draft!=='string'||![tenantId,storeId,draft].every(isId)) notFound();
  const store=`/stores/${tenantId}/${storeId}`;
  const back=store+'/studio?draft='+draft;
  const path='/api/tenants/'+tenantId+'/stores/'+storeId+'/studio/drafts/'+draft+'/merchandising';
  const auth=await formContext(path);
  if(!auth) redirect('/');
  let view:Workspace;
  try{view=await sellerApi<Workspace>(path,auth.session);}
  catch(error){
    if(error instanceof ApiFailure && error.status===401) redirect('/');
    if(error instanceof ApiFailure && [403,404].includes(error.status)) notFound();
    return <main>Workspace unavailable. <a className="text-link" href={back}>Return to draft</a></main>;
  }
  const tokens=await Promise.all(actions.map(async action=>(await formContext(path+'/'+action))?.csrf));
  const draftRevision=view.draftRevision;
  const save:Save=async function save(action,input){
    'use server';
    const index=actions.indexOf(action);
    const token=tokens[index];
    if(index<0||!token) return 403;
    const target=path+'/'+action;
    const request=await headers();
    const active=await formContext(target);
    if(!active || request.get('origin')!==settings().origin || request.get('sec-fetch-site')==='cross-site' ||
        !matchesToken(active.csrf,token)) return 403;
    try{
      await sellerCommand(target,active.session,'POST',{...input,draftRevision});
      return 200;
    }catch(error){return error instanceof ApiFailure?error.status:503;}
  };
  return <main style={{overflowWrap:'anywhere'}}>
    <a className="text-link" href={back}>← Return to draft</a>
    {' · '}<a className="text-link" href={store+'/studio/catalog'}>Browse private catalog</a>
    <div className="form-heading">
      <p className="eyebrow">PRIVATE · PRODUCT WORKSPACE</p>
      <h1>{view.name}</h1>
      <p>Changes here never publish products or change confirmed draft facts.</p>
      <a className="text-link" href={store+'/studio/sourcing?draft='+draft}>Manage sourcing</a>
    </div>
    {view.expiresAt!=null && <a className="text-link" href={store+'/studio/sourcing/availability?draft='+draft}>Review and renew availability</a>}
    <Products view={{...view,currencies}} save={save}/>
  </main>;
}
