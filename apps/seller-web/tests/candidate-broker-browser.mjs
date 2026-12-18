// Genuine candidate consent/PKCE/MFA callback and private proof-step integration. No diagnostic payloads.
import assert from 'node:assert/strict';
import https from 'node:https';
import {createHash,randomBytes,X509Certificate} from 'node:crypto';
import {chromium} from '@playwright/test';
import {totp} from './admin-mfa-contract.mjs';
import {reviewSecurityProfiles} from './review-v2-provider-contract.mjs';

export async function prepareCandidateBroker({metadata,candidateOrigin,identityOrigin,tls,serverCa,service,servicePassword,tokens,password,seeds,lastOtp,delay,control,register}) {
  const spki=certificate=>createHash('sha256').update(new X509Certificate(certificate).publicKey.export({type:'spki',format:'der'})).digest('base64');
  const browser=await chromium.launch({headless:true,args:[`--ignore-certificate-errors-spki-list=${spki(tls.cert)},${spki(serverCa)}`,'--host-resolver-rules=MAP localhost 127.0.0.1']});
  let unexpected=0;
  async function publicCall(url,{method='GET',form,headers={},cookie,details=false}={}){
    const body=form?new URLSearchParams(form).toString():undefined;
    return await new Promise((resolve,reject)=>{const outgoing=https.request(url,{method,ca:serverCa,agent:false,timeout:15000,
      headers:{...headers,...(body?{'content-type':'application/x-www-form-urlencoded'}:{}),...(cookie?{cookie:'__Host-merchora-review-candidate-v2='+cookie}:{})}},incoming=>{
        incoming.resume();incoming.on('end',()=>resolve(details?{status:incoming.statusCode,headers:incoming.headers}:incoming.statusCode));incoming.on('error',reject);
      });outgoing.on('error',reject);outgoing.on('timeout',()=>outgoing.destroy(Error()));outgoing.end(body);});
  }
  async function privateCall(path,body,key='security',expected=200,origin=metadata.brokerOrigin) {
    const response=await new Promise((resolve,reject)=>{
      const outgoing=https.request(origin+path,{method:'POST',ca:serverCa,pfx:service,passphrase:servicePassword,agent:false,timeout:15000,
        headers:{authorization:'Bearer '+tokens[key].access_token,'X-Merchora-Private-Session':metadata.sessions[key],'content-type':'application/json'}},incoming=>{
          let text='';incoming.setEncoding('utf8');incoming.on('data',part=>{text+=part;if(text.length>8192)incoming.destroy(Error());});incoming.on('error',reject);
          incoming.on('end',()=>resolve({status:incoming.statusCode,text,headers:incoming.headers}));
        });outgoing.on('error',error=>{console.error('CANDIDATE_V2_TRANSPORT: '+(['ECONNRESET','ECONNREFUSED','ERR_SSL_TLSV13_ALERT_CERTIFICATE_REQUIRED','ENOTFOUND'].includes(error.code)?error.code:'private-tls-request'));reject(error);});outgoing.on('timeout',()=>outgoing.destroy(Error()));outgoing.end(JSON.stringify(body));
    });
    if(response.status!==expected)console.error('CANDIDATE_V2_STATUS: actual='+response.status+' expected='+expected);
    assert.equal(response.status,expected);assert.equal(response.headers['cache-control'],'no-store');
    return response.text?JSON.parse(response.text):null;
  }
  async function ceremony(body,key,{fault,usernameKey='candidate',wrongOtp=false}={}) {
    let stage='private-challenge';
    const prefix=`/private/candidate-broker/enrollments/${metadata.enrollmentId}/challenges`;
    const challenge=(await privateCall(prefix,body,key)).challenge;assert.match(challenge,/^[A-Za-z0-9_-]{43}$/);register(challenge);
    const steps=`/private/candidate-broker/challenges/${challenge}/steps`;
    await privateCall(prefix.replace('/enrollments/','/Enrollments/'),body,key,404);
    await privateCall(steps,{replace:false},key,409);
    if(key==='security')await privateCall(steps,{replace:false},'securityPeer',403);
    const context=await browser.newContext(),page=await context.newPage();page.setDefaultTimeout(20000);
    await context.route('**/*',route=>{
      const url=new URL(route.request().url());
      if(![identityOrigin,candidateOrigin].includes(url.origin)||route.request().headers().authorization){unexpected++;return route.abort();}
      if(fault==='nonce'&&url.origin===candidateOrigin&&url.pathname==='/candidate/authorize'){
        // Playwright routing skips later URLs of a redirect chain. Tamper the actual
        // broker redirect after a real scoped-TLS consent POST, not a skipped auth hop.
        return (async()=>{const cookie=(await context.cookies(candidateOrigin)).find(x=>x.name==='__Host-merchora-review-candidate-v2')?.value;
          const result=await publicCall(url.href,{method:'POST',form:Object.fromEntries(new URLSearchParams(route.request().postData()??'')),cookie,headers:{origin:candidateOrigin},details:true});
          assert.equal(result.status,303);const target=new URL(result.headers.location);assert.equal(target.origin,identityOrigin);target.searchParams.set('nonce',randomBytes(32).toString('base64url'));
          await route.fulfill({status:303,headers:{location:target.href,'cache-control':'no-store','referrer-policy':'no-referrer'}});
        })();
      }
      return route.continue();
    });
    try {
      stage='public-consent-page';
      await page.goto(candidateOrigin+'/candidate/challenges/'+challenge);
      assert.equal(await publicCall(candidateOrigin+'/Candidate/challenges/'+challenge),404);
      assert.equal(await publicCall(candidateOrigin+'/candidate/challenges/'+challenge+'?scope=foreign'),400);
      const cookieValue=(await context.cookies(candidateOrigin)).find(x=>x.name==='__Host-merchora-review-candidate-v2')?.value;assert.ok(cookieValue);
      const cancelCsrf=await page.locator('form[action="/candidate/cancel"] input[name=csrf]').inputValue();
      const csrf=await page.locator('form[action="/candidate/authorize"] input[name=csrf]').inputValue();const form={challenge,csrf,consent:'yes'};
      assert.equal(await publicCall(candidateOrigin+'/candidate/authorize',{method:'POST',cookie:cookieValue,form,headers:{origin:'https://foreign.invalid'}}),403);
      assert.equal(await publicCall(candidateOrigin+'/candidate/authorize',{method:'POST',cookie:cookieValue,form:{challenge,csrf},headers:{origin:candidateOrigin}}),400);
      assert.equal(await publicCall(candidateOrigin+prefix,{method:'POST',cookie:cookieValue,form,headers:{origin:candidateOrigin}}),404);
      stage='consent-and-provider-redirect';await page.locator('input[name=consent]').check();
      const authorizeResponse=page.waitForResponse(response=>new URL(response.url()).origin===candidateOrigin&&new URL(response.url()).pathname==='/candidate/authorize');
      authorizeResponse.catch(()=>{}); // Closing a failed fixture must not produce unbounded promise diagnostics.
      await page.getByRole('button',{name:'Continue to MFA'}).click();const authorized=await authorizeResponse;
      if(authorized.status()!==303){const headers=await authorized.request().allHeaders();console.error('CANDIDATE_V2_AUTHORIZE_STATUS: '+authorized.status());console.error('CANDIDATE_V2_ORIGIN_MATCH: '+(headers.origin===candidateOrigin));console.error('CANDIDATE_V2_COOKIE_SENT: '+String(headers.cookie??'').includes('__Host-merchora-review-candidate-v2='));}assert.equal(authorized.status(),303);
      stage='candidate-provider-login';
      await page.locator('#username').fill(reviewSecurityProfiles[usernameKey].username);await page.locator('#password').fill(password);await page.locator('#kc-login').click();stage='candidate-provider-otp-form';await page.locator('#otp').waitFor();
      if(wrongOtp){const valid=new Set([-1,0,1,2].map(period=>totp(seeds[usernameKey],Date.now()+period*30000)));let wrong='000000';while(valid.has(wrong))wrong=String(Number(wrong)+1).padStart(6,'0');
        await page.locator('#otp').fill(wrong);await page.locator('#kc-login').click();await page.locator('#otp').waitFor();assert.equal(new URL(page.url()).origin,identityOrigin);}
      if(lastOtp.get(usernameKey)===totp(seeds[usernameKey]))await delay(30250-Date.now()%30000);
      const code=totp(seeds[usernameKey]);lastOtp.set(usernameKey,code);
      stage='candidate-otp-and-callback';const callbackResponse=page.waitForResponse(response=>new URL(response.url()).origin===candidateOrigin&&new URL(response.url()).pathname==='/candidate/callback');
      callbackResponse.catch(()=>{});
      await page.locator('#otp').fill(code);await page.locator('#kc-login').click();const response=await callbackResponse;
      const expected=fault==='nonce'?401:usernameKey!=='candidate'?403:303;
      if(response.status()!==expected)console.error('CANDIDATE_V2_CALLBACK_STATUS: actual='+response.status()+' expected='+expected);
      assert.equal(response.status(),expected);
      await control('verify'); // Callback must not dispatch any lifecycle command.
      stage='callback-no-dispatch-and-withdrawal';if(expected!==303){
        await privateCall(steps,{replace:false},key,409);
        assert.equal(await publicCall(candidateOrigin+'/candidate/cancel',{method:'POST',cookie:cookieValue,form:{challenge,csrf:cancelCsrf},headers:{origin:candidateOrigin}}),303);
        return null;
      }
      await page.waitForURL(url=>url.origin===candidateOrigin&&url.pathname==='/candidate/complete');
      const cookies=await context.cookies(candidateOrigin);const cookie=cookies.find(x=>x.name==='__Host-merchora-review-candidate-v2');assert.ok(cookie?.httpOnly&&cookie.secure&&cookie.sameSite==='Lax');register(cookie.value);
      assert.equal(await publicCall(response.url(),{cookie:cookieValue}),409);
      const storage=await page.evaluate(()=>JSON.stringify([Object.entries(localStorage),Object.entries(sessionStorage)]));assert.ok(!/eyJ[A-Za-z0-9_-]+\.eyJ/.test(storage));
      assert.ok(!(await page.content()).includes(tokens.security.access_token));
      stage='private-step-derivation';const first=(await privateCall(steps,{replace:false},key)).mfaAttestationRef;assert.match(first,/^[A-Za-z0-9_-]{43}$/);register(first);
      await privateCall(steps,{replace:false},key,409);
      if(wrongOtp){
        const replacement=(await privateCall(steps,{replace:true},key)).mfaAttestationRef;register(replacement);assert.notEqual(replacement,first);
        await privateCall(`/api/admin/v2/reviewer-enrollments/${metadata.enrollmentId}/transitions`,{...body,mfaAttestationRef:first},key,409,metadata.origin);
        await control('verify');return replacement;
      }
      return first;
    }catch(error){console.error('CANDIDATE_V2_BROWSER_STAGE: '+stage);for(const code of ['ERR_CERT_AUTHORITY_INVALID','ERR_CONNECTION_RESET','ERR_CONNECTION_REFUSED','ERR_CERT_COMMON_NAME_INVALID'])if(String(error?.message).includes(code))console.error('CANDIDATE_V2_BROWSER_CODE: '+code);
      const html=await page.content().catch(()=>'');for(const [pattern,code] of [[/Invalid parameter.*redirect_uri/i,'redirect-uri'],[/Invalid parameter.*response_type/i,'response-type'],[/Cookie not found/i,'missing-login-cookie'],[/Invalid request/i,'invalid-request'],[/Expired code/i,'expired-code'],[/Invalid username or password/i,'invalid-fixture-login']])if(pattern.test(html))console.error('CANDIDATE_V2_PROVIDER_CATEGORY: '+code);
      console.error('CANDIDATE_V2_LOGIN_SURFACE: '+(new URL(page.url()).origin===identityOrigin?'identity':new URL(page.url()).origin===candidateOrigin?'candidate':'other'));throw error;}
    finally{await context.close();}
  }
  return {
    async acquire(body,key,negativeCases=false){
      if(negativeCases){
        await ceremony(body,key,{fault:'nonce'});console.log('CANDIDATE_V2_PASS: genuine-signed-id-nonce-denial-and-explicit-withdrawal');
        await ceremony(body,key,{usernameKey:'securityPeer'});console.log('CANDIDATE_V2_PASS: genuine-candidate-profile-wrong-target-denial');
      }
      const reference=await ceremony(body,key,{wrongOtp:negativeCases});assert.equal(unexpected,0);return reference;
    },
    async close(){assert.equal(unexpected,0);await browser.close();}
  };
}
