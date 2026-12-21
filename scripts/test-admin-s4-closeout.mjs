// Release-candidate gate. The report contains only explicit public fields and digests.
// Run from the repository root with all executable inputs committed or staged.
import assert from 'node:assert/strict';
import { execFile, execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync, renameSync, writeFileSync } from 'node:fs';
import { promisify } from 'node:util';

const hash = data => createHash('sha256').update(data).digest('hex');
const git = (...args) => execFileSync('git', args, { windowsHide: true, maxBuffer: 16 << 20 });
const inputs = ['.', ':(exclude)docs', ':(exclude)AGENTS.md'];
function revision() {
  git('diff', '--quiet', '--', ...inputs);
  assert.equal(git('ls-files', '--others', '--exclude-standard', '--', ...inputs).length, 0);
  return hash(git('ls-files', '-s', '-z', '--', ...inputs));
}
const reportPath = 'docs/testing/admin-s4-coverage.json';
const modes = [...readFileSync('.github/workflows/ci.yml','utf8')
  .matchAll(/run: node scripts\/test-review-persistence\.mjs (--sources?\S*) --no-build/g)].map(m => m[1]);
const key = row => row.slice(4,8).join('|');
function checkRows(rows) {
  assert.equal(rows.length, 162);
  assert.equal(new Set(rows.map(key)).size, 162);
  assert.equal(new Set(rows.map(r => r.slice(0,4).join('|'))).size, 1);
  assert.equal(new Set(rows.map(r => r[4])).size, 15);
  assert.equal(new Set(rows.map(r => r[4] + '/' + r[5])).size, 47);
  assert.equal(rows.filter(r => r[9] === 'Guarded').length, 59);
  assert.equal(rows.filter(r => r[9] === 'Fenced').length, 103);
  for (const r of rows) {
    assert.equal(r.length, 11);
    assert.match(r[0], /^[a-f0-9]{32}$/);
    assert.equal(r[2], 's4-owned/1');
    assert.equal(r[3], 'combined-admin');
    assert.match(r[4], /^DEP-(0[1-9]|1[0-5])$/);
    assert.match(r[8], /^SwbCombined(\.[a-z-]+)?$/);
    assert.match(r[10], /^[A-Fa-f0-9]{64}$/);
  }
}
async function run(program, args) {
  try {
    return (await promisify(execFile)(program, args, { windowsHide: true, maxBuffer: 8 << 20,
      env: { ...process.env, MERCHORA_S4_REPORT: '1' } })).stdout;
  } catch (e) {
    if (e.stdout?.includes('Removed owned review PostgreSQL fixture.')) console.log('Failed mode confirmed owned cleanup');
    for (const line of (e.stdout + '\n' + e.stderr).split(/\r?\n/))
      if (/^(REVIEW_DATABASE_(CASE: Failed|FAILURE_LINE:|FAILURE_TYPE:|SQLSTATE:|CLEANUP_FAILED)|SOURCE_PROVIDER_(FAILED_PHASE|FAILURE|[A-Z_]+_CLEANUP_FAILED))[\w :.-]*$/.test(line))
        console.error(line);
    throw Error('Gate failed');
  }
}
const node = (...args) => run(process.execPath, args);
const assembly = () => hash(readFileSync('tests/Merchora.Tests/bin/Release/net10.0/Merchora.Tests.dll'));
const gates = new Map();
let rows;
async function postgres(mode) {
  console.log('Running ' + mode);
  const output = await node('scripts/test-review-persistence.mjs', mode, '--no-build');
  const cases = [...output.matchAll(/^REVIEW_DATABASE_CASE: Passed (\w+)/gm)].map(m => m[1]);
  const total = Number(output.match(/PostgreSQL gate: (\d+) passed, no skips\./)?.[1]);
  assert.ok(total > 0 && cases.length === total && new Set(cases).size === total);
  assert.ok(output.includes('Removed owned review PostgreSQL fixture.'));
  if (mode === '--source-withdrawal-sweep') {
    rows = [...output.matchAll(/^S4_OBS (.+)$/gm)].map(m => JSON.parse(m[1]));
    checkRows(rows);
    assert.ok(cases.includes('SwbCombined'));
  }
  gates.set(mode, { passed: total, cleanup: 'passed', casesSha256: hash(cases.sort().join('\n')) });
  console.log(mode + ' passed ' + total + ' with cleanup');
}
async function main() {
  const inputSha256 = revision();
  assert.equal(new Set(modes).size, 21);
  assert.equal(modes.length, 21);
  console.log('Building the release candidate');
  await run('dotnet', ['build', 'Merchora.slnx', '-c', 'Release', '-m:1', '--no-restore']);
  const assemblySha256 = assembly();
  const offline = await run('dotnet', ['test','tests/Merchora.Tests/Merchora.Tests.csproj','-c','Release',
    '--no-build','--filter','Category!=Live']);
  assert.match(offline, /Failed:\s+0,\s+Passed:\s+\d+,\s+Skipped:\s+0/);
  const deterministic = Number(offline.match(/Passed:\s+(\d+)/)[1]);
  console.log('Deterministic tests passed ' + deterministic);
  const contracts = await node('--test', 'apps/seller-web/tests/source-provider-contract.test.mjs');
  assert.match(contracts, /skipped 0/);
  const providerContracts = Number(contracts.match(/pass (\d+)/)?.[1]);
  assert.ok(providerContracts > 0);
  console.log('Running genuine provider cutover');
  const provider = await node('apps/seller-web/tests/run-source-provider-network.mjs', '--cutover');
  const phases = [...provider.matchAll(/^SOURCE_PROVIDER_PASS: ([a-z0-9-]+)$/gm)].map(m => m[1]);
  assert.equal(new Set(phases).size, 9);
  assert.ok(provider.includes('SOURCE_PROVIDER_CLEANUP_PASS:'));
  const versions = provider.match(/SOURCE_PROVIDER_VERSIONS: (Keycloak=[\d.]+ PostgreSQL=[\d.]+ Chromium=[\d.]+)/)[1];
  console.log(versions + ' passed with cleanup');
  // Keep each live mode in its own driver and database. Stop scheduling on failure.
  for (const mode of modes) await postgres(mode);
  assert.equal(revision(), inputSha256);
  assert.equal(assembly(), assemblySha256);
  checkRows(rows);
  const [fixture, build, format, owner] = rows[0];
  const report = { inputSha256, assemblySha256, build, format, owner, fixture,
    managedEnabledBefore: false, managedEnabledAfter: false, deterministic, providerContracts,
    provider: { versions, phases, cleanup: 'passed' }, postgres: Object.fromEntries(modes.map(m => [m, gates.get(m)])),
    paths: 15, requirements: 47, guarded: 59, fenced: 103, unknown: 0, skipped: 0, failures: 0,
    columns: ['path','action','surface','entry','test','disposition','evidenceSha256','result'],
    variants: rows.map(r => [...r.slice(4),'passed']) };
  writeFileSync(reportPath + '.tmp', JSON.stringify(report, null, 2) + '\n', { flag: 'wx' });
  renameSync(reportPath + '.tmp', reportPath);
  console.log('S4 disposable closeout passed. Managed scopes off.');
}
main().catch(() => { console.error('S4 closeout failed. No new report issued.'); process.exitCode = 1; });
