// CI-only macOS runner. No credentials are embedded in Dart defines, arguments or output.
import { spawn, spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, appendFileSync, writeFileSync } from 'node:fs';
import { resolve, join, sep } from 'node:path';
import { randomBytes, randomUUID, X509Certificate } from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { createServer } from 'node:net';
import assert from 'node:assert/strict';
import { createFixturePki } from './ios-native-pki.mjs';
import { createIOSFixture, request } from './ios-native-fixture.mjs';
import { countsSql, seedForeignSql, postconditionsSql, verifyCounts } from './ios-setup-database.mjs';
import { createSetupControl, setupPhases } from './ios-setup-control.mjs';

const root = resolve(fileURLToPath(new URL('../../../', import.meta.url)));
const mobile = join(root, 'apps/seller-mobile');
const phaseNames = new Set(['launch', 'provider-login', 'provider-form-scroll', 'provider-viewport-refresh', 'provider-fields-ready', 'provider-username-focused', 'provider-username-entered', 'provider-username-refocus', 'provider-password-focused', 'provider-credentials-entered', 'provider-submitted', 'private-stores', 'private-detail', 'pagination', 'process-restoration', 'provider-logout', 'logout-confirmation', 'logout-submitted', 'local-signout', 'signed-out-relaunch', 'passed', 'setup-assist-ready', 'setup-assist-complete']);
let phase = 'preflight', directory, device, keycloak, fixture, nativeControl;
let uiPassed = false, apiHost, gatewayHost, postgresStarted = false, pgEnv, pgBin;
const foreignTenant = randomUUID(), foreignStore = randomUUID();
const children = new Set();
function host(command, args, options = {}) {
  const child = spawn(command, args, { detached: true, stdio: 'ignore', ...options });
  child.on('error', () => {}); children.add(child);
  if (!child.pid) throw Error('Owned backend did not start');
  return child;
}
function sql(input) {
  const result = spawnSync(join(pgBin, 'psql'), ['-X', '-q', '-A', '-t', '-v', 'ON_ERROR_STOP=1'],
    { env: pgEnv, input, encoding: 'utf8', timeout: 30000, maxBuffer: 1048576 });
  if (result.status !== 0) throw Error('Owned SQL check failed');
  return result.stdout.trim();
}
async function health(url, child) {
  const deadline = Date.now() + 180000;
  while (Date.now() < deadline) {
    if (child.exitCode !== null || child.signalCode !== null) throw Error('Owned backend exited');
    try { if ((await request(url)).status === 200) return; } catch {}
    await new Promise(r => setTimeout(r, 500));
  }
  throw Error('Owned backend readiness timeout');
}

