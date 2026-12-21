// Private disposable S6 coordinator. No HTTP routes or runtime service registration.
import { DatabaseSync } from 'node:sqlite';
import { createHash, createHmac, randomUUID } from 'node:crypto';
import { existsSync } from 'node:fs';
import assert from 'node:assert/strict';

export const destinations = Object.freeze(['provider','east','west']);
export const hash = value => createHash('sha256').update(JSON.stringify(value)).digest('hex');
export const mac = (key,value) => createHmac('sha256',key).update(JSON.stringify(value)).digest('hex');
const digest = value => typeof value==='string' && /^[a-f0-9]{64}$/.test(value);

// A fixed dedicated candidate client/session. A shared target needs independent review.
export function planFor(source, profile) {
  assert.ok(source.managed===false && source.recoveryBlocked===true && source.kind==='ok');
  assert.ok(digest(source.digest) && digest(source.binding) && source.binding===profile.binding);
  for(const n of [source.epoch,source.generation]) assert.ok(Number.isSafeInteger(n) && n>0);
  assert.equal(profile.purpose,'Candidate');
  assert.equal(profile.dedicated,true);
  assert.equal(profile.client,'merchora-source-candidate-client');
  assert.ok(digest(profile.session));
  assert.deepEqual(profile.instances,['east','west']);
  const {epoch,generation,binding}=source;
  return Object.freeze({id:hash(['s6/1',source.digest,binding,generation,epoch,profile.client,profile.session,destinations]),
    binding,epoch,generation});
}

export function proof(key,claim,postcondition,quiescent) {
  const facts={claim,postcondition,quiescent};
  return {...facts,signature:mac(key,facts)};
}

