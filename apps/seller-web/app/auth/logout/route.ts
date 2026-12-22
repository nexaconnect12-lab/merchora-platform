import {quickCookie,syncCookie} from '../../../lib/quick-scope.ts';
import { NextRequest, NextResponse } from 'next/server';
import * as oidc from 'openid-client';
import { cookieNames, cookieOptions, sameOrigin } from '../../../lib/config.ts';
import { settings, sessions, identityProvider } from '../../../lib/server.ts';
export const runtime = 'nodejs';
export async function POST(request: NextRequest) {
  const config = settings(), names = cookieNames(config);
  if (!sameOrigin(request, config)) return new NextResponse('Request denied.', { status: 403 });
  sessions().remove(request.cookies.get(names.session)?.value);
  sessions().remove(request.cookies.get(names.transaction)?.value);
  let location = new URL('/?signedout=1', config.origin);
  try { location = oidc.buildEndSessionUrl(await identityProvider(), { client_id: config.clientId, post_logout_redirect_uri: config.origin + '/?signedout=1' }); } catch { /* Local logout still succeeds during provider outage. */ }
  const response = NextResponse.redirect(location, 303);
  response.cookies.set(quickCookie(config));
  response.cookies.set(syncCookie(config));
  response.cookies.set(names.session, '', cookieOptions(config, 0)); response.cookies.set(names.transaction, '', cookieOptions(config, 0));
  return response;
}
