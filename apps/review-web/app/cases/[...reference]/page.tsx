import { notFound } from 'next/navigation';
import { apiRead, current, readFailure, settings } from '../../../lib/server.ts';
import { csrf, apiPath, type Target } from '../../../lib/security.ts';
import type { Context, Completion, Receipt, DecisionReceipt } from '../../../lib/protocol.ts';
import { DecisionPreparation } from '../../decision-preparation.tsx';
import { contextDigest } from '../../../lib/completion-workflow.ts';
export const dynamic = 'force-dynamic';
export default async function Inspection({ params, searchParams }: { params: Promise<{ reference: string[] }>; searchParams: Promise<Record<string, unknown>> }) {
  const { handle, session } = await current(), { reference: segments } = await params, query = await searchParams;
  if (Object.keys(query).length || ![2,4].includes(segments.length) || segments.length === 4 && !['completions','operations'].includes(segments[2])) notFound();
  const target: Target = { seller: segments[0], caseId: segments[1], kind: segments.length === 2 ? 'review' : segments[2] === 'completions' ? 'completion' : 'receipt', ...(segments.length === 4 ? { reference: segments[3] } : {}) };
  try { apiPath(target); } catch { notFound(); }
  let value: Context | Completion | Receipt | DecisionReceipt | undefined;
  try { value = await apiRead(target, session); } catch (error) { readFailure(error, handle); }
  return <main><div className="toolbar"><a href="/workspace">← References</a><form action="/auth/logout" method="post"><input type="hidden" name="_csrf" value={csrf(settings().key, handle, '/auth/logout')}/><button className="secondary">Sign out</button></form></div>
    <p className="eyebrow">{target.kind === 'receipt' ? 'RECORDED RESULT' : target.kind === 'completion' ? 'KNOWN COMPLETION' : 'CURRENT CASE'}</p>
    {!value ? <section className="card"><h1>Review data unavailable</h1><p role="status">This reference cannot be inspected right now. Return to your references or reload to check again.</p></section> : 'kind' in value && value.kind==='Decision' ? <section className="card"><h1>Decision recorded</h1><p>This confirms the original decision record. Current state and eligibility are separate.</p><dl><dt>Original decision revision</dt><dd data-testid="decision-revision">{value.receipt.revision}</dd><dt>Decided at</dt><dd>{value.receipt.decidedAt}</dd></dl></section> : 'receipt' in value ? <section className="card"><h1>Completion recorded</h1><p>This confirms the original database record. It does not describe current completion eligibility or business verification.</p><dl>
      <dt>Original input revision</dt><dd data-testid="original-revision">{value.receipt.inputRevision}</dd><dt>Recorded at</dt><dd>{value.receipt.recordedAt}</dd><dt>Completion reference</dt><dd>{value.receipt.completionId}</dd></dl></section> : <>
      <section className="card"><h1>{'state' in value ? 'Completion '+value.state.toLowerCase() : 'Business review'}</h1><p className="status">{'state' in value ? value.state : value.status}</p>
        <dl><dt>Current seller revision</dt><dd>{value.binding.sellerRevision}</dd><dt>Current input revision</dt><dd data-testid="current-revision">{value.binding.inputRevision}</dd><dt>Policy version</dt><dd>{value.binding.policyVersion}</dd></dl></section>
      <details className="card"><summary>Current binding values</summary><dl><dt>Policy reference</dt><dd>{value.binding.policyId}</dd><dt>Selection revision</dt><dd>{value.binding.selectionRevision}</dd><dt>Policy digest</dt><dd className="reference">{value.binding.policyDigest}</dd><dt>Bundle digest</dt><dd className="reference">{value.binding.bundleDigest}</dd></dl></details>
      {'criteria' in value && <section className="card"><h2>Review input references</h2><p>These are code-only fixture references. They do not replace the evidence and approved criteria needed for an informed review.</p><table><thead><tr><th>Criterion</th><th>Evidence reference</th><th>Supported finding</th></tr></thead><tbody>{value.criteria.map(item => <tr key={item.criterionCode}><td>{item.criterionCode}</td><td className="reference">{item.evidenceRef}</td><td>{item.allowedOutcomes.join(', ')}</td></tr>)}</tbody></table></section>}
      {'criteria' in value && settings().completions && session.canComplete && value.status==='PendingVerification' && value.criteria.every(x=>x.criterionCode.startsWith('fixture_')) && <section className="card"><h2>Prepare synthetic completion</h2><p>Select each synthetic finding, then review the exact saved bindings before a separate confirmation.</p><form action="/completions/action" method="post">
        <input type="hidden" name="action" value="prepare"/><input type="hidden" name="sellerId" value={value.sellerId}/><input type="hidden" name="caseId" value={value.caseId}/><input type="hidden" name="digest" value={contextDigest(value)}/><input type="hidden" name="_csrf" value={csrf(settings().key,handle,'completion:prepare:'+contextDigest(value))}/>
        {value.criteria.map(x=><label key={x.criterionCode}><input type="checkbox" name={'finding_'+x.criterionCode} value={x.evidenceRef} required/>{x.criterionCode}: Satisfied ({x.evidenceRef})</label>)}<button>Prepare completion</button>
      </form></section>}
      {'state' in value && <section className="card"><h2>Current eligibility</h2><p>{value.state === 'Effective' ? 'This completion matches the current review inputs and authority checks.' : 'This completion is not currently effective. Keep the recorded result separate from current eligibility.'}</p></section>}
      <DecisionPreparation value={value} handle={handle} session={session}/>
    </>}
    <details className="card"><summary>Reference identifiers</summary><dl><dt>Seller</dt><dd>{target.seller}</dd><dt>Case</dt><dd>{target.caseId}</dd>{target.reference && <><dt>{target.kind === 'receipt' ? 'Operation' : 'Completion'}</dt><dd>{target.reference}</dd></>}</dl></details>
  </main>;
}
