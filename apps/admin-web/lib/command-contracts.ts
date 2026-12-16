import { isId } from './security.ts';
export const commands = ['Approve', 'Reject', 'Suspend', 'Reopen'] as const;
export type Command = typeof commands[number];
export const reasons: Record<Command, string> = { Approve: 'fixture_approve', Reject: 'fixture_reject', Suspend: 'fixture_suspend', Reopen: 'fixture_reopen' };
export const labels: Record<Command, string> = { Approve: 'Approve', Reject: 'Reject', Suspend: 'Suspend', Reopen: 'Reopen' };
export const reasonLabels: Record<Command, string> = { Approve: 'Fixture approval (test only)', Reject: 'Fixture rejection (test only)', Suspend: 'Fixture suspension (test only)', Reopen: 'Fixture reassessment (test only)' };
export interface DecisionContext { sellerId: string; caseId: string; status: string; revision: string; actions: { command: Command; reasonCodes: string[] }[] }
export interface Receipt { eventId: string; operationId: string; sellerId: string; caseId: string; revision: string; decidedAt: string }
interface TargetBinding { sellerId: string; caseId: string; operationId: string }
export interface DecisionBinding extends TargetBinding { kind: 'decision'; expectedRevision: string; status: string; command: Command; reasonCode: string }
export interface ReceiptBinding extends TargetBinding { kind: 'receipt' }
export type Binding = DecisionBinding | ReceiptBinding;
export const commandId = (value: unknown): value is string => typeof value === 'string' && isId(value) && value !== '00000000-0000-0000-0000-000000000000';
export function revision(value: unknown, expected = false): value is string {
  return typeof value === 'string' && value.length <= 19 && /^(0|[1-9][0-9]*)$/.test(value) && value.trim() === value && BigInt(value) <= (expected ? 9223372036854775806n : 9223372036854775807n);
}
export function exact(value: unknown, fields: string): value is Record<string, unknown> {
  return !!value && typeof value === 'object' && !Array.isArray(value) && Object.keys(value).sort().join(',') === fields;
}
export function parseJson(text: string): unknown {
  const stack: Set<string>[] = [];
  for (let i = 0; i < text.length; i++) {
    if (text[i] === '{') { stack.push(new Set()); if (stack.length > 8) throw Error('Invalid command response.'); }
    else if (text[i] === '}') stack.pop();
    else if (text[i] === '"') {
      const start = i++; while (i < text.length && text[i] !== '"') { if (text[i] === '\\') i++; i++; }
      const name = JSON.parse(text.slice(start, i + 1)); let next = i + 1; while (next < text.length && /\s/.test(text[next])) next++;
      if (text[next] === ':' && stack.length) { if (stack.at(-1)!.has(name)) throw Error('Ambiguous response.'); stack.at(-1)!.add(name); }
    }
  }
  return JSON.parse(text);
}
export function contextValue(value: unknown, sellerId: string): DecisionContext {
  if (!exact(value, 'actions,caseId,revision,sellerId,status') || value.sellerId !== sellerId || !commandId(value.caseId) || !revision(value.revision) ||
      !['PendingVerification', 'Verified', 'Rejected', 'Suspended'].includes(value.status as string) || !Array.isArray(value.actions) || value.actions.length > 4) throw Error('Invalid command context.');
  const seen = new Set();
  for (const action of value.actions) {
    if (!exact(action, 'command,reasonCodes') || !commands.includes(action.command as Command) || seen.has(action.command) ||
        !Array.isArray(action.reasonCodes) || action.reasonCodes.length !== 1 || action.reasonCodes[0] !== reasons[action.command as Command]) throw Error('Invalid command action.');
    const permitted = value.status === 'PendingVerification' ? ['Approve', 'Reject'] : value.status === 'Verified' ? ['Suspend'] : ['Reopen'];
    if (!permitted.includes(action.command as string) || !revision(value.revision, true)) throw Error('Invalid transition.'); seen.add(action.command);
  }
  return value as unknown as DecisionContext;
}
export function receiptValue(value: unknown, sellerId: string, operationId: string, binding?: Binding): Receipt {
  if (!exact(value, 'caseId,decidedAt,eventId,operationId,revision,sellerId') || value.sellerId !== sellerId || value.operationId !== operationId ||
      !commandId(value.caseId) || !commandId(value.eventId) || !revision(value.revision) || value.revision === '0' || typeof value.decidedAt !== 'string' ||
      !/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{6}Z$/.test(value.decidedAt) || !Number.isFinite(Date.parse(value.decidedAt)) ||
      new Date(value.decidedAt).toISOString().slice(0, 19) !== value.decidedAt.slice(0, 19) ||
      (binding && (value.caseId !== binding.caseId || (binding.kind === 'decision' && BigInt(value.revision) !== BigInt(binding.expectedRevision) + 1n)))) throw Error('Invalid command receipt.');
  return value as unknown as Receipt;
}
export function compatible(context: DecisionContext, binding: Binding) {
  return binding.kind === 'decision' && context.sellerId === binding.sellerId && context.caseId === binding.caseId && context.revision === binding.expectedRevision &&
    context.status === binding.status && context.actions.some(action => action.command === binding.command && action.reasonCodes.includes(binding.reasonCode));
}
export class CommandFailure extends Error {
  status: number;
  constructor(status = 0) { super('Decision service unavailable.'); this.status = status; }
}
