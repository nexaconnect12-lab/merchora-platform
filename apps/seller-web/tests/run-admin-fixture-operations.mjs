// Actual owned-container lifecycle tests. No provider/browser or shared service is involved.
import { fork } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import assert from 'node:assert/strict';
import { startAdminPostgres, docker, checkDatabaseOwner, removeOwnedDatabase } from './admin-postgres-fixture.mjs';

if (process.argv.includes('--child')) {
  let fixture;
  const mode = process.argv.at(-1);
  let finish;
  const interruption = new Promise(resolve => { finish = resolve; });
  process.on('SIGTERM', () => finish()); process.on('SIGINT', () => finish());
  process.on('message', message => { if (message === 'interrupt') finish(); });
  try {
    fixture = await startAdminPostgres(); process.send({ kind: 'ready', resource: fixture.resource });
    if (mode === 'assertion') throw Error('Injected assertion.');
    if (mode === 'deadline') await new Promise((_, reject) => setTimeout(() => reject(Error('Injected deadline.')), 30));
    if (mode === 'interrupt') { await interruption; process.exitCode = 1; }
  } catch { process.exitCode = 1; }
  finally {
    try { await fixture?.close(); process.send({ kind: 'cleaned' }); } catch { process.exitCode = 1; }
    process.disconnect();
  }
} else {
  let active, resource;
  try {
    // Inject a wrong-label result and a deletion error at the command boundary,
    // observe the actual container still exists, then use the owner-checked recovery path.
    const fixture = await startAdminPostgres(); resource = fixture.resource;
    try {
      await assert.rejects(removeOwnedDatabase(resource, async args => args[0] === 'inspect'
        ? { code: 0, text: 'tampered' } : docker(args)), /ownership refused/);
      await checkDatabaseOwner(resource);
      await assert.rejects(removeOwnedDatabase(resource, async args => args[0] === 'rm'
        ? { code: 1, text: '' } : docker(args)), /cleanup failed/);
      await checkDatabaseOwner(resource);
    } finally { await fixture.close(); resource = undefined; }
    console.log('ADMIN_OPERATIONS_PASS: ownership-refusal-and-cleanup-error-recovery');

    for (const mode of ['success', 'assertion', 'deadline', 'interrupt']) {
      let cleaned = false;
      await new Promise((resolve, reject) => {
        active = fork(fileURLToPath(import.meta.url), ['--child', mode], { windowsHide: true, stdio: ['ignore', 'pipe', 'pipe', 'ipc'] });
        // Never forward child/provider/engine output or exception payloads.
        active.stdout.resume(); active.stderr.resume();
        const timer = setTimeout(() => { active.kill('SIGKILL'); reject(Error('Lifecycle deadline.')); }, 60000);
        active.on('message', message => {
          if (message.kind === 'ready') {
            resource = message.resource;
            if (mode === 'interrupt') {
              // Windows TerminateProcess bypasses signal handlers; use the same cooperative
              // handler via IPC there. POSIX executes a real SIGTERM handler.
              if (process.platform === 'win32') active.send('interrupt'); else active.kill('SIGTERM');
            }
          }
          if (message.kind === 'cleaned') cleaned = true;
        });
        active.once('error', () => { clearTimeout(timer); reject(Error('Lifecycle process failed.')); });
        active.once('exit', code => {
          clearTimeout(timer); active = undefined;
          try { assert.equal(code, mode === 'success' ? 0 : 1); assert.equal(cleaned, true); assert.ok(resource); resolve(); }
          catch { reject(Error('Lifecycle outcome failed.')); }
        });
      });
      const result = await docker(['inspect', '--format', '{{.Id}}', resource.name]);
      assert.notEqual(result.code, 0); assert.match(result.text, /no such object|no such container/i); resource = undefined;
      console.log('ADMIN_OPERATIONS_PASS: ' + mode + '-cleanup');
    }
    console.log('Disposable Admin fixture operations: 5 passed.');
  } catch { console.error('ADMIN_OPERATIONS_FAILED'); process.exitCode = 1; }
  finally {
    active?.kill('SIGKILL');
    // Supervisor recovery is explicit and cannot erase an earlier test failure.
    if (resource) {
      try { await removeOwnedDatabase(resource); } catch { console.error('ADMIN_OPERATIONS_RECOVERY_FAILED'); process.exitCode = 1; }
    }
  }
}
