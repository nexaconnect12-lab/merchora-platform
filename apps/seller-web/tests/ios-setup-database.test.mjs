import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { countsSql, seedForeignSql, verifyCounts } from './ios-setup-database.mjs';
import { createIOSFixture } from './ios-native-fixture.mjs';

test('setup requires exactly one write per business table and catches missing or duplicate effects', () => {
  const before = [1, 1, 1, 1, 1, 1, 0], after = [2, 2, 2, 2, 2, 2, 1];
  verifyCounts(before, after);
  for (let i = 0; i < after.length; i++) {
    for (const delta of [-1, 1]) {
      const changed = [...after]; changed[i] += delta;
      assert.throws(() => verifyCounts(before, changed));
    }
  }
  assert.throws(() => verifyCounts([0, 0, 0, 0, 0, 0, 0], before));
  assert.equal((countsSql().match(/SELECT count/g) || []).length, 7);
});

test('direct fixture seeding refuses main realm identities and uses an explicit transaction', () => {
  const input = { issuer: 'https://localhost:8443/realms/merchora-ios-integration-' + 'a'.repeat(32),
    foreignSubject: randomUUID(), tenant: randomUUID(), store: randomUUID() };
  assert.match(seedForeignSql(input), /^BEGIN;[\s\S]+COMMIT;$/);
  assert.throws(() => seedForeignSql({ ...input, issuer: 'https://localhost:8443/realms/merchora' }));
  assert.throws(() => seedForeignSql({ ...input, tenant: "';DROP TABLE x;--" }));
});

test('real API proxy refuses remote, credential-bearing and path-bearing origins before creating a realm', async () => {
  for (const realApiBackend of ['https://example.com', 'http://localhost:15000', 'http://127.0.0.1:15000/api',
    'http://user:password@127.0.0.1:15000', 'http://127.0.0.1:15000?x=1']) {
    await assert.rejects(createIOSFixture({ adminPassword: 'test', password: 'test', realApiBackend }), /Invalid owned API origin/);
  }
});
