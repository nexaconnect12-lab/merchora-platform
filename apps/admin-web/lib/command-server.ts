import 'server-only';
import { notFound, redirect } from 'next/navigation';
import { NextResponse, type NextRequest } from 'next/server';
import { settings, current } from './server.ts';
import { names, sameOrigin } from './config.ts';
import { sessions, activeSession, sessionDeadline, type AdminSession } from './store.ts';
import { IntentStore } from './intent-store.ts';
import { CommandWorkflow } from './command-workflow.ts';
import { commandApi } from './command-api.ts';
import { CommandFailure } from './command-contracts.ts';
import { csrf, isHandle, matches } from './security.ts';
let instance: IntentStore | undefined;
export function commandSettings() { const config = settings(); if (!config.commands) notFound(); return config; }
export function intentStore() { const config = commandSettings(); return instance ??= new IntentStore(config.database, config.key); }
export function sameLiveSession(handle: string, session: AdminSession) { const latest = activeSession(handle);
  return !!latest && latest.subject === session.subject && latest.issuer === session.issuer && latest.client === session.client; }
export async function commandCurrent() {
  commandSettings(); const { handle, session } = await current();
  return { handle, session, deadline: sessionDeadline(session), workflow: new CommandWorkflow(intentStore(), commandApi(settings().api, session.accessToken), handle,
    () => sameLiveSession(handle, session)) };
}
export function actionPath(seller: string, action: string) { return '/reviews/' + seller + (action === 'recorded-result' ? '/recorded-result' : '/decisions/' + action); }
export function actionCsrf(owner: string, seller: string, action: string, intent = '') { return csrf(settings().key, owner, actionPath(seller, action) + '\0' + intent); }
export class FormFailure extends Error { constructor() { super('Request denied.'); } }
export async function commandForm(request: NextRequest, owner: string, seller: string, action: string, fields: string[], needsIntent = false) {
  if (!sameOrigin(request, settings()) || request.nextUrl.pathname !== actionPath(seller, action) || request.nextUrl.search || request.headers.get('content-type')?.split(';')[0].trim() !== 'application/x-www-form-urlencoded') throw new FormFailure();
  const reader = request.body?.getReader(); if (!reader) throw new FormFailure();
  const chunks: Uint8Array[] = []; let size = 0;
  try { for (;;) { const part = await reader.read(); if (part.done) break; size += part.value.length; if (size > 4096) { await reader.cancel(); throw new FormFailure(); } chunks.push(part.value); } } finally { reader.releaseLock(); }
  let form: URLSearchParams; try { form = new URLSearchParams(new TextDecoder('utf-8', { fatal: true }).decode(Buffer.concat(chunks))); } catch { throw new FormFailure(); }
  const expected = ['_csrf', ...fields].sort(); if ([...form.keys()].sort().join(',') !== expected.join(',')) throw new FormFailure();
  const intent = needsIntent ? form.get('_intent') ?? '' : ''; if (needsIntent && !isHandle(intent)) throw new FormFailure();
  if (!matches(actionCsrf(owner, seller, action, intent), form.get('_csrf') ?? undefined)) throw new FormFailure();
  return form;
}
export function commandError(error: unknown, owner?: string, seller?: string) {
  if (error instanceof FormFailure) return new NextResponse('Request denied.', { status: 403, headers: { 'cache-control': 'no-store' } });
  const status = error instanceof CommandFailure ? error.status : 0;
  if ([401, 403].includes(status)) { if (owner) sessions().remove(owner); return NextResponse.redirect(new URL('/?notice=access', settings().origin), 303); }
  return new NextResponse(status === 404 ? 'Decision information is unavailable.' : 'The decision request could not be completed. Return to the case to review its status.',
    { status: status === 404 ? 404 : status === 400 ? 400 : 503, headers: { 'cache-control': 'no-store' } });
}
export function commandPageError(error: unknown, owner: string, seller: string) {
  if (error instanceof CommandFailure && [401, 403].includes(error.status)) { sessions().remove(owner); redirect('/?notice=access'); }
}
export function postSession(request: NextRequest) {
  const handle = request.cookies.get(names.session)?.value;
  const session = activeSession(handle); if (!session || !handle) throw new CommandFailure(401); return { handle, session };
}
