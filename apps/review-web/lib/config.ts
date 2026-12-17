import { basename, isAbsolute, resolve } from 'node:path';
export interface Settings { origin: string; api: string; issuer: string; clientId: string; clientSecret: string; key: string; database: string; completions: boolean; decisions: boolean }
export function readSettings(env: Record<string, string | undefined> = process.env): Settings {
  if (env.REVIEW_WEB_ISOLATED_TESTING !== '1') throw Error('Review workspace is disabled.');
  const required = (name: string) => { const value = env[name]; if (!value || value.startsWith('replace-with-')) throw Error('Review configuration is incomplete.'); return value; };
  const url = (name: string, originOnly: boolean) => { const raw = required(name), value = new URL(raw);
    if (value.protocol !== 'https:' || value.hostname !== 'localhost' || Number(value.port) <= 1024 || value.username || value.password || value.search || value.hash || (originOnly && value.pathname !== '/')) throw Error('Invalid isolated review URL.');
    return originOnly ? value.origin : value.href;
  };
  const origin = url('REVIEW_WEB_ORIGIN', true), api = url('REVIEW_API_ORIGIN', true), issuer = url('REVIEW_OIDC_ISSUER', false), id = required('REVIEW_FIXTURE_ID');
  if (!/^[a-f0-9]{32}$/.test(id) || new URL(issuer).pathname !== '/realms/merchora-review-admin-' + id || env.REVIEW_OIDC_CLIENT_ID !== 'fixture-review-web-v2' ||
      origin === api || origin === new URL(issuer).origin || api === new URL(issuer).origin || env.REVIEW_WEB_COMMANDS && env.REVIEW_WEB_COMMANDS !== '0') throw Error('Only the generated read-only review profile is supported.');
  const key = required('REVIEW_SESSION_KEY'), database = required('REVIEW_SESSION_DATABASE');
  if (env.REVIEW_WEB_COMPLETIONS && !['0','1'].includes(env.REVIEW_WEB_COMPLETIONS)) throw Error('Invalid completion profile.');
  if (env.REVIEW_WEB_DECISIONS && !['0','1'].includes(env.REVIEW_WEB_DECISIONS)) throw Error('Invalid decision profile.');
  if (key.length !== 64 || !/^[a-f0-9]{64}$/i.test(key) || !isAbsolute(database) || basename(database) !== 'review-v2-sessions.sqlite' ||
      [env.ADMIN_SESSION_KEY, env.SELLER_SESSION_KEY].some(other => other?.toLowerCase() === key.toLowerCase()) ||
      [env.ADMIN_SESSION_DATABASE, env.SELLER_SESSION_DATABASE].some(other => other && resolve(other) === resolve(database))) throw Error('Independent review session storage is required.');
  return { origin, api, issuer, clientId: required('REVIEW_OIDC_CLIENT_ID'), clientSecret: required('REVIEW_OIDC_CLIENT_SECRET'), key, database, completions: env.REVIEW_WEB_COMPLETIONS === '1', decisions: env.REVIEW_WEB_DECISIONS === '1' };
}
export const names = { session: '__Host-merchora-review-v2', transaction: '__Host-merchora-review-v2-login', challenge: '__Host-merchora-review-v2-challenge' };
export const cookieOptions = (maxAge: number) => ({ httpOnly: true, secure: true, sameSite: 'lax' as const, path: '/', maxAge });
export const sameOrigin = (request: Request, config: Settings) => request.headers.get('origin') === config.origin && request.headers.get('sec-fetch-site') !== 'cross-site';
