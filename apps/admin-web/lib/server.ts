import 'server-only';
import * as oidc from 'openid-client';
import { cookies } from 'next/headers';
import { redirect } from 'next/navigation';
import { readSettings, names } from './config.ts';
import { sessions, activeSession, type AdminSession } from './store.ts';
import { allowedApi, boundedJson, isId } from './security.ts';
import { tokenVerifier } from './tokens.ts';

export const settings = readSettings;
export const safeIdentityFetch: typeof fetch = async (input, init) => {
  const config = settings(), url = new URL(typeof input === 'string' || input instanceof URL ? input : input.url);
  const allowed = ['/.well-known/openid-configuration', '/protocol/openid-connect/token', '/protocol/openid-connect/certs', '/protocol/openid-connect/logout'];
  if (!allowed.some(path => url.href === config.issuer + path)) throw Error('Identity request denied.');
  const response = await fetch(input, { ...init, redirect: 'error', signal: AbortSignal.timeout(5000) });
  const value = await boundedJson(response);
  return new Response(JSON.stringify(value), { status: response.status, headers: { 'content-type': 'application/json' } });
};
let provider: Promise<oidc.Configuration> | undefined;
let verifier: ReturnType<typeof tokenVerifier> | undefined;
export function identityProvider() {
  const config = settings();
  return provider ??= oidc.discovery(new URL(config.issuer), config.clientId, config.clientSecret, undefined,
    { execute: [oidc.enableNonRepudiationChecks], [oidc.customFetch]: (url, options) => safeIdentityFetch(url, options as unknown as RequestInit), timeout: 5 }).then(value => {
      const metadata = value.serverMetadata();
      for (const [field, path] of Object.entries({ authorization_endpoint: '/auth', token_endpoint: '/token', jwks_uri: '/certs', end_session_endpoint: '/logout' }))
        if (metadata[field] !== config.issuer + '/protocol/openid-connect' + path) throw Error('Invalid identity configuration.');
      return value;
    }).catch(() => { provider = undefined; throw Error('Identity unavailable.'); });
}
export function verifyToken(token: string, id: boolean, nonce: string) { return (verifier ??= tokenVerifier(settings(), safeIdentityFetch))(token, id, nonce); }
export class ApiFailure extends Error { constructor(public status: number) { super('Review data unavailable.'); } }
export async function apiRead(path: string, session: AdminSession): Promise<unknown> {
  if (!allowedApi(path)) throw Error('Review request denied.');
  const response = await fetch(settings().api + path, { method: 'GET', headers: { authorization: `Bearer ${session.accessToken}` },
    cache: 'no-store', redirect: 'error', signal: AbortSignal.timeout(5000) });
  if (!response.ok) throw new ApiFailure(response.status);
  return boundedJson(response);
}
export interface ReviewCase { sellerId: string; caseId: string; businessName: string; status: string; revision: number; createdAt: string }
export function reviewCase(value: unknown): ReviewCase {
  const item = value as ReviewCase;
  if (!item || typeof item !== 'object' || Object.keys(item).sort().join(',') !== 'businessName,caseId,createdAt,revision,sellerId,status' ||
      !isId(item.sellerId) || !isId(item.caseId) || typeof item.businessName !== 'string' || item.businessName.length > 160 ||
      !['PendingVerification', 'Verified', 'Rejected', 'Suspended'].includes(item.status) || !Number.isSafeInteger(item.revision) || item.revision < 0 ||
      typeof item.createdAt !== 'string' || !Number.isFinite(Date.parse(item.createdAt))) throw Error('Invalid review projection.');
  return item;
}
export async function current() {
  const handle = (await cookies()).get(names.session)?.value, session = activeSession(handle);
  if (!session || !handle) redirect('/?notice=expired'); return { handle, session };
}
export function readFailure(error: unknown, handle: string): never | void {
  if (error instanceof ApiFailure && (error.status === 401 || error.status === 403)) {
    sessions().remove(handle); redirect('/?notice=access');
  }
}
