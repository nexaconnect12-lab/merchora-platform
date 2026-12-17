import { NextRequest, NextResponse } from 'next/server';
import * as oidc from 'openid-client';
import { names, cookieOptions, sameOrigin } from '../../../lib/config.ts';
import { settings, identityProvider } from '../../../lib/server.ts';
import { sessions, type ReviewLogin } from '../../../lib/store.ts';
import { assurance, csrf, matches, isHandle, readCsrf } from '../../../lib/security.ts';
export const runtime = 'nodejs';
export async function POST(request: NextRequest) {
  const config = settings(), challenge = request.cookies.get(names.challenge)?.value;
  const denied = (code: string) => { console.warn('REVIEW_AUTH_LOGIN_FAILURE: ' + code); return new NextResponse('Request denied.', { status: 403 }); };
  if (!sameOrigin(request, config)) return denied('origin');
  if (!isHandle(challenge)) return denied('challenge');
  let supplied: string; try { supplied = await readCsrf(request); } catch { return denied('form'); }
  if (!matches(csrf(config.key, challenge, '/auth/login'), supplied)) return denied('csrf');
  try {
    const provider = await identityProvider();
    const transaction: ReviewLogin = { purpose: 'business-review-v2', state: oidc.randomState(), nonce: oidc.randomNonce(), verifier: oidc.randomPKCECodeVerifier(), startedAt: Date.now() };
    sessions().remove(request.cookies.get(names.transaction)?.value); sessions().remove(request.cookies.get(names.session)?.value);
    const id = sessions().create('login', transaction, Date.now() + 300000);
    const location = oidc.buildAuthorizationUrl(provider, { response_type: 'code', scope: 'openid', redirect_uri: config.origin + '/auth/callback',
      state: transaction.state, nonce: transaction.nonce, code_challenge: await oidc.calculatePKCECodeChallenge(transaction.verifier), code_challenge_method: 'S256',
      acr_values: assurance, prompt: 'login', max_age: '0' });
    const response = NextResponse.redirect(location, 303);
    response.cookies.set(names.transaction, id, cookieOptions(300)); response.cookies.set(names.session, '', cookieOptions(0));
    return response;
  } catch { console.warn('REVIEW_AUTH_LOGIN_FAILURE: identity'); return new NextResponse('Sign-in is temporarily unavailable. Please try again.', { status: 503 }); }
}
