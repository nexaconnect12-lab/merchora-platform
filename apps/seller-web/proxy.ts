import { NextRequest, NextResponse } from 'next/server';
import { randomBytes } from 'node:crypto';
import { readSettings } from './lib/config.ts';
export function proxy(request: NextRequest) {
  if (request.nextUrl.pathname === '/label-ocr/worker.min.js') {
    // Only the dedicated worker needs WebAssembly. Keep the page nonce policy intact.
    const response = NextResponse.next();
    response.headers.set('Content-Security-Policy',"default-src 'none'; script-src 'self' 'wasm-unsafe-eval'; connect-src 'self'");
    return response;
  }
  if (/^\/quick\/(index\.html|guide\.js|capture\.js|transfer\.js|vault\.js|style\.css|sw\.js)$/.test(request.nextUrl.pathname)) {
    const response=NextResponse.next();
    response.headers.set('Content-Security-Policy',"default-src 'none'; script-src 'self'; style-src 'self'; img-src blob:; worker-src 'self'; connect-src 'self'; form-action 'none'; frame-ancestors 'none'; base-uri 'none'");
    return response;
  }
  const nonce = randomBytes(18).toString('base64');
  const issuerOrigin = new URL(readSettings().issuer).origin;
  const policy = `default-src 'self'; script-src 'self' 'nonce-${nonce}' 'strict-dynamic'${process.env.NODE_ENV === 'development' ? " 'unsafe-eval'" : ''}; worker-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self' ${issuerOrigin}`;
  const headers = new Headers(request.headers); headers.set('content-security-policy', policy);
  const response = NextResponse.next({ request: { headers } });
  response.headers.set('Content-Security-Policy', policy); response.headers.set('Cache-Control', 'no-store');
  return response;
}
export const config = { matcher: ['/((?!_next/static|_next/image|favicon.ico).*)'] };
