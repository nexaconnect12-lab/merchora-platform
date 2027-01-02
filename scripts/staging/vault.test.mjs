import {test} from 'node:test';
import assert from 'node:assert/strict';
import {mkdtempSync,readFileSync,writeFileSync,rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {retain,list,openBackup} from './vault.mjs';

test('only verified generations rotate, protected data survives reopening',async t=>{
  const dir=mkdtempSync(join(tmpdir(),'merchora-vault-'));
  t.after(()=>rmSync(dir,{recursive:true,force:true}));
  const parts={archive:Buffer.from('private synthetic sample')};
  const saved=[];
  for(let n=0;n<4;n++){
    await retain(parts,async value=>assert.deepEqual(value,parts),dir);
    saved.unshift(list(dir)[0]);
  }
  assert.deepEqual(list(dir),saved.slice(0,3));
  await assert.rejects(retain(parts,async()=>{throw Error('Incomplete restoration');},dir));
  assert.deepEqual(list(dir),saved.slice(0,3));
  const path=join(dir,saved[0]);
  const bytes=readFileSync(path);
  assert.equal(bytes.includes(parts.archive),false);
  assert.deepEqual(openBackup(path,saved[0]),parts);
  bytes[bytes.length-1]^=1;
  writeFileSync(path,bytes);
  assert.throws(()=>openBackup(path,saved[0]));
});
