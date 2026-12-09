// Test-only read fixture. Actual tenant authorization remains covered by backend/Android live tests.
import { createPublicKey, verify } from 'node:crypto';

export function acceptsFixtureToken(token, { issuer, subject, jwks, now = Date.now() / 1000 }) {
  try {
    if (typeof token !== 'string' || token.length > 32768 || !/^[\w-]+\.[\w-]+\.[\w-]+$/.test(token)) return false;
    const [head, body, signature] = token.split('.');
    const header = JSON.parse(Buffer.from(head, 'base64url'));
    const claims = JSON.parse(Buffer.from(body, 'base64url'));
    if (header.alg !== 'RS256' || typeof header.kid !== 'string') return false;
    const key = jwks.keys.find(k => k.kid === header.kid && k.kty === 'RSA');
    if (!key || !verify('RSA-SHA256', Buffer.from(`${head}.${body}`), createPublicKey({ key, format: 'jwk' }), Buffer.from(signature, 'base64url'))) return false;
    const audience = Array.isArray(claims.aud) ? claims.aud : [claims.aud];
    return claims.iss === issuer && claims.sub === subject && claims.azp === 'merchora-seller-mobile' &&
      audience.includes('merchora-api') && Number.isSafeInteger(claims.exp) && claims.exp > now &&
      Number.isSafeInteger(claims.iat) && claims.iat <= now + 5;
  } catch { return false; }
}

const tenantId = '11111111-1111-4111-8111-111111111111';
export const fixtureStores = Array.from({ length: 21 }, (_, index) => ({
  id: `22222222-2222-4222-8222-${String(index + 1).padStart(12, '0')}`,
  tenantId, name: `iOS fixture store ${String(index + 1).padStart(3, '0')}`,
  slug: `ios-store-${String(index + 1).padStart(3, '0')}`, publicationStatus: 'Unpublished',
  createdAt: '2026-12-09T00:00:00Z', isConfigured: false, configurationRevision: 0,
}));

export function fixtureRead(method, url) {
  if (method !== 'GET') return { status: 405 };
  if (url.pathname === '/api/seller/dashboard' && !url.search) {
    return { status: 200, body: { totalStores: 21, configuredStores: 0, unconfiguredStores: 21 } };
  }
  if (url.pathname === '/api/seller/stores') {
    const query = url.searchParams;
    if ([...query.keys()].some(k => !['pageSize', 'afterSlug'].includes(k)) ||
        query.getAll('pageSize').length !== 1 || query.get('pageSize') !== '20' ||
        query.getAll('afterSlug').length > 1 || (query.has('afterSlug') && !/^ios-store-\d{3}$/.test(query.get('afterSlug')))) {
      return { status: 400 };
    }
    const all = fixtureStores.filter(s => s.slug > (query.get('afterSlug') ?? ''));
    const items = all.slice(0, 20);
    return { status: 200, body: { items, nextAfterSlug: all.length > 20 ? items.at(-1).slug : null } };
  }
  const store = fixtureStores.find(s => url.pathname === `/api/tenants/${tenantId}/stores/${s.id}` && !url.search);
  return store ? { status: 200, body: store } : { status: 404 };
}
