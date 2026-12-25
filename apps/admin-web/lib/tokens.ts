import { createRemoteJWKSet, customFetch, jwtVerify } from 'jose';
import { assurance, audience } from './security.ts';
import type { Settings } from './config.ts';

export function uniqueJson(token: string) {
  if (token.length > 32768 || token.split('.').length !== 3) throw Error('Invalid token.');
  for (const segment of token.split('.').slice(0, 2)) {
    const json = Buffer.from(segment, 'base64url').toString('utf8'); const stack: Set<string>[] = [];
    for (let i = 0; i < json.length; i++) {
      if (json[i] === '{') { stack.push(new Set()); if (stack.length > 16) throw Error('Invalid token.'); }
      else if (json[i] === '}') stack.pop();
      else if (json[i] === '"') {
        const start = i++; while (i < json.length && json[i] !== '"') { if (json[i] === '\\') i++; i++; }
        const key = JSON.parse(json.slice(start, i + 1)); let next = i + 1;
        while (next < json.length && /\s/.test(json[next])) next++;
        if (json[next] === ':' && stack.length) { if (stack.at(-1)!.has(key)) throw Error('Ambiguous token.'); stack.at(-1)!.add(key); }
      }
    }
    JSON.parse(json);
  }
}
export function validateProfile(payload: Record<string, unknown>, config: Settings, id: boolean, nonce: string, now = Date.now()) {
  const seconds = now / 1000;
  if (payload.iss !== config.issuer || payload.azp !== config.clientId || payload.typ !== (id ? 'ID' : 'Bearer') || payload.acr !== assurance ||
      typeof payload.sub !== 'string' || !payload.sub || payload.sub.length > 200 || payload.sub !== payload.sub.trim() ||
      ![payload.auth_time, payload.iat, payload.exp].every(Number.isSafeInteger)) throw Error('Invalid privileged profile.');
  const authenticated = payload.auth_time as number, issued = payload.iat as number, expires = payload.exp as number;
  if (expires <= issued || expires - issued > 300 || issued > seconds + 30 || authenticated > seconds + 30 ||
      authenticated > issued + 30 || seconds - authenticated > 300 || expires <= seconds || (id && payload.nonce !== nonce)) throw Error('Invalid privileged profile.');
  if (!id) {
    const roles = (payload.resource_access as Record<string, { roles?: unknown }> | undefined)?.[audience]?.roles;
    if (!Array.isArray(roles) || roles.length > 32 || roles.some(role => typeof role !== 'string') || new Set(roles).size !== roles.length ||
        !roles.includes('verification.read') || typeof payload.sid !== 'string' || !payload.sid ||
        typeof payload.scope !== 'string' || !payload.scope.split(' ').includes('openid')) throw Error('Invalid privileged profile.');
  }
  return { subject: payload.sub, issuedAt: issued * 1000, authenticatedAt: authenticated * 1000, tokenExpires: expires * 1000 };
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
