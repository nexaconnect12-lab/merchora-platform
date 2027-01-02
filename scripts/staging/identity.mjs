import {createHash,X509Certificate} from 'node:crypto';
import {createRequire} from 'node:module';
import {resolve} from 'node:path';
import {domain,secret} from './stack.mjs';

const {chromium}=createRequire(resolve('apps/seller-web/package.json'))('@playwright/test');
const client=role=>'merchora-'+role+'-mobile';
const callback=role=>'dev.merchora.'+role+':/oauthredirect';
const hash=(value,encoding='base64url')=>createHash('sha256').update(value).digest(encoding);
export function verify(value,reason){
  if(!value)throw Error(reason);
}

export function profile(role){
  const realm={realm:role,enabled:true,registrationAllowed:false,sslRequired:'all',
    users:['member','other'].map(username=>({username,enabled:true,emailVerified:true,
      firstName:'Private',lastName:'Tester',email:username+'@example.invalid',
      credentials:[{type:'password',value:secret(),temporary:false}]})),
    clients:[{clientId:client(role),publicClient:true,protocol:'openid-connect',
      standardFlowEnabled:true,directAccessGrantsEnabled:false,implicitFlowEnabled:false,
      defaultClientScopes:['basic','profile','email'],optionalClientScopes:[],redirectUris:[callback(role)],
      attributes:{'pkce.code.challenge.method':'S256','post.logout.redirect.uris':'dev.merchora.'+role+':/logout'},
      protocolMappers:[{name:'Dedicated audience',protocol:'openid-connect',protocolMapper:'oidc-audience-mapper',
        config:{'included.custom.audience':role==='customer'?'merchora-customer-api':'merchora-api',
          'access.token.claim':'true'}}]}]};
  return realm;
}

export async function login(stack,realm,index=0,withSession=false){
  const role=realm.realm;
  console.log('Testing '+role+' browser authorization');
  const user=realm.users[index];
  const issuer=stack.issuer+role;
  const root='/realms/'+role+'/protocol/openid-connect/';
  const discovery=await stack.http('/realms/'+role+'/.well-known/openid-configuration');
  verify(discovery.status===200 && JSON.parse(discovery.text).issuer===issuer,'Discovery issuer');
  const key=new X509Certificate(discovery.cert.raw).publicKey.export({type:'spki',format:'der'});
  const browser=await chromium.launch({args:[
    '--host-resolver-rules=MAP '+domain+' 127.0.0.1:'+stack.port,
    '--ignore-certificate-errors-spki-list='+hash(key,'base64'),'--no-proxy-server']});
  try{
    const page=await browser.newPage();
    const verifier=secret(),state=secret();
    const params=new URLSearchParams({client_id:client(role),response_type:'code',scope:'openid profile',
      state,nonce:secret(),redirect_uri:callback(role),code_challenge_method:'S256',code_challenge:hash(verifier)});
    const auth='https://'+domain+root+'auth?'+params;
    await page.goto(auth,{waitUntil:'domcontentloaded'});
    await page.locator('#username').fill(user.username,{timeout:8000});
    await page.locator('#password').fill(user.credentials[0].value);
    // Capture the provider's native callback without sending a code to a host protocol handler.
    const cdp=await page.context().newCDPSession(page);
    await cdp.send('Fetch.enable',{patterns:[{urlPattern:issuer+'/login-actions/*',requestStage:'Response'}]});
    const redirect=new Promise((done,fail)=>{
      cdp.once('Fetch.requestPaused',async event=>{
        try{
          const value=event.responseHeaders?.find(h=>h.name.toLowerCase()==='location')?.value;
          await cdp.send('Fetch.fulfillRequest',{requestId:event.requestId,responseCode:200,body:''});
          done(value);
        }catch(e){fail(e);}
      });
    });
    await page.locator('#kc-login').click();
    const location=await Promise.race([redirect,page.waitForTimeout(12000).then(()=>null)]);
    verify(location?.startsWith(callback(role)+'?'),'PKCE callback missing');
    const query=new URL(location).searchParams;
    verify(query.get('state')===state && query.get('code'),'Callback state');
    const body=new URLSearchParams({grant_type:'authorization_code',client_id:client(role),code:query.get('code'),
      redirect_uri:callback(role),code_verifier:verifier}).toString();
    const exchange=()=>stack.http(root+'token',{method:'POST',type:'application/x-www-form-urlencoded',body});
    const result=await exchange();
    verify(result.status===200,'PKCE exchange');
    const token=JSON.parse(result.text).access_token;
    verify(token,'Missing bearer');
    const claims=JSON.parse(Buffer.from(token.split('.')[1],'base64url'));
    verify(claims.iss===issuer,'Token issuer');
    verify(claims.sub,'Token subject');
    verify(claims.azp===client(role),'Token client');
    verify(claims.typ==='Bearer','Token type');
    verify(claims.aud==='merchora-'+(role==='customer'?'customer-':'')+'api','Token audience');
    if(role==='customer'||withSession){
      const refresh=JSON.parse(result.text).refresh_token;
      verify(refresh,'Missing generated session');
      const send=(action,fields)=>stack.http(root+action,{method:'POST',type:'application/x-www-form-urlencoded',
        body:new URLSearchParams({client_id:client(role),refresh_token:refresh,...fields}).toString()});
      return {token,subject:claims.sub,end:async()=>{
        verify((await send('logout',{})).status===204,role+' logout');
        const denied=await send('token',{grant_type:'refresh_token'});
        verify(denied.status===400 && JSON.parse(denied.text).error==='invalid_grant','Refresh after logout');
        console.log(role+' session logout and refresh denial passed');
      }};
    }
    return token;
  }finally{await browser.close();}
}

export async function customerCheck(stack,customer,seller){
  const {token,end}=await login(stack,customer);
  const account='/api/customer/account';
  const result=await stack.http(account,{token});
  verify(result.status===200,'Customer authentication '+result.status);
  const identity=JSON.parse(result.text);
  verify(identity.issuer===stack.issuer+'customer' && identity.subject &&
    Object.keys(identity).length===2 && result.headers['cache-control']==='no-store','Customer projection');
  verify((await stack.http('/api/account/profile',{token})).status===401,'Customer to Seller isolation');
  await end();
  const owner=await login(stack,seller);
  verify((await stack.http(account,{token:owner})).status===401,'Seller to Customer isolation');
  console.log('Customer and Seller browser PKCE, dedicated JWTs and cross-purpose denial passed');
  return {owner,customerSubject:identity.subject};
}
