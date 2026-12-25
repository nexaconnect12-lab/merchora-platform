import {quickCookie,syncCookie} from '../../../lib/quick-scope.ts';
import { NextRequest, NextResponse } from 'next/server';
import * as oidc from 'openid-client';
import { cookieNames, cookieOptions } from '../../../lib/config.ts';
import { type LoginTransaction } from '../../../lib/session-store.ts';
import { settings, sessions, identityProvider } from '../../../lib/server.ts';
export const runtime = 'nodejs';
export async function GET(request: NextRequest) {
  const config = settings(), names = cookieNames(config);
  const failure = () => { const response = NextResponse.redirect(config.origin + '/?signin=failed', 303); response.cookies.set(names.transaction, '', cookieOptions(config, 0)); return response; };
  try {
    const transaction = sessions().get<LoginTransaction>(request.cookies.get(names.transaction)?.value, 'login', true);
    if (!transaction || request.nextUrl.searchParams.getAll('state').length !== 1 || request.nextUrl.searchParams.get('state') !== transaction.state) return failure();
    const callback = new URL('/auth/callback', config.origin); callback.search = request.nextUrl.search;
    const tokens = await oidc.authorizationCodeGrant(await identityProvider(), callback, {
      pkceCodeVerifier: transaction.verifier, expectedState: transaction.state, expectedNonce: transaction.nonce, idTokenExpected: true });
    const claims = tokens.claims();
    if (!claims?.sub || !tokens.access_token || !tokens.expires_in || tokens.expires_in <= 5) return failure();
    const lifetime = Math.min(tokens.expires_in - 5, 1800);
    // Rotate the local session. Refresh/ID tokens are deliberately discarded and never serialized to the browser.
    sessions().remove(request.cookies.get(names.session)?.value);
    const id = sessions().create('session', { accessToken: tokens.access_token, subject: claims.sub }, Date.now() + lifetime * 1000);
    const response = NextResponse.redirect(config.origin + '/dashboard', 303);
    response.cookies.set(quickCookie(config));
    response.cookies.set(syncCookie(config));
    response.cookies.set(names.transaction, '', cookieOptions(config, 0));
    response.cookies.set(names.session, id, cookieOptions(config, lifetime));
    return response;
  } catch { return failure(); }
}
