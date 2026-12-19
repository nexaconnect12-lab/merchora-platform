import { commandCurrent, commandPageError, actionCsrf, actionPath, intentStore } from '../../../../../lib/command-server.ts';
import { commandId, CommandFailure, compatible, reasonLabels, type DecisionContext, type Receipt } from '../../../../../lib/command-contracts.ts';
import { isHandle } from '../../../../../lib/security.ts';
import type { Intent } from '../../../../../lib/intent-store.ts';
export const dynamic = 'force-dynamic';
export default async function Result({ params, searchParams }: { params: Promise<{ sellerId: string; intentId: string }>; searchParams: Promise<Record<string, unknown>> }) {
  const { sellerId, intentId } = await params, { handle, workflow } = await commandCurrent();
  let value: Intent | null = null, context: DecisionContext | undefined, receipt: Receipt | undefined;
  try {
    if (!commandId(sellerId) || !isHandle(intentId) || Object.keys(await searchParams).length) throw new CommandFailure(404);
    context = await workflow.context(sellerId); value = intentStore().get(intentId, handle);
    if (!value || value.sellerId !== sellerId) throw new CommandFailure(404);
    if (value.caseId !== context.caseId) { intentStore().clearTarget(handle, sellerId); throw new CommandFailure(404); }
    if (value.phase === 'Recorded') { const checked = await workflow.check(intentId, sellerId); value = checked; receipt = checked?.phase === 'Recorded' ? checked.receipt : undefined; }
  } catch (error) { commandPageError(error, handle, sellerId); value = null; }
  const unknown = value && ['Uncertain', 'Sending'].includes(value.phase);
  const heading = !value ? 'Decision draft is unavailable.' : value.phase === 'Recorded' ? 'Recorded operation' : unknown ? 'Outcome not yet confirmed' : value.phase === 'Prepared' ? 'Confirm this decision' : 'Review this draft';
  const form = (action: string, title: string, confirmation = false, discard = false) => <form className="decision-form" action={actionPath(sellerId, action)} method="post">
    <input type="hidden" name="_csrf" value={actionCsrf(handle, sellerId, action, intentId)}/><input type="hidden" name="_intent" value={intentId}/>
    {confirmation && <label className="confirmation"><input type="checkbox" name="_confirm" value={discard ? 'discard' : 'confirm'} required/>{discard ? 'Discard only this local draft. A submitted decision may still be recorded.' : 'I have reviewed this exact action, reason and revision.'}</label>}
    <button className={action === 'cancel' ? 'secondary' : ''}>{title}</button></form>;
  return <main><a href={'/reviews/' + sellerId + '/decision'}>← Decision options</a><h1>{heading}</h1>
    {!value ? <p>Its session, access or lifetime may have ended. Review current information before proceeding.</p> : <section className="detail">
      <p className="note">Isolated fixture workflow. This does not publish a store.</p>
      <p>Operation reference: <span className="reference">{value.operationId}</span></p>
      <dl><div><dt>Seller reference</dt><dd>{value.sellerId}</dd></div><div><dt>Case reference</dt><dd>{value.caseId}</dd></div></dl>
      {value.kind === 'decision' && <dl><div><dt>Prepared action</dt><dd>{value.command}</dd></div><div><dt>Selected reason</dt><dd>{reasonLabels[value.command]}</dd></div>
        <div><dt>Expected revision</dt><dd>{value.expectedRevision}</dd></div><div><dt>Prepared status</dt><dd>{value.status}</dd></div></dl>}
      {context && <p>Current status: <strong>{context.status}</strong> · Revision <strong>{context.revision}</strong></p>}
      {receipt && <section aria-label="Recorded receipt"><p>Recorded revision: <strong>{receipt.revision}</strong></p><p>Event reference: <span className="reference">{receipt.eventId}</span></p><p>Recorded at: {receipt.decidedAt}</p>
        <p>This receipt describes the original operation. Current status is shown separately.</p></section>}
      {unknown && <p role="status">The request may already have been recorded. Check its recorded result before retrying. A missing receipt does not prove that nothing happened. Resolve this operation before preparing another decision for this case.</p>}
      {value.note === 'not-visible' && <p role="status">No receipt is visible now. Keep this operation reference and check again; do not repeat it with a new reference.</p>}
      {value.note === 'unavailable' && <p role="status">The service was unavailable or the response could not be confirmed.</p>}
      {value.phase === 'Conflict' && <p role="status">The case or available action changed. Compare this draft with current information, then explicitly discard it before preparing another decision.</p>}
      {value.phase === 'Denied' && <p role="status">This submission was denied. Review current information and explicitly discard this draft before preparing another decision.</p>}
      {value.kind === 'decision' && value.phase === 'Prepared' && form('confirm', 'Confirm decision', true)}
      {value.kind === 'decision' && unknown && form('check', 'Check recorded result')}
      {value.kind === 'decision' && value.phase === 'Uncertain' && context && compatible(context, value) && form('retry', 'Retry same decision', true)}
      {value.phase !== 'Sending' && value.phase !== 'Recorded' && form('cancel', 'Discard local draft', true, true)}
    </section>}
  </main>;
}
