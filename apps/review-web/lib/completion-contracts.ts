import { projection, closed, type Context, type Binding, type Receipt } from './protocol.ts';
import { apiPath, isId } from './security.ts';
export interface Proposal { purpose: 'review-v2-completion-v1'; sellerId: string; caseId: string; operationId: string; completionId: string; binding: Binding; findings: {criterionCode:string;outcome:'Satisfied';evidenceRef:string}[] }
export function compatible(context: Context, proposal: Proposal) {
  return context.sellerId === proposal.sellerId && context.caseId === proposal.caseId && context.status === 'PendingVerification' &&
    Object.entries(proposal.binding).every(([key,value]) => context.binding[key as keyof Binding] === value) &&
    context.criteria.length === proposal.findings.length && context.criteria.every(x => proposal.findings.some(f => f.criterionCode === x.criterionCode && f.evidenceRef === x.evidenceRef && f.outcome === 'Satisfied'));
}
export function commandBody(value: Proposal) {
  apiPath({kind:'review',seller:value.sellerId,caseId:value.caseId});
  if(value.purpose !== 'review-v2-completion-v1' || !isId(value.operationId) || !isId(value.completionId)) throw Error('Invalid proposal.');
  const context = projection({contractVersion:'2',sellerId:value.sellerId,caseId:value.caseId,status:'PendingVerification',binding:value.binding,
    criteria:value.findings.map(x=>({criterionCode:x.criterionCode,evidenceRef:x.evidenceRef,allowedOutcomes:['Satisfied']})),completionRequired:true,decisionOptions:[]},
    {kind:'review',seller:value.sellerId,caseId:value.caseId}) as Context;
  if(!compatible(context,value)) throw Error('Invalid findings.');
  return {contractVersion:'2',operationId:value.operationId,completionId:value.completionId,binding:value.binding,findings:value.findings};
}
export function receiptValue(value: unknown, proposal: Proposal): Receipt {
  const result = projection(value,{kind:'receipt',seller:proposal.sellerId,caseId:proposal.caseId,reference:proposal.operationId}) as Receipt;
  if(result.receipt.completionId !== proposal.completionId || result.receipt.inputRevision !== proposal.binding.inputRevision) throw Error('Receipt binding mismatch.'); return result;
}
export function completionResponse(value: unknown, proposal: Proposal) {
  if(!closed(value,'contractVersion,kind,receipt,replayed') || typeof value.replayed !== 'boolean') throw Error('Invalid completion result.');
  return receiptValue({contractVersion:value.contractVersion,kind:value.kind,receipt:value.receipt},proposal);
}
