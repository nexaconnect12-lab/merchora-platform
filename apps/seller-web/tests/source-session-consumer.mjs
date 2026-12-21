// Each owned instance has its own SQLite file and IPC authentication key.
// Workers receive opaque session digests only. No provider or PostgreSQL credentials.
import { DatabaseSync } from 'node:sqlite';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import assert from 'node:assert/strict';
import { root } from '../../../scripts/lib/development-tls.mjs';
import { hash, mac, proof } from './source-delivery.mjs';

process.once('message',({id,destination,key,binding,candidate,operator,restore})=>{
  assert.match(id,/^[a-f0-9]{32}$/);
  assert.ok(['east','west'].includes(destination));
  const directory=join(root,'.artifacts/admin-mfa',id);
  assert.equal(readFileSync(join(directory,'owner'),'utf8'),id);
  const path=join(directory,destination+'.sqlite');
  assert.equal(existsSync(path),restore);
  const db=new DatabaseSync(path);
  db.exec('PRAGMA synchronous=FULL');
  const pin=mac(key,[id,destination,binding,candidate,operator]);
  if(!restore) {
    db.exec(`BEGIN IMMEDIATE;
      CREATE TABLE session(handle TEXT PRIMARY KEY, target TEXT NOT NULL);
      CREATE TABLE fence(target TEXT PRIMARY KEY, plan TEXT NOT NULL, ticket TEXT NOT NULL, epoch INTEGER, generation INTEGER, stamp TEXT);
      CREATE TABLE owner(pin TEXT PRIMARY KEY);
      CREATE TRIGGER guard BEFORE INSERT ON session WHEN EXISTS(SELECT 1 FROM fence WHERE target=NEW.target)
        BEGIN SELECT RAISE(ABORT,'fenced'); END;
      CREATE TRIGGER fixed BEFORE UPDATE ON fence BEGIN SELECT RAISE(ABORT,'immutable'); END;
      CREATE TRIGGER retain BEFORE DELETE ON fence BEGIN SELECT RAISE(ABORT,'retained'); END;`);
    db.prepare('INSERT INTO owner VALUES(?)').run(pin);
    db.prepare('INSERT INTO session VALUES(?,?),(?,?)').run(candidate,binding,operator,hash(['operator',operator]));
    db.exec('COMMIT');
  }
  assert.equal(db.prepare('SELECT pin FROM owner').get().pin,pin);
  const count=handle=>db.prepare('SELECT COUNT(*) AS n FROM session WHERE handle=?').get(handle).n;
  const receipt=()=>db.prepare('SELECT * FROM fence WHERE target=?').get(binding);
  function apply(action,claim) {
    assert.equal(claim.destination,destination);
    const {plan,ticket}=claim;
    assert.equal(plan.binding,binding);
    const stamp=mac(key,[binding,plan.id,ticket,plan.epoch,plan.generation]);
    if(action==='deny') {
      assert.ok(!claim.probe && Date.now()<claim.deadline);
      db.exec('BEGIN IMMEDIATE');
      try {
        const prior=receipt();
        if(!prior) {
          db.prepare('INSERT INTO fence VALUES(?,?,?,?,?,?)').run(binding,plan.id,ticket,plan.epoch,plan.generation,stamp);
          db.prepare('DELETE FROM session WHERE target=?').run(binding);
        }
        assert.equal(receipt().stamp,stamp);
        db.exec('COMMIT');
      } catch(error) { db.exec('ROLLBACK'); throw error; }
    } else assert.equal(action,'probe');
    const saved=receipt();
    assert.equal(saved?.stamp,stamp);
    assert.equal(saved.plan,plan.id);
    assert.equal(saved.ticket,ticket);
    assert.equal(saved.epoch,plan.epoch);
    assert.equal(saved.generation,plan.generation);
    assert.equal(count(candidate),0);
    assert.equal(count(operator),1);
    // A late callback cannot recreate the denied session, even after process restart.
    assert.throws(()=>db.prepare('INSERT INTO session VALUES(?,?)').run(hash([ticket,'late']),binding),/fenced/);
    assert.equal(db.prepare('SELECT COUNT(*) AS n FROM session WHERE target=?').get(binding).n,0);
    return proof(key,claim,true,true);
  }
  process.on('message',({body,signature})=>{
    try {
      assert.equal(signature,mac(key,body));
      const {action,claim,nonce}=body;
      const result=action==='restore' ? count(claim)===1 && (claim===operator || (claim===candidate && body.eligible===true && !receipt()))
        : action==='status' ? {active:count(candidate),unrelated:count(operator),stamp:receipt()?.stamp??null}
        : apply(action,claim);
      process.send({nonce,result,signature:mac(key,[nonce,result])});
    } catch { process.send({denied:true}); }
  });
  process.on('disconnect',()=>{db.close();process.exit(0);});
  process.send({ready:pin});
});
