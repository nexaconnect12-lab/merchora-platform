import {headers} from 'next/headers';
import {notFound,redirect} from 'next/navigation';
import {formContext} from '../../../../../../../lib/setup-server.ts';
import {isId,matchesToken} from '../../../../../../../lib/setup-validation.ts';
import {ApiFailure,sellerApi,sellerCommand,settings} from '../../../../../../../lib/server.ts';
import Documents,{type View} from './documents';

export const dynamic='force-dynamic';

export default async function EvidencePage({params,searchParams}:{
  params:Promise<{tenantId:string;storeId:string}>;searchParams:Promise<{draft?:string}>;
}){
  const {tenantId,storeId}=await params;
  const {draft}=await searchParams;
  if(typeof draft!=='string'||![tenantId,storeId,draft].every(isId)) notFound();
  const root=`/stores/${tenantId}/${storeId}/studio/sourcing`;
  const back=root+'?draft='+draft;
  const path=`/api/tenants/${tenantId}/stores/${storeId}/studio/drafts/${draft}/sourcing/documents`;
  const auth=await formContext(path);
  const archiveAuth=await formContext(path+'/archive');
  if(!auth || !archiveAuth) redirect('/');
  let view:View;
  try{view=await sellerApi<View>(path,auth.session);}
  catch(error){
    if(error instanceof ApiFailure && error.status===401) redirect('/');
    if(error instanceof ApiFailure && [403,404].includes(error.status)) notFound();
    return <main>Documents unavailable. <a className="text-link" href={back}>Return to sourcing</a></main>;
  }
  const token=archiveAuth.csrf;
  const scope={shopId:view.shop.id,shopRevision:view.shop.revision,draftRevision:view.draftRevision,sourceRevision:view.sourceRevision};
  async function archive(id:string,revision:number,archived:boolean){
    'use server';
    const request=await headers();
    const active=await formContext(path+'/archive');
    if(!active || request.get('origin')!==settings().origin || request.get('sec-fetch-site')==='cross-site' ||
      !matchesToken(active.csrf,token)) return 403;
    try{
      await sellerCommand(path+'/archive',active.session,'POST',{scope,id,revision,archived});
      return 200;
    }catch(error){return error instanceof ApiFailure?error.status:503;}
  }
  return <main style={{overflowWrap:'anywhere'}}>
    <a className="text-link" href={back}>← Return to sourcing</a>
    <div className="form-heading">
      <p className="eyebrow">PRIVATE · RECEIPTS AND EVIDENCE</p>
      <h1>{view.name}</h1>
      <p>{[view.shop.name,view.shop.branch,view.shop.country].filter(Boolean).join(' · ')}</p>
      <p>Only store editors can access these files. An upload does not verify authenticity, ownership or stock.</p>
    </div>
    <Documents view={view} csrf={auth.csrf} archive={archive} filePath={root+'/documents/file?draft='+draft+'&id='}/>
  </main>;
}
