import { current } from '../../../lib/session.ts';
import { selection } from '../../../lib/workflow.ts';
import { csrf,isId } from '../../../lib/primitives.ts';
import { readSettings } from '../../../lib/config.ts';
import { actions,type Action } from '../../../lib/protocol.ts';
export const dynamic='force-dynamic';
export default async function Enrollment({params}:{params:Promise<{id:string}>}){const{id}=await params,{cookie,session}=await current(),settings=readSettings();if(!isId(id))return <p>Invalid known reference.</p>;
  const{c,f}=await selection(session,id);return <main><h1>Reviewer confirmation</h1><p>{f.targetAlias} — {f.scopeAlias}</p><p>Enrollment {id}</p><p>Generation {f.generation}; revision {f.revision}; state {c.state}; reconciliation {c.reconciliation}</p><p>Authority binding {f.authorityBindingDigest}</p><p>Capabilities: {f.capabilityCodes.join(', ')||'None'}</p>
  {c.actions.filter(x=>actions.includes(x.action as Action)&&!x.identityProofRequired).map(x=><form key={x.action} method="post" action="/action">
    {Object.entries({action:'prepare',id,command:x.action,generation:c.generation,revision:c.revision,digest:c.authorityBindingDigest,_csrf:csrf(settings.key,cookie,'prepare:'+id+':'+[x.action,c.generation,c.revision,c.authorityBindingDigest].join(':'))}).map(([name,value])=><input key={name} type="hidden" name={name} value={value}/>)}
    <label><input type="checkbox" name="selection" value="yes" required/> Select {x.action} for this exact reviewer and scope</label><button>Prepare {x.action}</button></form>)}
  {c.actions.some(x=>x.identityProofRequired)&&<p>Identity binding requires the independent identity-source workstream and is unavailable here.</p>}
  <a href="/workspace">Return to workspace</a></main>;}
