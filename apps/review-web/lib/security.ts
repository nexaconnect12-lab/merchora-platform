import { createHmac, timingSafeEqual } from 'node:crypto';
export const assurance = 'urn:merchora:admin:mfa', audience = 'merchora-review-api-v2';
export const isHandle = (value: string | undefined): value is string => !!value && value.length === 43 && /^[A-Za-z0-9_-]{43}$/.test(value);
export const isId = (value: unknown): value is string => typeof value === 'string' && value.length === 36 && /^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/.test(value) && value !== '00000000-0000-0000-0000-000000000000';
export function csrf(key: string, handle: string, action: string) { return createHmac('sha256', Buffer.from(key, 'hex')).update('merchora-review-v2-session-v1\0' + handle + '\0' + action).digest('base64url'); }
export const matches = (expected: string, value: string | undefined) => isHandle(value) && timingSafeEqual(Buffer.from(expected), Buffer.from(value));
export async function readForm(request: Request): Promise<URLSearchParams> {
  if (request.headers.get('content-type')?.split(';')[0].trim().toLowerCase() !== 'application/x-www-form-urlencoded') throw Error('Invalid form.');
  const reader = request.body?.getReader(); if (!reader) throw Error('Invalid form.'); let size = 0; const chunks: Uint8Array[] = [];
  try { for (;;) { const next = await reader.read(); if (next.done) break; size += next.value.length; if (size > 4096) { await reader.cancel(); throw Error('Invalid form.'); } chunks.push(next.value); } } finally { reader.releaseLock(); }
  const text = new TextDecoder('utf-8', { fatal: true }).decode(Buffer.concat(chunks));
  if (/%(?![a-f0-9]{2})/i.test(text) || text.split('&').some(pair => /%|\+/.test(pair.split('=')[0]))) throw Error('Invalid form.');
  const form = new URLSearchParams(text); if ([...form.keys()].some(key => form.getAll(key).length !== 1)) throw Error('Invalid form.'); return form;
}
export async function readCsrf(request: Request) { const form = await readForm(request); if ([...form.keys()].join(',') !== '_csrf') throw Error('Invalid session action.'); return form.get('_csrf')!; }
export interface Target { kind: 'review' | 'completion' | 'receipt'; seller: string; caseId: string; reference?: string }
export function apiPath(value: Target) {
  if (!isId(value.seller) || !isId(value.caseId) || !['review', 'completion', 'receipt'].includes(value.kind) || (value.kind === 'review' ? value.reference !== undefined : !isId(value.reference))) throw Error('Invalid reference.');
  const base = `/api/admin/v2/seller-verifications/${value.seller}/cases/${value.caseId}`;
  return base + (value.kind === 'review' ? '/review-context' : value.kind === 'completion' ? `/completions/${value.reference}/context` : `/operations/${value.reference}`);
}
export function allowedApi(path: string) {
  const match = /^\/api\/admin\/v2\/seller-verifications\/([^/]+)\/cases\/([^/]+)(\/review-context|\/completions\/([^/]+)\/context|\/operations\/([^/]+))$/.exec(path);
  return !!match && match[0] === path && isId(match[1]) && isId(match[2]) && (!match[4] || isId(match[4])) && (!match[5] || isId(match[5]));
}
export function parseJson(bytes: Uint8Array, depth = 8): unknown {
  const text = new TextDecoder('utf-8', { fatal: true }).decode(bytes); const objects: Set<string>[] = []; let nesting = 0;
  for (let i = 0; i < text.length; i++) {
    if (text[i] === '{' || text[i] === '[') { if (++nesting > depth) throw Error('Invalid JSON.'); if (text[i] === '{') objects.push(new Set()); }
    else if (text[i] === '}' || text[i] === ']') { nesting--; if (text[i] === '}') objects.pop(); }
    else if (text[i] === '"') { const start = i++; while (i < text.length && text[i] !== '"') { if (text[i] === '\\') i++; i++; } const raw = text.slice(start, i + 1); const key = JSON.parse(raw); let next = i + 1;
      while (next < text.length && /\s/.test(text[next])) next++; if (text[next] === ':') { if (raw.includes('\\') || !objects.length || objects.at(-1)!.has(key)) throw Error('Ambiguous JSON.'); objects.at(-1)!.add(key); }
    }
  }
  return JSON.parse(text);
}
export async function boundedJson(response: Response, limit = 131072): Promise<unknown> {
  if (response.headers.get('content-type')?.split(';')[0].trim().toLowerCase() !== 'application/json') throw Error('Invalid server response.');
  const reader = response.body?.getReader(); if (!reader) throw Error('Invalid server response.'); const chunks: Uint8Array[] = []; let size = 0;
  try { for (;;) { const next = await reader.read(); if (next.done) break; size += next.value.length; if (size > limit) { await reader.cancel(); throw Error('Invalid server response.'); } chunks.push(next.value); } } finally { reader.releaseLock(); }
  return parseJson(Buffer.concat(chunks), limit > 16384 ? 16 : 8);
}