async function run(command, args, { cwd = root, env = process.env, collect = false, timeout = 180000 } = {}) {
  return new Promise((resolvePromise, reject) => {
    const child = spawn(command, args, { cwd, env, detached: true, stdio: ['ignore', 'pipe', 'pipe'] });
    children.add(child);
    let text = '', pending = '', timedOut = false, settled = false, forceTimer, drainTimer;
    const reportedCategories = new Set();
    const signal = value => { try { process.kill(-child.pid, value); } catch {} };
    const finish = code => {
      if (settled) return;
      settled = true;
      clearTimeout(timer); clearTimeout(forceTimer); clearTimeout(drainTimer);
      child.stdout?.destroy(); child.stderr?.destroy(); child.unref();
      if (timedOut) console.error('iOS owned command exceeded its deadline at: ' + phase);
      else if (code !== 0) console.error('iOS owned command exited at: ' + phase + ' (code ' + (Number.isInteger(code) ? code : 'signal') + ')');
      code === 0 && !timedOut ? resolvePromise(text) : reject(Error('Owned command failed'));
    };
    const timer = setTimeout(() => {
      timedOut = true; signal('SIGTERM');
      forceTimer = setTimeout(() => { signal('SIGKILL'); finish(null); }, 5000);
    }, timeout);
    const output = chunk => {
      if (collect && text.length < 1048576) text += chunk;
      pending += chunk;
      const lines = pending.split(/\r?\n/); pending = lines.pop().slice(-2000);
      for (const line of lines) {
        const match = line.match(/IOS_BROWSER_PHASE: ([a-z-]+)/);
        if (match && phaseNames.has(match[1])) {
          phase = match[1]; uiPassed ||= phase === 'setup-assist-complete';
          console.log('iOS native phase: ' + phase);
        }
        const setup = line.match(/MOBILE_SETUP_PHASE: ([a-z-]+)/);
        if (setup && new Set(['start','sign-in','account','business','slug-conflict','store','isolation','settings','settings-conflict','secure-restore','provider-logout','signed-out-relaunch','complete']).has(setup[1])) {
          phase = 'setup-' + setup[1]; console.log('iOS native setup phase: ' + setup[1]);
        }
        const location = line.match(/native_setup_test.dart:(\d+):\d+/);
        if (location) console.log('iOS setup assertion source line: ' + location[1]);
        const diagnostic = line.match(/IOS_BROWSER_DIAGNOSTIC: host=[0-4] state=\d+ web=\d+ text=\d+ secure=\d+ alerts=\d+/);
        if (diagnostic) console.log(diagnostic[0]);
        const appDiagnostic = line.match(/IOS_APP_DIAGNOSTIC: signin=[01] enabled=[01] failed=[01] cancelled=[01]/);
        if (appDiagnostic) console.log(appDiagnostic[0]);
        const inputDiagnostic = line.match(/IOS_INPUT_DIAGNOSTIC: username=[01] secureField=[012]/);
        if (inputDiagnostic) console.log(inputDiagnostic[0]);
        const alertDiagnostic = line.match(/IOS_ALERT_DIAGNOSTIC: host=[0-4] passwordPrompt=[01] merchoraPrompt=[01] later=[01] open=[01]/);
        if (alertDiagnostic) console.log(alertDiagnostic[0]);
        const providerDiagnostic = line.match(/IOS_PROVIDER_DIAGNOSTIC: host=[0-4] labels=\d+ usernameLabel=[01] secureLabel=[01] networkError=[01]/);
        if (providerDiagnostic) console.log(providerDiagnostic[0]);
        const issue = line.match(/NativeBrowserTests\.swift:(\d+)(?::\d+)?: error:/);
        if (!['public-dependency-restore', 'public-build-configuration', 'build-for-testing'].includes(phase) && /error|failed|failure/i.test(line)) {
          const categories = ['keyboard focus', 'not hittable', 'Failed to get matching snapshot', 'Failed to get matching elements',
            'Failed to synthesize event', 'Timed out', 'execution time allowance', 'Failed to scroll'];
          const category = categories.find(value => line.toLowerCase().includes(value.toLowerCase()));
          if (category && !reportedCategories.has(category)) {
            reportedCategories.add(category); console.log('iOS native interaction category: ' + category);
          }
        }
        if (issue && !['public-dependency-restore', 'public-build-configuration', 'build-for-testing'].includes(phase)) {
          const categories = ['XCTUnwrap failed', 'XCTAssertTrue failed', 'XCTAssertFalse failed', 'keyboard focus',
            'not hittable', 'Failed to get matching snapshot', 'Failed to synthesize event', 'Timed out'];
          const category = categories.find(value => line.includes(value)) || 'native assertion or interaction';
          console.log('iOS native issue: source line ' + issue[1] + ', ' + category);
        }
        if (phase === 'build-for-testing' && /NativeBrowserTests\.swift:\d+:\d+: error:/.test(line)) {
          // This phase has no secret environment. Emit only source compiler diagnostics.
          console.log('iOS test compiler: ' + line.slice(line.indexOf('NativeBrowserTests.swift:')).slice(0, 300));
        }
        if (['public-dependency-restore', 'public-build-configuration', 'build-for-testing'].includes(phase) &&
            /error:|Error:|failed|Could not|requires|must specify|Unable to|Downloading|Building flutter tool|Resolving dependencies|Got dependencies/i.test(line)) {
          // Build commands have no fixture credentials and cannot contact a login form.
          console.log('iOS public build diagnostic: ' + line.trim().slice(0, 400));
        }
      }
    };
    child.stdout.on('data', output);
    child.stderr.on('data', output);
    child.on('error', () => finish(-1));
    child.on('exit', code => {
      if (timedOut || settled) return;
      drainTimer = setTimeout(() => {
        console.log('iOS owned command bounded output drain at: ' + phase);
        finish(code);
      }, 1000);
    });
    child.on('close', code => { if (!timedOut) finish(code); });
  });
}

async function freePort(port) {
  await new Promise((resolvePromise, reject) => {
    const probe = createServer(); probe.once('error', reject);
    probe.listen(port, '127.0.0.1', () => probe.close(resolvePromise));
  });
}

