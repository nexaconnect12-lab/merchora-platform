export const fields = ['brand','category','model','description','sellerSku','manufacturerSku','gtin'] as const;
export const extra = {
  subcategory:'Subcategory',unit:'Sales unit',tags:'Tags',color:'Color',size:'Size',material:'Material',
  condition:'Condition',length:'Length',width:'Width',height:'Height',weight:'Weight',
  capacity:'Capacity',strapDrop:'Strap drop',sleeveLength:'Sleeve length',
  care:'Care instructions',origin:'Country of origin',warranty:'Warranty'
};
export type Extra = keyof typeof extra;
export const extras=Object.keys(extra) as Extra[];
export type Field = typeof fields[number]|Extra;
export const choices:Partial<Record<Extra,string[]>>={
  unit:['piece','pair','pack','box','set','kg','g','L','mL','m'],condition:['New','Used','Refurbished']
};
export const applies:Partial<Record<Extra,string[]>>={
  capacity:['kitchen','drinkware'],strapDrop:['bags'],sleeveLength:['apparel']
};
export const claim=(field:string)=>['care','origin','warranty'].includes(field);
const lengthUnits=['mm','cm','m','in'];
export const measures:Partial<Record<Extra,string[]>>={
  length:lengthUnits,width:lengthUnits,height:lengthUnits,strapDrop:lengthUnits,sleeveLength:lengthUnits,
  weight:['g','kg','oz','lb'],capacity:['mL','L']
};
export function detailIssue(facts:Facts,edits:Changes) {
  const get=(key:Field)=>(edits[key]?.value??facts[key]?.value??'').trim();
  for(const field of extras) {
    const value=get(field);
    if(!value) continue;
    const units=measures[field], categories=applies[field];
    if(categories && !categories.includes(get('category').toLowerCase()))
      return 'Clear '+extra[field]+' before changing category, or choose '+categories.join(' or ')+'.';
    if(units) {
      const match=/^(\d{1,7}(?:\.\d{1,3})?) ([a-zA-Z]+)$/.exec(value);
      if(!match || !Number(match[1]) || !units.includes(match[2]))
        return extra[field]+' needs a positive number and unit, for example 12 '+units[0]+'.';
    }
    if(field==='tags'){
      const tags=value.split(',').map(t=>t.trim().toLowerCase());
      if(tags.length>10 || tags.some(t=>!t || t.length>32) || new Set(tags).size!==tags.length)
        return 'Enter up to ten different tags, each 1–32 characters.';
    }
    const edit=edits[field];
    if(claim(field) && edit && (value!==facts[field]?.value || edit.evidence?.trim())) {
      const note=edit.evidence?.trim()??'';
      if(!edit.confirm || note.length<3 || note.toLowerCase()===value.toLowerCase())
        return 'Confirm '+extra[field]+' and describe its source separately, or leave it blank.';
    }
  }
  return '';
}
export const identifierLabels = {sellerSku:'Seller SKU',manufacturerSku:'Manufacturer SKU',sku:'SKU',gtin:'GTIN'} as const;
export type DuplicateIdentifier = keyof typeof identifierLabels;
export function validGtin(value:string) {
  if (![8,12,13,14].includes(value.length) || /[^0-9]/.test(value)) return false;
  let sum = 0;
  for (let i = 0; i < value.length; i++) sum += Number(value[value.length-1-i]) * (i % 2 ? 3 : 1);
  return sum > 0 && sum % 10 === 0;
}

// Compare valid identifiers at GS1 storage width without rewriting seller evidence.
export function sameGtin(a:string,b:string) {
  return validGtin(a) && validGtin(b) && a.padStart(14,'0')===b.padStart(14,'0');
}

export function validSku(value:string) {
  const trimmed = value.trim();
  return !trimmed || /^[A-Za-z0-9][A-Za-z0-9._/-]{0,63}$/.test(trimmed);
}
export type Facts = Partial<Record<Field|'name',{value:string; source:'UserEntered'|'UserConfirmed'}>>;
type Edit = {origin?:string; evidence?:string; value:string; confirm:boolean; replaceConfirmed:boolean};
export type Changes = Partial<Record<Field,Edit>>;

export function factChanges(facts:Facts, edits:Changes) {
  return [...fields,...extras].flatMap(field=>{
    const edit = edits[field];
    if (!edit) return [];
    const value = edit.value.trim();
    const prior = facts[field];
    if (prior?.source === 'UserConfirmed' && !edit.replaceConfirmed) return [];
    if (!edit.evidence?.trim() && value === (prior?.value ?? '') && (!edit.confirm || prior?.source === 'UserConfirmed')) return [];
    return [{field,value,confirm:edit.confirm && !!value,replaceConfirmed:edit.replaceConfirmed,
      ...(value && edit.origin?{origin:edit.origin}:{}),
      ...(value && edit.evidence?.trim()?{evidence:edit.evidence.trim()}:{})}];
  });
}
