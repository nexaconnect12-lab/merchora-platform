import type {Workspace} from '../app/stores/[tenantId]/[storeId]/studio/products/products';
import {isId} from './setup-validation.ts';

export type Picked={id:string;draftId:string;revision:number};
import {channels} from './export-channels.ts';
export type Channel=typeof channels[number];

export function selection(items:Picked[],channel:Channel){
  return channels.includes(channel) && Array.isArray(items) && items.length>0 && items.length<=5 &&
    items.every(i=>i && typeof i.id==='string' && isId(i.id) && typeof i.draftId==='string' && isId(i.draftId) &&
      Number.isSafeInteger(i.revision) && i.revision>0) &&
    new Set(items.map(i=>i.id)).size===items.length && new Set(items.map(i=>i.draftId)).size===items.length;
}

export function project(view:Workspace,pick:Picked,channel:Channel){
  const p=view.conversion.product;
  const listing=view.listings?.channels.find(l=>l.channel===channel);
  if(!p || p.archived || p.id!==pick.id || p.revision!==pick.revision || !view.conversion.ready ||
    p.snapshot.draftRevision!==view.draftRevision || p.snapshot.variantRevision!==view.conversion.variantRevision)
    throw Error('Refresh the active catalog product.');
  if(!listing || listing.stale || listing.blocker || listing.status!=='Approved privately')
    throw Error(listing?.blocker || 'Approve a current listing for this destination.');
  const {title,description,photo,mode,options}=listing.preview;
  const active=view.variants.filter(v=>!v.archived);
  if(!photo || photo!==view.conversion.approvedPhoto || photo!==p.snapshot.approvedPhoto ||
    !active.length || active.length!==options.length) throw Error('Refresh photos and variants.');
  const variants=active.map(({sku,size,color,verifiedQuantity,available,allocated},i)=>{
    const o=options[i];
    if(size!==o.size || color!==o.color || !o.price || !o.currency) throw Error('Review destination prices.');
    if(mode==='ready-stock' && (![available,verifiedQuantity,allocated].every(v=>Number.isSafeInteger(v)&&v>=0) ||
      available!==Math.max(0,verifiedQuantity-allocated))) throw Error('Refresh inventory balances.');
    return {sku,size,color,stock:mode==='ready-stock'?available:null,price:o.price,currency:o.currency};
  });
  const attributes=Object.fromEntries(['brand','category','model','gtin','manufacturerSku','sellerSku']
    .flatMap(k=>p.snapshot.attributes[k]?[[k,p.snapshot.attributes[k]]]:[]));
  return {revision:p.revision,listingRevision:listing.revision,title,description,photo,mode,attributes,variants};
}
export type Product=ReturnType<typeof project>;
export type Review={products:Product[];errors:string[];pin:string};
