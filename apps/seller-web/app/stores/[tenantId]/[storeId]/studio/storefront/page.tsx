import {createHash} from 'node:crypto';
import {notFound,redirect} from 'next/navigation';
import {formContext} from '../../../../../../lib/setup-server.ts';
import {isId} from '../../../../../../lib/setup-validation.ts';
import {ApiFailure,sellerCommand} from '../../../../../../lib/server.ts';
import Window,{type Shop} from './window';

export const dynamic='force-dynamic';
export const metadata={robots:{index:false,follow:false}};
export default async function Preview({params,searchParams}:{
  params:Promise<{tenantId:string;storeId:string}>;searchParams:Promise<{page?:string;q?:string;category?:string;mode?:string;sort?:string;product?:string}>}){
  const {tenantId,storeId}=await params;
  const filters=await searchParams;
  const {q='',category='',mode='',sort='asc',product}=filters;
  const page=Number(filters.page??1);
  if(Object.values(filters).some(x=>typeof x!=='string') || (product!==undefined&&!isId(product)) ||
    q.length>120 || category.length>120 || !['asc','desc'].includes(sort) ||
    !['','ready-stock','pre-order','personal-shopper'].includes(mode)) notFound();
  if(![tenantId,storeId].every(isId)||!Number.isInteger(page)||page<1||page>1000000) notFound();
  const root=`/api/tenants/${tenantId}/stores/${storeId}/studio/drafts/catalog/`;
  const auth=await formContext(root+'preview');
  if(!auth) redirect('/');
  let shop:Shop;
  try{shop=await sellerCommand<Shop>(root+'preview',auth.session,'POST',{page,search:q.trim(),category:category.trim(),mode,sort,product});}
  catch(e){
    if(e instanceof ApiFailure && e.status===401) redirect('/');
    if(e instanceof ApiFailure && [403,404].includes(e.status)) notFound();
    return <main>Preview unavailable. Reload to try again.</main>;
  }
  const studio=`/stores/${tenantId}/${storeId}/studio`;
  return <main><a className="text-link" href={studio+'/catalog'}>← Private catalog</a>
    <p>Private storefront preview · visible to authorized store editors only</p>
    <Window scope={createHash('sha256').update('shop/'+auth.csrf).digest('hex')} filters={{q,category,mode,sort,product}} shop={shop} studio={studio} page={page}/></main>;
}
