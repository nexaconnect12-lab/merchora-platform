// Test-control only: never serves /api or fabricates business responses.
import https from 'node:https';

export const setupPhases = Object.freeze(['start', 'sign-in', 'account', 'business', 'slug-conflict', 'store',
  'isolation', 'settings', 'settings-conflict', 'secure-restore', 'provider-logout', 'signed-out-relaunch', 'complete']);

export function setupControlHandler({ realm, providerLogoutCompleted, onPhase = () => {} }) {
  if (!/^merchora-ios-integration-[a-f0-9]{32}$/.test(realm)) throw Error('Disposable setup realm required');
  const state = { phases: [], result: null, invalidEvents: 0, invalidReasons: {}, failureCode: null };
  const handler = (incoming, response) => {
    response.setHeader('cache-control', 'no-store');
    const deny = (status, reason) => { ++state.invalidEvents; state.invalidReasons[reason] = (state.invalidReasons[reason] ?? 0) + 1;
      response.writeHead(status); response.end(); };
    if (incoming.headers.host !== 'localhost:5544') { deny(404, 'host'); return; }
    if (incoming.url !== '/native-setup/' + realm) { deny(404, 'path'); return; }
    if (incoming.headers.authorization) { deny(404, 'authorization'); return; }
    if (incoming.method === 'GET') {
      response.writeHead(200, { 'content-type': 'application/json' });
      response.end(JSON.stringify({ providerLogoutCompleted: providerLogoutCompleted(), finished: state.result !== null,
        passed: state.result?.passed === true && state.result.count === 1 && state.invalidEvents === 0,
        phase: state.phases.at(-1) ?? 'none' }));
      return;
    }
    if (incoming.method !== 'POST') { deny(405, 'method'); return; }
    if (!/^application\/json(?:\s*;\s*charset=(?:utf-8|"utf-8"))?$/i.test(incoming.headers['content-type'] ?? '')) {
      deny(415, 'content-type'); return;
    }
    const chunks = []; let size = 0;
    incoming.on('data', chunk => { size += chunk.length; if (size <= 512) chunks.push(chunk); });
    incoming.on('end', () => {
      if (size > 512) { deny(413, 'size'); return; }
      let event;
      try { event = JSON.parse(Buffer.concat(chunks).toString('utf8')); } catch { deny(400, 'json'); return; }
      if (!event || Array.isArray(event) || typeof event !== 'object' || state.result !== null) { deny(409, 'terminal'); return; }
      const keys = Object.keys(event).sort().join(',');
      if (event.kind === 'phase' && keys === 'kind,phase' && event.phase === setupPhases[state.phases.length]) {
        state.phases.push(event.phase); onPhase(event.phase);
      } else if (event.kind === 'diagnostic' && keys === 'code,kind' && state.failureCode === null &&
          ['bootstrap', 'missing-test', 'semantics', 'ticker', 'invariant', 'assertion', 'other'].includes(event.code)) {
        state.failureCode = event.code;
      } else if (event.kind === 'result' && keys === 'count,kind,passed' && typeof event.passed === 'boolean' &&
          Number.isInteger(event.count) && event.count >= 0 && event.count <= 1 &&
          (!event.passed || (event.count === 1 && state.phases.length === setupPhases.length && state.failureCode === null))) {
        state.result = { passed: event.passed, count: event.count };
      } else {
        const reason = event.kind === 'phase' && keys === 'kind,phase'
          ? (setupPhases.includes(event.phase) ? 'phase-order' : 'unknown-phase')
          : 'event-schema';
        deny(400, reason); return;
      }
      response.writeHead(204); response.end();
    });
  };
  return { handler, state };
}

export async function createSetupControl(options) {
  const { handler, state } = setupControlHandler(options);
  const server = https.createServer(options.tls, handler);
  server.requestTimeout = 5000; server.headersTimeout = 5000; server.timeout = 5000;
  await new Promise((resolve, reject) => { server.once('error', reject); server.listen(5544, '127.0.0.1', resolve); });
  return { state, close: async () => { server.closeAllConnections(); await new Promise(resolve => server.close(resolve)); } };
}
