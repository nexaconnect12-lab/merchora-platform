import 'server-only';
import * as oidc from 'openid-client';
import { cookies } from 'next/headers';
import { readSettings, cookieNames } from './config.ts';
import { SessionStore, type Session } from './session-store.ts';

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
export class ApiFailure extends Error { constructor(public status: number) { super('Seller data is unavailable.'); } }
export async function sellerApi<T>(path: string, session: Session): Promise<T> {
  if (!/^\/api\/(seller\/(stores(?:\?[^#]*)?|dashboard)|tenants\/[a-f0-9-]{36}\/stores\/[a-f0-9-]{36})$/.test(path)) throw new Error('Invalid API path.');
  const response = await fetch(settings().api + path, { headers: { Authorization: `Bearer ${session.accessToken}` }, cache: 'no-store', redirect: 'error', signal: AbortSignal.timeout(5000) });
  if (!response.ok) throw new ApiFailure(response.status);
  return await response.json() as T;
}
