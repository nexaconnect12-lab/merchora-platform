import { CommandFailure, commandId, contextValue, exact, parseJson, receiptValue, type Binding, type DecisionContext, type Receipt } from './command-contracts.ts';
export interface CommandApi { context(sellerId: string): Promise<DecisionContext>; receipt(sellerId: string, operationId: string): Promise<Receipt>; decide(binding: Binding): Promise<Receipt> }
const errors: Record<number, string[]> = { 400: ['invalid_decision'], 401: ['invalid_authentication'], 403: ['access_denied'], 404: ['case_unavailable'],
  409: ['decision_conflict', 'operation_conflict'], 413: ['request_too_large'], 415: ['unsupported_media'], 429: ['rate_limited'] };
export function commandApi(origin: string, accessToken: string, transport: typeof fetch = fetch): CommandApi {
  async function call(method: 'GET' | 'POST', sellerId: string, suffix: string, body?: object) {
    if (!commandId(sellerId)) throw new CommandFailure(400);
    try {
      const response = await transport(origin + '/api/admin/seller-verifications/' + sellerId + suffix, { method,
        headers: { authorization: 'Bearer ' + accessToken, ...(body ? { 'content-type': 'application/json' } : {}) },
        cache: 'no-store', redirect: 'error', signal: AbortSignal.timeout(5000), ...(body ? { body: JSON.stringify(body) } : {}) });
      if (response.status >= 500 || response.headers.get('content-type')?.split(';')[0] !== 'application/json') throw new CommandFailure();
      const reader = response.body?.getReader(); if (!reader) throw new CommandFailure();
      let size = 0; const chunks: Uint8Array[] = [];
      try { for (;;) { const part = await reader.read(); if (part.done) break; size += part.value.length;
        if (size > 16384) { await reader.cancel(); throw new CommandFailure(); } chunks.push(part.value); } } finally { reader.releaseLock(); }
      const value = parseJson(new TextDecoder('utf-8', { fatal: true }).decode(Buffer.concat(chunks)));
      if (response.status !== 200) {
        if (exact(value, 'error') && errors[response.status]?.includes(value.error as string)) throw new CommandFailure(response.status);
        throw new CommandFailure();
      }
      return value;
    } catch (error) { if (error instanceof CommandFailure) throw error; throw new CommandFailure(); }
  }
  return {
    async context(sellerId) { try { return contextValue(await call('GET', sellerId, '/decision-context'), sellerId); } catch (error) { if (error instanceof CommandFailure) throw error; throw new CommandFailure(); } },
    async receipt(sellerId, operationId) {
      if (!commandId(operationId)) throw new CommandFailure(400);
      try { const value = await call('GET', sellerId, '/decisions/' + operationId); if (!exact(value, 'receipt')) throw Error(); return receiptValue(value.receipt, sellerId, operationId); }
      catch (error) { if (error instanceof CommandFailure) throw error; throw new CommandFailure(); }
    },
    async decide(binding) {
      if (binding.kind !== 'decision' || !commandId(binding.operationId)) throw new CommandFailure(400);
      try {
        const value = await call('POST', binding.sellerId, '/decisions', { operationId: binding.operationId, caseId: binding.caseId,
          expectedRevision: binding.expectedRevision, command: binding.command, reasonCode: binding.reasonCode });
        if (!exact(value, 'receipt,replayed') || typeof value.replayed !== 'boolean') throw Error();
        return receiptValue(value.receipt, binding.sellerId, binding.operationId, binding);
      } catch (error) { if (error instanceof CommandFailure) throw error; throw new CommandFailure(); }
    }
  };
}
