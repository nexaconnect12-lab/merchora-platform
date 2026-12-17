import {NextRequest,NextResponse} from 'next/server';
import {decisionSettings,decisionFor,decisionIntents} from '../../../lib/decision-server.ts';
import {sameOrigin,names} from '../../../lib/config.ts';
import {sessions,activeSession} from '../../../lib/store.ts';
import {csrf,matches,readForm,isHandle,isId} from '../../../lib/security.ts';
import {prepareAction,type Command} from '../../../lib/decision-contracts.ts';
import {ApiFailure} from '../../../lib/api.ts';
export async function POST(request:NextRequest) {
  const config=decisionSettings(),handle=request.cookies.get(names.session)?.value,session=activeSession(handle);
  if(!handle||!session)return NextResponse.redirect(config.origin+'/?notice=expired',303);
  const {workflow,deadline}=decisionFor(handle,session);
  if(!sameOrigin(request,config)||request.nextUrl.search)return new NextResponse('Request denied.',{status:403});
  try {
    const form=await readForm(request),action=form.get('action'),id=form.get('intent')??'',digest=form.get('digest')??'';
    if(!['prepare','confirm','retry','check','discard'].includes(action??''))throw new ApiFailure(400);
    const expected=action==='prepare'?['_csrf','action','sellerId','caseId','digest','command','reasonCode','completionId','selection']:['_csrf','action','intent',...(action==='confirm'||action==='retry'?['confirm']:[])];
    if([...form.keys()].sort().join(',')!==expected.sort().join(','))throw new ApiFailure(400);
    const command=form.get('command') as Command,reason=form.get('reasonCode')??'',completion=form.get('completionId')||null;
    const actionBinding=action==='prepare'?prepareAction(digest,command,reason,completion):'decision:'+action+':'+id;
    if(!matches(csrf(config.key,handle,actionBinding),form.get('_csrf')??undefined))return new NextResponse('Request denied.',{status:403});
    let result;
    if(action==='prepare') {
      if(!session.decisionCommands?.includes(command))throw new ApiFailure(403);
      if(!isId(form.get('sellerId'))||!isId(form.get('caseId'))||digest.length!==64||!/^[a-f0-9]{64}$/.test(digest)||form.get('selection')!=='yes'||
        !['Approve','Reject','Suspend','Reopen'].includes(command)||(command==='Approve'?!isId(completion):completion!==null))throw new ApiFailure(400);
      result=await workflow.prepare(form.get('sellerId')!,form.get('caseId')!,command,reason,completion,digest,deadline);
    } else {
      if(!isHandle(id))throw new ApiFailure(400);
      if(action==='discard'){if(!decisionIntents().cancel(id,handle))throw new ApiFailure(409);return NextResponse.redirect(config.origin+'/workspace',303);}
      if(action==='check')result=await workflow.check(id);
      else {if(form.get('confirm')!=='yes')throw new ApiFailure(400);result=await workflow.send(id,action==='retry');}
    }
    if(!result)throw new ApiFailure(404);return NextResponse.redirect(config.origin+'/decisions/'+result.id,303);
  } catch(error) {if(error instanceof ApiFailure&&[401,403].includes(error.status)){sessions().remove(handle);return NextResponse.redirect(config.origin+'/?notice=access',303);}return new NextResponse(error instanceof ApiFailure&&error.status===409?'The displayed selection changed. Return to the current case or known completion and review it again.':'Decision request unavailable. Return to the saved intent to check its original result.',
    {status:error instanceof ApiFailure&&[400,404,409].includes(error.status)?error.status:503,headers:{'cache-control':'no-store'}});}
}
