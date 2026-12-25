import 'server-only';
import { createHmac } from 'node:crypto';
import { notFound } from 'next/navigation';
import { settings, current } from './server.ts';
import { sessions, activeSession, sessionDeadline } from './store.ts';
import { IntentStore } from './intent-store.ts';
import { CompletionWorkflow } from './completion-workflow.ts';
import { completionApi } from './completion-api.ts';
let instance:IntentStore|undefined;
export function completionSettings() {const config=settings();if(!config.completions) notFound();return config;}
export function intents() {const config=completionSettings();sessions();return instance??=new IntentStore(config.database,createHmac('sha256',Buffer.from(config.key,'hex')).update('review-v2-completion-intents-v1').digest('hex'));}
export async function completionCurrent() {
  completionSettings();const {handle,session}=await current();return {handle,session,deadline:sessionDeadline(session),workflow:new CompletionWorkflow(intents(),completionApi(settings(),session),handle,
    ()=>{const value=activeSession(handle);return !!value&&value.subject===session.subject&&value.issuer===session.issuer&&value.client===session.client;})};
}
