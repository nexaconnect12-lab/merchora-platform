import {validSku,type Facts,type Changes} from './draft-facts.ts';

export const targets = ['name','brand','category','model','description','sellerSku','manufacturerSku'] as const;
export type Target = typeof targets[number];

export function canStage(key:Target, facts:Facts, changes:Changes, nameLocked:boolean) {
  return targets.includes(key) && facts[key]?.source !== 'UserConfirmed' &&
    (key==='name' ? !nameLocked : !changes[key]?.confirm);
}

export function reviewedText(key:Target, text:string) {
  const value = text.replace(/\r\n?/g,'\n').trim();
  if (!value || value.length > (key==='description'?2000:120) ||
      /[\x00-\x09\x0b-\x1f\x7f\u202a-\u202e\u2066-\u2069]/.test(value) ||
      (key!=='description' && value.includes('\n'))) return null;
  if ((key==='sellerSku' || key==='manufacturerSku') && !validSku(value)) return null;
  return value;
}

export const labels = {name:'Product name',brand:'Brand',category:'Category',model:'Model',
  description:'Description',sellerSku:'Seller SKU',manufacturerSku:'Manufacturer SKU',sku:'SKU'};
type Key = 'name'|'brand'|'model'|'sellerSku'|'manufacturerSku'|'sku';
export type Suggestion = {key:Key; text:string; approved:boolean};

const headings:Record<string,Key> = {
  'product name':'name',product:'name',name:'name',brand:'brand',model:'model',
  'model no':'model','model number':'model','seller sku':'sellerSku',
  'manufacturer sku':'manufacturerSku','mfr sku':'manufacturerSku',sku:'sku'
};

export function suggestFields(raw:string):Suggestion[] {
  if (raw.length>8000) return [];
  const lines=raw.split(/[\r\n]+/).map(line=>line.trim()).filter(Boolean);
  const values=new Map<Key,Set<string>>();
  for (const line of lines) {
    const match=/^([a-z]+(?:\s+[a-z]+)?)\.?\s*(?:[:=]|\s-)\s*(.+)$/i.exec(line);
    if (!match) continue;
    const heading=match[1].toLowerCase().replace(/\s+/g,' ');
    if (!Object.hasOwn(headings,heading)) continue;
    const key=headings[heading];
    const entries=values.get(key) ?? new Set<string>();
    entries.add(match[2].trim());
    values.set(key,entries);
  }
  // A short unlabelled first line may be a title. Never guess the owner of a SKU.
  const title=lines[0];
  if (!values.has('name') && title && /^[a-z][a-z0-9 '&().+-]{1,79}$/i.test(title) &&
      !/^(brand|model|sku|manufacturer|seller|product|name|ingredients|warning|made in|net wt|barcode|gtin)\b/i.test(title)) {
    values.set('name',new Set([title]));
  }
  if (values.has('sellerSku') || values.has('manufacturerSku')) values.delete('sku');
  const suggestions:Suggestion[]=[];
  for (const [key,entries] of values) {
    if (entries.size!==1) continue;
    const text=reviewedText(key==='sku'?'sellerSku':key,[...entries][0]);
    if (text) suggestions.push({key,text,approved:false});
  }
  return suggestions;
}
