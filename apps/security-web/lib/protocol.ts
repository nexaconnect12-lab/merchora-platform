import { isHandle,isId } from './primitives.ts';
export const actions=['ValidateMfa','Review','Activate','Suspend','Revoke'] as const;
export type Action=typeof actions[number];
export type Command={contractVersion:'2';operationId:string;generation:string;expectedRevision:string;authorityBindingDigest:string;action:Action;reasonCode:'fixture_lifecycle';identityAttestationRef:null;mfaAttestationRef:string|null};
export type Confirmation={contractVersion:'2';enrollmentId:string;generation:string;revision:string;authorityBindingDigest:string;targetAlias:string;scopeAlias:string;capabilityCodes:string[]};
export type Context={contractVersion:'2';enrollmentId:string;generation:string;revision:string;authorityBindingDigest:string;state:string;actions:{action:string;reasonCodes:string[];identityProofRequired:boolean;mfaProofRequired:boolean}[];reconciliation:string};
export type Receipt={contractVersion:'2';kind:'Lifecycle';receipt:{eventId:string;operationId:string;enrollmentId:string;generation:string;revision:string;recordedAt:string};replayed?:boolean};
export type Intent={command:Command;confirmation:Confirmation;state:'Prepared'|'ProofPending'|'Ready'|'Sending'|'Unknown'|'Conflict'|'Complete'|'Cancelled';challenge?:string;receipt?:Receipt;notice?:'ReceiptNotVisible'};
export type Stored={version:string;data:Intent};
export const needsMfa=(action:Action)=>['ValidateMfa','Review','Activate'].includes(action);
export function path(id:string,kind:'context'|'confirmation'|'receipt'|'transition',op?:string){
  if(!isId(id)||(kind==='receipt'?!isId(op):op!==undefined))throw Error('Invalid known reference.');
  return '/api/admin/v2/reviewer-enrollments/'+id+(kind==='context'?'/transition-context':kind==='confirmation'?'/confirmation-context':kind==='transition'?'/transitions':'/operations/'+op);
}
export function allowed(method:string,value:string){
  const match=/^\/api\/admin\/v2\/reviewer-enrollments\/([^/]+)\/(transition-context|confirmation-context|transitions|operations\/([^/]+))$/.exec(value);
  return !!match&&match[0]===value&&isId(match[1])&&(match[2]==='transitions'?method==='POST':method==='GET')&&(!match[3]||isId(match[3]));
}
const record=(x:unknown):x is Record<string,unknown>=>!!x&&typeof x==='object'&&!Array.isArray(x);
const closed=(x:Record<string,unknown>,keys:string[])=>Object.keys(x).sort().join(',')===[...keys].sort().join(',');
const integer=(v:unknown)=>typeof v==='string'&&/^(0|[1-9][0-9]{0,18})$/.test(v)&&BigInt(v)<=9223372036854775807n;
const digest=(v:unknown)=>typeof v==='string'&&/^[a-f0-9]{64}$/.test(v);
export function confirmation(value:unknown):Confirmation {
  if(!record(value)||!closed(value,['contractVersion','enrollmentId','generation','revision','authorityBindingDigest','targetAlias','scopeAlias','capabilityCodes'])||value.contractVersion!=='2'||!isId(value.enrollmentId)||!integer(value.generation)||!integer(value.revision)||!digest(value.authorityBindingDigest)||
    ![value.targetAlias,value.scopeAlias].every(x=>typeof x==='string'&&x===x.trim()&&/^[\x20-\x7e]{1,80}$/.test(x))||!Array.isArray(value.capabilityCodes)||value.capabilityCodes.length>8||value.capabilityCodes.some(x=>!['review.read','review.complete','review.decide','review.enrollment.manage','review.enrollment.approve','review.authority.deny','review.decision.suspend','review.decision.reopen'].includes(x))||JSON.stringify([...new Set(value.capabilityCodes)].sort())!==JSON.stringify(value.capabilityCodes))throw Error('Invalid confirmation.');
  return value as Confirmation;
}
export function context(value:unknown):Context {
  if(!record(value)||!closed(value,['contractVersion','enrollmentId','generation','revision','state','authorityBindingDigest','actions','reconciliation'])||value.contractVersion!=='2'||!isId(value.enrollmentId)||!integer(value.generation)||!integer(value.revision)||!digest(value.authorityBindingDigest)||
    !['Requested','IdentityBound','MfaValidated','IndependentlyReviewed','Active','Suspended','Revoked'].includes(String(value.state))||!['NotRequired','Pending','Blocked','Confirmed'].includes(String(value.reconciliation))||!Array.isArray(value.actions)||value.actions.length>6||new Set(value.actions.map(x=>x.action)).size!==value.actions.length||value.actions.some(x=>!record(x)||!closed(x,['action','reasonCodes','identityProofRequired','mfaProofRequired'])||!['BindIdentity',...actions].includes(String(x.action))||JSON.stringify(x.reasonCodes)!=='["fixture_lifecycle"]'||x.identityProofRequired!==(x.action==='BindIdentity')||x.mfaProofRequired!==needsMfa(x.action as Action)))throw Error('Invalid transition context.');
  return value as Context;
}
export function knownReceipt(value:unknown,id:string,operation:string):Receipt {
  if(!record(value)||!closed(value,['contractVersion','kind','receipt',...(Object.hasOwn(value,'replayed')?['replayed']:[])])||value.contractVersion!=='2'||value.kind!=='Lifecycle'||(value.replayed!==undefined&&typeof value.replayed!=='boolean')||!record(value.receipt))throw Error('Invalid original receipt.');
  const r=value.receipt;
  if(!closed(r,['eventId','operationId','enrollmentId','generation','revision','recordedAt'])||!isId(r.eventId)||r.operationId!==operation||r.enrollmentId!==id||!integer(r.generation)||r.generation==='0'||!integer(r.revision)||r.revision==='0'||typeof r.recordedAt!=='string'||!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{6}Z$/.test(r.recordedAt)||!Number.isFinite(Date.parse(r.recordedAt)))throw Error('Invalid original receipt.');
  return value as Receipt;
}
export function receipt(value:unknown,intent:Intent):Receipt {const r=knownReceipt(value,intent.confirmation.enrollmentId,intent.command.operationId);
  if(r.receipt.generation!==intent.command.generation||BigInt(r.receipt.revision)!==BigInt(intent.command.expectedRevision)+1n)throw Error('Invalid original receipt.');return r;}
export function sameBinding(c:Context,f:Confirmation){return c.enrollmentId===f.enrollmentId&&c.generation===f.generation&&c.revision===f.revision&&c.authorityBindingDigest===f.authorityBindingDigest;}
export function canConfirm(intent:Intent){return needsMfa(intent.command.action)?intent.state==='Ready'&&isHandle(intent.command.mfaAttestationRef??undefined):intent.state==='Prepared';}
