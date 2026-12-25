import { NextRequest,NextResponse } from 'next/server';
import { names,cookieOptions,sameOrigin,readSettings } from '../../../lib/config.ts';
import { csrf,matches,isHandle,readCsrf } from '../../../lib/primitives.ts';
import { rpc } from '../../../lib/transport.ts';
export async function POST(request:NextRequest){const c=readSettings(),cookie=request.cookies.get(names.session)?.value;
  try{if(!sameOrigin(request,c)||!isHandle(cookie)||!matches(csrf(c.key,cookie,'logout'),await readCsrf(request)))return new NextResponse('Request denied.',{status:403});
    await rpc('session-revoke',cookie);const url=new URL(c.issuer+'/protocol/openid-connect/logout');url.search=new URLSearchParams({client_id:c.clientId,post_logout_redirect_uri:c.origin+'/?signedout=1'}).toString();
    const r=NextResponse.redirect(url,303);r.cookies.set(names.session,'',cookieOptions(0));r.headers.set('Clear-Site-Data','"cache", "storage"');return r;
  }catch{return new NextResponse('Local session revocation was not acknowledged. Retry logout; provider logout has not been confirmed.',{status:503});}
}