try {
  if (process.platform !== 'darwin' || process.env.CI !== 'true') throw Error('Disposable macOS CI required');
  await Promise.all([8080, 8443, 5443, 5544, 15432, 15100, 15000].map(freePort));
  mkdirSync(join(root, '.artifacts'), { recursive: true });
  directory = mkdtempSync(join(root, '.artifacts/ios-setup-'));
  createFixturePki(directory);
  const realmName = 'merchora-ios-integration-' + randomUUID().replaceAll('-', '');
  const issuer = 'https://localhost:8443/realms/' + realmName, api = 'https://localhost:5443';
  // Compile while the owned simulator is shut down and before starting the JVM.
  phase = 'owned-simulator';
  const inventory = JSON.parse(await run('xcrun', ['simctl', 'list', 'devices', 'available', '-j'], { collect: true }));
  const compatible = Object.entries(inventory.devices).filter(([runtime]) => runtime.includes('.iOS-'))
    .flatMap(([, devices]) => devices).filter(d => d.isAvailable && d.state === 'Shutdown' && d.name.startsWith('iPhone'));
  assert.ok(compatible.length);
  device = (await run('xcrun', ['simctl', 'clone', compatible.at(-1).udid, 'MerchoraSetupGate'], { collect: true })).trim();
  assert.match(device, /^[A-Fa-f0-9-]{36}$/);
  if (process.env.GITHUB_ENV) appendFileSync(process.env.GITHUB_ENV, `MERCHORA_IOS_SETUP_DEVICE=${device}\n`);
  phase = 'public-dependency-restore';
  const flutter = join(root, '.artifacts/toolchains/flutter/bin/flutter');
  await run(flutter, ['pub', 'get', '--enforce-lockfile'], { cwd: mobile, timeout: 900000 });
  phase = 'public-build-configuration';
  await run(flutter, ['build', 'ios', '--config-only', '--simulator', '--debug', '-t', 'integration_test/ios_native_setup.dart',
    '--dart-define=MERCHORA_NATIVE_IOS_XCTEST=true',
    '--dart-define=MERCHORA_ISSUER=' + issuer, '--dart-define=MERCHORA_API=' + api, '--dart-define=MERCHORA_SETUP_FOREIGN_TENANT=' + foreignTenant, '--dart-define=MERCHORA_SETUP_FOREIGN_STORE=' + foreignStore], { cwd: mobile, timeout: 900000 });
  const args = ['-workspace', 'Runner.xcworkspace', '-scheme', 'NativeBrowser', '-configuration', 'Debug',
    '-sdk', 'iphonesimulator', '-destination', 'id=' + device, '-derivedDataPath', join(directory, 'xcode'),
    '-parallel-testing-enabled', 'NO', '-hideShellScriptEnvironment'];
  phase = 'build-for-testing';
  await run('xcodebuild', ['build-for-testing', ...args], { cwd: join(mobile, 'ios'), timeout: 900000 });
  phase = 'real-backend-build';
  await run('dotnet', ['tool', 'restore']);
  await run('dotnet', ['build', 'Merchora.slnx', '-c', 'Release', '-m:1'], { timeout: 900000 });
  pgBin = process.env.MERCHORA_PG_BIN;
  assert.ok(pgBin && pgBin.startsWith('/') && !pgBin.includes('..'));
  assert.match(await run(join(pgBin, 'postgres'), ['--version'], { collect: true }), /PostgreSQL\) 17\./);
  const dbPassword = randomBytes(32).toString('hex');
  writeFileSync(join(directory, 'pg-password'), dbPassword, { mode: 0o600, flag: 'wx' });
  const data = join(directory, 'postgres');
  await run(join(pgBin, 'initdb'), ['-D', data, '-U', 'merchora_ios', '--auth=scram-sha-256', '--pwfile=' + join(directory, 'pg-password')]);
  appendFileSync(join(data, 'postgresql.conf'), "\nlisten_addresses='127.0.0.1'\nport=15432\nunix_socket_directories=''\n");
  await run(join(pgBin, 'pg_ctl'), ['-D', data, '-l', join(directory, 'postgres.log'), '-w', 'start']);
  postgresStarted = true;
  pgEnv = { ...process.env, PGHOST: '127.0.0.1', PGPORT: '15432', PGUSER: 'merchora_ios', PGPASSWORD: dbPassword, PGDATABASE: 'postgres' };
  sql('CREATE DATABASE merchora_ios_setup;'); pgEnv.PGDATABASE = 'merchora_ios_setup';
  const backendEnv = { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development',
    ConnectionStrings__Platform: 'Host=127.0.0.1;Port=15432;Database=merchora_ios_setup;Username=merchora_ios;Password=' + dbPassword,
    Identity__Authority: issuer,
    Identity__DevelopmentMetadataAddress: 'http://localhost:8080/realms/' + realmName + '/.well-known/openid-configuration',
    Logging__LogLevel__Default: 'Warning', Logging__LogLevel__Microsoft: 'Warning' };
  phase = 'real-database-migrations';
  await run('dotnet', ['ef', 'database', 'update', '--project', 'services/platform/Merchora.Infrastructure', '--configuration', 'Release', '--no-build'], { env: backendEnv });
  const adminPassword = randomBytes(32).toString('hex'), password = randomBytes(32).toString('hex');
  phase = 'owned-keycloak-startup';
  keycloak = spawn(join(root, '.artifacts/toolchains/keycloak-26.4.7/bin/kc.sh'), ['start-dev',
    '--http-host=127.0.0.1', '--http-port=8080', '--hostname=https://localhost:8443', '--proxy-headers=xforwarded', '--hostname-backchannel-dynamic=true', '--db=dev-file'], {
    cwd: directory, detached: true, stdio: ['ignore', 'pipe', 'pipe'], env: { ...process.env,
      KC_BOOTSTRAP_ADMIN_USERNAME: 'ios-fixture-admin', KC_BOOTSTRAP_ADMIN_PASSWORD: adminPassword,
      JAVA_OPTS_APPEND: '-Xms128m -Xmx768m -XX:ActiveProcessorCount=2',
    },
  });
  let memoryFaultReported = false;
  const observeIdentity = chunk => {
    if (!memoryFaultReported && /OutOfMemoryError|Cannot allocate memory/.test(chunk.toString('utf8'))) {
      memoryFaultReported = true; console.error('iOS owned identity resource failure: memory');
    }
  };
  keycloak.stdout.on('data', observeIdentity); keycloak.stderr.on('data', observeIdentity);
  keycloak.on('error', () => {});
  if (!keycloak.pid) throw Error('Owned identity host did not start');
  const deadline = Date.now() + 180000;
  let ready = false;
  while (Date.now() < deadline) {
    try { ready = (await request('http://127.0.0.1:8080/realms/master/.well-known/openid-configuration')).status === 200; } catch {}
    if (ready) break;
    if (keycloak.exitCode !== null) throw Error('Owned identity host exited');
    await new Promise(r => setTimeout(r, 500));
  }
  if (!ready) throw Error('Owned identity readiness timeout');
  phase = 'fixture-and-tls';
  fixture = await createIOSFixture({ directory, adminPassword, password, realmName, realApiBackend: 'http://127.0.0.1:15000' });
  assert.equal(fixture.issuer, issuer); assert.equal(fixture.api, api);
  const ca = readFileSync(join(directory, 'ca.pem'));
  let untrustedDenied = false;
  try { await request(fixture.issuer + '/.well-known/openid-configuration'); } catch { untrustedDenied = true; }
  assert.ok(untrustedDenied);
  const discovery = await request(fixture.issuer + '/.well-known/openid-configuration', { ca });
  assert.equal(discovery.status, 200); assert.equal(JSON.parse(discovery.text).issuer, fixture.issuer);
  phase = 'real-backend-startup';
  sql(seedForeignSql({ issuer, foreignSubject: fixture.foreignSubject, tenant: foreignTenant, store: foreignStore }));
  const before = JSON.parse(sql(countsSql()));
  assert.deepEqual(before, [1,1,1,1,1,1,0]);
  apiHost = host('dotnet', [join(root, 'services/platform/Merchora.Api/bin/Release/net10.0/Merchora.Api.dll')],
    { cwd: join(root, 'services/platform/Merchora.Api'), env: { ...backendEnv, ASPNETCORE_URLS: 'http://127.0.0.1:15100' } });
  await health('http://127.0.0.1:15100/health/ready', apiHost);
  gatewayHost = host('dotnet', [join(root, 'services/api-gateway/Merchora.Gateway/bin/Release/net10.0/Merchora.Gateway.dll')],
    { cwd: join(root, 'services/api-gateway/Merchora.Gateway'), env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development',
      ASPNETCORE_URLS: 'http://127.0.0.1:15000', ReverseProxy__Clusters__platform__Destinations__local__Address: 'http://127.0.0.1:15100' } });
  await health('http://127.0.0.1:15000/health/live', gatewayHost);
  assert.equal((await request(api + '/api/account/profile', { ca })).status, 401);
  nativeControl = await createSetupControl({ realm: realmName,
    tls: { key: readFileSync(join(directory, 'server.key')), cert: readFileSync(join(directory, 'server.pem')), minVersion: 'TLSv1.2' },
    providerLogoutCompleted: () => fixture.stats.logoutCallbacks === 1,
    onPhase: value => { phase = 'setup-' + value; console.log('iOS native setup phase: ' + value); } });
  phase = 'owned-login-form-warmup';
  await fixture.warmAuthorizationPage();
  phase = 'owned-simulator';
  await run('xcrun', ['simctl', 'boot', device]);
  await run('xcrun', ['simctl', 'bootstatus', device, '-b'], { timeout: 300000 });
  await run('xcrun', ['simctl', 'keychain', device, 'add-root-cert', join(directory, 'ca.pem')]);
  phase = 'pre-login-provider-health';
  assert.equal(keycloak.exitCode, null);
  assert.equal((await request(issuer + '/.well-known/openid-configuration', { ca })).status, 200);
  phase = 'native-ui-test';
  await run('xcodebuild', ['test-without-building', ...args,
    '-only-testing:NativeBrowserUITests/NativeBrowserTests/testAssistNativeSetupBrowser'], {
    cwd: join(mobile, 'ios'), timeout: 1800000,
    env: { ...process.env, TEST_RUNNER_MERCHORA_IOS_NATIVE_GATE: '1', TEST_RUNNER_MERCHORA_IOS_PASSWORD: password,
      TEST_RUNNER_MERCHORA_IOS_SETUP_REALM: realmName,
      TEST_RUNNER_MERCHORA_IOS_SETUP_CA: new X509Certificate(ca).raw.toString('base64') },
  });
  assert.ok(uiPassed);
  assert.deepEqual(nativeControl.state.phases, setupPhases);
  assert.deepEqual(nativeControl.state.result, { passed: true, count: 1 });
  assert.equal(nativeControl.state.invalidEvents, 0);
  assert.equal(nativeControl.state.failureCode, null);
  phase = 'database-postconditions';
  verifyCounts(before, JSON.parse(sql(countsSql())));
  assert.equal(sql(postconditionsSql({ issuer, subject: fixture.subject, foreignSubject: fixture.foreignSubject,
    tenant: foreignTenant, store: foreignStore })), 't');
  assert.ok(fixture.stats.authorizations === 1 && fixture.stats.authorizations === fixture.stats.validAuthorizations);
  assert.ok(fixture.stats.credentialSubmissions === 1 && fixture.stats.matchingFixtureCredentials === 1 && fixture.stats.codeCallbacks === 1);
  assert.ok(fixture.stats.tokenRequests === 1 && fixture.stats.tokenRequests === fixture.stats.validTokenRequests && fixture.stats.tokenStatus === 200);
  assert.ok(fixture.stats.logoutRequests === 1 && fixture.stats.logoutRequests === fixture.stats.validLogoutRequests);
  assert.ok(fixture.stats.logoutSubmissions === 1 && fixture.stats.logoutStatus === 302 && fixture.stats.logoutCallbacks === 1);
  assert.ok(fixture.stats.apiReads >= 6 && fixture.stats.transportErrors === 0);
  console.log('iOS native complete setup with real API/PostgreSQL, isolation, conflict, secure restoration and provider logout passed.');
} catch {
  console.error('iOS native check failed at: ' + phase + '. Private command/provider/UI diagnostics suppressed.');
  if (fixture) console.log('iOS fixture counters: ' + JSON.stringify(fixture.stats));
  if (nativeControl) console.log('iOS native setup progress: ' + JSON.stringify(nativeControl.state));
  if (keycloak) console.log('iOS owned identity state: ' + (keycloak.exitCode === null && keycloak.signalCode === null ? 'running' : 'exited'));
  process.exitCode = 1;
} finally {
  let cleanupFailed = false;
  try { await nativeControl?.close(); } catch { cleanupFailed = true; }
  for (const child of children) if (child.pid && child.exitCode === null && child.signalCode === null) {
    try { process.kill(-child.pid, 'SIGTERM'); } catch {}
  }
  if (postgresStarted) {
    try { await run(join(pgBin, 'pg_ctl'), ['-D', join(directory, 'postgres'), '-m', 'fast', '-w', 'stop']); } catch { cleanupFailed = true; }
  }
  try { await fixture?.close(); } catch { cleanupFailed = true; }
  if (keycloak?.pid) {
    try { process.kill(-keycloak.pid, 'SIGTERM'); } catch {}
  }
  if (device && /^[A-Fa-f0-9-]{36}$/.test(device)) {
    try { await run('xcrun', ['simctl', 'shutdown', device]); } catch {}
    try { await run('xcrun', ['simctl', 'delete', device]); } catch { cleanupFailed = true; }
  }
  if (directory && resolve(directory).startsWith(join(root, '.artifacts') + sep) && directory.includes('ios-setup-')) {
    try { rmSync(directory, { recursive: true, force: true }); } catch { cleanupFailed = true; }
  }
  if (cleanupFailed) { console.error('iOS native fixture cleanup failed.'); process.exitCode = 1; }
}
