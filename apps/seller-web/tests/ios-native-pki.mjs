import { spawnSync } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';

export function createFixturePki(directory, openssl = 'openssl') {
  mkdirSync(directory, { recursive: true, mode: 0o700 });
  const run = args => {
    if (spawnSync(openssl, args, { cwd: directory, windowsHide: true, stdio: 'ignore' }).status !== 0) {
      throw Error('Fixture PKI generation failed');
    }
  };
  run(['req', '-x509', '-newkey', 'rsa:2048', '-nodes', '-sha256', '-days', '2', '-subj', '/CN=Merchora disposable test CA',
    '-addext', 'basicConstraints=critical,CA:TRUE', '-addext', 'keyUsage=critical,keyCertSign,cRLSign',
    '-keyout', 'ca.key', '-out', 'ca.pem']);
  run(['req', '-newkey', 'rsa:2048', '-nodes', '-sha256', '-subj', '/CN=localhost', '-keyout', 'server.key', '-out', 'server.csr']);
  writeFileSync(directory + '/server.ext', 'basicConstraints=critical,CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\nsubjectAltName=DNS:localhost,IP:127.0.0.1\n', { mode: 0o600 });
  run(['x509', '-req', '-in', 'server.csr', '-CA', 'ca.pem', '-CAkey', 'ca.key', '-CAcreateserial', '-days', '1', '-sha256',
    '-extfile', 'server.ext', '-out', 'server.pem']);
}
