import { randomBytes,randomUUID } from 'node:crypto';
import { api,broker,rpc,Failure,type Session } from './transport.ts';
import { canConfirm,needsMfa,sameBinding,type Action,type Confirmation,type Context,type Intent,type Stored,type Receipt } from './protocol.ts';
export async function selection(session:Session,id:string){const c=await api(session,id,'context') as Context,f=await api(session,id,'confirmation') as Confirmation;
  if(!sameBinding(c,f))throw new Failure(409);return{c,f};}
export async function prepare(cookie:string,session:Session,id:string,action:Action,expected:{generation:string;revision:string;digest:string}){
  const{c,f}=await selection(session,id);if(c.generation!==expected.generation||c.revision!==expected.revision||c.authorityBindingDigest!==expected.digest||!c.actions.some(x=>x.action===action&&!x.identityProofRequired))throw new Failure(409);
  const intent:Intent={command:{contractVersion:'2',operationId:randomUUID(),generation:c.generation,expectedRevision:c.revision,authorityBindingDigest:c.authorityBindingDigest,action,reasonCode:'fixture_lifecycle',identityAttestationRef:null,mfaAttestationRef:needsMfa(action)?randomBytes(32).toString('base64url'):null},confirmation:f,state:'Prepared'};
  const handle=randomBytes(32).toString('base64url');await rpc('intent-create',cookie,{id:handle,data:intent});return handle;
}
// The placeholder is never a ready proof. Readiness is persisted only after the private broker derives it.
export async function act(cookie:string,session:Session,id:string,stored:Stored,action:string):Promise<Receipt|undefined>{
  const current=stored.data;
  const put=async(data:Intent)=>{stored=await rpc('intent-put',cookie,{id,version:stored.version,data}) as Stored;return stored.data;};
  const original=async()=>{try{const r=await api(session,current.confirmation.enrollmentId,'receipt',current) as Receipt;await put({...current,state:'Complete',receipt:r,notice:undefined});return r;}catch(e){if(e instanceof Failure&&e.status===404){await put({...current,notice:'ReceiptNotVisible'});return undefined;}throw e;}};
  if(action==='check')return await original();
  if(action==='cancel'){
    if(['Sending','Unknown'].includes(current.state)){const r=await original();if(r)return r;throw new Failure(409);}
    if(current.challenge)throw new Failure(409); // Candidate consent is withdrawn at the broker, never silently by another surface.
    await put({...current,state:'Cancelled'});return;
  }
  if(['Complete','Cancelled'].includes(current.state))throw new Failure(409);
  // A possibly sent command must be resolved against its original operation before any proof/retry action.
  if(['Sending','Unknown','Conflict'].includes(current.state)){const r=await original();if(r)return r;}
  if(action==='proof'){
    if(!needsMfa(current.command.action)||current.challenge||!['Prepared','Ready'].includes(current.state))throw new Failure(409);
    await put({...current,state:'ProofPending'}); // Claim before creating any challenge; uncertainty never repeats automatically.
    const challenge=await broker(session,current);await put({...current,state:'ProofPending',challenge});return;
  }
  if(action==='derive'||action==='replace'){
    if(!needsMfa(current.command.action)||!current.challenge||!['ProofPending','Ready','Unknown','Conflict','Sending'].includes(current.state))throw new Failure(409);
    const reference=await broker(session,current,current.challenge,action==='replace');
    await put({...current,state:'Ready',command:{...current.command,mfaAttestationRef:reference}});return;
  }
  if(action!=='confirm'&&action!=='retry')throw new Failure(400);
  if(action==='confirm'&&!canConfirm(current)||action==='retry'&&!['Sending','Unknown','Conflict'].includes(current.state))throw new Failure(409);
  if(needsMfa(current.command.action)&&current.state!=='Ready'&&action!=='retry')throw new Failure(409);
  const{c,f}=await selection(session,current.confirmation.enrollmentId);
  if(!sameBinding(c,current.confirmation)||JSON.stringify(f)!==JSON.stringify(current.confirmation)||!c.actions.some(x=>x.action===current.command.action)){
    await put({...current,state:'Conflict'});return;
  }
  await put({...current,state:'Sending'});
  let result:Receipt;
  try{result=await api(session,current.confirmation.enrollmentId,'transition',current) as Receipt;}
  catch(e){if(e instanceof Failure&&[401,403].includes(e.status))throw e;
    await put({...current,state:e instanceof Failure&&e.status===409?'Conflict':'Unknown'});return;}
  try{await put({...current,state:'Complete',receipt:result});}
  catch(e){if(!(e instanceof Failure)||![401,403].includes(e.status))throw e;
    // A self-denial may end this session in the command transaction. Only this confirmed POST can show the returned original receipt.
    return result;}
  return result;
}
