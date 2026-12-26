import type {Item,Option} from '../app/stores/[tenantId]/[storeId]/studio/storefront/window';

export type Line={product:string;draft:string;variant:string;revision:number;listing:number;title:string;
  label:string;mode:string;price:string;currency:string;limit:number;quantity:number};

export function add(lines:Line[],item:Item,v:Option){
  const prior=lines.find(l=>l.variant===v.id);
  if(prior && (prior.listing!==item.listingRevision || prior.revision!==item.revision || prior.price!==v.price))
    throw Error('Remove the outdated line before adding this variant.');
  if(lines.some(l=>l.mode!==item.mode || l.currency!==v.currency))
    throw Error('Use one currency and fulfilment mode per request.');
  if(!prior && lines.length>=10) throw Error('Limit each request to ten variants.');
  const limit=Math.min(99,v.available??99);
  const quantity=(prior?.quantity??0)+1;
  if(quantity>limit) throw Error('Quantity limit reached.');
  const next:Line={product:item.id,draft:item.draftId,variant:v.id,revision:item.revision,listing:item.listingRevision,
    title:item.title,label:[v.size,v.color].filter(Boolean).join(' / ')||'Standard',mode:item.mode,
    price:v.price,currency:v.currency,quantity,limit};
  return prior?lines.map(l=>l===prior?next:l):[...lines,next];
}

export function total(lines:Line[]){
  const sum=lines.reduce((sum,l)=>{
    if(!/^\d{1,18}(\.\d{1,2})?$/.test(l.price) || !Number.isInteger(l.quantity) || l.quantity<1 || l.quantity>99)
      throw Error('Invalid line.');
    const [whole,fraction='']=l.price.split('.');
    return sum+BigInt(whole+fraction.padEnd(2,'0'))*BigInt(l.quantity);
  },0n);
  const digits=sum.toString().padStart(3,'0');
  return lines[0]?.currency+' '+(lines.some(l=>l.price.includes('.'))?digits.slice(0,-2)+'.'+digits.slice(-2):digits.slice(0,-2));
}
