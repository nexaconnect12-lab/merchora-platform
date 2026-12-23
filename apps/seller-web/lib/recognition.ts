import {validGtin} from './draft-facts.ts';

export type Evidence={gtin:string; name:string; brand:string; model:string; capture:string|null};
type Entry={id:string; gtin:string; fields:{name:string; brand:string; model:string; category:string; description:string}};
const catalog:Entry[]=[
  {id:'DEMO-01',gtin:'2000000000015',fields:{name:'Orchard test mug',brand:'Orchard Demo',model:'OM-01',
    category:'Drinkware',description:'Mock catalog example of a mug with a handle.'}},
  {id:'DEMO-02',gtin:'2000000000022',fields:{name:'Harbor test tote',brand:'Harbor Demo',model:'HT-02',
    category:'Bags',description:'Mock catalog example of a tote bag.'}}
];

type Verdict={state:'unknown'|'conflict'} |
  {state:'matched'; reference:Entry; evidence:string[]; confidence:'Medium'|'High'};
export interface LocalProvider {
  model:string;
  match:(input:Evidence)=>Verdict;
}
const normalize=(s:string)=>s.trim().toLowerCase();

// Exact 256px split-color test cards only. Real photographs cannot be classified by color.
function card(capture:string|null) {
  if (!capture) return;
  if (capture.length!==262144) throw Error();
  const pixels=atob(capture);
  if (pixels.length!==196608) throw Error();
  const first=pixels.charCodeAt(0);
  if (first!==255 && first!==0) return;
  for (let i=0;i<pixels.length;i+=3) {
    const red=i<pixels.length/2?first:255-first;
    if (pixels.charCodeAt(i)!==red || pixels.charCodeAt(i+1)!==0 || pixels.charCodeAt(i+2)!==255-red) return;
  }
  return first===255?'DEMO-01':'DEMO-02';
}

export const mock:LocalProvider={model:'studio-fixtures-v1',match(input) {
  const image=card(input.capture);
  const gtin=input.gtin.trim();
  if (gtin && !validGtin(gtin)) return {state:'unknown'};
  const hits=catalog.map(reference=>{
    const evidence:string[]=[];
    const fields=reference.fields;
    if (gtin && gtin.padStart(14,'0')===reference.gtin.padStart(14,'0')) evidence.push('GTIN');
    if (image===reference.id) evidence.push('Image test card');
    if (normalize(input.name)===normalize(fields.name)) evidence.push('Product name');
    if (normalize(input.brand)===normalize(fields.brand) && normalize(input.model)===normalize(fields.model))
      evidence.push('Brand and model');
    return {reference,evidence};
  }).filter(hit=>hit.evidence.length);
  if (!hits.length) return {state:'unknown'};
  const {reference,evidence}=hits[0];
  if (hits.length>1 || (gtin && !evidence.includes('GTIN')) ||
      (['brand','model','name'] as const).some(k=>normalize(input[k]) && normalize(input[k])!==normalize(reference.fields[k])))
    return {state:'conflict'};
  return {state:'matched',reference,evidence,confidence:evidence.length>1?'High':'Medium'};
}};

type Outcome=Verdict | {state:'error'; reason:'disabled'|'limit'|'invalid'|'failed'};
export type Report=Outcome & {model:string; duration:number; cached:boolean; uses:number; cost:number; retryable:boolean};
export const limit=12;

// Lifetime is one review dialog. No browser storage, credentials or remote fallback.
export function recognitionSession(provider:LocalProvider|null) {
  let uses=0;
  const cache=new Map<string,Verdict>();
  return (input:Evidence):Report=>{
    const start=performance.now();
    function report(result:Outcome,cached=false):Report {
      return {...result,model:provider?.model ?? 'Off',duration:Math.round(performance.now()-start),
        cached,uses,cost:0,retryable:result.state==='error' && result.reason==='failed'};
    }
    if (!provider) return report({state:'error',reason:'disabled'});
    if ([input.name,input.brand,input.model].some(s=>s.length>120) || input.gtin.length>14 ||
        (input.capture!==null && input.capture.length!==262144)) return report({state:'error',reason:'invalid'});
    const key=JSON.stringify([input.name,input.brand,input.model,input.gtin,input.capture]);
    const prior=cache.get(key);
    if (prior) return report(prior,true);
    if (uses>=limit) return report({state:'error',reason:'limit'});
    uses++;
    try {
      const result=provider.match(input);
      cache.set(key,result);
      return report(result);
    } catch { return report({state:'error',reason:'failed'}); }
  };
}
