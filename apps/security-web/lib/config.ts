import { isAbsolute } from 'node:path';
export interface Settings { origin:string; api:string; broker:string; candidate:string; issuer:string; clientId:string; clientSecret:string; key:string; ca:string; pfx:string; passphrase:string }
export function readSettings(env:Record<string,string|undefined>=process.env):Settings {
  if(env.SECURITY_WEB_ISOLATED_TESTING!=='1')throw Error('Security workspace is disabled.');
  const get=(name:string)=>{const value=env[name];if(!value)throw Error('Incomplete security profile.');return value;};
  const url=(name:string,origin=true)=>{const value=new URL(get(name));if(value.protocol!=='https:'||value.hostname!=='localhost'||Number(value.port)<=1024||value.username||value.password||value.search||value.hash||(origin&&value.pathname!=='/'))throw Error('Invalid isolated URL.');return origin?value.origin:value.href;};
  const origin=url('SECURITY_WEB_ORIGIN'),api=url('SECURITY_API_ORIGIN'),broker=url('SECURITY_BROKER_ORIGIN'),candidate=url('SECURITY_CANDIDATE_ORIGIN'),issuer=url('SECURITY_OIDC_ISSUER',false),id=get('SECURITY_FIXTURE_ID');
  const key=get('SECURITY_CSRF_KEY'),clientId=get('SECURITY_OIDC_CLIENT_ID'),clientSecret=get('SECURITY_OIDC_CLIENT_SECRET');
  if(!/^[a-f0-9]{32}$/.test(id)||new URL(issuer).pathname!=='/realms/merchora-review-admin-'+id||clientId!=='fixture-review-security-web-v2'||
    new Set([origin,api,broker,candidate,new URL(issuer).origin]).size!==5||! /^[a-f0-9]{64}$/.test(key)||! /^[a-f0-9]{64}$/.test(clientSecret)||
    ['REVIEW_SESSION_KEY','ADMIN_SESSION_KEY','SELLER_SESSION_KEY','REVIEW_OIDC_CLIENT_SECRET'].some(name=>env[name]===key||env[name]===clientSecret)||key===clientSecret)throw Error('Independent generated security profile required.');
  const ca=get('SECURITY_API_CA'),pfx=get('SECURITY_SERVICE_PFX'),passphrase=get('SECURITY_SERVICE_PASSWORD');
  if(!isAbsolute(ca)||!isAbsolute(pfx))throw Error('Scoped TLS files required.');
  return{origin,api,broker,candidate,issuer,clientId,clientSecret,key,ca,pfx,passphrase};
}
export const names={session:'__Host-merchora-review-security-v2',transaction:'__Host-merchora-review-security-v2-login',challenge:'__Host-merchora-review-security-v2-challenge'};
export const cookieOptions=(maxAge:number)=>({httpOnly:true,secure:true,sameSite:'lax' as const,path:'/',maxAge});
export const sameOrigin=(request:Request,settings:Settings)=>request.headers.get('origin')===settings.origin&&request.headers.get('sec-fetch-site')!=='cross-site';
