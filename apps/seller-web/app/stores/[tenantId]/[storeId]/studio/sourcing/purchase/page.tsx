import {headers} from 'next/headers';
import {notFound, redirect} from 'next/navigation';
import {formContext} from '../../../../../../../lib/setup-server.ts';
import {matchesToken,isId,currencies} from '../../../../../../../lib/setup-validation.ts';
import {ApiFailure,sellerApi,sellerCommand,settings} from '../../../../../../../lib/server.ts';
import type {Prices,Purchase} from '../../../../../../../lib/purchase.ts';
import Costs from './costs';

type View={name:string;draftRevision:number;sourceRevision:number;purchase:Purchase|null;
  shop:{id:string;revision:number;name:string;branch:string;currency:string}};

export const dynamic='force-dynamic';

export default async function PurchasePage({params,searchParams}:{
  params:Promise<{tenantId:string;storeId:string}>;searchParams:Promise<{draft?:string}>;
}){
  const {tenantId,storeId}=await params;
  const {draft}=await searchParams;
  if(typeof draft!=='string'||![tenantId,storeId,draft].every(isId)) notFound();
  const back=`/stores/${tenantId}/${storeId}/studio/sourcing?draft=${draft}`;
  const path=`/api/tenants/${tenantId}/stores/${storeId}/studio/drafts/${draft}/sourcing/purchase`;
  const auth=await formContext(path);
  if(!auth) redirect('/');
  let view:View;
  try {
    view=await sellerApi<View>(path,auth.session);
  }catch(error){
    if(error instanceof ApiFailure && error.status===401) redirect('/');
    if(error instanceof ApiFailure && [403,404].includes(error.status)) notFound();
    return <main>Purchase costs unavailable. <a className="text-link" href={back}>Return to sourcing</a></main>;
  }
  const token=auth.csrf;
  const binding={shopId:view.shop.id,shopRevision:view.shop.revision,sourceRevision:view.sourceRevision,
    draftRevision:view.draftRevision};
  async function save(prices:Prices,expectedRevision:number){
    'use server';
    const request=await headers();
    const active=await formContext(path);
    if(!active || request.get('origin')!==settings().origin || request.get('sec-fetch-site')==='cross-site' ||
        !matchesToken(active.csrf,token)) return 403;
    try {
      return await sellerCommand<Purchase>(path,active.session,'POST',{...prices,...binding,expectedRevision});
    } catch(error) {
      return error instanceof ApiFailure?error.status:503;
    }
  }
  return <main style={{overflowWrap:'anywhere'}}>
    <a className="text-link" href={back}>← Return to sourcing</a>
    <div className="form-heading">
      <p className="eyebrow">PRIVATE · PURCHASE COSTS</p>
      <h1>{view.name}</h1>
      <p>{[view.shop.name,view.shop.branch,view.shop.currency].filter(Boolean).join(' · ')}</p>
      <p>Costs are private to store editors and kept separately for each source shop. Saving does not confirm stock.</p>
    </div>
    <Costs key={draft+view.shop.id} initial={view.purchase} shopCurrency={view.shop.currency} currencies={currencies} save={save}/>
  </main>;
}
