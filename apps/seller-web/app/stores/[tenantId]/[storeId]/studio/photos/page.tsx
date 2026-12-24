import { headers } from 'next/headers';
import { notFound, redirect } from 'next/navigation';
import { formContext } from '../../../../../../lib/setup-server.ts';
import { matchesToken, isId } from '../../../../../../lib/setup-validation.ts';
import { ApiFailure, sellerApi, sellerCommand, settings } from '../../../../../../lib/server.ts';
import type { Draft } from '../editor';
import Versions, { type Version, type Review, type Approval } from './versions';
import { validEdit, type Edit } from '../../../../../../lib/photo-edit.ts';

export const dynamic = 'force-dynamic';

export default async function PhotoStudio({params,searchParams}:{
  params:Promise<{tenantId:string;storeId:string}>; searchParams:Promise<{draft?:string}>;
}) {
  const {tenantId,storeId}=await params;
  const {draft}=await searchParams;
  if (typeof draft!=='string' || ![tenantId,storeId,draft].every(isId)) notFound();
  const back=`/stores/${tenantId}/${storeId}/studio?draft=${draft}`;
  const root=`/api/tenants/${tenantId}/stores/${storeId}/studio/drafts/${draft}`;
  const path=root+'/versions';
  const approvals=root+'/photo-approvals';
  const reviewAuth=await formContext(approvals);
  const auth=await formContext(path);
  if (!auth || !reviewAuth) redirect('/');
  let product:Draft, history:Version[], review:Review;
  try {
    product=await sellerApi<Draft>(root,auth.session);
    history=await sellerApi<Version[]>(path,auth.session);
    review=await sellerApi<Review>(approvals,auth.session);
  } catch (error) {
    if (error instanceof ApiFailure && error.status===401) redirect('/');
    if (error instanceof ApiFailure && [403,404].includes(error.status)) notFound();
    return <main>Photo Studio unavailable. <a className="text-link" href={back}>Return to draft</a></main>;
  }
  const sources:string[]=[];
  if (product.storageEnabled && product.originalBound) sources.push('original');
  if (product.storageEnabled) for (let i=1;i<=product.angleCount;i++) sources.push('angle-'+i);
  if (product.capture) sources.push('preview');
  const revision=product.revision, token=auth.csrf;
  const reviewToken=reviewAuth.csrf;
  const restoration=path+'/restore';
  const restoreToken=(await formContext(restoration))?.csrf;
  async function restore(number:number,head:number,operation:string,confirmed:boolean) {
    'use server';
    const active=await formContext(restoration);
    const request=await headers();
    if (!active || !restoreToken || !matchesToken(active.csrf,restoreToken) || request.get('origin')!==settings().origin ||
        request.get('sec-fetch-site')==='cross-site') return 403;
    if (confirmed!==true || typeof operation!=='string' || !isId(operation) || !Number.isInteger(number) ||
        !Number.isInteger(head) || number<1 || number>=head || head>=50) return 400;
    try {
      return await sellerCommand<Version>(restoration,active.session,'POST',{operation,number,revision,head,confirmed});
    } catch (error) { return error instanceof ApiFailure ? error.status : 503; }
  }
  async function approve(number:number,head:number,operation:string,confirmed:boolean) {
    'use server';
    const active=await formContext(approvals);
    const request=await headers();
    if (!active || !matchesToken(active.csrf,reviewToken) || request.get('origin')!==settings().origin ||
        request.get('sec-fetch-site')==='cross-site') return 403;
    if (confirmed!==true || typeof operation!=='string' || !isId(operation) || !Number.isInteger(number) ||
        !Number.isInteger(head) || number<1 || number>head || head>50) return 400;
    try {
      return await sellerCommand<Approval>(approvals,active.session,'POST',{operation,number,revision,head,confirmed});
    } catch (error) { return error instanceof ApiFailure ? error.status : 503; }
  }
  async function create(source:string,operation:string,head:number,edit:Edit) {
    'use server';
    const active=await formContext(path);
    const request=await headers();
    if (!active || !matchesToken(active.csrf,token) || request.get('origin')!==settings().origin ||
        request.get('sec-fetch-site')==='cross-site') return 403;
    if (typeof source!=='string' || typeof operation!=='string' || !isId(operation) ||
        !Number.isInteger(head) || head<0 || head>=50 || !validEdit(edit)) return 400;
    if (!sources.includes(source) && !(/^version-[1-9]\d?$/.test(source) && Number(source.slice(8))<=head)) return 400;
    try {
      return await sellerCommand<Version>(path,active.session,'POST',{source,operation,head,revision,edit});
    } catch (error) { return error instanceof ApiFailure ? error.status : 503; }
  }
  return <main>
    <a className="text-link" href={back}>← Return to draft</a>
    <div className="form-heading">
      <p className="eyebrow">PRIVATE · PHOTO STUDIO</p>
      <h1>{product.name}</h1>
      <p>Saved draft v{revision} · Versions keep your original photos and product details unchanged.</p>
    </div>
    <Versions id={draft} sources={sources} primary={product.primaryPhoto+1} initial={history} create={create}
      review={review} approve={approve} restore={restore}/>
  </main>;
}
