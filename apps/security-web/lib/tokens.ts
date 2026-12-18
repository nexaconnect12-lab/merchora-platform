import { createRemoteJWKSet, customFetch, jwtVerify } from 'jose';
import { assurance, audience } from './primitives.ts';
import type { Settings } from './config.ts';
import { parseJson } from './primitives.ts';

export function uniqueJson(token: string) {
  if (token.length > 32768 || token.split('.').length !== 3) throw Error('Invalid token.');
  for (const segment of token.split('.').slice(0, 2)) parseJson(Buffer.from(segment, 'base64url'), 16);
}
export function validateProfile(payload: Record<string, unknown>, config: Settings, id: boolean, nonce: string, now = Date.now()) {
  const seconds = now / 1000;
  if (payload.iss !== config.issuer || payload.azp !== config.clientId || payload.typ !== (id ? 'ID' : 'Bearer') || payload.acr !== assurance ||
      typeof payload.sub !== 'string' || !payload.sub || payload.sub.length > 200 || payload.sub !== payload.sub.trim() || [...payload.sub].some(c => c.charCodeAt(0) < 32 || c.charCodeAt(0) === 127) ||
      ![payload.auth_time, payload.iat, payload.exp].every(Number.isSafeInteger)) throw Error('Invalid privileged profile.');
  if (JSON.stringify([payload.aud].flat()) !== JSON.stringify([id ? config.clientId : audience]) || payload.gty === 'password' || payload.gty === 'client_credentials' ||
      payload.sub.startsWith('service-account-')) throw Error('Invalid purpose.');
  const authenticated = payload.auth_time as number, issued = payload.iat as number, expires = payload.exp as number;
  if (expires <= issued || expires - issued > 300 || issued > seconds + 30 || authenticated > seconds + 30 ||
      authenticated > issued + 30 || seconds - authenticated > 300 || expires <= seconds || (id && payload.nonce !== nonce)) throw Error('Invalid privileged profile.');
  if (!id) {
    const roles = (payload.resource_access as Record<string, { roles?: unknown }> | undefined)?.[audience]?.roles;
    if (!Array.isArray(roles) || roles.length > 32 || roles.some(role => typeof role !== 'string') || new Set(roles).size !== roles.length ||
        !roles.some(role=>['review.enrollment.manage','review.enrollment.approve','review.authority.deny'].includes(role)) || roles.some(role => !['review.enrollment.manage','review.enrollment.approve','review.authority.deny'].includes(role)) ||
        typeof payload.sid !== 'string' || !payload.sid.trim() || payload.sid !== payload.sid.trim() || payload.sid.length > 200 || [...payload.sid].some(c => c.charCodeAt(0) < 32 || c.charCodeAt(0) === 127) ||
        typeof payload.scope !== 'string' || payload.scope.length > 2048 || !payload.scope.split(' ').includes('openid')) throw Error('Invalid privileged profile.');
  }
  if(typeof payload.sid!=='string'||!payload.sid.trim()||payload.sid!==payload.sid.trim()||payload.sid.length>200||[...payload.sid].some(c=>c.charCodeAt(0)<32||c.charCodeAt(0)===127))throw Error('Invalid provider session.');
  return {subject:payload.sub,session:payload.sid,issuedAt:issued*1000,authenticatedAt:authenticated*1000,tokenExpires:expires*1000};
}
export function tokenVerifier(config: Settings, transport: typeof fetch) {
  const keys = createRemoteJWKSet(new URL(config.issuer + '/protocol/openid-connect/certs'), { [customFetch]: transport, timeoutDuration: 5000 });
  return async (token: string, id: boolean, nonce: string) => {
    uniqueJson(token);
    const verified = await jwtVerify(token, keys, { issuer: config.issuer, audience: id ? config.clientId : audience,
      algorithms: ['RS256'], requiredClaims: ['sub', 'azp', 'acr', 'auth_time', 'iat', 'exp'], clockTolerance: 30 });
    if (verified.protectedHeader.typ !== 'JWT') throw Error('Invalid token type.');
    return validateProfile(verified.payload, config, id, nonce);
  };
}
