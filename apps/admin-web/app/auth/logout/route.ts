import { NextRequest, NextResponse } from 'next/server';
import * as oidc from 'openid-client';
import { names, cookieOptions, sameOrigin } from '../../../lib/config.ts';
import { settings, identityProvider } from '../../../lib/server.ts';
import { sessions } from '../../../lib/store.ts';
import { csrf, matches, isHandle, readCsrf } from '../../../lib/security.ts';
export const runtime = 'nodejs';
export async function POST(request: NextRequest) {
  const config = settings(), handle = request.cookies.get(names.session)?.value;
  try { if (!sameOrigin(request, config) || !isHandle(handle) || !matches(csrf(config.key, handle, '/auth/logout'), await readCsrf(request))) throw Error(); }
  catch { return new NextResponse('Request denied.', { status: 403 }); }
  sessions().remove(handle); sessions().remove(request.cookies.get(names.transaction)?.value);
  let location = new URL('/?signedout=1', config.origin);
  try { location = oidc.buildEndSessionUrl(await identityProvider(), { client_id: config.clientId, post_logout_redirect_uri: config.origin + '/?signedout=1' }); } catch { /* Local revocation precedes provider I/O. */ }
  const response = NextResponse.redirect(location, 303); response.headers.set('Clear-Site-Data', '"cache", "storage"');
  for (const name of Object.values(names)) response.cookies.set(name, '', cookieOptions(0));
  return response;
}
