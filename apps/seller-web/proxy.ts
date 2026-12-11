import { NextRequest, NextResponse } from 'next/server';
import { randomBytes } from 'node:crypto';
import { readSettings } from './lib/config.ts';
export function proxy(request: NextRequest) {
  const nonce = randomBytes(18).toString('base64');
  const issuerOrigin = new URL(readSettings().issuer).origin;
  const policy = `default-src 'self'; script-src 'self' 'nonce-${nonce}' 'strict-dynamic'${process.env.NODE_ENV === 'development' ? " 'unsafe-eval'" : ''}; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self' ${issuerOrigin}`;
  const headers = new Headers(request.headers); headers.set('content-security-policy', policy);
  const response = NextResponse.next({ request: { headers } });
  response.headers.set('Content-Security-Policy', policy); response.headers.set('Cache-Control', 'no-store');
  return response;
}
export const config = { matcher: ['/((?!_next/static|_next/image|favicon.ico).*)'] };
