import {headers} from 'next/headers';
import {redirect,notFound} from 'next/navigation';
import {formContext} from '../../../../../../../lib/setup-server.ts';
import {matchesToken,isId} from '../../../../../../../lib/setup-validation.ts';
import {sellerApi,sellerCommand,settings,ApiFailure} from '../../../../../../../lib/server.ts';
import {allowed,type Report,type Command} from '../../../../../../../lib/split-payments.ts';
import Dashboard from './dashboard';

export const dynamic='force-dynamic';
export const metadata={robots:{index:false,follow:false}};
export default async function Payments({params}:{params:Promise<{tenantId:string;storeId:string}>}){
  const {tenantId,storeId}=await params;
  if(!isId(tenantId)||!isId(storeId))notFound();
  const path=`/api/commerce/simulation/${tenantId}/stores/${storeId}/split-payments`;
  const auth=await formContext(path);
  if(!auth)redirect('/');
  const csrf=auth.csrf;
  async function send(command:Command){
    'use server';
    const current=await formContext(path);
    const h=await headers();
    if(!current||!matchesToken(current.csrf,csrf)||h.get('origin')!==settings().origin||
      h.get('sec-fetch-site')==='cross-site'||!command||!isId(command.operation)||!isId(command.child))return 403;
    try{
      const report=await sellerApi<Report>(path,current.session);
      const row=report.lines.find(l=>l.id===command.child);
      if(!report.matched||!row||!allowed(row,command))return 409;
      await sellerCommand(path,current.session,'POST',command);
      return 200;
    }catch(error){return error instanceof ApiFailure?error.status:503;}
  }
  let report:Report|undefined;
  try{report=await sellerApi<Report>(path,auth.session);}
  catch(error){
    if(error instanceof ApiFailure&&error.status===401)redirect('/');
  }
  return <main><a className="text-link" href={`/stores/${tenantId}/${storeId}/studio/storefront`}>← Storefront orders</a>
    <h1>Payments &amp; settlements</h1>
    <p>Private simulation · This store only · No transfers or real charges</p>
    {report?<Dashboard report={report} send={send}/>:<p>Payment data unavailable. Check the isolated store configuration and your approval access.</p>}
  </main>;
}
