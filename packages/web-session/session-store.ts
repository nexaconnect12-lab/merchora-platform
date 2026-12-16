import { DatabaseSync } from 'node:sqlite';
import { randomBytes, createHash, createCipheriv, createDecipheriv } from 'node:crypto';
import { mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';

export interface LoginTransaction { state: string; nonce: string; verifier: string }
export interface Session { accessToken: string; subject: string }
export interface FormDraft { binding: string; action: string; code: string; values: Record<string, string> }
export class SessionStore {
  private db: DatabaseSync;
  private key: Buffer;
  constructor(path: string, key: string) {
    if (!/^[a-f0-9]{64}$/i.test(key)) throw new Error('Invalid encryption key.');
    this.key = Buffer.from(key, 'hex');
    if (path !== ':memory:') mkdirSync(dirname(resolve(path)), { recursive: true, mode: 0o700 });
    this.db = new DatabaseSync(path);
    this.db.exec('PRAGMA busy_timeout=3000; CREATE TABLE IF NOT EXISTS records (id TEXT PRIMARY KEY, kind TEXT NOT NULL, payload TEXT NOT NULL, expires INTEGER NOT NULL); CREATE INDEX IF NOT EXISTS expiry ON records(expires)');
  }
  close() { this.db.close(); }
  private hash(id: string) { return createHash('sha256').update(id).digest('hex'); }
  private seal(value: object) {
    const iv = randomBytes(12), cipher = createCipheriv('aes-256-gcm', this.key, iv);
    const data = Buffer.concat([cipher.update(JSON.stringify(value), 'utf8'), cipher.final()]);
    return Buffer.concat([iv, cipher.getAuthTag(), data]).toString('base64');
  }
  private open(payload: string) {
    const data = Buffer.from(payload, 'base64'), decipher = createDecipheriv('aes-256-gcm', this.key, data.subarray(0, 12));
    decipher.setAuthTag(data.subarray(12, 28));
    return JSON.parse(Buffer.concat([decipher.update(data.subarray(28)), decipher.final()]).toString('utf8'));
  }
  create(kind: 'login' | 'session' | 'form', value: LoginTransaction | Session | FormDraft, expires: number): string {
    this.db.prepare('DELETE FROM records WHERE expires <= ?').run(Date.now());
    const count = this.db.prepare('SELECT count(*) AS count FROM records').get() as {count:number};
    if (count.count >= 2000) throw new Error('Session capacity reached.');
    if (kind === 'form' && (this.db.prepare("SELECT count(*) AS count FROM records WHERE kind='form'").get() as {count:number}).count >= 100)
      throw new Error('Form draft capacity reached.');
    const id = randomBytes(32).toString('base64url');
    this.db.prepare('INSERT INTO records VALUES (?, ?, ?, ?)').run(this.hash(id), kind, this.seal(value), expires);
    return id;
  }
  get<T>(id: string | undefined, kind: 'login' | 'session' | 'form', consume = false): T | null {
    if (!id || !/^[A-Za-z0-9_-]{43}$/.test(id)) return null;
    const hash = this.hash(id);
    const row = (consume
      ? this.db.prepare('DELETE FROM records WHERE id=? AND kind=? RETURNING payload,expires').get(hash, kind)
      : this.db.prepare('SELECT payload,expires FROM records WHERE id=? AND kind=?').get(hash, kind)) as { payload: string; expires: number } | undefined;
    if (!row) return null;
    if (row.expires <= Date.now()) { this.remove(id); return null; }
    try { return this.open(row.payload) as T; } catch { this.remove(id); return null; }
  }
  remove(id: string | undefined) { if (id) this.db.prepare('DELETE FROM records WHERE id=?').run(this.hash(id)); }
  replace(id: string, value: Session, expires: number): boolean {
    return this.db.prepare("UPDATE records SET payload=?,expires=? WHERE id=? AND kind='session' AND expires>?")
      .run(this.seal(value), expires, this.hash(id), Date.now()).changes === 1;
  }
}
