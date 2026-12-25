import { SessionStore, type LoginTransaction, type Session } from '../../../packages/web-session/session-store.ts';
import { readSettings } from './config.ts';
import { createHmac } from 'node:crypto';
import { lstatSync, realpathSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
export interface ReviewLogin extends LoginTransaction { purpose: 'business-review-v2'; startedAt: number }
export interface ReviewSession extends Session { purpose: 'business-review-v2'; issuer: string; client: string; issuedAt: number; authenticatedAt: number; tokenExpires: number; startedAt: number; seenAt: number; canComplete?: boolean; decisionCommands?: string[] }
let instance: SessionStore | undefined;
export const storageKey = (key: string) => createHmac('sha256', Buffer.from(key, 'hex')).update('merchora-business-review-v2-storage-v1').digest('hex');
export function sessions() { const config = readSettings();
  if (!instance) { const parent = dirname(config.database); if (lstatSync(parent).isSymbolicLink() || realpathSync(parent) !== resolve(parent)) throw Error('Invalid session directory.');
    try { if (lstatSync(config.database).isSymbolicLink()) throw Error('Invalid session database.'); } catch (error) { if ((error as NodeJS.ErrnoException).code !== 'ENOENT') throw error; }
    instance = new SessionStore(config.database, storageKey(config.key)); }
  return instance;
}
export function sessionDeadline(value: ReviewSession) { return Math.min(value.tokenExpires, value.authenticatedAt + 300_000, value.startedAt + 1800_000, value.seenAt + 600_000); }
export function activeSession(handle: string | undefined, now = Date.now()): ReviewSession | null {
  const value = sessions().get<ReviewSession>(handle, 'session'); if (!value || !handle) return null;
  const config = readSettings();
  if (value.purpose !== 'business-review-v2' || value.issuer !== config.issuer || value.client !== config.clientId || !value.accessToken || !value.subject ||
      ![value.issuedAt, value.authenticatedAt, value.tokenExpires, value.startedAt, value.seenAt].every(Number.isSafeInteger) ||
      value.startedAt > now || value.seenAt > now || value.issuedAt > now + 30000 || sessionDeadline(value) <= now) {
    sessions().remove(handle); return null;
  }
  value.seenAt = now;
  return sessions().replace(handle, value, sessionDeadline(value)) ? value : null;
}
