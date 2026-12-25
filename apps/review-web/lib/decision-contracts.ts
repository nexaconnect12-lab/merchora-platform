import {createHash} from 'node:crypto';
import {closed,projection,revision,validBinding,type Context,type Completion,type Binding,type DecisionReceipt} from './protocol.ts';
import {apiPath,isId} from './security.ts';
export type Command='Approve'|'Reject'|'Suspend'|'Reopen';
export interface Selection { context:Context; completion:Completion|null }
export interface DecisionProposal {purpose:'review-v2-decision-v1';sellerId:string;caseId:string;operationId:string;binding:Binding;status:string;command:Command;reasonCode:string;completionId:string|null}
export const sameBinding=(a:Binding,b:Binding)=>Object.entries(a).every(([key,value])=>b[key as keyof Binding]===value);
export const selectionDigest=(s:Selection)=>createHash('sha256').update(JSON.stringify({context:s.context,completion:s.completion})).digest('hex');
export const prepareAction=(digest:string,command:string,reason:string,completion:string|null)=>'decision:prepare:'+digest+':'+command+':'+reason+':'+(completion??'');
export function compatible(s:Selection,p:DecisionProposal) {
  const c=s.context,selected=p.command==='Approve'?s.completion:c;
  return c.sellerId===p.sellerId&&c.caseId===p.caseId&&c.status===p.status&&sameBinding(p.binding,c.binding)&&
    (p.command==='Approve'?s.completion?.completionId===p.completionId&&s.completion.state==='Effective'&&sameBinding(p.binding,s.completion.binding):p.completionId===null&&s.completion===null)&&
    !!selected?.decisionOptions.some(x=>x.command===p.command&&x.reasonCodes.includes(p.reasonCode));
}
export function commandBody(p:DecisionProposal) {
  apiPath({kind:'review',seller:p.sellerId,caseId:p.caseId});
  if(!validBinding(p.binding)||p.purpose!=='review-v2-decision-v1'||!isId(p.operationId)||!revision(p.binding.sellerRevision)||BigInt(p.binding.sellerRevision)===9223372036854775807n||
    typeof p.reasonCode!=='string'||p.reasonCode.match(/^fixture_[a-z0-9_]{1,56}$/)?.[0]!==p.reasonCode||!['Approve','Reject','Suspend','Reopen'].includes(p.command)||
    (p.command==='Approve'?!isId(p.completionId):p.completionId!==null)||
    !({Approve:['PendingVerification'],Reject:['PendingVerification'],Suspend:['Verified'],Reopen:['Rejected','Suspended']}[p.command].includes(p.status))) throw Error('Invalid decision proposal.');
  return {contractVersion:'2',operationId:p.operationId,binding:p.binding,command:p.command,reasonCode:p.reasonCode,completionId:p.completionId};
}
export function receiptValue(value:unknown,p:DecisionProposal):DecisionReceipt {
  const r=projection(value,{kind:'receipt',seller:p.sellerId,caseId:p.caseId,reference:p.operationId});
  if(!('kind' in r)||r.kind!=='Decision'||r.receipt.revision!==(BigInt(p.binding.sellerRevision)+1n).toString()) throw Error('Decision receipt mismatch.');return r;
}
export function decisionResponse(value:unknown,p:DecisionProposal) {
  if(!closed(value,'contractVersion,kind,receipt,replayed')||typeof value.replayed!=='boolean')throw Error('Invalid decision result.');
  return receiptValue({contractVersion:value.contractVersion,kind:value.kind,receipt:value.receipt},p);
}
