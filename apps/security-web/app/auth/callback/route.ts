import { NextRequest,NextResponse } from 'next/server';
import { randomBytes } from 'node:crypto';
import * as oidc from 'openid-client';
import { names,cookieOptions,readSettings } from '../../../lib/config.ts';
import { identityProvider,verifyToken } from '../../../lib/identity.ts';
import { rpc,type Session } from '../../../lib/transport.ts';
export async function GET(request:NextRequest){const c=readSettings();let stage='transaction';
  const fail=()=>{const r=NextResponse.redirect(c.origin+'/?signin=failed',303);r.cookies.set(names.transaction,'',cookieOptions(0));return r;};
  try{
    const t=await rpc('login-take',request.cookies.get(names.transaction)?.value??'') as {purpose:string;state:string;nonce:string;verifier:string;startedAt:number};
    const q=request.nextUrl.searchParams;
    if(!t||t.purpose!=='security-management-v2'||q.get('state')!==t.state||q.get('iss')!==c.issuer||!q.get('code')||['state','iss','code'].some(key=>q.getAll(key).length!==1)||[...q.keys()].some(key=>!['state','iss','code','session_state'].includes(key)||q.getAll(key).length!==1))return fail();
    stage='exchange';const url=new URL('/auth/callback',c.origin);url.search=q.toString();
    const tokens=await oidc.authorizationCodeGrant(await identityProvider(),url,{pkceCodeVerifier:t.verifier,expectedState:t.state,expectedNonce:t.nonce,idTokenExpected:true});
    if(!tokens.access_token||!tokens.id_token||tokens.refresh_token)return fail();stage='profile';
    const a=await verifyToken(tokens.access_token,false,t.nonce),i=await verifyToken(tokens.id_token,true,t.nonce);
    if(a.subject!==i.subject||a.session!==i.session||a.authenticatedAt!==i.authenticatedAt||a.issuedAt!==i.issuedAt||a.authenticatedAt<t.startedAt-30000)return fail();
    stage='session';const cookie=randomBytes(32).toString('base64url'),session=await rpc('session-create',cookie,{},tokens.access_token) as Session;
    const response=NextResponse.redirect(c.origin+'/workspace',303);response.cookies.set(names.transaction,'',cookieOptions(0));response.cookies.set(names.session,cookie,cookieOptions(Math.max(0,Math.floor((session.expires-Date.now())/1000))));return response;
  }catch{console.warn('SECURITY_AUTH_FAILURE: '+stage);return fail();}
}
