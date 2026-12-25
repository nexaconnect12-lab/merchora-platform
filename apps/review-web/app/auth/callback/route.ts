import { NextRequest, NextResponse } from 'next/server';
import * as oidc from 'openid-client';
import { names, cookieOptions } from '../../../lib/config.ts';
import { settings, identityProvider, verifyToken } from '../../../lib/server.ts';
import { sessions, sessionDeadline, type ReviewLogin, type ReviewSession } from '../../../lib/store.ts';
export const runtime = 'nodejs';
export async function GET(request: NextRequest) {
  const config = settings();
  let stage = 'transaction';
  const failure = () => { const response = NextResponse.redirect(config.origin + '/?signin=failed', 303); response.cookies.set(names.transaction, '', cookieOptions(0)); return response; };
  try {
    const transaction = sessions().get<ReviewLogin>(request.cookies.get(names.transaction)?.value, 'login', true);
    const query = request.nextUrl.searchParams;
    if (!transaction || transaction.purpose !== 'business-review-v2' || !Number.isSafeInteger(transaction.startedAt) || query.getAll('state').length !== 1 || query.get('state') !== transaction.state ||
        query.getAll('iss').length !== 1 || query.get('iss') !== config.issuer || query.getAll('code').length !== 1 ||
        [...query.keys()].some(key => !['state', 'iss', 'code', 'session_state'].includes(key)) || [...query.keys()].some(key => query.getAll(key).length !== 1)) return failure();
    const callback = new URL('/auth/callback', config.origin); callback.search = request.nextUrl.search;
    stage = 'exchange';
    const tokens = await oidc.authorizationCodeGrant(await identityProvider(), callback,
      { pkceCodeVerifier: transaction.verifier, expectedState: transaction.state, expectedNonce: transaction.nonce, idTokenExpected: true });
    if (!tokens.access_token || !tokens.id_token || tokens.refresh_token) return failure();
    stage = 'profile';
    const access = await verifyToken(tokens.access_token, false, transaction.nonce), id = await verifyToken(tokens.id_token, true, transaction.nonce);
    if (access.subject !== id.subject || access.authenticatedAt < transaction.startedAt - 30000) return failure();
    const now = Date.now(), session: ReviewSession = { purpose: 'business-review-v2', accessToken: tokens.access_token, subject: access.subject, issuer: config.issuer, client: config.clientId,
      issuedAt: access.issuedAt, authenticatedAt: access.authenticatedAt, tokenExpires: access.tokenExpires, startedAt: now, seenAt: now, canComplete: access.canComplete, decisionCommands: access.decisionCommands };
    // Authentication creates only this purpose's session. Current scope/grants are checked on each supplied known reference.
    stage = 'session';
    sessions().remove(request.cookies.get(names.session)?.value);
    const expires = sessionDeadline(session), handle = sessions().create('session', session, expires);
    const response = NextResponse.redirect(config.origin + '/workspace', 303);
    response.cookies.set(names.transaction, '', cookieOptions(0)); response.cookies.set(names.session, handle, cookieOptions(Math.max(0, Math.floor((expires - now) / 1000))));
    return response;
  } catch { console.warn('REVIEW_AUTH_CALLBACK_FAILURE: ' + stage); return failure(); }
}
