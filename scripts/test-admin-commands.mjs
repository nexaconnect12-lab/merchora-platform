// Fresh owned PostgreSQL only. Suppress raw xUnit/SQL/token diagnostics and retain fixed outcomes.
import { spawn } from 'node:child_process';
import { startAdminPostgres } from '../apps/seller-web/tests/admin-postgres-fixture.mjs';
import { root } from './lib/development-tls.mjs';

let fixture, active, interrupted = false;
for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => { interrupted = true; active?.kill(); process.exitCode = 1; });
try {
  fixture = await startAdminPostgres();
  if (interrupted) throw Error();
  const args = ['test', 'tests/Merchora.Tests/Merchora.Tests.csproj', '-c', 'Release', '-m:1', '--filter', 'FullyQualifiedName~AdminCommandDatabaseTests', '--logger', 'console;verbosity=normal'];
  if (process.argv.includes('--no-build')) args.push('--no-build');
  const result = await new Promise((resolve, reject) => {
    active = spawn('dotnet', args, { cwd: root, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'], env: {
      ...process.env, MERCHORA_ADMIN_COMMAND_OWNED: '1', MERCHORA_ADMIN_COMMAND_DATABASE: fixture.connection } });
    let output = ''; const timer = setTimeout(() => active?.kill(), 180000);
    for (const pipe of [active.stdout, active.stderr]) pipe.on('data', value => { output = (output + value).slice(-524288); });
    active.once('error', () => { clearTimeout(timer); reject(Error()); });
    active.once('close', code => { clearTimeout(timer); active = undefined; resolve({ code, output }); });
  });
  for (const match of result.output.matchAll(/(?:Passed|Failed) Merchora\.Tests\.Live\.AdminCommandDatabaseTests\.([A-Za-z0-9_]+)(?=\s|\[)/g))
    console.log('ADMIN_COMMAND_CASE: ' + match[1]);
  if (interrupted || result.code !== 0 || !/Passed:\s+8\b/.test(result.output) || /Skipped:\s+[1-9]/.test(result.output)) throw Error();
  console.log('Disposable Admin command API/PostgreSQL gate: 8 passed, no skips.');
} catch { console.error('ADMIN_COMMAND_GATE_FAILED'); process.exitCode = 1; }
finally {
  try { await fixture?.close(); console.log('Removed owned Admin command PostgreSQL fixture.'); }
  catch { console.error('ADMIN_COMMAND_CLEANUP_FAILED'); process.exitCode = 1; }
}
