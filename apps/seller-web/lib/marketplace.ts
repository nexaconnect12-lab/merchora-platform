import type {Product,Channel} from './export.ts';

export const labels={category:'Destination category or code',brand:'Destination brand or code',attribute:'Model attribute name',
  shipping:'Shipping service or instructions',weight:'Packed weight (grams)'};
export type Mapping=Record<keyof typeof labels,string>;
export function defaults(p:Product):Mapping{
  return {category:p.attributes.category??'',brand:p.attributes.brand??'',attribute:'Model',shipping:'',weight:''};
}
export function mapped(p:Product,m:Mapping){
  for(const k of Object.keys(labels) as (keyof Mapping)[]){
    if(!m[k].trim() || m[k].length>120 || /[\x00-\x1f\x7f]/.test(m[k])) throw Error('Check '+labels[k]+'.');
  }
  if(!/^[1-9]\d{0,6}$/.test(m.weight)) throw Error('Enter packed weight in whole grams.');
  if(!p.attributes.model?.trim()) throw Error('Confirm the product model.');
  return {category:m.category.trim(),brand:m.brand.trim(),properties:[{name:m.attribute.trim(),value:p.attributes.model}],
    shipping:{service:m.shipping.trim(),grams:Number(m.weight)}};
}

export type Entry=Product & {mapping:ReturnType<typeof mapped>;image:string};
export const names:Record<Channel,string>={store:'Store',lazada:'Lazada',shopee:'Shopee',tiktok:'TikTok Shop'};

// These are manual transfer worksheets. Keep identifiers and decimal amounts as text.
export function worksheet(channel:Channel,products:Entry[]){
  if(channel==='store') return null;
  const rows=products.map(p=>{
    const m=p.mapping;
    const title=p.title.trim().replace(/\s+/g,' ');
    const description=p.description.replace(/\r\n?/g,'\n').trim();
    const variants=p.variants.map(v=>({sellerSku:v.sku,options:[{name:'Size',value:v.size},{name:'Color',value:v.color}]
      .filter(o=>o.value),sellingPrice:{currency:v.currency,amount:v.price},availableStock:v.stock}));
    switch(channel){
      case 'lazada':return {primaryCategory:m.category,attributes:{name:title,brand:m.brand,description,
        specifications:m.properties},images:[p.image],fulfilment:p.mode,
        offers:p.variants.map(v=>({sellerSku:v.sku,colorFamily:v.color,size:v.size,quantity:v.stock,
          price:v.price,currency:v.currency,packageWeightKg:m.shipping.grams/1000,delivery:m.shipping.service}))};
      case 'shopee':{
        const tiers=(['size','color'] as const).map(key=>({key,options:[...new Set(p.variants.map(v=>v[key]))]}))
          .filter(t=>t.options.some(Boolean));
        if(tiers.some(t=>t.options.includes(''))) throw Error('Complete every Shopee variation tier.');
        return {itemName:title,description,category:m.category,brand:m.brand,attributes:m.properties,image:p.image,
          weightKg:m.shipping.grams/1000,logistics:m.shipping.service,fulfilment:p.mode,tiers,
          models:p.variants.map(v=>({modelSku:v.sku,tierIndex:tiers.map(t=>t.options.indexOf(v[t.key])),
            price:v.price,currency:v.currency,stock:v.stock}))};
      }
      case 'tiktok':return {productName:title,description,categoryId:m.category,brandId:m.brand,
        productAttributes:m.properties,mainImages:[p.image],packageWeightGrams:m.shipping.grams,
        shippingService:m.shipping.service,fulfilment:p.mode,skus:variants};
    }
  });
  return {destination:names[channel],purpose:'Manual transfer only',rows};
}

export function issues(channel:Channel,products:Product[]){
  const errors:string[]=[];
  const used=new Set<string>();
  products.forEach((p,i)=>{
    const fail=(message:string)=>errors.push(names[channel]+' · Product '+(i+1)+' · '+message);
    if(!p.title.trim() || !p.description.trim() || !p.attributes.model?.trim()) fail('Check title, description and model.');
    if(!['ready-stock','pre-order','personal-shopper'].includes(p.mode)) fail('Check fulfilment mode.');
    if(!p.variants.length) fail('Add a variant.');
    for(const [j,v] of p.variants.entries()){
      const sku=v.sku.trim().normalize('NFKC').toUpperCase();
      if(!sku || used.has(sku)) fail('Missing or duplicate SKU on variant '+(j+1)+'.');
      used.add(sku);
      if(!/^[A-Z]{3}$/.test(v.currency) || v.currency!==p.variants[0].currency ||
        !/^\d+(\.\d{1,2})?$/.test(v.price) || Number(v.price)<=0) fail('Check selling price and currency on variant '+(j+1)+'.');
      if(p.mode==='ready-stock'?(!Number.isSafeInteger(v.stock) || !v.stock || v.stock<1):v.stock!==null)
        fail('Recheck stock for variant '+(j+1)+'.');
    }
    if(channel==='shopee' && (['size','color'] as const).some(k=>p.variants.some(v=>v[k]) && p.variants.some(v=>!v[k])))
      fail('Complete all variation tiers.');
  });
  return errors;
}
