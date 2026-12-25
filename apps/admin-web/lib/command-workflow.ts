import { CommandFailure, compatible, receiptValue, type Command } from './command-contracts.ts';
import type { CommandApi } from './command-api.ts';
import { IntentStore, type Intent } from './intent-store.ts';
export class CommandWorkflow {
  private store: IntentStore; private api: CommandApi; private owner: string; private live: () => boolean;
  constructor(store: IntentStore, api: CommandApi, owner: string, live = () => true) { this.store = store; this.api = api; this.owner = owner; this.live = live; }
  async context(seller: string) {
    try { return await this.api.context(seller); }
    catch (error) { if (error instanceof CommandFailure && error.status === 404) this.store.clearTarget(this.owner, seller); throw error; }
  }
  async prepare(seller: string, command: Command, reason: string, deadline: number) {
    const context = await this.context(seller);
    if (!context.actions.some(action => action.command === command && action.reasonCodes.includes(reason))) throw new CommandFailure(400);
    if (!this.live()) throw new CommandFailure(401);
    return this.store.prepare(this.owner, context, command, reason, deadline);
  }
  async readback(seller: string, operation: string, deadline: number) {
    const context = await this.context(seller), receipt = await this.api.receipt(seller, operation);
    if (receipt.caseId !== context.caseId || !this.live()) throw new CommandFailure(404);
    return this.store.saveReadback(this.owner, context, receipt, deadline);
  }
  async check(id: string, seller: string) {
    const value = this.store.get(id, this.owner); if (!value || value.sellerId !== seller) throw new CommandFailure(404);
    const context = await this.context(seller);
    if (context.caseId !== value.caseId) { this.store.clearTarget(this.owner, seller); throw new CommandFailure(404); }
    try {
      const receipt = receiptValue(await this.api.receipt(seller, value.operationId), seller, value.operationId, value);
      if (!this.live()) throw new CommandFailure(401);
      this.store.settle(value, this.owner, 'Recorded', receipt);
    } catch (error) {
      if (!(error instanceof CommandFailure) || error.status !== 404) throw error;
      // Missing now does not prove that a prior in-flight request cannot commit later.
      this.store.settle(value, this.owner, value.phase === 'Recorded' ? 'Uncertain' : value.phase, undefined, 'not-visible');
    }
    return this.store.get(id, this.owner);
  }
  async send(id: string, seller: string, retry = false) {
    const before = this.store.get(id, this.owner);
    if (!before || before.sellerId !== seller || before.kind !== 'decision') throw new CommandFailure(404);
    const lease = this.store.claim(id, this.owner, retry); if (!lease) return this.store.get(id, this.owner);
    if (lease.kind !== 'decision') throw new CommandFailure(404);
    let dispatched = false;
    try {
      if (retry) {
        try {
          const receipt = receiptValue(await this.api.receipt(seller, lease.operationId), seller, lease.operationId, lease);
          this.store.settle(lease, this.owner, 'Recorded', receipt); return this.store.get(id, this.owner);
        } catch (error) { if (!(error instanceof CommandFailure) || error.status !== 404) throw error; }
      }
      const context = await this.context(seller);
      if (context.caseId !== lease.caseId) { this.store.clearTarget(this.owner, seller); throw new CommandFailure(404); }
      if (!compatible(context, lease)) { this.store.settle(lease, this.owner, retry ? 'Uncertain' : 'Conflict', undefined, 'changed'); return this.store.get(id, this.owner); }
      if (!this.live() || !this.store.owns(lease, this.owner)) return null;
      dispatched = true;
      const receipt = receiptValue(await this.api.decide(lease), seller, lease.operationId, lease);
      this.store.settle(lease, this.owner, 'Recorded', receipt);
    } catch (error) {
      if (error instanceof CommandFailure && [401, 403].includes(error.status)) throw error;
      if (error instanceof CommandFailure && error.status === 404 && dispatched) { this.store.clearTarget(this.owner, seller); throw error; }
      const definitive = error instanceof CommandFailure && error.status > 0;
      const phase = retry ? 'Uncertain' : !dispatched ? 'Prepared' : definitive ? (error.status === 409 ? 'Conflict' : 'Denied') : 'Uncertain';
      this.store.settle(lease, this.owner, phase, undefined, definitive ? 'denied' : 'unavailable');
    }
    return this.store.get(id, this.owner);
  }
}
