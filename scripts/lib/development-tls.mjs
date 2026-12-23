import https from 'node:https';
import http from 'node:http';
import { X509Certificate, createHash } from 'node:crypto';
import { readFileSync, writeFileSync, mkdirSync, existsSync, chmodSync, realpathSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { resolve, join, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

export const root = resolve(fileURLToPath(new URL('../../', import.meta.url)));
export const tlsDirectory = join(root, '.artifacts/development-tls');
export const markerPath = join(root, '.artifacts/development/https.json');
export const profile = Object.freeze({ issuer: 'https://localhost:8443/realms/merchora', api: 'https://localhost:5443',
  callback: 'dev.merchora.seller:/oauthredirect', logout: 'dev.merchora.seller:/logout', client: 'merchora-seller-mobile' });

export function protectArtifactDirectory(directory) {
  const artifacts = join(root, '.artifacts');
  mkdirSync(artifacts, { recursive: true, mode: 0o700 });
  if (!realpathSync(artifacts).startsWith(realpathSync(root) + sep) || !resolve(directory).startsWith(artifacts + sep)) throw Error('Artifact directory must stay in the workspace.');
  mkdirSync(directory, { recursive: true, mode: 0o700 });
  if (!realpathSync(directory).startsWith(realpathSync(artifacts) + sep)) throw Error('Artifact directory cannot point outside the workspace.');
  chmodSync(directory, 0o700);
  if (process.platform === 'win32') {
    const sid = spawnSync('whoami', ['/user', '/fo', 'csv', '/nh'], { encoding: 'utf8', windowsHide: true }).stdout?.match(/S-1-5-[0-9-]+/)?.[0];
    if (!sid || spawnSync('icacls', [directory, '/inheritance:r', '/grant:r', `*${sid}:(OI)(CI)F`, '*S-1-5-18:(OI)(CI)F'],
      { stdio: 'ignore', windowsHide: true }).status !== 0) throw Error('Cannot protect development artifact directory.');
  }
}

export function prepareCertificates(directory = tlsDirectory) {
  directory = resolve(directory);
  if (!directory.startsWith(join(root, '.artifacts') + sep)) throw Error('Development certificates must stay in ignored project artifacts.');
  protectArtifactDirectory(directory);
  const run = args => {
    const gitOpenSsl = join(process.env.ProgramFiles || 'C:/Program Files', 'Git/usr/bin/openssl.exe');
    const binary = process.env.MERCHORA_TEST_OPENSSL || (process.platform === 'win32' && existsSync(gitOpenSsl) ? gitOpenSsl : 'openssl');
    if (spawnSync(binary, args, { cwd: directory, stdio: 'ignore', windowsHide: true }).status !== 0) throw Error('Development certificate operation failed.');
  };
  const files = ['ca.pem', 'ca.key', 'server.pem', 'server.key'];
  if (files.some(f => existsSync(join(directory, f)))) {
    if (!files.every(f => existsSync(join(directory, f)))) throw Error('Incomplete existing certificate set; refusing to overwrite keys.');
  } else {
    run(['req', '-x509', '-newkey', 'rsa:2048', '-nodes', '-sha256', '-days', '30', '-subj', '/CN=Merchora local development CA',
      '-addext', 'basicConstraints=critical,CA:TRUE', '-addext', 'keyUsage=critical,keyCertSign,cRLSign', '-keyout', 'ca.key', '-out', 'ca.pem']);
    run(['req', '-newkey', 'rsa:2048', '-nodes', '-sha256', '-subj', '/CN=localhost', '-keyout', 'server.key', '-out', 'server.csr']);
    writeFileSync(join(directory, 'server.ext'), 'basicConstraints=critical,CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\nsubjectAltName=DNS:localhost,IP:127.0.0.1\n', { mode: 0o600 });
    run(['x509', '-req', '-in', 'server.csr', '-CA', 'ca.pem', '-CAkey', 'ca.key', '-CAcreateserial', '-days', '14', '-sha256',
      '-extfile', 'server.ext', '-out', 'server.pem']);
    for (const f of ['ca.key', 'server.key']) chmodSync(join(directory, f), 0o600);
  }
  run(['verify', '-CAfile', 'ca.pem', '-verify_hostname', 'localhost', 'server.pem']);
  const ca = new X509Certificate(readFileSync(join(directory, 'ca.pem')));
  const certificate = new X509Certificate(readFileSync(join(directory, 'server.pem')));
  if (!ca.ca || certificate.ca || !certificate.checkHost('localhost') || Date.parse(certificate.validTo) <= Date.now() + 86400000 ||
      Date.parse(ca.validTo) <= Date.now() + 86400000) throw Error('Development certificate renewal is required; keys were preserved.');
  return { fingerprint: certificate.fingerprint256,
    spki: createHash('sha256').update(certificate.publicKey.export({ type: 'spki', format: 'der' })).digest('base64') };
}

export function request(url, { method = 'GET', headers = {}, body, ca, timeout = 10000 } = {}) {
  return new Promise((resolvePromise, reject) => {
    const client = new URL(url).protocol === 'https:' ? https : http;
    const outgoing = client.request(url, { method, headers, ca, timeout, agent: false, servername: new URL(url).hostname }, response => {
      const chunks = []; let size = 0;
      response.on('data', chunk => { size += chunk.length; if (size > 262144) outgoing.destroy(Error('Response limit')); else chunks.push(chunk); });
      response.on('end', () => resolvePromise({ status: response.statusCode, headers: response.headers, text: Buffer.concat(chunks).toString('utf8') }));
      response.on('error', reject);
    });
    outgoing.on('timeout', () => outgoing.destroy(Error('Local request timeout')));
    outgoing.on('error', reject);
    outgoing.end(body);
  });
}

function cleanHeaders(headers) {
  const result = { ...headers };
  for (const name of ['connection', 'keep-alive', 'proxy-authenticate', 'proxy-authorization', 'te', 'trailer', 'transfer-encoding', 'upgrade',
    ...String(headers.connection || '').split(',').map(s => s.trim().toLowerCase()), 'forwarded', 'x-forwarded-host', 'x-forwarded-port', 'x-forwarded-proto', 'x-forwarded-for']) delete result[name];
  return result;
}

// Match StudioEndpoints and OriginalLimits only for the three Studio writes.
const guid = '[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}';
const studioWrite = new RegExp(`^/api/tenants/${guid}/stores/${guid}/studio/drafts/${guid}(/original|/sync)?$`);
function bodyLimit(kind, method, path) {
  const match = kind === 'api' && studioWrite.exec(path.split('?')[0]);
  if (match) {
    if (method === 'PUT' && !match[1]) return 330_000;
    if (method === 'PUT' && match[1] === '/original') return 10_000_000;
    if (method === 'POST' && match[1] === '/sync') return 1_410_000;
  }
  return 262_144;
}

export async function createDevelopmentProxy({ directory = tlsDirectory, identityPort = 8443, apiPort = 5443,
  identityBackend = 'http://127.0.0.1:8080', apiBackend = 'http://127.0.0.1:5000', readinessBackend = apiBackend } = {}) {
  for (const value of [identityBackend, apiBackend, readinessBackend]) {
    const url = new URL(value);
    if (url.protocol !== 'http:' || url.hostname !== '127.0.0.1' || url.username || url.password || url.pathname !== '/' || url.search || url.hash) throw Error('Upstreams must be exact HTTP IPv4 loopback origins.');
  }
  const tls = { cert: readFileSync(join(directory, 'server.pem')), key: readFileSync(join(directory, 'server.key')), minVersion: 'TLSv1.2' };
  const servers = [];
  async function listen(kind, port, backend) {
    const server = https.createServer(tls, (incoming, response) => {
      const expected = `localhost:${server.address().port}`;
      const path = incoming.url;
      let canonicalPath = false;
      try {
        const decoded = decodeURIComponent(path.split('?')[0]);
        canonicalPath = !decoded.includes('\\') && !/%2f|%5c/i.test(path.split('?')[0]) && !/%(?:2e|2f|5c|25)/i.test(decoded) &&
          !decoded.split('/').some(segment => segment === '.' || segment === '..');
      } catch { /* Malformed escape sequences are denied before upstream I/O. */ }
      const allowed = canonicalPath && typeof path === 'string' && path.startsWith('/') && !path.startsWith('//') && path.length <= 8192 &&
        (kind === 'identity' ? ['/realms/merchora/', '/resources/', '/js/'].some(p => path.startsWith(p)) :
          path.startsWith('/api/') || ['/health/live', '/health/ready'].includes(path));
      if (incoming.headers.host !== expected || !allowed) { response.writeHead(404); response.end(); return; }
      const target = kind === 'api' && path === '/health/ready' ? readinessBackend : backend;
      const headers = cleanHeaders(incoming.headers);
      Object.assign(headers, kind === 'identity' ? { host: expected, 'x-forwarded-host': expected, 'x-forwarded-port': String(server.address().port),
        'x-forwarded-proto': 'https', 'x-forwarded-for': '127.0.0.1' } : { host: new URL(target).host });
      const limit = bodyLimit(kind, incoming.method, path);
      if (Number(headers['content-length']) > limit) {
        incoming.resume();
        response.writeHead(413).end();
        return;
      }
      const outgoing = http.request(target + path, { method: incoming.method, headers, agent: false, timeout: 30000 }, upstream => {
        if (kind === 'api' && upstream.statusCode >= 300 && upstream.statusCode < 400) {
          upstream.resume(); response.writeHead(502); response.end(); return;
        }
        const responseHeaders = cleanHeaders(upstream.headers);
        responseHeaders['cache-control'] = 'no-store';
        response.writeHead(upstream.statusCode, responseHeaders);
        upstream.pipe(response);
        upstream.on('error', () => response.destroy());
      });
      let bytes = 0;
      incoming.on('data', chunk => {
        bytes += chunk.length;
        if (bytes > limit && !outgoing.destroyed) {
          incoming.unpipe(outgoing);
          outgoing.destroy();
          if (!response.headersSent) response.writeHead(413);
          response.end();
          incoming.resume();
        }
      });
      incoming.on('aborted', () => outgoing.destroy());
      outgoing.on('timeout', () => outgoing.destroy());
      outgoing.on('error', () => { if (!response.headersSent) response.writeHead(502); response.end(); });
      incoming.pipe(outgoing);
    });
    servers.push(server);
    await new Promise((resolvePromise, reject) => { server.once('error', reject); server.listen(port, '127.0.0.1', resolvePromise); });
    return `https://localhost:${server.address().port}`;
  }
  try {
    const identity = await listen('identity', identityPort, identityBackend);
    const api = await listen('api', apiPort, apiBackend);
    return { identity, api, close: async () => { await Promise.all(servers.map(s => { s.closeAllConnections(); return new Promise(r => s.close(r)); })); } };
  } catch (error) { for (const s of servers) { s.closeAllConnections(); s.close(); } throw error; }
}
