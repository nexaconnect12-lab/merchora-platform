import {sameGtin,validGtin} from './draft-facts.ts';
import {reviewedText,targets,type Target} from './label-text.ts';

export type Key=Target|'gtin';
export type Row={options:string[]; choice?:string|null};
export type Review=Partial<Record<Key,Row>>;

function valid(key:Key,value:string) {
  return key==='gtin' ? validGtin(value) : targets.includes(key) && reviewedText(key,value)===value;
}

export function collect(review:Review,key:Key,value:string,current:string):Review {
  const options=review[key]?.options ?? [];
  const matches=(other:string)=>key==='gtin' ? sameGtin(value,other.trim()) : value===other;
  if (!valid(key,value) || options.some(matches) || matches(current)) return review;
  // New evidence invalidates the decision for this field only.
  return {...review,[key]:{options:[...options,value]}};
}

// Changing the lookup inputs invalidates any suggestions derived from the earlier match.
export function withoutReference(review:Review,sources:Record<string,string>) {
  const next:Review={};
  for (const key of Object.keys(review) as Key[]) {
    const row=review[key]!;
    const options=row.options.filter(option=>!sources[key+'|'+option]);
    if (options.length) next[key]={options,choice:row.choice && !options.includes(row.choice)?undefined:row.choice};
  }
  return next;
}

export function resolveReview(review:Review,allowed:(key:Key)=>boolean) {
  const edits:Partial<Record<Key,string>>={};
  let pending=0;
  for (const key of ['gtin',...targets] as const) {
    const row=review[key];
    if (!row || !allowed(key) || row.choice===null) continue;
    if (!row.choice || !row.options.includes(row.choice) || !valid(key,row.choice)) pending++;
    else edits[key]=row.choice;
  }
  return {pending,edits:pending?{} as typeof edits:edits};
}
