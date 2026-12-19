import { readApi, ApiFailure } from './api.ts';
import type { Settings } from './config.ts';
import type { ReviewSession } from './store.ts';
import { apiPath, boundedJson } from './security.ts';
import { validError, type Context, type Receipt } from './protocol.ts';
import { commandBody, completionResponse, type Proposal } from './completion-contracts.ts';
export interface CompletionApi { context(seller:string,caseId:string):Promise<Context>; receipt(value:Proposal):Promise<Receipt>; complete(value:Proposal):Promise<Receipt> }
export function completionApi(config:Settings,session:ReviewSession,transport:typeof fetch=fetch): CompletionApi {
  if(!config.completions) throw Error('Completions are disabled.');
  return {
    context: async(seller,caseId)=>await readApi(config,{kind:'review',seller,caseId},session,transport) as Context,
    receipt: async(value)=>await readApi(config,{kind:'receipt',seller:value.sellerId,caseId:value.caseId,reference:value.operationId},session,transport) as Receipt,
    complete: async(value)=>{
      const body=commandBody(value), path=apiPath({kind:'review',seller:value.sellerId,caseId:value.caseId}).replace('/review-context','/completions');
      let response:Response;
      try { response=await transport(config.api+path,{method:'POST',headers:{authorization:`Bearer ${session.accessToken}`,'content-type':'application/json; charset=utf-8'},
        body:JSON.stringify(body),cache:'no-store',redirect:'error',signal:AbortSignal.timeout(5000)}); } catch { throw new ApiFailure(0); }
      try {
        if(response.headers.get('cache-control')!=='no-store') throw Error();
        if(response.status!==200) { const error=await boundedJson(response,2048); if(!validError(response.status,error)) throw Error(); throw new ApiFailure(response.status); }
        return completionResponse(await boundedJson(response,2048),value);
      } catch(error) { if(error instanceof ApiFailure) throw error; throw new ApiFailure(0); }
    }
  };
}
