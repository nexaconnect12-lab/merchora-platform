export const fields = ['brand','category','model','description'] as const;
export type Field = typeof fields[number];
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
