// Owned disposable PostgreSQL only; raw framework/SQL/private assertion diagnostics never leave this driver.
import { spawn } from 'node:child_process';
import { startAdminPostgres } from '../apps/seller-web/tests/admin-postgres-fixture.mjs';
import { root } from './lib/development-tls.mjs';

const sweep = process.argv.includes('--source-withdrawal-sweep');
const inventory = process.argv.includes('--source-inventory');
const lifecycleFlow = process.argv.includes('--source-lifecycle-flow');
const stepConsumption = process.argv.includes('--source-step-consumption');
const stepReads = process.argv.includes('--source-step-reads');
const candidateStep = process.argv.includes('--source-candidate-steps');
const candidateRoot = process.argv.includes('--source-candidate-roots');
const callback = process.argv.includes('--source-claimed-callback');
const consent = process.argv.includes('--source-challenge-consent');
const reservation = process.argv.includes('--source-challenge-reservations');
const challenge = process.argv.includes('--source-candidate-challenge');
const candidateSessions = process.argv.includes('--source-candidate-sessions');
const issuance = process.argv.includes('--source-session-issuance');
const sessionSource = process.argv.includes('--source-sessions');
const lifecycleSource = process.argv.includes('--source-lifecycle-reads');
const decisionSource = process.argv.includes('--source-decisions');
const completionSource = process.argv.includes('--source-completions');
const cutover = process.argv.includes('--source-cutover');
const v2 = process.argv.includes('--v2');
const lifecycle = process.argv.includes('--lifecycle');
const security = process.argv.includes('--security-api');
const candidate = process.argv.includes('--candidate-broker');
const web = process.argv.includes('--security-web');
const source = process.argv.includes('--sources');
const acquisition = process.argv.includes('--source-acquisition');
const sourceService = process.argv.includes('--source-service');
const expected = sweep ? 7 : inventory ? 3 : lifecycleFlow ? 5 : stepConsumption ? 19 : stepReads ? 17 : candidateStep ? 17 : candidateRoot ? 15 : callback ? 14 : consent ? 28 : reservation ? 26 : challenge ? 18 : candidateSessions ? 21 : issuance ? 14 : sessionSource ? 16 : lifecycleSource ? 22 : decisionSource ? 25 : completionSource ? 20 : cutover ? 18 : sourceService ? 20 : acquisition ? 20 : source ? 31 : web ? 10 : candidate ? 10 : security ? 20 : lifecycle ? 19 : v2 ? 10 : 12;
let fixture, active, interrupted = false;
for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => { interrupted = true; active?.kill(); process.exitCode = 1; });
try {
  fixture = await startAdminPostgres(); if (interrupted) throw Error();
  const filter = sweep ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Swb' : inventory ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Sia' : lifecycleFlow ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Sfl' : stepConsumption ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Spc' : stepReads ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Spe' : candidateStep ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Spt' : candidateRoot ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Spr' : callback ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Scc' : consent ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Soc' : reservation ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Scr' : challenge ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Sch' : candidateSessions ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Scs' : issuance ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Ssi' : sessionSource ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Sbs' : lifecycleSource ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Slr' : decisionSource ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Dsw' : completionSource ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Cpw' : cutover ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Scv' : sourceService ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Ssv' : acquisition ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Sai' : source ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Spi' : web ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Swi' : candidate ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Cbi' : security ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Sapi' : lifecycle ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.Lbi' : v2 ? 'FullyQualifiedName~ReviewPersistenceDatabaseTests.V2' : 'FullyQualifiedName~ReviewPersistenceDatabaseTests&FullyQualifiedName!~ReviewPersistenceDatabaseTests.V2&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Lbi&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Sapi&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Cbi&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Swi&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Spi&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Sai&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Ssv&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Scv&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Cpw&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Dsw&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Slr&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Sbs&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Ssi&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Scs&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Sch&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Scr&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Soc&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Scc&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Spr&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Spt&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Spe&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Spc&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Sfl&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Sia&FullyQualifiedName!~ReviewPersistenceDatabaseTests.Swb';
  const args = ['test', 'tests/Merchora.Tests/Merchora.Tests.csproj', '-c', 'Release', '-m:1', '--filter', filter, '--logger', 'console;verbosity=normal'];
  if (process.argv.includes('--no-build')) args.push('--no-build');
  const result = await new Promise((resolve, reject) => {
    active = spawn('dotnet', args, { cwd: root, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'], env: {
      ...process.env, MERCHORA_REVIEW_OWNED: '1', MERCHORA_REVIEW_DATABASE: fixture.connection } });
    let output = ''; const timer = setTimeout(() => active?.kill(), process.env.MERCHORA_S4_REPORT === '1' ? 600000 : 180000);
    for (const pipe of [active.stdout, active.stderr]) pipe.on('data', value => { output = (output + value).slice(-524288); });
    active.once('error', () => { clearTimeout(timer); reject(Error()); });
    active.once('close', code => { clearTimeout(timer); active = undefined; resolve({ code, output }); });
  });
  for (const match of result.output.matchAll(/(Passed|Failed) Merchora\.Tests\.Live\.ReviewPersistenceDatabaseTests\.([A-Za-z0-9_]+)(?=\s|\[)/g))
    console.log('REVIEW_DATABASE_CASE: ' + match[1] + ' ' + match[2]);
  if (interrupted || result.code !== 0 || !new RegExp(`Passed:\\s+${expected}\\b`).test(result.output) || /Skipped:\s+[1-9]/.test(result.output)) {
    for (const line of new Set([...result.output.matchAll(/((?:Review(?:V2)?(?:Persistence|Lifecycle|SecurityApi|CandidateBroker|SecurityWeb)DatabaseTests|SourcePersistenceDatabaseTests|SourceAcquisitionDatabaseTests|SourceServiceDatabaseTests|DisposableSourceCutover|SourceFenceDatabaseTests|SourceWithdrawalSweepDatabaseTests|SourceInventoryDatabaseTests|SourceLifecycleFlowDatabaseTests|SourceStepConsumptionDatabaseTests|SourceStepReadDatabaseTests|SourceCandidateStepDatabaseTests|SourceCandidateRootDatabaseTests|SourceClaimedCallbackDatabaseTests|SourceOperationConsentDatabaseTests|SourceReservationDatabaseTests|SourceChallengeDatabaseTests|SourceCandidateSessionDatabaseTests|SourceSessionIssuanceDatabaseTests|SourceSessionDatabaseTests|SourceLifecycleReadDatabaseTests|SourceDecisionDatabaseTests|SourceCompletionDatabaseTests|SourceCutoverDatabaseTests|SourceServiceFactory|GeneratedSourceFixture|ReviewV2SecurityFactory)\.cs):line (\d+)/g)].map(m => m[1] + ':' + m[2]))) console.error('REVIEW_DATABASE_FAILURE_LINE: ' + line);
    for (const code of new Set([...result.output.matchAll(/Npgsql\.PostgresException[^\r\n]*?\b([0-9A-Z]{5}):/g)].map(m => m[1]))) console.error('REVIEW_DATABASE_SQLSTATE: ' + code);
    for (const type of ['NpgsqlException','TimeoutException','SocketException','InvalidOperationException', 'ArgumentException', 'JsonException', 'NotSupportedException', 'XunitException', 'CryptographicException', 'KeyNotFoundException', 'IOException', 'ArgumentOutOfRangeException'])
      if (result.output.includes(type)) console.error('REVIEW_DATABASE_FAILURE_TYPE: ' + type);
    if (security || sourceService) for (const match of result.output.matchAll(/(?:Expected|Actual):\s+(OK|Unauthorized|Forbidden|BadRequest|NotFound|ServiceUnavailable|TooManyRequests)\b/g)) console.error('SECURITY_API_STATUS: ' + match[0].trim());
    throw Error();
  }
  if (sweep && process.env.MERCHORA_S4_REPORT === '1') {
    const rows = [...result.output.matchAll(/S4_OBS (\[[^\r\n]+\])/g)].map(m => JSON.parse(m[1]));
    if (rows.length !== 162) throw Error();
    for (const row of rows) {
      if (row.length !== 11 || !row.every(x => typeof x === 'string' && /^[a-zA-Z0-9.+_/-]{1,160}$/.test(x))) throw Error();
      console.log('S4_OBS ' + JSON.stringify(row));
    }
  }
  console.log(`Disposable ${sweep ? 'S4 authenticated withdrawal sweep' : inventory ? 'S4 generated role inventory' : lifecycleFlow ? 'consolidated source lifecycle flow' : stepConsumption ? 'source-bound step consumption' : stepReads ? 'stored candidate step eligibility' : candidateStep ? 'source candidate step derivation' : candidateRoot ? 'source candidate root consumption' : callback ? 'claimed challenge callback eligibility' : consent ? 'operation consent and one-shot claim' : reservation ? 'source-bound challenge reservations' : challenge ? 'source-bound candidate challenge eligibility' : candidateSessions ? 'source-bound candidate sessions' : issuance ? 'source-bound security session issuance' : sessionSource ? 'source-bound session validation/revocation' : lifecycleSource ? 'issued security session lifecycle projections' : decisionSource ? 'source-bound decisions/independent dependency locking' : completionSource ? 'source-bound completion/dependency locking' : cutover ? 'staged source cutover/fences' : sourceService ? 'authenticated scoped source admission/deny-only withdrawal service' : acquisition ? 'generated source mTLS/assertion/provenance/acquisition' : source ? 'source admission/dependency/withdrawal/manifest' : web ? 'v2 security confirmation/session/intent' : candidate ? 'v2 candidate challenge/session/root/step' : security ? 'private v2 security API/TLS/session' : lifecycle ? 'v2 lifecycle/proof/session/outbox' : v2 ? 'v2 reference/receipt/binding' : 'policy/input/completion/lifecycle'} PostgreSQL gate: ${expected} passed, no skips.`);
} catch { console.error('REVIEW_DATABASE_GATE_FAILED'); process.exitCode = 1; }
finally {
  try { if (fixture) { await fixture.close(); console.log('Removed owned review PostgreSQL fixture.'); } }
  catch { console.error('REVIEW_DATABASE_CLEANUP_FAILED'); process.exitCode = 1; }
}
