import 'server-only';
import { createHmac } from 'node:crypto';
import { notFound } from 'next/navigation';
import { settings, current } from './server.ts';
import { sessions, activeSession, sessionDeadline, type ReviewSession } from './store.ts';
import { DecisionIntentStore } from './decision-intent-store.ts';
import { DecisionWorkflow } from './decision-workflow.ts';
import { decisionApi } from './decision-api.ts';
let instance:DecisionIntentStore|undefined;
export function decisionSettings() {const config=settings();if(!config.decisions) notFound();return config;}
export function decisionIntents() {const config=decisionSettings();sessions();return instance??=new DecisionIntentStore(config.database,createHmac('sha256',Buffer.from(config.key,'hex')).update('review-v2-decision-intents-v1').digest('hex'));}
export function decisionFor(handle:string,session:ReviewSession) {
  decisionSettings();return {handle,session,deadline:sessionDeadline(session),workflow:new DecisionWorkflow(decisionIntents(),decisionApi(settings(),session),handle,
    ()=>{const value=activeSession(handle);return !!value&&value.subject===session.subject&&value.issuer===session.issuer&&value.client===session.client;})};
}
export async function decisionCurrent() {decisionSettings();const {handle,session}=await current();return decisionFor(handle,session);}
