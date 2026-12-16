import { isAbsolute } from 'node:path';
export interface Settings { origin: string; api: string; issuer: string; clientId: string; clientSecret: string; key: string; database: string; pageSize: number; commands: boolean }
export function readSettings(env: Record<string, string | undefined> = process.env): Settings {
  if (env.ADMIN_WEB_ISOLATED_TESTING !== '1') throw Error('Admin workspace is disabled.');
  const required = (name: string) => { const value = env[name]; if (!value || value.startsWith('replace-with-')) throw Error('Admin configuration is incomplete.'); return value; };
  const url = (name: string, originOnly: boolean) => {
    const raw = required(name), value = new URL(raw);
    if (value.protocol !== 'https:' || value.hostname !== 'localhost' || value.username || value.password || value.search || value.hash ||
        (originOnly && value.pathname !== '/')) throw Error('Invalid isolated Admin URL.');
    return originOnly ? value.origin : value.href;
  };
  const origin = url('ADMIN_WEB_ORIGIN', true), api = url('ADMIN_API_ORIGIN', true), issuer = url('ADMIN_OIDC_ISSUER', false);
  if (!/^\/realms\/merchora-mfa-admin-[a-f0-9]{32}$/.test(new URL(issuer).pathname) || origin === api || origin === new URL(issuer).origin ||
      env.ADMIN_OIDC_CLIENT_ID !== 'fixture-admin-web') throw Error('Only the reviewed disposable Admin profile is allowed.');
  const key = required('ADMIN_SESSION_KEY'), database = required('ADMIN_SESSION_DATABASE');
  if (key.length !== 64 || !/^[a-f0-9]{64}$/i.test(key) || !isAbsolute(database)) throw Error('Invalid isolated session configuration.');
  const pageSize = Number(env.ADMIN_TEST_PAGE_SIZE ?? 20); if (!Number.isInteger(pageSize) || pageSize < 1 || pageSize > 20) throw Error('Invalid page size.');
  if (env.ADMIN_WEB_COMMANDS !== undefined && !['0', '1'].includes(env.ADMIN_WEB_COMMANDS)) throw Error('Invalid command gate.');
  const commands = env.ADMIN_WEB_COMMANDS === '1';
  if (commands && (env.ADMIN_COMMAND_FIXTURE_ID?.length !== 32 || new URL(issuer).pathname !== '/realms/merchora-mfa-admin-' + env.ADMIN_COMMAND_FIXTURE_ID)) throw Error('Only the exact generated command fixture is allowed.');
  return { origin, api, issuer, clientId: required('ADMIN_OIDC_CLIENT_ID'), clientSecret: required('ADMIN_OIDC_CLIENT_SECRET'), key, database, pageSize, commands };
}
export const names = { session: '__Host-merchora-admin', transaction: '__Host-merchora-admin-login', challenge: '__Host-merchora-admin-challenge' };
export const cookieOptions = (maxAge: number) => ({ httpOnly: true, secure: true, sameSite: 'lax' as const, path: '/', maxAge });
export function sameOrigin(request: Request, config: Settings) {
  return request.headers.get('origin') === config.origin && request.headers.get('sec-fetch-site') !== 'cross-site';
}
