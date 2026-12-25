import { NextRequest, NextResponse } from 'next/server';
import { completionSettings, completionCurrent, intents } from '../../../lib/completion-server.ts';
import { sameOrigin } from '../../../lib/config.ts';
import { csrf, matches, readForm, isHandle, isId } from '../../../lib/security.ts';
import { readFailure } from '../../../lib/server.ts';
import { ApiFailure } from '../../../lib/api.ts';
export async function POST(request:NextRequest) {
  const config=completionSettings(),{handle,session,workflow,deadline}=await completionCurrent();
  if(!sameOrigin(request,config)||request.nextUrl.search) return new NextResponse('Request denied.',{status:403});
  try {
    const form=await readForm(request),action=form.get('action'),id=form.get('intent')??'',digest=form.get('digest')??'';
    if(!['prepare','confirm','retry','check','discard'].includes(action??'')) throw new ApiFailure(400);
    const expected=action==='prepare'?['_csrf','action','sellerId','caseId','digest',...[...form.keys()].filter(x=>x.startsWith('finding_'))]:['_csrf','action','intent',...(action==='confirm'||action==='retry'?['confirm']:[])];
    if([...form.keys()].sort().join(',')!==expected.sort().join(',')) throw new ApiFailure(400);
    if(!matches(csrf(config.key,handle,'completion:'+action+':'+(action==='prepare'?digest:id)),form.get('_csrf')??undefined)) return new NextResponse('Request denied.',{status:403});
    let result;
    if(action==='prepare') {
      if(!session.canComplete) throw new ApiFailure(403);
      if(!isId(form.get('sellerId'))||!isId(form.get('caseId'))||!/^[a-f0-9]{64}$/.test(digest)) throw new ApiFailure(400);
      result=await workflow.prepare(form.get('sellerId')!,form.get('caseId')!,digest,new Map([...form.entries()].filter(([key])=>key.startsWith('finding_'))),deadline);
    } else {
      if(!isHandle(id)) throw new ApiFailure(400);
      if(action==='discard') { if(!intents().cancel(id,handle)) throw new ApiFailure(409);return NextResponse.redirect(config.origin+'/workspace',303); }
      if(action==='check') result=await workflow.check(id);
      else {if(form.get('confirm')!=='yes') throw new ApiFailure(400);result=await workflow.send(id,action==='retry');}
    }
    if(!result) throw new ApiFailure(404);return NextResponse.redirect(config.origin+'/completions/'+result.id,303);
  } catch(error) {readFailure(error,handle);return new NextResponse(error instanceof ApiFailure&&error.status===409?'Inputs changed. Return to the case and review the current values.':'Completion request unavailable. Return to the saved intent to check its result.',{status:error instanceof ApiFailure&&[400,404,409].includes(error.status)?error.status:503,headers:{'cache-control':'no-store'}});}
}
