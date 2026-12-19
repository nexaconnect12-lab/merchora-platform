// Server-side operator tooling. No user provisioning, business commands or token output.
import { readFileSync, writeFileSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { spawnSync } from 'node:child_process';
import { root, tlsDirectory, markerPath, profile, prepareCertificates, protectArtifactDirectory, request, createDevelopmentProxy } from './lib/development-tls.mjs';
import { pathToFileURL } from 'node:url';

export function validateMobile(client) {
  if (client.clientId !== profile.client || !client.publicClient || !client.standardFlowEnabled || client.directAccessGrantsEnabled ||
      client.implicitFlowEnabled || client.serviceAccountsEnabled || client.fullScopeAllowed || client.webOrigins?.length ||
      client.attributes?.['pkce.code.challenge.method'] !== 'S256') throw Error('Mobile security flags differ from review.');
  if (!Array.isArray(client.redirectUris) || client.redirectUris.some(v => v !== profile.callback) ||
      (client.enabled && (client.redirectUris.length !== 1 || client.redirectUris[0] !== profile.callback))) throw Error('Unreviewed callback.');
  const logout = client.attributes?.['post.logout.redirect.uris'];
  if (logout !== profile.logout && !(!client.enabled && (!logout || logout === '+'))) throw Error('Unreviewed logout return.');
  for (const scope of ['basic', 'profile', 'email', 'merchora-api-audience']) if (!client.defaultClientScopes?.includes(scope)) throw Error('Missing reviewed default scope.');
  if (client.defaultClientScopes.length !== 4 || client.optionalClientScopes?.length) throw Error('Unreviewed additional scopes.');
}

function privateSettings(path) {
  if (spawnSync('git', ['check-ignore', '--quiet', path], { cwd: root, windowsHide: true }).status !== 0) throw Error('Private settings must be Git-ignored.');
  const result = {};
  for (const line of readFileSync(path, 'utf8').split(/\r?\n/)) {
    const match = line.match(/^([A-Z_]+)=(.*)$/);
    if (match) { if (Object.hasOwn(result, match[1])) throw Error('Duplicate private setting.'); result[match[1]] = match[2]; }
  }
  return result;
}

export function businessCounts() {
  const sql = `SELECT json_build_object('profiles',(SELECT count(*) FROM "UserProfiles"),'legacy',(SELECT count(*) FROM "StoreMemberships"),'sellers',(SELECT count(*) FROM "SellerProfiles"),'stores',(SELECT count(*) FROM "Stores"),'tenants',(SELECT count(*) FROM "Tenants"));`;
  const command = spawnSync('docker', ['exec', '-i', 'merchora-dev-postgres-1', 'psql', '-U', 'merchora', '-d', 'merchora', '-At'],
    { input: sql, encoding: 'utf8', windowsHide: true });
  if (command.status !== 0) throw Error('Cannot verify shared development database.');
  const counts = JSON.parse(command.stdout);
  if (Object.keys(counts).length !== 5 || Object.values(counts).some(v => !Number.isSafeInteger(v) || v < 0)) throw Error('Invalid database count result.');
  return counts;
}

export async function verifyTransport() {
  const ca = readFileSync(join(tlsDirectory, 'ca.pem'));
  let denied = false;
  try { await request(profile.issuer + '/.well-known/openid-configuration'); } catch { denied = true; }
  if (!denied) throw Error('Expected project CA to remain outside global trust.');
  const response = await request(profile.issuer + '/.well-known/openid-configuration', { ca });
  const metadata = JSON.parse(response.text);
  if (response.status !== 200 || metadata.issuer !== profile.issuer) throw Error('Canonical HTTPS issuer mismatch.');
  for (const key of ['authorization_endpoint', 'token_endpoint', 'jwks_uri', 'end_session_endpoint']) {
    const url = new URL(metadata[key]);
    if (url.origin !== 'https://localhost:8443' || !url.pathname.startsWith('/realms/merchora/') || url.username || url.password || url.hash) throw Error('Unexpected public identity endpoint.');
  }
  const keys = await request(metadata.jwks_uri, { ca });
  if (keys.status !== 200 || !JSON.parse(keys.text).keys?.length) throw Error('Signing keys unavailable.');
  if ((await request(profile.api + '/health/ready', { ca })).status !== 200) throw Error('Backend is not ready.');
  for (const path of ['/api/account/profile', '/api/seller/dashboard', '/api/seller/stores?pageSize=20']) {
    if ((await request(profile.api + path, { ca })).status !== 401) throw Error('Private API did not deny anonymous access.');
  }
}

async function operate(mode) {
  if (mode === 'serve') {
    prepareCertificates();
    const proxy = await createDevelopmentProxy({ readinessBackend: 'http://127.0.0.1:5100' });
    console.log('Development HTTPS identity/API listening on loopback 8443/5443.');
    for (const signal of ['SIGINT', 'SIGTERM']) process.once(signal, async () => { await proxy.close(); process.exit(0); });
    return;
  }
  if (mode === 'verify') { await verifyTransport(); console.log('Development HTTPS issuer, signing keys, backend readiness and anonymous denial verified.'); return; }
  const env = privateSettings(join(root, 'infrastructure/.env'));
  let refresh;
  const base = 'http://localhost:8080';
  const json = async (path, { method = 'GET', body, token } = {}) => {
    const response = await request(base + path, { method, body: body === undefined ? undefined : JSON.stringify(body),
      headers: { ...(token ? { authorization: 'Bearer ' + token } : {}), ...(body === undefined ? {} : { 'content-type': 'application/json' }) } });
    if (response.status < 200 || response.status >= 300) throw Error('Development identity administration failed.');
    return response.text ? JSON.parse(response.text) : null;
  };
  try {
    const auth = await request(base + '/realms/master/protocol/openid-connect/token', { method: 'POST',
      headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({ grant_type: 'password', client_id: 'admin-cli',
        username: env.KEYCLOAK_ADMIN, password: env.KEYCLOAK_ADMIN_PASSWORD }).toString() });
    if (auth.status !== 200) throw Error('Bootstrap authentication failed.');
    const credentials = JSON.parse(auth.text); refresh = credentials.refresh_token;
    const token = credentials.access_token;
    const clients = await json('/admin/realms/merchora/clients', { token });
    const mobile = clients.filter(c => c.clientId === profile.client);
    if (mobile.length !== 1) throw Error('Unexpected mobile inventory.');
    const client = await json('/admin/realms/merchora/clients/' + mobile[0].id, { token });
    // Older disabled imports inherited Keycloak's broad defaults. Narrow only
    // this inactive client to the shipped native scope contract before activation.
    validateMobile(!client.enabled ? { ...client, fullScopeAllowed: false, optionalClientScopes: [] } : client);
    const disabled = ['merchora-customer-mobile', 'merchora-customer-web', 'merchora-studio-mobile', 'merchora-studio-web'];
    for (const name of disabled) if (clients.filter(c => c.clientId === name && !c.enabled).length !== 1) throw Error('Another application has unreviewed activation.');
    if ((await json('/admin/realms/merchora-admin', { token })).enabled) throw Error('Admin realm must remain disabled.');
    const binding = readFileSync(join(root, 'apps/seller-mobile/lib/config.dart'), 'utf8');
    for (const [name, value] of [['clientId', profile.client], ['redirect', profile.callback], ['logoutRedirect', profile.logout]]) {
      if (binding.match(new RegExp(`static const ${name} = '([^']+)';`))?.[1] !== value) throw Error('Native binding changed since review.');
    }
    const appProfile = JSON.parse(readFileSync(join(root, 'apps/seller-mobile/config/development.json'), 'utf8'));
    if (appProfile.MERCHORA_ISSUER !== profile.issuer || appProfile.MERCHORA_API !== profile.api || Object.keys(appProfile).length !== 2) throw Error('Unexpected public mobile profile.');
    const before = businessCounts();
    const discovery = JSON.parse((await request(base + '/realms/merchora/.well-known/openid-configuration')).text);
    if (!['http://localhost:8080/realms/merchora', profile.issuer].includes(discovery.issuer)) throw Error('Unexpected existing issuer.');
    if (discovery.issuer !== profile.issuer && Object.values(before).some(v => v !== 0)) throw Error('Issuer transition requires a separately reviewed identity-data migration.');
    if (mode === 'preview') {
      console.log('Reviewed public Seller mobile S256, exact native callback/logout, disabled unrelated applications and shared identity transition.');
      console.log('Business record counts: ' + JSON.stringify(before)); return;
    }
    if (mode === 'prepare') {
      const certificate = prepareCertificates();
      const webPath = join(root, 'apps/seller-web/.env.local');
      const web = privateSettings(webPath);
      if (web.SELLER_WEB_ORIGIN !== 'http://127.0.0.1:3000' || web.SELLER_OIDC_CLIENT_ID !== 'merchora-seller-web' ||
          !web.SELLER_OIDC_CLIENT_SECRET || !/^[a-f0-9]{64}$/i.test(web.SELLER_SESSION_KEY || '') ||
          !['http://localhost:8080/realms/merchora', profile.issuer].includes(web.SELLER_OIDC_ISSUER) ||
          !['http://127.0.0.1:5000', profile.api].includes(web.SELLER_API_ORIGIN)) throw Error('Conflicting Seller web configuration.');
      const webClients = clients.filter(c => c.clientId === 'merchora-seller-web');
      if (webClients.length !== 1 || !webClients[0].enabled) throw Error('Reviewed Seller web client is unavailable.');
      const webSecret = await json('/admin/realms/merchora/clients/' + webClients[0].id + '/client-secret', { token });
      if (webSecret.value !== web.SELLER_OIDC_CLIENT_SECRET) throw Error('Existing Seller web secret does not match; it was not replaced.');
      let content = readFileSync(webPath, 'utf8');
      content = content.replace(/^SELLER_OIDC_ISSUER=.*$/m, 'SELLER_OIDC_ISSUER=' + profile.issuer)
        .replace(/^SELLER_API_ORIGIN=.*$/m, 'SELLER_API_ORIGIN=' + profile.api);
      writeFileSync(webPath, content, { mode: 0o600 });
      protectArtifactDirectory(join(root, '.artifacts/development'));
      const previous = existsSync(markerPath) ? JSON.parse(readFileSync(markerPath, 'utf8')) : {};
      if (previous.enabled && (previous.fingerprint !== certificate.fingerprint || !client.enabled)) throw Error('Existing activation receipt differs; explicit review is required.');
      writeFileSync(markerPath, JSON.stringify({ version: 1, ...profile, nativeEvidence: 'a0e41f120655d295b846edd4bc11a93719985771', ...certificate,
        ...(previous.enabled ? { enabled: true, activatedAt: previous.activatedAt } : {}) }, null, 2));
      writeFileSync(join(root, '.artifacts/development/mobile-defines.json'), JSON.stringify({ MERCHORA_ISSUER: profile.issuer, MERCHORA_API: profile.api,
        MERCHORA_DEVELOPMENT_CA_BASE64: readFileSync(join(tlsDirectory, 'ca.pem')).toString('base64') }, null, 2));
      console.log('Prepared ignored project certificates and public mobile defines; preserved web secrets and session database.'); return;
    }
    if (!['configure', 'enable'].includes(mode) || discovery.issuer !== profile.issuer || !existsSync(markerPath)) throw Error('Prepare the reviewed HTTPS environment first.');
    const marker = JSON.parse(readFileSync(markerPath, 'utf8'));
    if (marker.version !== 1 || marker.api !== profile.api || marker.nativeEvidence !== 'a0e41f120655d295b846edd4bc11a93719985771' ||
        marker.issuer !== profile.issuer || marker.callback !== profile.callback || marker.logout !== profile.logout ||
        marker.fingerprint !== prepareCertificates().fingerprint) throw Error('Development review/certificate mismatch.');
    await verifyTransport();
    client.redirectUris = [profile.callback];
    client.fullScopeAllowed = false;
    client.optionalClientScopes = [];
    client.attributes['post.logout.redirect.uris'] = profile.logout;
    if (mode === 'enable') client.enabled = true;
    await json('/admin/realms/merchora/clients/' + client.id, { method: 'PUT', body: client, token });
    const checked = await json('/admin/realms/merchora/clients/' + client.id, { token });
    validateMobile(checked);
    if (mode === 'enable' && !checked.enabled) throw Error('Mobile activation verification failed.');
    const after = await json('/admin/realms/merchora/clients', { token });
    for (const old of clients.filter(c => c.id !== client.id)) {
      const current = after.find(c => c.id === old.id);
      for (const key of ['enabled', 'publicClient', 'standardFlowEnabled', 'directAccessGrantsEnabled', 'serviceAccountsEnabled'])
        if (current?.[key] !== old[key]) throw Error('Unrelated client changed during activation.');
    }
    if (JSON.stringify(before) !== JSON.stringify(businessCounts())) throw Error('Business data changed during activation.');
    if (mode === 'enable') writeFileSync(markerPath, JSON.stringify({ ...marker, enabled: true, activatedAt: new Date().toISOString() }, null, 2));
    console.log('Seller mobile development configured. Enabled: ' + checked.enabled + '. Other clients/admin unchanged; business counts unchanged.');
  } finally {
    if (refresh) { try { await request(base + '/realms/master/protocol/openid-connect/logout', { method: 'POST',
      headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({ client_id: 'admin-cli', refresh_token: refresh }).toString() }); } catch {} }
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const mode = process.argv[2] || 'preview';
  try { await operate(mode); } catch { console.error('Seller mobile development operation failed at ' + (['preview','prepare','configure','enable','serve','verify'].includes(mode) ? mode : 'arguments') + '. Private diagnostics suppressed.'); process.exitCode = 1; }
}
