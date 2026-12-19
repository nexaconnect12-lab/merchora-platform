import { current } from '../../../lib/session.ts';
import { rpc } from '../../../lib/transport.ts';
import { csrf,isHandle } from '../../../lib/primitives.ts';
import { readSettings } from '../../../lib/config.ts';
import { needsMfa,canConfirm,type Stored } from '../../../lib/protocol.ts';
export const dynamic='force-dynamic';
export default async function Preview({params}:{params:Promise<{id:string}>}){const{id}=await params,{cookie}=await current(),c=readSettings();if(!isHandle(id))return <p>Invalid intent reference.</p>;
  const{data:i}=await rpc('intent-get',cookie,{id}) as Stored,f=i.confirmation;
  const form=(action:string,label:string,confirm=false)=><form key={action} method="post" action="/action"><input type="hidden" name="action" value={action}/><input type="hidden" name="id" value={id}/><input type="hidden" name="_csrf" value={csrf(c.key,cookie,action+':'+id)}/>
    {confirm&&<label><input type="checkbox" name="confirm" value="yes" required/> I confirm {i.command.action} for this exact selection and original operation</label>}<button>{label}</button></form>;
  return <main><h1>Lifecycle {i.state.toLowerCase()}</h1><p>{f.targetAlias} — {f.scopeAlias}</p><p>Enrollment {f.enrollmentId}</p><p>Generation {f.generation}; expected revision {f.revision}</p><p>Authority binding {f.authorityBindingDigest}</p><p>Capabilities: {f.capabilityCodes.join(', ')||'None'}</p><p>Action {i.command.action}; reason {i.command.reasonCode}</p><p>Original operation {i.command.operationId}</p>
    <p>Reloading this page does not acquire proof or send a transition. Candidate consent and MFA record proof only.</p>
    {i.notice==='ReceiptNotVisible'&&<p>No original receipt is currently visible. This does not establish noncommit.</p>}
    {i.receipt&&<p>Recorded event {i.receipt.receipt.eventId}; revision {i.receipt.receipt.revision}; time {i.receipt.receipt.recordedAt}</p>}
    {!['Complete','Cancelled'].includes(i.state)&&<>
      {needsMfa(i.command.action)&&!i.challenge&&['Prepared','Ready'].includes(i.state)&&form('proof','Request candidate MFA')}
      {i.challenge&&<><a href={c.candidate+'/candidate/challenges/'+i.challenge} target="_blank" rel="noreferrer">Open candidate consent and MFA</a><p>The candidate may withdraw consent at that page. Return here after completing MFA.</p>{form('derive','Acquire candidate proof')}{form('replace','Replace candidate proof')}</>}
      {canConfirm(i)&&form('confirm','Confirm transition',true)}
      {['Sending','Unknown','Conflict'].includes(i.state)&&<><p>The original operation may have committed. A missing receipt does not establish noncommit. Recovery checks its receipt before an explicit exact retry.</p>{form('retry','Retry original operation',true)}</>}
    </>}
    {form('check','Check original receipt')}
    {!i.challenge&&!['Complete','Cancelled','Unknown','Sending'].includes(i.state)&&form('cancel','Cancel intent')}
    <a href={'/enrollments/'+f.enrollmentId}>Inspect current reviewer values</a></main>;}
