import {apiRead,readFailure,settings} from '../lib/server.ts';
import {csrf} from '../lib/security.ts';
import {prepareAction,selectionDigest,sameBinding,type Selection} from '../lib/decision-contracts.ts';
import type {Context,Completion} from '../lib/protocol.ts';
import type {ReviewSession} from '../lib/store.ts';
export async function DecisionPreparation({value,handle,session}:{value:Context|Completion;handle:string;session:ReviewSession}) {
  const config=settings();if(!config.decisions||!session.decisionCommands?.length)return null;
  let selection:Selection;
  try {selection='state' in value?{context:await apiRead({kind:'review',seller:value.sellerId,caseId:value.caseId},session) as Context,completion:value}:{context:value,completion:null};}
  catch(error){readFailure(error,handle);return <p role="status">Decision selection is unavailable.</p>;}
  const c=selection.context;if(!c.criteria.every(x=>x.criterionCode.startsWith('fixture_')))return null;
  if(selection.completion&&(selection.completion.state!=='Effective'||c.status!=='PendingVerification'||!sameBinding(c.binding,selection.completion.binding)))return null;
  const options=value.decisionOptions.filter(x=>session.decisionCommands!.includes(x.command)&&(selection.completion?x.command==='Approve':x.command!=='Approve'));
  if(!options.length)return null;const digest=selectionDigest(selection);
  return <section className="card"><h2>Prepare a synthetic decision</h2><p>Review the current case and select the exact command and reason below. Preparation saves a preview; a separate confirmation submits it.</p>
    {selection.completion&&<p>Approval uses only this known completion: <strong>{selection.completion.completionId}</strong>. No latest completion is selected automatically.</p>}
    {options.flatMap(option=>option.reasonCodes.filter(x=>x.startsWith('fixture_')).map(reason=><form key={option.command+':'+reason} action="/decisions/action" method="post">
      <input type="hidden" name="action" value="prepare"/><input type="hidden" name="sellerId" value={c.sellerId}/><input type="hidden" name="caseId" value={c.caseId}/><input type="hidden" name="digest" value={digest}/><input type="hidden" name="command" value={option.command}/><input type="hidden" name="reasonCode" value={reason}/><input type="hidden" name="completionId" value={selection.completion?.completionId??''}/>
      <input type="hidden" name="_csrf" value={csrf(config.key,handle,prepareAction(digest,option.command,reason,selection.completion?.completionId??null))}/>
      <label><input type="checkbox" name="selection" value="yes" required/> Select {option.command} / {reason}{selection.completion?' using this known completion':''}</label><button>Prepare {option.command}</button>
    </form>))}
  </section>;
}
