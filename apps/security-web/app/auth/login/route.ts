import { NextRequest,NextResponse } from 'next/server';
import { randomBytes } from 'node:crypto';
import * as oidc from 'openid-client';
import { names,cookieOptions,sameOrigin,readSettings } from '../../../lib/config.ts';
import { assurance,csrf,matches,isHandle,readCsrf } from '../../../lib/primitives.ts';
import { identityProvider } from '../../../lib/identity.ts';
import { rpc } from '../../../lib/transport.ts';
export async function POST(request:NextRequest){const c=readSettings(),challenge=request.cookies.get(names.challenge)?.value;
  try{
    if(!sameOrigin(request,c)||!isHandle(challenge)||!matches(csrf(c.key,challenge,'login'),await readCsrf(request)))return new NextResponse('Request denied.',{status:403});
    const old=request.cookies.get(names.session)?.value;if(isHandle(old))await rpc('session-revoke',old);
    const transaction={purpose:'security-management-v2',state:oidc.randomState(),nonce:oidc.randomNonce(),verifier:oidc.randomPKCECodeVerifier(),startedAt:Date.now()},cookie=randomBytes(32).toString('base64url');
    await rpc('login-create',cookie,{data:transaction});
    const url=oidc.buildAuthorizationUrl(await identityProvider(),{response_type:'code',scope:'openid',redirect_uri:c.origin+'/auth/callback',state:transaction.state,nonce:transaction.nonce,
      code_challenge:await oidc.calculatePKCECodeChallenge(transaction.verifier),code_challenge_method:'S256',acr_values:assurance,prompt:'login',max_age:'0'});
    const response=NextResponse.redirect(url,303);response.cookies.set(names.transaction,cookie,cookieOptions(120));response.cookies.set(names.session,'',cookieOptions(0));return response;
  }catch{return new NextResponse('Sign-in temporarily unavailable.',{status:503});}
}
