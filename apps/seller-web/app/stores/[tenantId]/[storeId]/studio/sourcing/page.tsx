import { headers } from 'next/headers';
import { notFound, redirect } from 'next/navigation';
import { formContext } from '../../../../../../lib/setup-server.ts';
import { matchesToken, isId, countries, currencies } from '../../../../../../lib/setup-validation.ts';
import { ApiFailure, sellerApi, sellerCommand, settings } from '../../../../../../lib/server.ts';
import Sourcing, {type View, type Command} from './sourcing';

export const dynamic = 'force-dynamic';

export default async function SourcePage({params,searchParams}:{
  params:Promise<{tenantId:string;storeId:string}>; searchParams:Promise<{draft?:string}>;
}) {
  const {tenantId,storeId}=await params;
  const {draft}=await searchParams;
  if (typeof draft!=='string' || ![tenantId,storeId,draft].every(isId)) notFound();
  const back=`/stores/${tenantId}/${storeId}/studio?draft=${draft}`;
  const path=`/api/tenants/${tenantId}/stores/${storeId}/studio/drafts/${draft}/sourcing`;
  const auth=await formContext(path);
  const shops=await formContext(path+'/shops');
  if (!auth || !shops) redirect('/');
  let view:View;
  try {
    view=await sellerApi<View>(path,auth.session);
  } catch(error) {
    if(error instanceof ApiFailure && error.status===401) redirect('/');
    if(error instanceof ApiFailure && [403,404].includes(error.status)) notFound();
    return <main>Sourcing unavailable. <a className="text-link" href={back}>Return to draft</a></main>;
  }
  const token=auth.csrf, shopToken=shops.csrf;
  async function save(input:Command){
    'use server';
    const shop=input?.kind==='shop';
    if(!shop && input?.kind!=='source') return 400;
    const target=shop?path+'/shops':path;
    const request=await headers();
    const active=await formContext(target);
    if(request.get('origin')!==settings().origin || request.get('sec-fetch-site')==='cross-site' ||
       !active || !matchesToken(active.csrf,shop?shopToken:token)) return 403;
    try {
      await sellerCommand(target,active.session,'POST',input.data);
      return 200;
    } catch(error) {
      return error instanceof ApiFailure ? error.status : 503;
    }
  }
  return <main>
    <a className="text-link" href={back}>← Return to draft</a>
    <div className="form-heading">
      <p className="eyebrow">PRIVATE · PRODUCT SOURCING</p>
      <h1 style={{overflowWrap:'anywhere'}}>{view.name}</h1>
      <p>Only store editors can see sourcing details. Saving here never confirms stock or publishes a product.</p>
    </div>
    <Sourcing key={draft} initial={view} save={save} countries={countries} currencies={currencies}
      purchasePath={back.replace('/studio?', '/studio/sourcing/purchase?')}/>
  </main>;
}
