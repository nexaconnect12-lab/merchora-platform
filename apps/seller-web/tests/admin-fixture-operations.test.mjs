import test from 'node:test';
import assert from 'node:assert/strict';
import { mkdirSync, mkdtempSync, writeFileSync, existsSync, rmSync, realpathSync, symlinkSync, unlinkSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { checkDatabaseOwner, removeOwnedDatabase, waitForOwnedPostgres } from './admin-postgres-fixture.mjs';
import { removeAdminArtifacts } from './admin-fixture-cleanup.mjs';

test('database readiness waits through socket-only initialization for the owned TCP listener', async () => {
  const owner = 'a'.repeat(32), resource = { owner, name: 'merchora-admin-pg-' + owner };
  let probes = 0;
  await waitForOwnedPostgres(resource, async args => {
    if (args[0] === 'inspect') return { code: 0, text: owner };
    assert.deepEqual(args, ['exec', resource.name, 'pg_isready', '-h', '127.0.0.1', '-p', '5432',
      '-U', 'postgres', '-d', 'admin_disposable']);
    return { code: ++probes === 1 ? 2 : 0 };
  });
  assert.equal(probes, 2);
});

test('container cleanup refuses malformed scope and wrong labels before deletion', async () => {
  const owner = 'a'.repeat(32), resource = { owner, name: 'merchora-admin-pg-' + owner }; let deletes = 0;
  const execute = async args => { if (args[0] === 'rm') deletes++; return { code: 0, text: 'wrong-label' }; };
  await assert.rejects(removeOwnedDatabase(resource, execute), /ownership refused/);
  await assert.rejects(checkDatabaseOwner({ ...resource, name: 'shared-database' }, execute), /ownership refused/);
  await assert.rejects(checkDatabaseOwner({ owner: owner + '\n', name: resource.name }, execute), /ownership refused/);
  assert.equal(deletes, 0);
});
test('container deletion failure is surfaced and never reported as cleanup success', async () => {
  const owner = 'b'.repeat(32), resource = { owner, name: 'merchora-admin-pg-' + owner };
  await assert.rejects(removeOwnedDatabase(resource, async args => ({ code: args[0] === 'rm' ? 1 : 0, text: owner })), /cleanup failed/);
});
test('artifact cleanup refuses changed markers and sibling paths, preserving unrelated files', () => {
  const root = realpathSync(mkdtempSync(join(tmpdir(), 'merchora-admin-cleanup-'))), owner = 'c'.repeat(32);
  const directory = join(root, '.artifacts', 'admin-mfa', owner), sibling = join(root, 'preserve');
  mkdirSync(directory, { recursive: true }); writeFileSync(sibling, 'unchanged'); writeFileSync(join(directory, 'owner'), 'wrong');
  try {
    assert.throws(() => removeAdminArtifacts(root, directory, owner), /ownership refused/);
    assert.throws(() => removeAdminArtifacts(root, sibling, owner), /ownership refused/);
    assert.equal(existsSync(directory), true); assert.equal(existsSync(sibling), true);
    writeFileSync(join(directory, 'owner'), owner); removeAdminArtifacts(root, directory, owner);
    assert.equal(existsSync(directory), false); assert.equal(existsSync(sibling), true);
    const target = join(root, 'linked-target'); mkdirSync(target); writeFileSync(join(target, 'owner'), owner);
    symlinkSync(target, directory, process.platform === 'win32' ? 'junction' : 'dir');
    assert.throws(() => removeAdminArtifacts(root, directory, owner), /ownership refused/);
    assert.equal(existsSync(join(target, 'owner')), true); unlinkSync(directory);
  } finally {
    // Only the exact mkdtemp return beneath the temporary root is removed.
    assert.ok(root.startsWith(join(realpathSync(tmpdir()), 'merchora-admin-cleanup-')));
    rmSync(root, { recursive: true, force: true });
  }
});
