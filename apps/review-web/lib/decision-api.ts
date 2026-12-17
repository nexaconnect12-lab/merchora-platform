import { readApi, ApiFailure } from './api.ts';
import type { Settings } from './config.ts';
import type { ReviewSession } from './store.ts';
import { apiPath, boundedJson } from './security.ts';
import { validError, type Context, type Completion, type DecisionReceipt } from './protocol.ts';
import { commandBody, decisionResponse, receiptValue, type DecisionProposal, type Selection } from './decision-contracts.ts';
export interface DecisionApi { selection(seller:string,caseId:string,completionId:string|null):Promise<Selection>; receipt(value:DecisionProposal):Promise<DecisionReceipt>; decide(value:DecisionProposal):Promise<DecisionReceipt> }
export function decisionApi(config:Settings,session:ReviewSession,transport:typeof fetch=fetch): DecisionApi {
  if(!config.decisions) throw Error('Decisions are disabled.');
  return {
    selection: async(seller,caseId,completionId)=>{
      const context=await readApi(config,{kind:'review',seller,caseId},session,transport) as Context;
      try {return {context,completion:completionId===null?null:await readApi(config,{kind:'completion',seller,caseId,reference:completionId},session,transport) as Completion};}
      catch(error){if(error instanceof ApiFailure&&error.status===404)throw new ApiFailure(409);throw error;}
    },
    receipt: async(value)=>receiptValue(await readApi(config,{kind:'receipt',seller:value.sellerId,caseId:value.caseId,reference:value.operationId},session,transport),value),
    decide: async(value)=>{
      const body=commandBody(value), path=apiPath({kind:'review',seller:value.sellerId,caseId:value.caseId}).replace('/review-context','/decisions');
      let response:Response;
      try { response=await transport(config.api+path,{method:'POST',headers:{authorization:`Bearer ${session.accessToken}`,'content-type':'application/json; charset=utf-8'},
        body:JSON.stringify(body),cache:'no-store',redirect:'error',signal:AbortSignal.timeout(5000)}); } catch { throw new ApiFailure(0); }
      try {
        if(response.headers.get('cache-control')!=='no-store') throw Error();
        if(response.status!==200) { const error=await boundedJson(response,2048); if(!validError(response.status,error)) throw Error(); throw new ApiFailure(response.status); }
        return decisionResponse(await boundedJson(response,2048),value);
      } catch(error) { if(error instanceof ApiFailure) throw error; throw new ApiFailure(0); }
    }
  };
}
