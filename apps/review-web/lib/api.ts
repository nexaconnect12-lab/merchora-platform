import type { Settings } from './config.ts';
import type { ReviewSession } from './store.ts';
import { allowedApi, apiPath, boundedJson, type Target } from './security.ts';
import { projection, validError } from './protocol.ts';
export class ApiFailure extends Error { status: number; constructor(status: number) { super('Review data unavailable.'); this.status = status; } }
export async function readApi(config: Settings, target: Target, session: ReviewSession, transport: typeof fetch = fetch) {
  const path = apiPath(target); if (!allowedApi(path)) throw Error('Review request denied.');
  const response = await transport(config.api + path, { method: 'GET', headers: { authorization: `Bearer ${session.accessToken}` }, cache: 'no-store', redirect: 'error', signal: AbortSignal.timeout(5000) });
  if (response.headers.get('cache-control') !== 'no-store') throw new ApiFailure(503);
  if (response.status !== 200) { const body = await boundedJson(response, 2048); if (!validError(response.status, body)) throw new ApiFailure(503); throw new ApiFailure(response.status); }
  return projection(await boundedJson(response, target.kind === 'receipt' ? 2048 : 16384), target);
}
