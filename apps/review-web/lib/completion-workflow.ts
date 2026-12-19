import { createHash } from 'node:crypto';
import { ApiFailure } from './api.ts';
import { compatible, receiptValue } from './completion-contracts.ts';
import type { Context } from './protocol.ts';
import type { CompletionApi } from './completion-api.ts';
import { IntentStore } from './intent-store.ts';
export const contextDigest = (context:Context) => createHash('sha256').update(JSON.stringify({seller:context.sellerId,caseId:context.caseId,status:context.status,
  binding: Object.entries(context.binding).sort(([a],[b])=>a.localeCompare(b)),criteria:[...context.criteria].sort((a,b)=>a.criterionCode.localeCompare(b.criterionCode))})).digest('hex');
export class CompletionWorkflow {
  private store:IntentStore; private api:CompletionApi; private owner:string; private live:()=>boolean;
  constructor(store:IntentStore,api:CompletionApi,owner:string,live=()=>true) {this.store=store;this.api=api;this.owner=owner;this.live=live;}
  async prepare(seller:string,caseId:string,digest:string,findings:Map<string,string>,deadline:number) {
    const context=await this.api.context(seller,caseId);
    if(contextDigest(context)!==digest || context.status!=='PendingVerification' || findings.size!==context.criteria.length ||
      !context.criteria.every(x=>findings.get('finding_'+x.criterionCode)===x.evidenceRef)) throw new ApiFailure(409);
    if(!this.live()) throw new ApiFailure(401); return this.store.prepare(this.owner,context,deadline);
  }
  async check(id:string) {
    const value=this.store.get(id,this.owner); if(!value) throw new ApiFailure(404);
    try { const receipt=receiptValue(await this.api.receipt(value),value); if(!this.live()) throw new ApiFailure(401); this.store.settle(value,this.owner,'Recorded',receipt); }
    catch(error) { if(!(error instanceof ApiFailure) || error.status!==404) throw error;
      this.store.settle(value,this.owner,value.phase==='Recorded'?'Uncertain':value.phase,undefined,'not-visible'); }
    return this.store.get(id,this.owner);
  }
  async send(id:string,retry=false) {
    const lease=this.store.claim(id,this.owner,retry); if(!lease) return this.store.get(id,this.owner);
    let dispatched=false;
    try {
      if(retry) {try {const receipt=receiptValue(await this.api.receipt(lease),lease); if(!this.live()) throw new ApiFailure(401);
        this.store.settle(lease,this.owner,'Recorded',receipt); return this.store.get(id,this.owner);}
        catch(error) {if(!(error instanceof ApiFailure) || error.status!==404) throw error;}}
      const context=await this.api.context(lease.sellerId,lease.caseId);
      if(!compatible(context,lease)) {this.store.settle(lease,this.owner,retry?'Uncertain':'Conflict',undefined,'changed');return this.store.get(id,this.owner);}
      if(!this.live()) throw new ApiFailure(401);
      if(!this.store.owns(lease,this.owner)) return null;
      dispatched=true;const receipt=receiptValue(await this.api.complete(lease),lease);this.store.settle(lease,this.owner,'Recorded',receipt);
    } catch(error) {
      if(error instanceof ApiFailure && [401,403].includes(error.status)) throw error;
      if(error instanceof ApiFailure && error.status===404) {this.store.clearTarget(this.owner,lease.sellerId);throw error;}
      const definitive=error instanceof ApiFailure && [400,409,413,415,429].includes(error.status);
      this.store.settle(lease,this.owner,retry?'Uncertain':!dispatched?'Prepared':definitive?(error.status===409?'Conflict':'Denied'):'Uncertain',undefined,definitive?'denied':'unavailable');
    }
    return this.store.get(id,this.owner);
  }
}
