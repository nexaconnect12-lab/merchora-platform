import {ApiFailure} from './api.ts';
import {compatible,receiptValue,selectionDigest,type Command} from './decision-contracts.ts';
import type {DecisionApi} from './decision-api.ts';
import {DecisionIntentStore} from './decision-intent-store.ts';
export class DecisionWorkflow {
  private store:DecisionIntentStore; private api:DecisionApi; private owner:string; private live:()=>boolean;
  constructor(store:DecisionIntentStore,api:DecisionApi,owner:string,live=()=>true) {this.store=store;this.api=api;this.owner=owner;this.live=live;}
  async prepare(seller:string,caseId:string,command:Command,reason:string,completionId:string|null,digest:string,deadline:number) {
    const selection=await this.api.selection(seller,caseId,completionId);
    if(selectionDigest(selection)!==digest)throw new ApiFailure(409);
    if(!this.live())throw new ApiFailure(401);return this.store.prepare(this.owner,selection,command,reason,deadline);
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
      const context=await this.api.selection(lease.sellerId,lease.caseId,lease.completionId);
      if(!compatible(context,lease)) {this.store.settle(lease,this.owner,retry?'Uncertain':'Conflict',undefined,'changed');return this.store.get(id,this.owner);}
      if(!this.live()) throw new ApiFailure(401);
      if(!this.store.owns(lease,this.owner)) return null;
      dispatched=true;const receipt=receiptValue(await this.api.decide(lease),lease);this.store.settle(lease,this.owner,'Recorded',receipt);
    } catch(error) {
      if(error instanceof ApiFailure && [401,403].includes(error.status)) throw error;
      if(error instanceof ApiFailure && error.status===404) {this.store.clearTarget(this.owner,lease.sellerId);throw error;}
      const definitive=error instanceof ApiFailure && [400,409,413,415,429].includes(error.status);
      this.store.settle(lease,this.owner,retry?'Uncertain':error instanceof ApiFailure&&error.status===409?'Conflict':!dispatched?'Prepared':definitive?'Denied':'Uncertain',undefined,definitive?'denied':'unavailable');
    }
    return this.store.get(id,this.owner);
  }
}
