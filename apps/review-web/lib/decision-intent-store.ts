import { DatabaseSync } from 'node:sqlite';
import { createHash, createCipheriv, createDecipheriv, randomBytes, randomUUID } from 'node:crypto';
import { isHandle } from './security.ts';
import { receiptValue, commandBody, compatible, type DecisionProposal, type Command, type Selection } from './decision-contracts.ts';
import type { DecisionReceipt } from './protocol.ts';
export type Phase = 'Prepared' | 'Sending' | 'Recorded' | 'Denied' | 'Conflict' | 'Uncertain';
export type Note = 'unavailable' | 'changed' | 'not-visible' | 'denied' | undefined;
export type Intent = DecisionProposal & { id: string; phase: Phase; version: number; expires: number; leaseUntil: number; receipt?: DecisionReceipt; note?: Note };
type Row = { id: string; owner: string; payload: string; expires: number; version: number; phase: Phase };
const hash = (value: string) => createHash('sha256').update(value).digest('hex');
export class DecisionIntentStore {
  private db: DatabaseSync;
  private key: Buffer;
  constructor(path: string, key: string) {
    if (key.length !== 64 || !/^[a-f0-9]{64}$/i.test(key)) throw Error('Invalid intent key.');
    this.key = Buffer.from(key, 'hex'); this.db = new DatabaseSync(path);
    this.db.exec(`PRAGMA busy_timeout=3000;
      CREATE TABLE IF NOT EXISTS records(id TEXT PRIMARY KEY,kind TEXT NOT NULL,payload TEXT NOT NULL,expires INTEGER NOT NULL);
      CREATE TABLE IF NOT EXISTS review_v2_decision_intents(id TEXT PRIMARY KEY,owner TEXT NOT NULL,payload TEXT NOT NULL,expires INTEGER NOT NULL,version INTEGER NOT NULL,phase TEXT NOT NULL);
      CREATE INDEX IF NOT EXISTS review_v2_decision_intent_owner ON review_v2_decision_intents(owner);
      CREATE TRIGGER IF NOT EXISTS review_v2_decision_intent_session_delete AFTER DELETE ON records BEGIN DELETE FROM review_v2_decision_intents WHERE owner=OLD.id; END;`);
  }
  close() { this.db.close(); }
  private tx<T>(action: () => T): T { this.db.exec('BEGIN IMMEDIATE'); try { const value = action(); this.db.exec('COMMIT'); return value; } catch (error) { this.db.exec('ROLLBACK'); throw error; } }
  private live(owner: string, now: number) { return isHandle(owner) && !!this.db.prepare("SELECT 1 FROM records WHERE id=? AND kind='session' AND expires>?").get(hash(owner), now); }
  private aad(row: Omit<Row, 'payload'>) { return Buffer.from(['review-v2-decision-intent-v1', row.id, row.owner, row.expires, row.version, row.phase].join('\0')); }
  private seal(intent: Intent, owner: string) {
    const row = { id: hash(intent.id), owner: hash(owner), expires: intent.expires, version: intent.version, phase: intent.phase };
    const iv = randomBytes(12), cipher = createCipheriv('aes-256-gcm', this.key, iv); cipher.setAAD(this.aad(row));
    const encrypted = Buffer.concat([cipher.update(JSON.stringify(intent), 'utf8'), cipher.final()]);
    return { ...row, payload: Buffer.concat([iv, cipher.getAuthTag(), encrypted]).toString('base64') };
  }
  private open(row: Row): Intent {
    const data = Buffer.from(row.payload, 'base64'), decipher = createDecipheriv('aes-256-gcm', this.key, data.subarray(0, 12)); decipher.setAAD(this.aad(row)); decipher.setAuthTag(data.subarray(12, 28));
    const value = JSON.parse(Buffer.concat([decipher.update(data.subarray(28)), decipher.final()]).toString('utf8')) as Intent;
    commandBody(value);
    if (!isHandle(value.id) || hash(value.id) !== row.id || value.expires !== row.expires || value.phase !== row.phase || value.version !== row.version) throw Error('Invalid intent record.');
    return value;
  }
  private write(value: Intent, owner: string, version: number, now: number) {
    const row = this.seal(value, owner);
    return this.db.prepare(`UPDATE review_v2_decision_intents SET payload=?,expires=?,version=?,phase=? WHERE id=? AND owner=? AND version=? AND expires>?
      AND EXISTS(SELECT 1 FROM records WHERE id=? AND kind='session' AND expires>?)`).run(row.payload, row.expires, row.version, row.phase, row.id, row.owner, version, now, row.owner, now).changes === 1;
  }
  private fetch(id: string, owner: string, now: number): Intent | null {
    if (!isHandle(id) || !this.live(owner, now)) { this.purgeExpired(now); return null; }
    const row = this.db.prepare('SELECT * FROM review_v2_decision_intents WHERE id=? AND owner=?').get(hash(id), hash(owner)) as Row | undefined;
    if (!row) return null;
    if (row.expires <= now) { this.db.prepare('DELETE FROM review_v2_decision_intents WHERE id=?').run(row.id); return null; }
    try {
      let value = this.open(row);
      if (value.phase === 'Sending' && value.leaseUntil <= now) { value = { ...value, phase: 'Uncertain', version: value.version + 1 }; this.write(value, owner, row.version, now); }
      return value;
    } catch { this.db.prepare('DELETE FROM review_v2_decision_intents WHERE id=? AND owner=?').run(row.id, row.owner); return null; }
  }
  private purgeExpired(now: number) {
    this.db.prepare("DELETE FROM review_v2_decision_intents WHERE expires<=? OR NOT EXISTS(SELECT 1 FROM records WHERE records.id=review_v2_decision_intents.owner AND kind='session' AND records.expires>?)").run(now, now);
  }
  get(id: string, owner: string, now = Date.now()) { return this.tx(() => this.fetch(id, owner, now)); }
  list(owner: string) { return this.tx(() => {const now=Date.now();this.purgeExpired(now);if(!this.live(owner,now))return [];
    return (this.db.prepare('SELECT * FROM review_v2_decision_intents WHERE owner=? ORDER BY expires').all(hash(owner)) as Row[])
      .flatMap(row=>{try{const value=this.open(row);return [{id:value.id,phase:value.phase}];}catch{return [];}});}); }
  private create(owner: string, binding: DecisionProposal, expires: number, receipt?: DecisionReceipt): Intent {
    const now = Date.now(); if (!this.live(owner, now)) throw Error('Session ended.'); this.purgeExpired(now);
    const session = this.db.prepare('SELECT expires FROM records WHERE id=?').get(hash(owner)) as { expires: number };
    expires = Math.min(expires, session.expires, now + 300000); if (expires <= now) throw Error('Intent expired.');
    if ((this.db.prepare('SELECT count(*) AS n FROM review_v2_decision_intents WHERE owner=?').get(hash(owner)) as { n: number }).n >= 20 ||
        (this.db.prepare('SELECT count(*) AS n FROM review_v2_decision_intents').get() as { n: number }).n >= 100) throw Error('Intent capacity reached.');
    const value: Intent = { ...binding, id: randomBytes(32).toString('base64url'), phase: receipt ? 'Recorded' : 'Prepared', version: 0, expires, leaseUntil: 0, ...(receipt ? { receipt } : {}) };
    const row = this.seal(value, owner); this.db.prepare('INSERT INTO review_v2_decision_intents VALUES (?,?,?,?,?,?)').run(row.id, row.owner, row.payload, row.expires, row.version, row.phase); return value;
  }
  prepare(owner:string, selection:Selection, command:Command, reasonCode:string, deadline:number) {
    return this.tx(()=>{
      const context=selection.context;
      if(!this.live(owner,Date.now())||!context.criteria.every(x=>x.criterionCode.startsWith('fixture_')))throw Error('Synthetic current context required.');this.purgeExpired(Date.now());
      for(const row of this.db.prepare('SELECT * FROM review_v2_decision_intents WHERE owner=?').all(hash(owner)) as Row[]) {
        let value:Intent;try{value=this.open(row);}catch{this.db.prepare('DELETE FROM review_v2_decision_intents WHERE id=?').run(row.id);continue;}
        if(value.sellerId===context.sellerId&&value.caseId===context.caseId&&['Prepared','Sending','Uncertain','Conflict','Denied'].includes(value.phase))return value;
      }
      const proposal:DecisionProposal={purpose:'review-v2-decision-v1',sellerId:context.sellerId,caseId:context.caseId,operationId:randomUUID(),binding:structuredClone(context.binding),status:context.status,
        command,reasonCode,completionId:selection.completion?.completionId??null};commandBody(proposal);if(!compatible(selection,proposal))throw Error('Decision not currently offered.');return this.create(owner,proposal,deadline);
    });
  }
  claim(id: string, owner: string, retry: boolean, now = Date.now()) {
    return this.tx(() => {
      const value = this.fetch(id, owner, now);
      if (!value || value.phase !== (retry ? 'Uncertain' : 'Prepared')) return null;
      const next: Intent = { ...value, phase: 'Sending', version: value.version + 1, leaseUntil: now + 15000, note: undefined };
      return this.write(next, owner, value.version, now) ? next : null;
    });
  }
  settle(lease: Intent, owner: string, phase: Phase, receipt?: DecisionReceipt, note?: Note, now = Date.now()) {
    return this.tx(() => {
      const current = this.fetch(lease.id, owner, now); if (!current || current.version !== lease.version) return false;
      const allowed: Record<Phase, Phase[]> = { Prepared: ['Prepared', 'Recorded'], Sending: ['Sending', 'Recorded', 'Prepared', 'Denied', 'Conflict', 'Uncertain'],
        Uncertain: ['Uncertain', 'Recorded'], Recorded: ['Recorded', 'Uncertain'], Denied: ['Denied', 'Recorded'], Conflict: ['Conflict', 'Recorded'] };
      if (!allowed[current.phase].includes(phase)) return false;
      if (receipt) receiptValue(receipt, current);
      // Never trust a caller's mutated copy of the original binding or lifetime.
      return this.write({ ...current, version: current.version + 1, phase, receipt, note }, owner, current.version, now);
    });
  }
  owns(lease: Intent, owner: string) { const value = this.get(lease.id, owner); return value?.version === lease.version && value.phase === 'Sending'; }
  clearTarget(owner: string, sellerId: string) {
    this.tx(() => { for (const row of this.db.prepare('SELECT * FROM review_v2_decision_intents WHERE owner=?').all(hash(owner)) as Row[]) {
      try { if (this.open(row).sellerId !== sellerId) continue; } catch { /* Remove unreadable private state. */ }
      this.db.prepare('DELETE FROM review_v2_decision_intents WHERE id=? AND owner=?').run(row.id, row.owner);
    } });
  }
  cancel(id: string, owner: string) { return this.tx(() => { const value = this.fetch(id, owner, Date.now()); if (!value || value.phase === 'Sending') return false;
    return this.db.prepare('DELETE FROM review_v2_decision_intents WHERE id=? AND owner=?').run(hash(id), hash(owner)).changes === 1; }); }
}
