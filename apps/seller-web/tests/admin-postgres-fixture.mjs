import { spawn } from 'node:child_process';
import { randomBytes, randomUUID } from 'node:crypto';
import { root } from '../../../scripts/lib/development-tls.mjs';
import net from 'node:net';

const label = 'merchora.admin-postgres-fixture';
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
export async function docker(args, env = process.env) {
  return new Promise((resolve, reject) => {
    const child = spawn('docker', args, { cwd: root, env, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'] });
    let text = ''; const timer = setTimeout(() => child.kill(), 30000);
    for (const pipe of [child.stdout, child.stderr]) pipe.on('data', value => { if (text.length < 65536) text += value; });
    child.once('error', () => { clearTimeout(timer); reject(Error('Owned database command failed.')); });
    child.once('close', code => { clearTimeout(timer); resolve({ code, text }); });
  });
}
export async function checkDatabaseOwner(resource, execute = docker) {
  if (resource.owner?.length !== 32 || !/^[a-f0-9]{32}$/.test(resource.owner) || resource.name !== 'merchora-admin-pg-' + resource.owner)
    throw Error('Database ownership refused.');
  const result = await execute(['inspect', '--format', `{{index .Config.Labels "${label}"}}`, resource.name]);
  if (result.code !== 0 || result.text.replace(/\r?\n$/, '') !== resource.owner) throw Error('Database ownership refused.');
}
export async function waitForOwnedPostgres(resource, execute = docker) {
  await checkDatabaseOwner(resource, execute);
  // The image starts a temporary Unix-socket-only server during initdb.
  // Only the final server listens on the TCP port used by the fixture clients.
  for (let i = 0; i < 80; i++) {
    const probe = await execute(['exec', resource.name, 'pg_isready', '-h', '127.0.0.1', '-p', '5432',
      '-U', 'postgres', '-d', 'admin_disposable']);
    if (probe.code === 0) return;
    await delay(250);
  }
  throw Error('Owned PostgreSQL deadline.');
}

export async function removeOwnedDatabase(resource, execute = docker) {
  await checkDatabaseOwner(resource, execute);
  if ((await execute(['rm', '--force', resource.name])).code !== 0) throw Error('Database cleanup failed.');
}
export async function startAdminPostgres() {
  const owner = randomUUID().replaceAll('-', ''), name = 'merchora-admin-pg-' + owner;
  const resource = Object.freeze({ owner, name }), password = randomBytes(32).toString('hex');
  let attempted = false, closed = false;
  const close = async () => { if (attempted && !closed) { await removeOwnedDatabase(resource); closed = true; } };
  try {
    // Docker can allocate a different ephemeral published port on restart. Request one
    // explicit free loopback port so the API connection remains stable during outages.
    const socket = net.createServer();
    await new Promise((resolve, reject) => { socket.once('error', reject); socket.listen(0, '127.0.0.1', resolve); });
    const hostPort = socket.address().port; await new Promise(resolve => socket.close(resolve));
    attempted = true;
    const start = await docker(['run', '--detach', '--name', name, '--label', label + '=' + owner,
      '--env', 'POSTGRES_PASSWORD', '--env', 'POSTGRES_DB=admin_disposable', '--publish', `127.0.0.1:${hostPort}:5432`,
      'postgres:17.7'], { ...process.env, POSTGRES_PASSWORD: password });
    if (start.code !== 0) throw Error('Owned PostgreSQL start failed.');
    await waitForOwnedPostgres(resource);
    const port = await docker(['port', name, '5432/tcp']), match = /^127\.0\.0\.1:(\d+)\s*$/.exec(port.text);
    if (port.code !== 0 || !match) throw Error('Database loopback port required.');
    return { resource, close,
      connection: `Host=127.0.0.1;Port=${match[1]};Database=admin_disposable;Username=postgres;Password=${password};Include Error Detail=false;Log Parameters=false;Pooling=false`,
      async unavailable() { await checkDatabaseOwner(resource); if ((await docker(['stop', '--time', '1', name])).code !== 0) throw Error('Database stop failed.'); },
      async recover() { await checkDatabaseOwner(resource); if ((await docker(['start', name])).code !== 0) throw Error('Database recovery failed.'); await waitForOwnedPostgres(resource); }
    };
  } catch {
    // Failed creation may leave an owned container. Never remove an unverified name.
    const present = await docker(['inspect', '--format', '{{.Id}}', name]);
    if (present.code === 0) await close();
    throw Error('Owned PostgreSQL setup failed.');
  }
}
