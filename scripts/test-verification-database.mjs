import { randomBytes, randomUUID } from 'node:crypto';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

// A fresh container, never an existing Compose/database service. No persistent volumes.
const root = fileURLToPath(new URL('../', import.meta.url));
const suffix = randomUUID().replaceAll('-', '');
const name = `merchora-verification-${suffix}`;
const password = randomBytes(32).toString('hex');
const label = 'merchora.verification-fixture';
let created = false;
let active;
let interrupted = false;
const redact = value => value.replaceAll(password, '[redacted]');
async function run(command, args, env = process.env, show = false, cleanup = false) {
  if (interrupted && !cleanup) throw new Error('Fixture interrupted.');
  return await new Promise((resolve, reject) => {
    const child = spawn(command, args, { cwd: root, env, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'] });
    active = child;
    let output = '';
    child.stdout.on('data', data => { output += data; });
    child.stderr.on('data', data => { output += data; });
    child.on('error', () => reject(new Error(`Could not launch ${command}.`)));
    child.on('close', code => { active = undefined; if (show) process.stdout.write(redact(output)); resolve({ code, output }); });
  });
}
for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => { interrupted = true; active?.kill(); process.exitCode = 1; });
try {
  const start = await run('docker', ['run', '--detach', '--name', name, '--label', `${label}=${suffix}`,
    '--env', 'POSTGRES_PASSWORD', '--env', 'POSTGRES_DB=verification_disposable', '--publish', '127.0.0.1::5432',
    'postgres:17.7'], { ...process.env, POSTGRES_PASSWORD: password });
  if (start.code !== 0) throw new Error('Disposable PostgreSQL container could not start. Check Docker and the postgres:17.7 image.');
  created = true;
  let ready = false;
  for (let attempt = 0; attempt < 60; attempt++) {
    if ((await run('docker', ['exec', name, 'pg_isready', '-U', 'postgres', '-d', 'verification_disposable'])).code === 0) { ready = true; break; }
    await new Promise(resolve => setTimeout(resolve, 500));
  }
  if (!ready) throw new Error('Disposable PostgreSQL readiness timed out.');
  const portResult = await run('docker', ['port', name, '5432/tcp']);
  const match = /^127\.0\.0\.1:(\d+)\s*$/.exec(portResult.output);
  if (portResult.code !== 0 || !match) throw new Error('Expected loopback-only fixture port.');
  const args = ['test', 'tests/Merchora.Tests/Merchora.Tests.csproj', '-c', 'Release', '-m:1',
    '--filter', 'FullyQualifiedName~VerificationDatabaseTests', '--logger', 'console;verbosity=normal'];
  if (process.argv.includes('--no-build')) args.push('--no-build');
  const result = await run('dotnet', args, { ...process.env, MERCHORA_VERIFICATION_OWNED: '1',
    MERCHORA_VERIFICATION_DATABASE: `Host=127.0.0.1;Port=${match[1]};Database=verification_disposable;Username=postgres;Password=${password};Include Error Detail=false;Log Parameters=false` }, true);
  if (result.code !== 0 || !/Passed:\s+8\b/.test(result.output) || /Skipped:\s+[1-9]/.test(result.output))
    throw new Error('Disposable verification persistence/read gate failed or did not execute all eight tests.');
  console.log('Disposable PostgreSQL verification persistence/reads: 8 passed, no skips.');
} catch (error) {
  console.error(redact(error.message)); process.exitCode = 1;
} finally {
  if (created) {
    const ownership = await run('docker', ['inspect', '--format', `{{index .Config.Labels "${label}"}}`, name], process.env, false, true);
    if (ownership.code !== 0 || ownership.output.trim() !== suffix) {
      console.error('Fixture ownership check failed; container cleanup refused.'); process.exitCode = 1;
    } else if ((await run('docker', ['rm', '--force', name], process.env, false, true)).code !== 0) {
      console.error('Owned PostgreSQL container cleanup failed.'); process.exitCode = 1;
    } else console.log('Removed owned disposable PostgreSQL container.');
  }
}
