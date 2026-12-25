import test from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { setupControlHandler, setupPhases } from './ios-setup-control.mjs';
import { request } from './ios-native-fixture.mjs';

const realm = 'merchora-ios-integration-' + 'a'.repeat(32);
async function fixture(run) {
  const control = setupControlHandler({ realm, providerLogoutCompleted: () => true });
  const server = http.createServer(control.handler);
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const base = 'http://127.0.0.1:' + server.address().port;
  const send = (event, extra = {}) => request(base + '/native-setup/' + realm, { method: 'POST',
    headers: { host: 'localhost:5544', 'content-type': 'application/json' }, body: JSON.stringify(event), ...extra });
  const status = async () => JSON.parse((await send(null, { method: 'GET', body: undefined })).text);
  try { await run({ ...control, send, status, base }); }
  finally { server.closeAllConnections(); await new Promise(resolve => server.close(resolve)); }
}

test('native control requires every ordered phase and exactly one successful framework result', async () => {
  await fixture(async ({ send, status, state }) => {
    assert.equal((await status()).finished, false);
    for (const phase of setupPhases) assert.equal((await send({ kind: 'phase', phase }, {
      headers: { host: 'localhost:5544', 'content-type': 'application/json; charset=utf-8' } })).status, 204);
    assert.equal((await status()).passed, false);
    assert.equal((await send({ kind: 'result', passed: true, count: 1 })).status, 204);
    assert.deepEqual(state.phases, setupPhases);
    assert.deepEqual(await status(), { providerLogoutCompleted: true, finished: true, passed: true, phase: 'complete' });
    assert.equal((await send({ kind: 'result', passed: true, count: 1 })).status, 409);
    assert.equal((await status()).passed, false);
  });
});

test('XCTest can distinguish bootstrap, Flutter start and the browser handoff', async () => {
  await fixture(async ({ send, status }) => {
    assert.equal((await status()).phase, 'none');
    for (const phase of ['start', 'sign-in']) {
      assert.equal((await send({ kind: 'phase', phase })).status, 204);
      const progress = await status();
      assert.equal(progress.phase, phase);
      assert.equal(progress.finished, false);
      assert.equal(progress.passed, false);
    }
  });
});

test('native control never accepts missing/skipped tests, premature success or out-of-order phases', async () => {
  await fixture(async ({ send, status, state }) => {
    for (const event of [{ kind: 'phase', phase: 'sign-in' }, { kind: 'result', passed: true, count: 1 },
      { kind: 'result', passed: true, count: 0 }, { kind: 'result', passed: false, count: 2 }]) {
      assert.equal((await send(event)).status, 400);
    }
    assert.deepEqual(state.phases, []);
    assert.equal((await send({ kind: 'result', passed: false, count: 0 })).status, 204);
    assert.equal((await status()).finished, true); assert.equal((await status()).passed, false);
  });
});

test('native control rejects private payload fields, oversized data and arbitrary paths/methods', async () => {
  assert.throws(() => setupControlHandler({ realm: 'merchora', providerLogoutCompleted: () => false }));
  await fixture(async ({ send, state, base }) => {
    const rejected = await send({ kind: 'phase', phase: 'start', password: 'must-not-appear' });
    assert.equal(rejected.status, 400); assert.equal(rejected.text.includes('must-not-appear'), false);
    assert.equal((await send(null, { body: 'x'.repeat(513) })).status, 413);
    assert.equal((await send(null, { method: 'PUT' })).status, 405);
    assert.equal((await send(null, { headers: { host: 'localhost:5544', 'content-type': 'text/plain' } })).status, 415);
    assert.equal((await request(base + '/api/account/profile', { headers: { host: 'localhost:5544' } })).status, 404);
    assert.equal((await send(null, { headers: { host: 'localhost:5544', authorization: 'Bearer must-not-appear' } })).status, 404);
    assert.deepEqual(state.phases, []); assert.equal(state.result, null);
  });
});

test('native failure diagnostics accept fixed codes only and cannot turn into a successful result', async () => {
  await fixture(async ({ send, state, status }) => {
    assert.equal((await send({ kind: 'diagnostic', code: 'private failure details' })).status, 400);
    assert.equal((await send({ kind: 'diagnostic', code: 'semantics' })).status, 204);
    assert.equal(state.failureCode, 'semantics');
    assert.equal((await send({ kind: 'result', passed: false, count: 1 })).status, 204);
    assert.equal((await status()).passed, false);
  });
});
