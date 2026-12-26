import type {Product} from './export.ts';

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
