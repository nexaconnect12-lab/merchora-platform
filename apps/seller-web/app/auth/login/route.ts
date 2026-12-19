import { NextRequest, NextResponse } from 'next/server';
import * as oidc from 'openid-client';
import { cookieNames, cookieOptions, sameOrigin } from '../../../lib/config.ts';
import { settings, sessions, identityProvider } from '../../../lib/server.ts';
export const runtime = 'nodejs';
export async function POST(request: NextRequest) {
  const config = settings();
  if (!sameOrigin(request, config)) return new NextResponse('Request denied.', { status: 403 });
  try {
    const provider = await identityProvider();
    const transaction = { state: oidc.randomState(), nonce: oidc.randomNonce(), verifier: oidc.randomPKCECodeVerifier() };
    sessions().remove(request.cookies.get(cookieNames(config).transaction)?.value);
    const id = sessions().create('login', transaction, Date.now() + 5 * 60_000);
    const url = oidc.buildAuthorizationUrl(provider, { response_type: 'code', scope: 'openid profile email', redirect_uri: config.origin + '/auth/callback',
      state: transaction.state, nonce: transaction.nonce, code_challenge: await oidc.calculatePKCECodeChallenge(transaction.verifier), code_challenge_method: 'S256' });
    const response = NextResponse.redirect(url, 303);
    response.cookies.set(cookieNames(config).transaction, id, cookieOptions(config, 300));
    return response;
  } catch { return new NextResponse('Sign-in is temporarily unavailable. Please try again.', { status: 503 }); }
}
