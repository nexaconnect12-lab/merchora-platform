import { notFound } from 'next/navigation';
import { completionCurrent, completionSettings, intents } from '../../../lib/completion-server.ts';
import { csrf, isHandle } from '../../../lib/security.ts';
import { apiRead, readFailure } from '../../../lib/server.ts';
import { ApiFailure } from '../../../lib/api.ts';
export const dynamic='force-dynamic';
export default async function CompletionIntent({params,searchParams}:{params:Promise<{intent:string}>;searchParams:Promise<Record<string,unknown>>}) {
  const {handle,session}=await completionCurrent(),{intent:id}=await params;if(!isHandle(id)||Object.keys(await searchParams).length) notFound();
  const value=intents().get(id,handle);if(!value) notFound();const config=completionSettings();
  try { try { await apiRead({kind:'receipt',seller:value.sellerId,caseId:value.caseId,reference:value.operationId},session); }
    catch(error) { if(!(error instanceof ApiFailure)||error.status!==404) throw error; await apiRead({kind:'review',seller:value.sellerId,caseId:value.caseId},session); }
  } catch(error) {readFailure(error,handle);return <main><h1>Completion information unavailable</h1><p>The saved intent has not been resubmitted. Current authority and target visibility must be checked before showing its details.</p><a href="/workspace">Return to references</a></main>;}
  const action=(name:string,label:string,confirm=false)=><form action="/completions/action" method="post"><input type="hidden" name="_csrf" value={csrf(config.key,handle,'completion:'+name+':'+id)}/><input type="hidden" name="action" value={name}/><input type="hidden" name="intent" value={id}/>{confirm&&<label><input type="checkbox" name="confirm" value="yes" required/> I confirm these exact synthetic findings and bindings.</label>}<button>{label}</button></form>;
  return <main><a href={`/cases/${value.sellerId}/${value.caseId}`}>← Current case</a><section className="card"><h1>Completion {value.phase.toLowerCase()}</h1><p>This disposable synthetic completion does not verify a business or publish a store.</p>
    <dl><dt>Original seller revision</dt><dd>{value.binding.sellerRevision}</dd><dt>Original input revision</dt><dd>{value.binding.inputRevision}</dd><dt>Policy reference / version / selection</dt><dd>{value.binding.policyId} / {value.binding.policyVersion} / {value.binding.selectionRevision}</dd><dt>Policy digest</dt><dd className="reference">{value.binding.policyDigest}</dd><dt>Bundle digest</dt><dd className="reference">{value.binding.bundleDigest}</dd><dt>Operation</dt><dd>{value.operationId}</dd><dt>Completion</dt><dd>{value.completionId}</dd></dl>
    <ul>{value.findings.map(x=><li key={x.criterionCode}>{x.criterionCode}: {x.outcome} — {x.evidenceRef}</li>)}</ul>
    {value.receipt&&<p role="status">Original result recorded at {value.receipt.receipt.recordedAt}, input revision {value.receipt.receipt.inputRevision}. Current eligibility is separate.</p>}
    {value.receipt&&<a href={`/cases/${value.sellerId}/${value.caseId}/completions/${value.completionId}`}>Inspect current completion eligibility</a>}
    {value.phase==='Prepared'&&action('confirm','Confirm completion',true)}
    {value.phase==='Sending'&&<p role="status">Submission in progress. Reload after the lease expires to recover; reloading never submits.</p>}
    {value.phase==='Uncertain'&&<><p role="status">The result is uncertain. A missing receipt does not prove the submission failed. Check the original receipt or explicitly retry these same facts. Current values never replace this intent.</p>{action('retry','Retry identical completion',true)}</>}
    {value.phase==='Conflict'&&<p role="status">Current bindings conflict. Compare this saved intent with the current case, check its original receipt, or discard it before preparing new findings.</p>}
    {value.phase!=='Sending'&&<>{action('check','Check original receipt')}{action('discard','Discard saved intent')}</>}
    {value.note==='not-visible'&&<p role="status">No original receipt is currently visible. The saved bindings remain unchanged.</p>}
  </section></main>;
}
