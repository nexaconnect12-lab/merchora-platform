import { commandCurrent, commandPageError, actionCsrf, actionPath } from '../../../../lib/command-server.ts';
import { commandId, CommandFailure, reasonLabels, type DecisionContext } from '../../../../lib/command-contracts.ts';
export const dynamic = 'force-dynamic';
export default async function Options({ params, searchParams }: { params: Promise<{ sellerId: string }>; searchParams: Promise<Record<string, unknown>> }) {
  const { sellerId } = await params, { handle, workflow } = await commandCurrent(); let context: DecisionContext | undefined;
  try { if (!commandId(sellerId) || Object.keys(await searchParams).length) throw new CommandFailure(404); context = await workflow.context(sellerId); }
  catch (error) { commandPageError(error, handle, sellerId); }
  return <main><a href="/reviews">← Review queue</a><h1>Decision options</h1>
    {!context ? <section className="empty"><h2>Decision information is unavailable.</h2><p>Return to the case and try again later.</p></section> : <section className="detail">
      <p className="note">Isolated fixture workflow. These reasons test the software and are not a real review policy. Stores remain unpublished.</p>
      <p>Current status: <strong>{context.status}</strong> · Revision <strong>{context.revision}</strong></p>
      <dl><div><dt>Seller reference</dt><dd>{context.sellerId}</dd></div><div><dt>Case reference</dt><dd>{context.caseId}</dd></div></dl>
      {context.actions.length === 0 && <p>No decision action is available.</p>}
      {context.actions.map(action => <form className="decision-form" key={action.command} action={actionPath(sellerId, 'prepare')} method="post">
        <input type="hidden" name="_csrf" value={actionCsrf(handle, sellerId, 'prepare')}/><input type="hidden" name="command" value={action.command}/>
        <label htmlFor={'reason-' + action.command}>Reason for {action.command.toLowerCase()}</label><select id={'reason-' + action.command} name="reasonCode" required defaultValue=""><option value="" disabled>Select a reason</option>
          {action.reasonCodes.map(code => <option key={code} value={code}>{reasonLabels[action.command]}</option>)}</select><button>Prepare {action.command.toLowerCase()}</button>
      </form>)}
      <section className="decision-form"><h2>Check a recorded operation</h2><p>Use a known reference from an earlier submission. This only reads a receipt.</p>
        <form action={'/reviews/' + sellerId + '/recorded-result'} method="post"><input type="hidden" name="_csrf" value={actionCsrf(handle, sellerId, 'recorded-result')}/>
          <label>Operation reference<input name="operationId" required maxLength={36} autoComplete="off"/></label><button className="secondary">Find recorded result</button></form></section>
    </section>}
  </main>;
}
