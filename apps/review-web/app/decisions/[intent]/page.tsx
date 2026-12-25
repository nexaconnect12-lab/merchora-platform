import {notFound} from 'next/navigation';
import {decisionCurrent,decisionSettings,decisionIntents} from '../../../lib/decision-server.ts';
import {csrf,isHandle} from '../../../lib/security.ts';
import {apiRead,readFailure} from '../../../lib/server.ts';
import {ApiFailure} from '../../../lib/api.ts';
export const dynamic='force-dynamic';
export default async function DecisionIntent({params,searchParams}:{params:Promise<{intent:string}>;searchParams:Promise<Record<string,unknown>>}) {
  const {handle,session}=await decisionCurrent(),{intent:id}=await params;if(!isHandle(id)||Object.keys(await searchParams).length)notFound();
  const value=decisionIntents().get(id,handle);if(!value)notFound();const config=decisionSettings();
  try {try {await apiRead({kind:'receipt',seller:value.sellerId,caseId:value.caseId,reference:value.operationId},session);}
    catch(error){if(!(error instanceof ApiFailure)||error.status!==404)throw error;await apiRead({kind:'review',seller:value.sellerId,caseId:value.caseId},session);}
  } catch(error){readFailure(error,handle);return <main><h1>Decision information unavailable</h1><p>The saved intent has not been submitted again. Current authority and target access must be checked before showing it.</p><a href="/workspace">Return to references</a></main>;}
  const action=(name:string,label:string,confirm=false)=><form action="/decisions/action" method="post"><input type="hidden" name="_csrf" value={csrf(config.key,handle,'decision:'+name+':'+id)}/><input type="hidden" name="action" value={name}/><input type="hidden" name="intent" value={id}/>{confirm&&<label><input type="checkbox" name="confirm" value="yes" required/> I confirm this exact synthetic decision, selected completion and original bindings.</label>}<button>{label}</button></form>;
  return <main><a href={`/cases/${value.sellerId}/${value.caseId}`}>← Current case</a><section className="card"><h1>Decision {value.phase.toLowerCase()}</h1><p>This is a disposable synthetic decision. Stores remain unpublished. An unresolved decision for this case keeps its original selection until explicitly discarded.</p><dl>
    <dt>Command</dt><dd>{value.command}</dd><dt>Reason</dt><dd>{value.reasonCode}</dd><dt>Original status</dt><dd>{value.status}</dd><dt>Original seller revision</dt><dd>{value.binding.sellerRevision}</dd><dt>Original input revision</dt><dd>{value.binding.inputRevision}</dd>
    <dt>Selected completion</dt><dd data-testid="selected-completion">{value.completionId??'None required'}</dd><dt>Policy / version / selection</dt><dd>{value.binding.policyId} / {value.binding.policyVersion} / {value.binding.selectionRevision}</dd>
    <dt>Policy digest</dt><dd className="reference">{value.binding.policyDigest}</dd><dt>Bundle digest</dt><dd className="reference">{value.binding.bundleDigest}</dd><dt>Original operation</dt><dd>{value.operationId}</dd></dl>
    {value.completionId&&<a href={`/cases/${value.sellerId}/${value.caseId}/completions/${value.completionId}`}>Compare the selected completion now</a>}
    {value.receipt&&<p role="status">Original decision recorded at {value.receipt.receipt.decidedAt}, revision {value.receipt.receipt.revision}. This does not describe current eligibility.</p>}
    {value.phase==='Prepared'&&action('confirm','Confirm decision',true)}
    {value.phase==='Sending'&&<p role="status">Submission in progress. Reload after the lease expires to recover; reload never submits.</p>}
    {value.phase==='Uncertain'&&<><p role="status">The original result is uncertain. A missing receipt does not prove failure. Check its receipt or explicitly retry these identical facts. Current values never replace this intent.</p>{action('retry','Retry identical decision',true)}</>}
    {value.phase==='Conflict'&&<p role="status">Current eligibility or bindings conflict. Compare the original selection with the current case, check the original receipt, or explicitly discard before preparing another decision.</p>}
    {value.phase==='Denied'&&<p role="status">The submission was denied. Check the original result or discard this saved intent before a new preparation.</p>}
    {value.phase!=='Sending'&&<>{action('check','Check original decision receipt')}{action('discard','Discard saved decision')}</>}
    {value.note==='not-visible'&&<p role="status">No original decision receipt is currently visible. The saved selection remains unchanged.</p>}
  </section></main>;
}
