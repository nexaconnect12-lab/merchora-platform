import { current, settings } from '../../lib/server.ts';
import { csrf } from '../../lib/security.ts';
import { intents } from '../../lib/completion-server.ts';
import { decisionIntents } from '../../lib/decision-server.ts';
export const dynamic = 'force-dynamic';
export default async function Workspace({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const { handle } = await current(), config = settings(), query = await searchParams;
  return <main><div className="toolbar"><div><p className="eyebrow">KNOWN REFERENCES</p><h1>Your review workspace</h1></div><form action="/auth/logout" method="post"><input type="hidden" name="_csrf" value={csrf(config.key, handle, '/auth/logout')}/><button className="secondary">Sign out</button></form></div>
    <p className="lead">Choose a reference to inspect. Access is checked each time you open it.</p>{query.invalid && <p role="alert">Enter valid reference identifiers and try again.</p>}
    {config.completions && <section className="card"><h2>Saved completion intents</h2><p>Opening a saved intent never submits it. Intents expire with this session or after five minutes.</p><ul>{intents().list(handle).map((x,i)=><li key={x.id}><a href={'/completions/'+x.id}>Saved completion {i+1} ({x.phase.toLowerCase()})</a></li>)}</ul></section>}
    {config.decisions && <section className="card"><h2>Saved decision intents</h2><p>Open a known completion reference below to select it for approval. Opening or reloading an intent never submits it.</p><ul>{decisionIntents().list(handle).map((x,i)=><li key={x.id}><a href={'/decisions/'+x.id}>Saved decision {i+1} ({x.phase.toLowerCase()})</a></li>)}</ul></section>}
    <div className="lookup-grid">{(['review','completion','receipt'] as const).map(kind => <section className="card" key={kind}><h2>{kind === 'review' ? 'Current case' : kind === 'completion' ? 'Known completion' : 'Recorded result'}</h2>
      <p>{kind === 'review' ? 'Inspect the current case and its review inputs.' : kind === 'completion' ? 'Check the current state of a supplied completion.' : 'Read the original result for your operation reference.'}</p>
      <form action="/inspect" method="post" autoComplete="off"><input type="hidden" name="_csrf" value={csrf(config.key, handle, 'inspect:'+kind)}/><input type="hidden" name="kind" value={kind}/>
        <label>Seller reference<input name="sellerId" required maxLength={36} placeholder="xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx" spellCheck={false}/></label>
        <label>Case reference<input name="caseId" required maxLength={36} spellCheck={false}/></label>{kind !== 'review' && <label>{kind === 'completion' ? 'Completion reference' : 'Operation reference'}<input name="reference" required maxLength={36} spellCheck={false}/></label>}
        <button>{kind === 'review' ? 'Open case' : kind === 'completion' ? 'Inspect completion' : 'Check recorded result'}</button></form></section>)}</div>
    <p className="note">A recorded result confirms an earlier database record. Current eligibility is shown separately.</p></main>;
}
