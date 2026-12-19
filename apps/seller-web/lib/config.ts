export interface Settings { origin: string; api: string; issuer: string; clientId: string; clientSecret: string; key: string; database: string; secure: boolean }
export function readSettings(env: Record<string, string | undefined> = process.env): Settings {
  const required = (name: string) => { const value = env[name]; if (!value || value.startsWith('replace-with-')) throw new Error('Seller web configuration is incomplete.'); return value; };
  const url = (name: string, originOnly: boolean) => {
    const value = new URL(required(name));
    if (value.username || value.password || value.search || value.hash ||
      (originOnly && value.pathname !== '/') || (value.protocol !== 'https:' && !(value.protocol === 'http:' && ['localhost', '127.0.0.1', '[::1]'].includes(value.hostname)))) throw new Error('Invalid seller web URL.');
    return originOnly ? value.origin : value.href.replace(/\/$/, '');
  };
  const origin = url('SELLER_WEB_ORIGIN', true), api = url('SELLER_API_ORIGIN', true), issuer = url('SELLER_OIDC_ISSUER', false);
  const secure = origin.startsWith('https:');
  if (secure && (!api.startsWith('https:') || !issuer.startsWith('https:'))) throw new Error('HTTPS deployments require HTTPS dependencies.');
  const key = required('SELLER_SESSION_KEY'); if (!/^[a-f0-9]{64}$/i.test(key)) throw new Error('Invalid session encryption key.');
  const clientId = required('SELLER_OIDC_CLIENT_ID'); if (!/^[a-z0-9-]{1,100}$/.test(clientId)) throw new Error('Invalid client ID.');
  return { origin, api, issuer, clientId, clientSecret: required('SELLER_OIDC_CLIENT_SECRET'), key,
    database: required('SELLER_SESSION_DATABASE'), secure };
}
export function sameOrigin(request: Request, settings: Settings): boolean {
  return request.headers.get('origin') === settings.origin && request.headers.get('sec-fetch-site') !== 'cross-site';
}
export function cookieNames(settings: Settings) {
  return { session: settings.secure ? '__Host-merchora-seller' : 'merchora-seller-local', transaction: settings.secure ? '__Host-merchora-login' : 'merchora-login-local' };
}
export function cookieOptions(settings: Settings, maxAge: number) {
  return { httpOnly: true, secure: settings.secure, sameSite: 'lax' as const, path: '/', maxAge };
}
