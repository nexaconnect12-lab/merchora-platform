import { isId, type Target } from './security.ts';
export interface Binding { sellerRevision: string; inputRevision: string; policyId: string; policyVersion: string; selectionRevision: string; policyDigest: string; bundleDigest: string }
export interface Option { command: string; reasonCodes: string[] }
export interface Context { contractVersion: '2'; sellerId: string; caseId: string; status: string; binding: Binding; criteria: { criterionCode: string; evidenceRef: string; allowedOutcomes: string[] }[]; completionRequired: boolean; decisionOptions: Option[] }
export interface Completion { contractVersion: '2'; sellerId: string; caseId: string; completionId: string; state: string; binding: Binding; decisionOptions: Option[] }
export interface Receipt { contractVersion: '2'; kind: 'Completion'; receipt: { eventId: string; operationId: string; sellerId: string; caseId: string; completionId: string; inputRevision: string; recordedAt: string } }
export interface DecisionReceipt { contractVersion: '2'; kind: 'Decision'; receipt: { eventId: string; operationId: string; sellerId: string; caseId: string; revision: string; decidedAt: string } }
export const closed = (value: unknown, fields: string): value is Record<string, unknown> => !!value && typeof value === 'object' && !Array.isArray(value) && Object.keys(value).sort().join(',') === fields.split(',').sort().join(',');
export const revision = (value: unknown, positive = false) => typeof value === 'string' && value.match(/^(0|[1-9][0-9]{0,18})$/)?.[0] === value && BigInt(value) <= 9223372036854775807n && (!positive || BigInt(value) > 0n);
const code = (value: unknown): value is string => typeof value === 'string' && value.match(/^[a-z][a-z0-9_]{0,63}$/)?.[0] === value;
export function validBinding(value: unknown) { return closed(value, 'sellerRevision,inputRevision,policyId,policyVersion,selectionRevision,policyDigest,bundleDigest') &&
  revision(value.sellerRevision) && revision(value.inputRevision) && isId(value.policyId) && revision(value.policyVersion, true) && revision(value.selectionRevision) &&
  [value.policyDigest, value.bundleDigest].every(x => typeof x === 'string' && x.length === 64 && /^[a-f0-9]{64}$/.test(x)); }
function options(value: unknown, approve: boolean) { let reasons = 0; return Array.isArray(value) && value.length <= 32 && new Set(value.map(x => x?.command)).size === value.length && value.every(item =>
  closed(item, 'command,reasonCodes') && ['Approve', 'Reject', 'Suspend', 'Reopen'].includes(item.command as string) && (approve || item.command !== 'Approve') &&
  Array.isArray(item.reasonCodes) && item.reasonCodes.length > 0 && item.reasonCodes.every(code) && new Set(item.reasonCodes).size === item.reasonCodes.length && (reasons += item.reasonCodes.length) <= 128); }
export function projection(value: unknown, target: Target): Context | Completion | Receipt | DecisionReceipt {
  if (!value || typeof value !== 'object') throw Error('Invalid projection.'); const item = value as Record<string, unknown>;
  if (item.contractVersion !== '2') throw Error('Invalid projection.');
  if (target.kind === 'receipt') {
    if (closed(item,'contractVersion,kind,receipt') && item.kind==='Decision' && closed(item.receipt,'eventId,operationId,sellerId,caseId,revision,decidedAt')) {
      const r=item.receipt,t=r.decidedAt;
      if(r.sellerId!==target.seller||r.caseId!==target.caseId||r.operationId!==target.reference||!isId(r.eventId)||!revision(r.revision,true)||
        typeof t!=='string'||!t.endsWith('Z')||t.startsWith('0000')||!/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d{1,6})?Z$/.test(t)||!Number.isFinite(Date.parse(t))||new Date(t).toISOString().slice(0,19)!==t.slice(0,19)) throw Error('Invalid decision receipt.');
      return value as DecisionReceipt;
    }
    if (!closed(item, 'contractVersion,kind,receipt') || item.kind !== 'Completion' || !closed(item.receipt, 'eventId,operationId,sellerId,caseId,completionId,inputRevision,recordedAt')) throw Error('Invalid receipt.');
    const receipt = item.receipt; const time = receipt.recordedAt;
    if (receipt.sellerId !== target.seller || receipt.caseId !== target.caseId || receipt.operationId !== target.reference || !isId(receipt.eventId) || !isId(receipt.completionId) || !revision(receipt.inputRevision) ||
        typeof time !== 'string' || !time.endsWith('Z') || time.startsWith('0000') || !/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d{1,6})?Z$/.test(time) || !Number.isFinite(Date.parse(time)) || new Date(time).toISOString().slice(0, 19) !== time.slice(0, 19)) throw Error('Invalid receipt.');
    return value as Receipt;
  }
  if (item.sellerId !== target.seller || item.caseId !== target.caseId || !validBinding(item.binding)) throw Error('Invalid context.');
  if (target.kind === 'completion') {
    if (!closed(item, 'contractVersion,sellerId,caseId,completionId,state,binding,decisionOptions') || item.completionId !== target.reference || !['Effective', 'Stale', 'Expired', 'Withdrawn'].includes(item.state as string) || !options(item.decisionOptions, item.state === 'Effective')) throw Error('Invalid completion.');
    return value as Completion;
  }
  if (!closed(item, 'contractVersion,sellerId,caseId,status,binding,criteria,completionRequired,decisionOptions') || !['PendingVerification', 'Verified', 'Rejected', 'Suspended'].includes(item.status as string) || typeof item.completionRequired !== 'boolean' || !options(item.decisionOptions, false) ||
      !Array.isArray(item.criteria) || item.criteria.length < 1 || item.criteria.length > 32 || new Set(item.criteria.map(x => x?.criterionCode)).size !== item.criteria.length || new Set(item.criteria.map(x => x?.evidenceRef)).size !== item.criteria.length ||
      !item.criteria.every(x => closed(x, 'criterionCode,evidenceRef,allowedOutcomes') && code(x.criterionCode) && isId(x.evidenceRef) && Array.isArray(x.allowedOutcomes) && x.allowedOutcomes.length === 1 && x.allowedOutcomes[0] === 'Satisfied')) throw Error('Invalid context.');
  return value as Context;
}
export function validError(status: number, body: unknown) { return closed(body, 'error') && ({ 400: ['invalid_request'], 401: ['invalid_authentication'], 403: ['access_denied'], 404: ['resource_unavailable'], 409: ['binding_conflict', 'operation_conflict'], 413: ['request_too_large'], 415: ['unsupported_media'], 429: ['rate_limited'], 503: ['operation_unavailable'] } as Record<number, string[]>)[status]?.includes(body.error as string) === true; }
