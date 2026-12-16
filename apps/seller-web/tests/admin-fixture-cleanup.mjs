import { lstatSync, readFileSync, realpathSync, rmSync } from 'node:fs';
import { join, resolve } from 'node:path';

export function removeAdminArtifacts(root, directory, owner) {
  if (owner?.length !== 32 || !/^[a-f0-9]{32}$/.test(owner) || resolve(directory) !== join(realpathSync(root), '.artifacts', 'admin-mfa', owner) ||
      lstatSync(directory).isSymbolicLink() || realpathSync(directory) !== resolve(directory) ||
      readFileSync(join(directory, 'owner'), 'utf8') !== owner) throw Error('Artifact ownership refused.');
  // The resolved absolute target has been verified against the exact owned workspace directory.
  rmSync(directory, { recursive: true, force: true });
}
