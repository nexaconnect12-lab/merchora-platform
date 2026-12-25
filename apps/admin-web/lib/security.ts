import { createHmac, timingSafeEqual } from 'node:crypto';
export const assurance = 'urn:merchora:admin:mfa', audience = 'merchora-admin-api';
export const isHandle = (value: string | undefined): value is string => !!value && value.length === 43 && /^[A-Za-z0-9_-]{43}$/.test(value);
export const isId = (value: string) => typeof value === 'string' && value.length === 36 && /^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/.test(value);
export function csrf(key: string, handle: string, action: string) {
  return createHmac('sha256', Buffer.from(key, 'hex')).update('merchora-admin-session-v1\0' + handle + '\0' + action).digest('base64url');
}
export function matches(expected: string, value: string | undefined) { return isHandle(value) && timingSafeEqual(Buffer.from(expected), Buffer.from(value)); }
export async function readCsrf(request: Request) {
  if (request.headers.get('content-type')?.split(';')[0].trim() !== 'application/x-www-form-urlencoded') throw Error('Invalid session action.');
  const reader = request.body?.getReader(); if (!reader) throw Error('Invalid session action.');
  let size = 0; const chunks: Uint8Array[] = [];
  try { for (;;) { const next = await reader.read(); if (next.done) break; size += next.value.length;
    if (size > 4096) { await reader.cancel(); throw Error('Invalid session action.'); } chunks.push(next.value); } } finally { reader.releaseLock(); }
  const form = new URLSearchParams(Buffer.concat(chunks).toString('utf8'));
  if ([...form.keys()].some(key => key !== '_csrf') || form.getAll('_csrf').length !== 1) throw Error('Invalid session action.');
  return form.get('_csrf')!;
}
export function allowedApi(path: string) {
  if (/^\/api\/admin\/seller-verifications\?pageSize=([1-9]|1\d|20)(&after=[A-Za-z0-9_-]{1,2048})?$/.test(path)) return true;
  return path.startsWith('/api/admin/seller-verifications/') && isId(path.slice('/api/admin/seller-verifications/'.length));
}
export async function boundedJson(response: Response): Promise<unknown> {
  if (response.headers.get('content-type')?.split(';')[0] !== 'application/json') throw Error('Invalid server response.');
  const reader = response.body?.getReader(); if (!reader) throw Error('Invalid server response.');
  let size = 0; const chunks: Uint8Array[] = [];
  try { for (;;) { const next = await reader.read(); if (next.done) break; size += next.value.length;
    if (size > 131072) { await reader.cancel(); throw Error('Invalid server response.'); } chunks.push(next.value); } } finally { reader.releaseLock(); }
  return JSON.parse(Buffer.concat(chunks).toString('utf8'));
}
