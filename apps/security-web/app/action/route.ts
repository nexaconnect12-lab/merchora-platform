import { NextRequest,NextResponse } from 'next/server';
import { names,cookieOptions,readSettings,sameOrigin } from '../../lib/config.ts';
import { csrf,matches,isHandle,isId,readForm } from '../../lib/primitives.ts';
import { actions,type Action,type Stored } from '../../lib/protocol.ts';
import { load,rpc,Failure } from '../../lib/transport.ts';
import { act,prepare } from '../../lib/workflow.ts';
export async function POST(request:NextRequest){
  const c=readSettings(),cookie=request.cookies.get(names.session)?.value;
  try{
    if(!sameOrigin(request,c)||!isHandle(cookie))throw new Failure(403);
    const form=await readForm(request),action=form.get('action')??'',id=form.get('id')??'';
    const keys=action==='inspect'?['action','id','_csrf']:action==='inspect-receipt'?['action','id','operation','_csrf']:action==='prepare'?['action','id','_csrf','command','generation','revision','digest','selection']:['action','id','_csrf',...(['confirm','retry'].includes(action)?['confirm']:[])];
    if([...form.keys()].sort().join(',')!==keys.sort().join(','))throw new Failure(400);
    const command=form.get('command')??'',binding=action==='prepare'?':'+[command,form.get('generation'),form.get('revision'),form.get('digest')].join(':'):'';
    if(!matches(csrf(c.key,cookie,action+':'+(['inspect','inspect-receipt'].includes(action)?'':id)+binding),form.get('_csrf')??''))throw new Failure(403);
    const session=await load(cookie);
    if(action==='inspect'){if(!isId(id))throw new Failure(400);return NextResponse.redirect(c.origin+'/enrollments/'+id,303);}
    if(action==='inspect-receipt'){const operation=form.get('operation');if(!isId(id)||!isId(operation))throw new Failure(400);return NextResponse.redirect(c.origin+'/receipts/'+id+'/'+operation,303);}
    if(action==='prepare'){
      if(!isId(id)||!actions.includes(command as Action)||form.get('selection')!=='yes')throw new Failure(400);
      const handle=await prepare(cookie,session,id,command as Action,{generation:form.get('generation')!,revision:form.get('revision')!,digest:form.get('digest')!});
      return NextResponse.redirect(c.origin+'/intents/'+handle,303);
    }
    if(!isHandle(id)||!['confirm','retry','proof','derive','replace','check','cancel'].includes(action)||(['confirm','retry'].includes(action)&&form.get('confirm')!=='yes'))throw new Failure(400);
    const stored=await rpc('intent-get',cookie,{id}) as Stored;
    const result=await act(cookie,session,id,stored,action);
    if(result){try{await load(cookie);}catch(e){if(!(e instanceof Failure)||![401,403].includes(e.status))throw e;
      const r=NextResponse.json({message:'Transition recorded. This security session has ended.',receipt:result});r.cookies.set(names.session,'',cookieOptions(0));return r;}}
    return NextResponse.redirect(c.origin+'/intents/'+id,303);
  }catch(e){
    if(e instanceof Failure&&[401,403].includes(e.status)){const r=new NextResponse('Security access ended. Sign in again.',{status:403});r.cookies.set(names.session,'',cookieOptions(0));return r;}
    return new NextResponse(e instanceof Failure&&e.status===409?'The exact selection conflicted or the original result remains unresolved. Return to the intent and explicitly check its original receipt.':'Security operation unavailable. Return to the intent; no result is inferred.',{status:e instanceof Failure?[400,409].includes(e.status)?e.status:503:400});
  }
}