export class Delivery {
  #db;
  #plan;
  #keys;
  #witness;
  constructor(path,plan,keys,witness) {
    // The supervisor holds a separate high-water mark across coordinator restarts.
    // A missing witness cannot adopt a restored file.
    assert.ok(witness && typeof witness==='object');
    this.#witness=witness;
    const restore=Object.hasOwn(witness,'checkpoint');
    assert.equal(path!==':memory:' && existsSync(path),restore);
    assert.equal(new Set(destinations.map(d=>keys[d])).size,3);
    assert.ok(destinations.every(d=>digest(keys[d])));
    assert.ok(digest(plan.id) && digest(plan.binding));
    this.#plan=Object.freeze({...plan});
    this.#keys=keys;
    this.#db=new DatabaseSync(path);
    try {
      this.#db.exec('PRAGMA synchronous=FULL; PRAGMA busy_timeout=2000;');
      if (!restore) {
        this.#db.exec(`BEGIN IMMEDIATE;
          CREATE TABLE effect(destination TEXT PRIMARY KEY, plan TEXT NOT NULL, state TEXT NOT NULL,
            ticket TEXT, deadline INTEGER, probeDeadline INTEGER, evidence TEXT, probes INTEGER NOT NULL DEFAULT 0);
          CREATE TABLE audit(seq INTEGER PRIMARY KEY, destination TEXT, state TEXT, stamp TEXT);
          CREATE TRIGGER immutable BEFORE UPDATE ON audit BEGIN SELECT RAISE(ABORT,'immutable'); END;
          CREATE TRIGGER retained BEFORE DELETE ON audit BEGIN SELECT RAISE(ABORT,'retained'); END;`);
        for(const d of destinations) {
          this.#db.prepare("INSERT INTO effect(destination,plan,state) VALUES(?,?,'pending')").run(d,plan.id);
          this.#record(d);
        }
        this.#db.exec('COMMIT');
        witness.checkpoint=this.#checkpoint();
      }
      this.#read();
    } catch(error) { this.close(); throw error; }
  }
  close(){this.#db.close();}
  #record(destination) {
    const row=this.#db.prepare('SELECT * FROM effect WHERE destination=?').get(destination);
    this.#db.prepare('INSERT INTO audit(destination,state,stamp) VALUES(?,?,?)')
      .run(destination,row.state,mac(this.#keys[destination],row));
  }
  #checkpoint(){
    return hash([this.#plan,this.#db.prepare('SELECT * FROM audit ORDER BY seq').all()]);
  }
  #read(){
    assert.equal(this.#witness.checkpoint,this.#checkpoint());
    const rows=this.#db.prepare('SELECT * FROM effect').all();
    assert.deepEqual(rows.map(r=>r.destination).sort(),[...destinations].sort());
    for(const row of rows) {
      assert.equal(row.plan,this.#plan.id);
      const last=this.#db.prepare('SELECT stamp FROM audit WHERE destination=? ORDER BY seq DESC LIMIT 1').get(row.destination);
      assert.equal(last.stamp,mac(this.#keys[row.destination],row));
    }
    return rows;
  }
  #update(destination,change){
    this.#db.exec('BEGIN IMMEDIATE');
    try {
      const row=this.#read().find(r=>r.destination===destination);
      assert.ok(row);
      const result=change(row);
      this.#record(destination);
      this.#db.exec('COMMIT');
      this.#witness.checkpoint=this.#checkpoint();
      return result;
    } catch(error) { this.#db.exec('ROLLBACK'); throw error; }
  }
  #claim(row) {
    return {destination:row.destination,plan:this.#plan,ticket:row.ticket,deadline:row.deadline};
  }
  claim(destination,now=Date.now()){
    return this.#update(destination,row=>{
      assert.equal(row.state,'pending');
      row.ticket=randomUUID();
      row.deadline=now+15000;
      this.#db.prepare("UPDATE effect SET ticket=?,deadline=?,state='sending' WHERE destination=?")
        .run(row.ticket,row.deadline,destination);
      return this.#claim(row);
    });
  }
  // An expired or lost send cannot be redelivered. It may still be in progress.
  unknown(claim){
    this.#update(claim.destination,row=>{
      assert.equal(row.state,'sending');
      assert.deepEqual(claim,this.#claim(row));
      this.#db.prepare("UPDATE effect SET state='unknown' WHERE destination=?").run(row.destination);
    });
  }
  // Recovery reads the original consumer's durable acknowledgment under a new nonce.
  // The provider has no such receipt interface. An unknown provider send stays blocked.
  probe(destination,now=Date.now()){
    return this.#update(destination,row=>{
      assert.ok(destination!=='provider' && row.state==='unknown' && row.probes<5);
      const probeDeadline=now+5000;
      this.#db.prepare('UPDATE effect SET probes=probes+1,probeDeadline=? WHERE destination=?').run(probeDeadline,destination);
      return {...this.#claim(row),probe:row.probes+1,probeDeadline};
    });
  }
  settle(receipt,now=Date.now()){
    const {claim,postcondition,quiescent,signature}=receipt;
    this.#update(claim.destination,row=>{
      const expected=this.#claim(row);
      if (row.state==='unknown') {
        assert.ok(row.destination!=='provider' && row.probes>0);
        assert.ok(now>=row.probeDeadline-5000 && now<row.probeDeadline);
        expected.probe=row.probes;
        expected.probeDeadline=row.probeDeadline;
      } else {
        assert.equal(row.state,'sending');
        assert.ok(now>=row.deadline-15000 && now<row.deadline);
      }
      assert.deepEqual(claim,expected);
      assert.equal(signature,mac(this.#keys[row.destination],{claim,postcondition,quiescent}));
      assert.equal(postcondition,true);
      assert.equal(quiescent,true);
      this.#db.prepare("UPDATE effect SET state='verified',evidence=? WHERE destination=?")
        .run(signature,row.destination);
    });
  }
  status(current,live,now=Date.now()){
    const rows=this.#read();
    const ok=current?.id===this.#plan.id && current.binding===this.#plan.binding &&
      current.generation===this.#plan.generation && current.epoch===this.#plan.epoch &&
      Array.isArray(live) && live.length===destinations.length && destinations.every(d=>live.includes(d));
    const unsafe=rows.some(r=>r.state==='unknown' || (r.state==='sending' && now>=r.deadline));
    const complete=rows.every(r=>r.state==='verified' && digest(r.evidence));
    return {reconciliation:!ok||unsafe?'Blocked':complete?'Confirmed':'Pending',recoveryBlocked:true,managedEnabled:false};
  }
}
