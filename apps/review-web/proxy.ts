import { randomBytes } from 'node:crypto';
import { NextRequest, NextResponse } from 'next/server';
import { readSettings, names, cookieOptions } from './lib/config.ts';
import { activeSession } from './lib/store.ts';
import { isHandle } from './lib/security.ts';
export function proxy(request: NextRequest) {
  let settings; try { settings = readSettings(); } catch { return new NextResponse('Review workspace is unavailable.', { status: 503, headers: { 'cache-control': 'no-store' } }); }
  if (request.headers.get('host') !== new URL(settings.origin).host) return new NextResponse('Request denied.', { status: 403 });
  const nonce = randomBytes(18).toString('base64'), headers = new Headers(request.headers);
  const policy = `default-src 'self'; script-src 'self' 'nonce-${nonce}' 'strict-dynamic'; style-src 'self' 'unsafe-inline'; img-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self' ${new URL(settings.issuer).origin}`;
  headers.set('content-security-policy', policy);
  let challenge = request.cookies.get(names.challenge)?.value;
  const newChallenge = request.method === 'GET' && request.nextUrl.pathname === '/' && !isHandle(challenge);
  if (newChallenge) { challenge = randomBytes(32).toString('base64url'); const existing = (headers.get('cookie') ?? '').split(';').filter(pair => pair.trim().split('=')[0] !== names.challenge && pair.trim()).join(';'); headers.set('cookie', (existing ? existing + '; ' : '') + names.challenge + '=' + challenge); }
  const handle = request.cookies.get(names.session)?.value;
  let invalid = false; try { invalid = Boolean(handle && !activeSession(handle)); } catch { return new NextResponse('Review workspace is temporarily unavailable.', { status: 503, headers: { 'cache-control': 'no-store' } }); }
  // A server-component redirect can discard headers from NextResponse.next. End this
  // request here so unreadable/expired handles always receive the clearing cookie.
  const response = invalid && request.method === 'GET' && (request.nextUrl.pathname.startsWith('/decisions') || request.nextUrl.pathname.startsWith('/completions') || request.nextUrl.pathname.startsWith('/cases') || request.nextUrl.pathname.startsWith('/workspace') || request.nextUrl.pathname === '/')
    ? NextResponse.redirect(new URL('/?notice=expired', settings.origin)) : NextResponse.next({ request: { headers } });
  response.headers.set('Content-Security-Policy', policy); response.headers.set('Cache-Control', 'no-store');
  if (newChallenge) response.cookies.set(names.challenge, challenge!, cookieOptions(300));
  if (invalid) { response.cookies.set(names.session, '', cookieOptions(0)); response.headers.set('Clear-Site-Data', '"cache", "storage"'); }
  return response;
}
export const config = { matcher: ['/((?!_next/static|_next/image|favicon.ico).*)'] };
