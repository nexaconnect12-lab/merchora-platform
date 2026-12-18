import { randomBytes } from 'node:crypto';
import { NextRequest,NextResponse } from 'next/server';
import { readSettings,names,cookieOptions } from './lib/config.ts';
import { isHandle } from './lib/primitives.ts';
import { load,Failure } from './lib/transport.ts';
export async function proxy(request:NextRequest){
  let c;try{c=readSettings();}catch{return new NextResponse('Security workspace unavailable.',{status:503});}
  if(request.headers.get('host')!==new URL(c.origin).host)return new NextResponse('Request denied.',{status:403});
  const headers=new Headers(request.headers),nonce=randomBytes(18).toString('base64');
  const policy=`default-src 'self'; script-src 'self' 'nonce-${nonce}' 'strict-dynamic'; style-src 'self' 'unsafe-inline'; img-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self' ${new URL(c.issuer).origin}`;
  headers.set('content-security-policy',policy);
  let challenge=request.cookies.get(names.challenge)?.value;const create=request.method==='GET'&&request.nextUrl.pathname==='/'&&!isHandle(challenge);
  if(create){challenge=randomBytes(32).toString('base64url');headers.set('cookie',(headers.get('cookie')??'').split(';').filter(x=>x.trim()&&!x.trim().startsWith(names.challenge+'=')).concat(names.challenge+'='+challenge).join('; '));}
  let response;
  if(request.method==='GET'&&/^\/(workspace|enrollments|intents|receipts)(\/|$)/.test(request.nextUrl.pathname)){
    try{const value=request.cookies.get(names.session)?.value;if(!isHandle(value))throw new Failure(403);await load(value);}
    catch(e){if(e instanceof Failure&&[401,403].includes(e.status)){response=NextResponse.redirect(c.origin+'/?notice=access');response.cookies.set(names.session,'',cookieOptions(0));response.headers.set('Clear-Site-Data','"cache", "storage"');}else response=new NextResponse('Security workspace temporarily unavailable. No result is inferred.',{status:503});}
  }
  response??=NextResponse.next({request:{headers}});response.headers.set('Content-Security-Policy',policy);response.headers.set('Cache-Control','no-store');
  if(create)response.cookies.set(names.challenge,challenge!,cookieOptions(120));return response;
}
export const config={matcher:['/((?!_next/static|_next/image|favicon.ico).*)']};
