import {issues} from '../../../../../../lib/marketplace.ts';
import {createHash} from 'node:crypto';
import {project,selection,type Channel,type Picked,type Review} from '../../../../../../lib/export.ts';
import type {Workspace} from '../products/products';
import {headers} from 'next/headers';
import {notFound,redirect} from 'next/navigation';
import {formContext} from '../../../../../../lib/setup-server.ts';
import {isId,matchesToken} from '../../../../../../lib/setup-validation.ts';
import {ApiFailure,sellerApi,sellerCommand,settings} from '../../../../../../lib/server.ts';
import Catalog,{type Page,type Query} from './catalog';

export const dynamic='force-dynamic';

export default async function CatalogPage({params}:{params:Promise<{tenantId:string;storeId:string}>}){
  const {tenantId,storeId}=await params;
  if(![tenantId,storeId].every(isId)) notFound();
  const studio=`/stores/${tenantId}/${storeId}/studio`;
  const root=`/api/tenants/${tenantId}/stores/${storeId}/studio/drafts/catalog/`;
  const auth=await formContext(root+'search');
  const batch=await formContext(root+'batch');
  if(!auth||!batch) redirect('/');
  const searchToken=auth.csrf,batchToken=batch.csrf;
  const query:Query={page:1,status:'active',search:'',photo:'all',order:'asc'};
  let initial:Page;
  try{initial=await sellerCommand<Page>(root+'search',auth.session,'POST',query);}
  catch(error){
    if(error instanceof ApiFailure && error.status===401) redirect('/');
    if(error instanceof ApiFailure && [403,404].includes(error.status)) notFound();
    return <main>Private catalog unavailable. <a href={studio}>Return to Studio</a></main>;
  }
  async function run(action:'search'|'batch',input:object){
    'use server';
    if(action!=='search'&&action!=='batch') return 400;
    const request=await headers();
    const active=await formContext(root+action);
    if(!active || request.get('origin')!==settings().origin || request.get('sec-fetch-site')==='cross-site' ||
      !matchesToken(active.csrf,action==='search'?searchToken:batchToken)) return 403;
    try{
      const result=await sellerCommand<Page>(root+action,active.session,'POST',input);
      return action==='search'?result:200;
    }catch(error){return error instanceof ApiFailure?error.status:503;}
  }
  const exportPath=root+'export';
  const exportToken=(await formContext(exportPath))?.csrf;
  async function inspect(items:Picked[],channel:Channel):Promise<Review>{
    'use server';
    const request=await headers();
    const active=await formContext(exportPath);
    const denied={errors:['Check access and selection.'],products:[],pin:''};
    if(!active || !exportToken || !matchesToken(active.csrf,exportToken) || request.get('origin')!==settings().origin ||
      request.get('sec-fetch-site')==='cross-site' || !selection(items,channel)) return denied;
    const products=[],errors=[],bindings=[];
    for(const [i,item] of items.entries()){
      let view:Workspace;
      try{view=await sellerApi<Workspace>(root.replace(/catalog\/$/,'')+item.draftId+'/merchandising',active.session);}
      catch{return denied;}
      try{
        products.push(project(view,item,channel));
        bindings.push(view.listings?.channels.find(c=>c.channel===channel)?.binding);
      }catch(error){errors.push('Product '+(i+1)+' · '+(error as Error).message);}
    }
    if(!errors.length) errors.push(...issues(channel,products));
    const pin=createHash('sha256').update(JSON.stringify([items,channel,bindings,products])).digest('hex');
    return {errors,products:errors.length?[]:products,pin};
  }
  const scope=createHash('sha256').update('private-downloads/'+exportToken).digest('hex');
  return <main><a className="text-link" href={studio}>← Product Studio</a>
    <h1>Private catalog</h1><a className="text-link" href={studio+'/storefront'}>Preview storefront</a><Catalog scope={scope} inspect={inspect} initial={initial} defaults={query} run={run} studio={studio}/></main>;
}
