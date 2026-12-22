export const fields = ['brand','category','model','description','sellerSku','manufacturerSku'] as const;
export type Field = typeof fields[number];
export const skuLabels = {sellerSku:'Seller SKU',manufacturerSku:'Manufacturer SKU',sku:'SKU'} as const;
export type DuplicateSku = keyof typeof skuLabels;
export function validSku(value:string) {
  const trimmed = value.trim();
  return !trimmed || /^[A-Za-z0-9][A-Za-z0-9._/-]{0,63}$/.test(trimmed);
}
export type Facts = Partial<Record<Field|'name',{value:string; source:'UserEntered'|'UserConfirmed'}>>;
type Edit = {value:string; confirm:boolean; replaceConfirmed:boolean};
export type Changes = Partial<Record<Field,Edit>>;

export function factChanges(facts:Facts, edits:Changes) {
  return fields.flatMap(field=>{
    const edit = edits[field];
    if (!edit) return [];
    const value = edit.value.trim();
    const prior = facts[field];
    if (prior?.source === 'UserConfirmed' && !edit.replaceConfirmed) return [];
    if (value === (prior?.value ?? '') && (!edit.confirm || prior?.source === 'UserConfirmed')) return [];
    return [{field,value,confirm:edit.confirm && !!value,replaceConfirmed:edit.replaceConfirmed}];
  });
}
