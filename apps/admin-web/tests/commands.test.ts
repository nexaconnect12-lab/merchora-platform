import test from 'node:test';
import assert from 'node:assert/strict';
import { mkdtempSync, readFileSync, rmSync, realpathSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, sep } from 'node:path';
import { pathToFileURL } from 'node:url';
import { randomUUID } from 'node:crypto';
import { spawn } from 'node:child_process';
import { DatabaseSync } from 'node:sqlite';
import { SessionStore } from '../../../packages/web-session/session-store.ts';
import { readSettings } from '../lib/config.ts';
import { IntentStore } from '../lib/intent-store.ts';
import { CommandWorkflow } from '../lib/command-workflow.ts';
import { commandApi, type CommandApi } from '../lib/command-api.ts';
import { CommandFailure, contextValue, receiptValue, parseJson, type DecisionContext, type Receipt, type Binding } from '../lib/command-contracts.ts';

const key = 'a'.repeat(64), seller = '11111111-1111-1111-1111-111111111111', caseId = '22222222-2222-2222-2222-222222222222';
const context = (id = seller): DecisionContext => ({ sellerId: id, caseId, status: 'PendingVerification', revision: '0', actions: [{ command: 'Approve', reasonCodes: ['fixture_approve'] }, { command: 'Reject', reasonCodes: ['fixture_reject'] }] });
function fixture() {
  const directory = mkdtempSync(join(tmpdir(), 'merchora-admin-intent-')), path = join(directory, 'session.sqlite');
  const sessions = new SessionStore(path, key), owner = sessions.create('session', { accessToken: 'synthetic-access-token', subject: 'synthetic-reviewer' }, Date.now() + 300000);
  const store = new IntentStore(path, key);
  return { path, owner, sessions, store, close() { store.close(); sessions.close(); const target = realpathSync(directory);
    assert.ok(target.startsWith(realpathSync(tmpdir()) + sep + 'merchora-admin-intent-')); rmSync(target, { recursive: true, force: true }); } };
}
function apiFixture() {
  let current = context(), lost = false, deny: number | undefined, barrier: Promise<void> | undefined;
  const writes: Binding[] = [], receipts = new Map<string, Receipt>();
  const api: CommandApi = {
    async context() { if (deny) throw new CommandFailure(deny); return structuredClone(current); },
    async receipt(sellerId, operationId) { const value = receipts.get(operationId); if (!value || value.sellerId !== sellerId) throw new CommandFailure(404); return value; },
    async decide(binding) {
      assert.equal(binding.kind, 'decision'); if (binding.kind !== 'decision') throw Error();
      writes.push(structuredClone(binding)); if (barrier) await barrier;
      let value = receipts.get(binding.operationId);
      if (!value) {
        value = { eventId: randomUUID(), operationId: binding.operationId, sellerId: binding.sellerId, caseId: binding.caseId,
          revision: (BigInt(binding.expectedRevision) + 1n).toString(), decidedAt: new Date().toISOString().replace('Z', '000Z') };
        receipts.set(binding.operationId, value); current = { ...current, revision: value.revision, status: 'Verified', actions: [] };
      }
      if (lost) throw new CommandFailure(); return value;
    }
  };
  return { api, writes, receipts, set current(value: DecisionContext) { current = value; }, set lost(value: boolean) { lost = value; },
    set deny(value: number | undefined) { deny = value; }, set barrier(value: Promise<void> | undefined) { barrier = value; } };
}

