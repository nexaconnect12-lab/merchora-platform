import { SessionStore, type LoginTransaction, type Session } from '../../../packages/web-session/session-store.ts';
import { readSettings } from './config.ts';
export interface AdminLogin extends LoginTransaction { startedAt: number }
export interface AdminSession extends Session { issuer: string; client: string; issuedAt: number; authenticatedAt: number; tokenExpires: number; startedAt: number; seenAt: number }
let instance: SessionStore | undefined;
export function sessions() { const config = readSettings(); return instance ??= new SessionStore(config.database, config.key); }
export function sessionDeadline(value: AdminSession) { return Math.min(value.tokenExpires, value.authenticatedAt + 300_000, value.startedAt + 1800_000, value.seenAt + 600_000); }
export function activeSession(handle: string | undefined, now = Date.now()): AdminSession | null {
  const value = sessions().get<AdminSession>(handle, 'session'); if (!value || !handle) return null;
  const config = readSettings();
  if (value.issuer !== config.issuer || value.client !== config.clientId || !value.accessToken || !value.subject ||
      ![value.issuedAt, value.authenticatedAt, value.tokenExpires, value.startedAt, value.seenAt].every(Number.isSafeInteger) ||
      value.startedAt > now || value.seenAt > now || value.issuedAt > now + 30000 || sessionDeadline(value) <= now) {
    sessions().remove(handle); return null;
  }
  value.seenAt = now;
  return sessions().replace(handle, value, sessionDeadline(value)) ? value : null;
}
