import 'server-only';
import * as oidc from 'openid-client';
import { cookies } from 'next/headers';
import { readSettings, cookieNames } from './config.ts';
import { SessionStore, type Session } from './session-store.ts';
import { allowedApiRequest } from './api-policy.ts';

export const settings = () => readSettings();
let store: SessionStore | undefined;
export function sessions() { const config = settings(); return store ??= new SessionStore(config.database, config.key); }
let configuration: Promise<oidc.Configuration> | undefined;
export function identityProvider() {
  const config = settings();
  return configuration ??= oidc.discovery(new URL(config.issuer), config.clientId, config.clientSecret, undefined,
    { execute: [oidc.enableNonRepudiationChecks, ...(config.issuer.startsWith('http:') ? [oidc.allowInsecureRequests] : [])], timeout: 5 })
    .then(value => {
      const meta = value.serverMetadata();
      for (const endpoint of [meta.authorization_endpoint, meta.token_endpoint, meta.jwks_uri, meta.end_session_endpoint]) {
        if (!endpoint) throw new Error('Missing identity endpoint.');
        const uri = new URL(endpoint), issuer = new URL(config.issuer);
        if (uri.origin !== issuer.origin || !uri.pathname.startsWith(issuer.pathname + '/') || uri.username || uri.password || uri.hash) throw new Error('Invalid identity endpoint.');
      }
      return value;
    }).catch(() => { configuration = undefined; throw new Error('Identity provider is unavailable.'); });
}
export async function currentSession() {
  return sessions().get<Session>((await cookies()).get(cookieNames(settings()).session)?.value, 'session');
}
export class ApiFailure extends Error { constructor(public status: number, public duplicateIdentifier?:'sellerSku'|'manufacturerSku'|'sku'|'gtin') { super('Seller data is unavailable.'); } }
export async function sellerApi<T>(path: string, session: Session): Promise<T> {
  return apiRequest(path, session, 'GET');
}
export async function sellerCommand<T>(path: string, session: Session, method: 'POST' | 'PUT', body?: object): Promise<T> {
  return apiRequest(path, session, method, body);
}
async function apiRequest<T>(path: string, session: Session, method: string, body?: object): Promise<T> {
  if (!allowedApiRequest(method, path)) throw new Error('Invalid API request.');
  const response = await fetch(settings().api + path, { method, body: body === undefined ? undefined : JSON.stringify(body),
    headers: { Authorization: `Bearer ${session.accessToken}`, ...(body === undefined ? {} : { 'Content-Type': 'application/json' }) },
    cache: 'no-store', redirect: 'error', signal: AbortSignal.timeout(5000) });
  if (response.status === 409 && method === 'PUT' && path.includes('/studio/drafts/')) {
    const conflict = await response.json().catch(()=>null);
    if (conflict?.error === 'duplicate_gtin' && conflict.field === 'gtin') throw new ApiFailure(409,'gtin');
    if (conflict?.error === 'duplicate_sku' && ['sellerSku','manufacturerSku','sku'].includes(conflict.field))
      throw new ApiFailure(409,conflict.field);
  }
  if (!response.ok) throw new ApiFailure(response.status);
  return await response.json() as T;
}