test('Command feature defaults off and needs an exact generated fixture binding', () => {
  const env = { ADMIN_WEB_ISOLATED_TESTING: '1', ADMIN_WEB_ORIGIN: 'https://localhost:14443', ADMIN_API_ORIGIN: 'https://localhost:15443',
    ADMIN_OIDC_ISSUER: 'https://localhost:18443/realms/merchora-mfa-admin-' + '0'.repeat(32), ADMIN_OIDC_CLIENT_ID: 'fixture-admin-web',
    ADMIN_OIDC_CLIENT_SECRET: 'synthetic', ADMIN_SESSION_KEY: key, ADMIN_SESSION_DATABASE: join(tmpdir(), 'unused.sqlite') };
  assert.equal(readSettings(env).commands, false);
  assert.throws(() => readSettings({ ...env, ADMIN_WEB_COMMANDS: '1' }));
  assert.throws(() => readSettings({ ...env, ADMIN_WEB_COMMANDS: 'true' }));
  assert.throws(() => readSettings({ ...env, ADMIN_WEB_COMMANDS: '1', ADMIN_COMMAND_FIXTURE_ID: '1'.repeat(32) }));
  assert.equal(readSettings({ ...env, ADMIN_WEB_COMMANDS: '1', ADMIN_COMMAND_FIXTURE_ID: '0'.repeat(32) }).commands, true);
});
test('Command protocols reject private/unknown/duplicate fields and preserve lossless revisions', () => {
  const value = { ...context(), revision: '9007199254740993' };
  assert.equal(contextValue(value, seller).revision, '9007199254740993');
  for (const changed of [{ ...value, actor: 'private' }, { ...value, revision: 9007199254740993 }, { ...value, revision: '00' }, { ...value, revision: '0\n' },
    { ...value, actions: [{ command: 'Approve', reasonCodes: ['real_approval'] }] }, { ...value, actions: [value.actions[0], value.actions[0]] }]) assert.throws(() => contextValue(changed, seller));
  assert.throws(() => parseJson('{"receipt":{},"rec\\u0065ipt":{}}'));
  const binding: Binding = { kind: 'decision', sellerId: seller, caseId, operationId: randomUUID(), expectedRevision: value.revision, status: value.status, command: 'Approve', reasonCode: 'fixture_approve' };
  const receipt: Receipt = { sellerId: seller, caseId, operationId: binding.operationId, eventId: randomUUID(), revision: '9007199254740994', decidedAt: '2026-12-16T10:00:00.123456Z' };
  assert.equal(receiptValue(receipt, seller, binding.operationId, binding).revision, receipt.revision);
  for (const changed of [{ ...receipt, revision: value.revision }, { ...receipt, actor: 'private' }, { ...receipt, decidedAt: '2026-02-31T10:00:00.123456Z' }, { ...receipt, caseId: randomUUID() }]) assert.throws(() => receiptValue(changed, seller, binding.operationId, binding));
});
test('Command transport keeps separate exact paths/methods, validates errors and bounds private responses', async () => {
  const seen: { url: string; options: RequestInit }[] = []; let response = new Response(JSON.stringify(context()), { headers: { 'content-type': 'application/json' } });
  const api = commandApi('https://localhost:15443', 'synthetic-bearer', async (url, options) => { seen.push({ url: String(url), options: options! }); return response; });
  await api.context(seller); assert.equal(seen[0].url, 'https://localhost:15443/api/admin/seller-verifications/' + seller + '/decision-context');
  assert.equal(seen[0].options.method, 'GET'); assert.equal(seen[0].options.redirect, 'error'); assert.equal(seen[0].options.cache, 'no-store');
  await assert.rejects(api.context('https://unrelated.invalid')); assert.equal(seen.length, 1);
  response = new Response('{"error":"case_unavailable"}', { status: 404, headers: { 'content-type': 'application/json' } });
  await assert.rejects(api.receipt(seller, randomUUID()), (error: unknown) => error instanceof CommandFailure && error.status === 404);
  for (const body of ['{"error":"case_unavailable","private":"hidden"}', '{"error":"case_unavailable","error":"private"}', 'x'.repeat(16385)]) {
    response = new Response(body, { status: 404, headers: { 'content-type': 'application/json' } });
    await assert.rejects(api.receipt(seller, randomUUID()), (error: unknown) => error instanceof CommandFailure && error.status === 0);
  }
});
test('Intents encrypt target, operation, reason, receipt and handles on disk', () => {
  const f = fixture(); try {
    const intent = f.store.prepare(f.owner, context(), 'Approve', 'fixture_approve', Date.now() + 300000);
    const bytes = readFileSync(f.path);
    for (const value of [intent.id, f.owner, seller, intent.operationId, 'fixture_approve', 'synthetic-access-token']) assert.equal(bytes.includes(Buffer.from(value)), false);
    assert.equal(f.store.get(intent.id, f.owner)?.operationId, intent.operationId);
    const second = f.sessions.create('session', { accessToken: 'other', subject: 'same-reviewer' }, Date.now() + 300000);
    assert.equal(f.store.get(intent.id, second), null);
  } finally { f.close(); }
});
test('Persistent claims have one winner across independent connections and reject replay after logout', () => {
  const f = fixture(), second = new IntentStore(f.path, key); try {
    const value = f.store.prepare(f.owner, context(), 'Approve', 'fixture_approve', Date.now() + 300000);
    const lease = f.store.claim(value.id, f.owner, false)!; assert.ok(lease); assert.equal(second.claim(value.id, f.owner, false), null); assert.equal(second.cancel(value.id, f.owner), false);
    f.sessions.remove(f.owner); assert.equal(second.get(value.id, f.owner), null); assert.equal(f.store.settle(lease, f.owner, 'Uncertain'), false);
    const db = new DatabaseSync(f.path); assert.equal(db.prepare('SELECT count(*) AS n FROM admin_intents').get()!.n, 0); db.close();
  } finally { second.close(); f.close(); }
});
test('Independent processes cannot both claim a prepared send', async () => {
  const f = fixture(); try {
    const value = f.store.prepare(f.owner, context(), 'Approve', 'fixture_approve', Date.now() + 300000);
    const source = `import {IntentStore} from ${JSON.stringify(pathToFileURL(join(import.meta.dirname, '../lib/intent-store.ts')).href)};
      const s=new IntentStore(process.env.INTENT_TEST_DB,process.env.INTENT_TEST_KEY);
      process.stdout.write(s.claim(process.env.INTENT_TEST_ID,process.env.INTENT_TEST_OWNER,false)?'claimed':'blocked');s.close();`;
    const child = () => new Promise<string>((resolve, reject) => {
      const p = spawn(process.execPath, ['--input-type=module', '-e', source], { windowsHide: true, stdio: ['ignore', 'pipe', 'ignore'],
        env: { ...process.env, INTENT_TEST_DB: f.path, INTENT_TEST_KEY: key, INTENT_TEST_ID: value.id, INTENT_TEST_OWNER: f.owner } });
      let out = ''; const timer = setTimeout(() => { p.kill(); reject(Error('Claim deadline.')); }, 10000);
      p.stdout.on('data', data => { out += data; }); p.once('error', reject); p.once('exit', code => { clearTimeout(timer); code === 0 ? resolve(out) : reject(Error('Claim process failed.')); });
    });
    assert.deepEqual((await Promise.all([child(), child()])).sort(), ['blocked', 'claimed']);
  } finally { f.close(); }
});
test('Restart retains bindings; a stale send lease becomes uncertain and never prepared', () => {
  const f = fixture(), restarted = new IntentStore(f.path, key); try {
    const value = f.store.prepare(f.owner, context(), 'Approve', 'fixture_approve', Date.now() + 300000), lease = f.store.claim(value.id, f.owner, false)!;
    assert.equal(restarted.get(value.id, f.owner)?.phase, 'Sending'); assert.equal(restarted.claim(value.id, f.owner, true), null);
    const recovered = restarted.get(value.id, f.owner, lease.leaseUntil + 1)!;
    assert.equal(recovered.phase, 'Uncertain'); assert.equal(recovered.operationId, value.operationId); assert.equal(restarted.claim(value.id, f.owner, false), null);
    assert.equal(f.store.settle(lease, f.owner, 'Recorded'), false);
  } finally { restarted.close(); f.close(); }
});
test('Expiry, key loss, target clearing and ciphertext metadata tampering fail closed', () => {
  const f = fixture(), wrong = new IntentStore(f.path, 'b'.repeat(64)); try {
    let value = f.store.prepare(f.owner, context(), 'Approve', 'fixture_approve', Date.now() + 500);
    assert.equal(f.store.get(value.id, f.owner, value.expires + 1), null);
    value = f.store.prepare(f.owner, context(), 'Approve', 'fixture_approve', Date.now() + 300000); assert.equal(wrong.get(value.id, f.owner), null);
    value = f.store.prepare(f.owner, context(), 'Approve', 'fixture_approve', Date.now() + 300000);
    const db = new DatabaseSync(f.path); db.exec("UPDATE admin_intents SET phase='Uncertain'"); db.close(); assert.equal(f.store.get(value.id, f.owner), null);
    value = f.store.prepare(f.owner, context(), 'Approve', 'fixture_approve', Date.now() + 300000); f.store.clearTarget(f.owner, seller); assert.equal(f.store.get(value.id, f.owner), null);
  } finally { wrong.close(); f.close(); }
});
test('Capacity is transactional, bounded per session and global, without uncertain eviction', () => {
  const f = fixture(); try {
    const value = f.store.prepare(f.owner, context(), 'Approve', 'fixture_approve', Date.now() + 300000), lease = f.store.claim(value.id, f.owner, false)!;
    f.store.settle(lease, f.owner, 'Uncertain');
    for (let ownerIndex = 0; ownerIndex < 5; ownerIndex++) {
      const owner = ownerIndex === 0 ? f.owner : f.sessions.create('session', { accessToken: 'synthetic', subject: 'synthetic' }, Date.now() + 300000);
      for (let i = ownerIndex === 0 ? 1 : 0; i < 20; i++) f.store.prepare(owner, context(randomUUID()), 'Approve', 'fixture_approve', Date.now() + 300000);
      assert.throws(() => f.store.prepare(owner, context(randomUUID()), 'Approve', 'fixture_approve', Date.now() + 300000));
    }
    const other = f.sessions.create('session', { accessToken: 'synthetic', subject: 'synthetic' }, Date.now() + 300000);
    assert.throws(() => f.store.prepare(other, context(randomUUID()), 'Approve', 'fixture_approve', Date.now() + 300000));
    assert.equal(f.store.get(value.id, f.owner)?.phase, 'Uncertain');
  } finally { f.close(); }
});
test('Prepare is read-only, duplicate preparation reuses an operation, and refresh cannot dispatch', async () => {
  const f = fixture(), a = apiFixture(); try {
    const flow = new CommandWorkflow(f.store, a.api, f.owner);
    const value = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000);
    const duplicate = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000);
    assert.equal(value.operationId, duplicate.operationId); assert.equal(value.id, duplicate.id); assert.equal(a.writes.length, 0);
    f.store.get(value.id, f.owner); await flow.context(seller); assert.equal(a.writes.length, 0);
    await assert.rejects(flow.prepare(seller, 'Approve', 'forged', Date.now() + 300000));
  } finally { f.close(); }
});
test('Concurrent confirm dispatches once; a committed receipt is immutable and never resubmitted', async () => {
  const f = fixture(), a = apiFixture(); let release!: () => void; a.barrier = new Promise<void>(resolve => { release = resolve; });
  try {
    const flow = new CommandWorkflow(f.store, a.api, f.owner), value = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000);
    const first = flow.send(value.id, seller); await new Promise(resolve => setTimeout(resolve, 10));
    await flow.send(value.id, seller); assert.equal(a.writes.length, 1); release(); await first;
    const recorded = f.store.get(value.id, f.owner)!; assert.equal(recorded.phase, 'Recorded');
    await flow.send(value.id, seller); await flow.send(value.id, seller, true); await flow.check(value.id, seller);
    assert.equal(a.writes.length, 1); assert.deepEqual(f.store.get(value.id, f.owner)?.receipt, recorded.receipt);
  } finally { release(); f.close(); }
});
test('Stale context preserves the exact draft without a POST or revision advance', async () => {
  const f = fixture(), a = apiFixture(); try {
    const flow = new CommandWorkflow(f.store, a.api, f.owner), value = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000);
    a.current = { ...context(), revision: '1' }; await flow.send(value.id, seller);
    const retained = f.store.get(value.id, f.owner)!; assert.equal(retained.phase, 'Conflict'); assert.equal(retained.kind, 'decision'); if (retained.kind !== 'decision') throw Error(); assert.equal(retained.expectedRevision, '0'); assert.equal(a.writes.length, 0);
    assert.equal(retained.operationId, value.operationId); assert.equal(f.store.cancel(value.id, f.owner), true);
  } finally { f.close(); }
});
test('Lost response remains uncertain; missing lookup is not noncommit, and explicit check finds the original', async () => {
  const f = fixture(), a = apiFixture(); try {
    const flow = new CommandWorkflow(f.store, a.api, f.owner), value = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000);
    a.lost = true; await flow.send(value.id, seller); const original = a.receipts.get(value.operationId)!; assert.equal(f.store.get(value.id, f.owner)?.phase, 'Uncertain');
    a.receipts.delete(value.operationId); await flow.check(value.id, seller); assert.equal(f.store.get(value.id, f.owner)?.phase, 'Uncertain'); assert.equal(a.writes.length, 1);
    const reused = await flow.prepare(seller, 'Reject', 'fixture_reject', Date.now() + 300000).catch(() => null);
    assert.equal(reused, null); // Current context has no action; no new decision can be fabricated.
    a.receipts.set(value.operationId, original); await flow.check(value.id, seller);
    assert.equal(f.store.get(value.id, f.owner)?.phase, 'Recorded'); assert.equal(a.writes.length, 1);
  } finally { f.close(); }
});
test('Explicit retry reuses the original operation after receipt absence and matching context', async () => {
  const f = fixture(), a = apiFixture(); try {
    let calls = 0; const firstApi = { ...a.api, async decide(binding: Binding) { if (++calls === 1) throw new CommandFailure(); return a.api.decide(binding); } };
    const flow = new CommandWorkflow(f.store, firstApi, f.owner), value = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000);
    await flow.send(value.id, seller); assert.equal(f.store.get(value.id, f.owner)?.phase, 'Uncertain');
    assert.equal((await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000)).id, value.id);
    await flow.send(value.id, seller, true); assert.equal(a.writes[0].operationId, value.operationId); assert.equal(a.writes[0].kind, 'decision'); assert.equal(f.store.get(value.id, f.owner)?.phase, 'Recorded');
  } finally { f.close(); }
});
test('Session removal during preflight and unavailable targets cannot dispatch or resurrect state', async () => {
  const f = fixture(), a = apiFixture(); try {
    const flow = new CommandWorkflow(f.store, a.api, f.owner), value = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000);
    const api = { ...a.api, async context() { f.sessions.remove(f.owner); return context(); } };
    assert.equal(await new CommandWorkflow(f.store, api, f.owner).send(value.id, seller), null); assert.equal(a.writes.length, 0); assert.equal(f.store.get(value.id, f.owner), null);
  } finally { f.close(); }
});
test('Known-reference readback produces a read-only receipt intent and never a dispatchable decision', async () => {
  const f = fixture(), a = apiFixture(); try {
    const flow = new CommandWorkflow(f.store, a.api, f.owner), value = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000);
    await flow.send(value.id, seller); const readback = await flow.readback(seller, value.operationId, Date.now() + 300000);
    assert.equal(readback.kind, 'receipt'); assert.equal(f.store.claim(readback.id, f.owner, false), null);
    await assert.rejects(flow.send(readback.id, seller)); assert.equal(a.writes.length, 1);
  } finally { f.close(); }
});
test('An unresolved attempt stays uncertain after a later definitive denial', async () => {
  const f = fixture(), a = apiFixture(); try {
    let calls = 0; const api = { ...a.api, async decide() { if (++calls === 1) throw new CommandFailure(); throw new CommandFailure(409); } };
    const flow = new CommandWorkflow(f.store, api, f.owner), value = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000);
    await flow.send(value.id, seller); await flow.send(value.id, seller, true);
    const retained = f.store.get(value.id, f.owner)!; assert.equal(retained.phase, 'Uncertain'); assert.equal(retained.operationId, value.operationId); assert.equal(calls, 2);
  } finally { f.close(); }
});
test('An uncertain stale binding cannot be rebased or retried against a newer revision', async () => {
  const f = fixture(), a = apiFixture(); try {
    const api = { ...a.api, async decide() { throw new CommandFailure(); } }, flow = new CommandWorkflow(f.store, api, f.owner);
    const value = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000); await flow.send(value.id, seller);
    a.current = { ...context(), revision: '1' }; await flow.send(value.id, seller, true);
    const retained = f.store.get(value.id, f.owner)!; assert.equal(retained.kind, 'decision'); if (retained.kind !== 'decision') throw Error();
    assert.equal(retained.phase, 'Uncertain'); assert.equal(retained.expectedRevision, '0'); assert.equal(retained.operationId, value.operationId); assert.equal(a.writes.length, 0);
  } finally { f.close(); }
});
test('Current target loss clears only that target while preserving other private drafts', async () => {
  const f = fixture(), a = apiFixture(); try {
    const flow = new CommandWorkflow(f.store, a.api, f.owner), value = await flow.prepare(seller, 'Approve', 'fixture_approve', Date.now() + 300000);
    const other = f.store.prepare(f.owner, context(randomUUID()), 'Approve', 'fixture_approve', Date.now() + 300000);
    a.deny = 404; await assert.rejects(flow.context(seller)); assert.equal(f.store.get(value.id, f.owner), null); assert.ok(f.store.get(other.id, f.owner)); assert.equal(a.writes.length, 0);
  } finally { f.close(); }
});
test('A mutated completion copy cannot replace confirmed binding facts, extend expiry or rebase uncertainty', () => {
  const f = fixture(); try {
    const prepared = f.store.prepare(f.owner, context(), 'Approve', 'fixture_approve', Date.now() + 300000), lease = f.store.claim(prepared.id, f.owner, false)!;
    if (prepared.kind !== 'decision') throw Error();
    assert.equal(lease.kind, 'decision'); if (lease.kind !== 'decision') throw Error();
    lease.expectedRevision = '999'; lease.operationId = randomUUID(); lease.expires += 100000;
    assert.equal(f.store.settle(lease, f.owner, 'Uncertain'), true);
    const retained = f.store.get(prepared.id, f.owner)!; assert.equal(retained.kind, 'decision'); if (retained.kind !== 'decision') throw Error();
    assert.equal(retained.expectedRevision, prepared.expectedRevision); assert.equal(retained.operationId, prepared.operationId); assert.equal(retained.expires, prepared.expires);
    assert.equal(f.store.settle(retained, f.owner, 'Prepared'), false);
  } finally { f.close(); }
});
