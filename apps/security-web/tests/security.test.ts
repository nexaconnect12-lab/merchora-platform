import test from 'node:test';
import assert from 'node:assert/strict';
import { randomBytes,randomUUID } from 'node:crypto';
import { generateKeyPair,exportJWK,SignJWT } from 'jose';
import { readSettings,names } from '../lib/config.ts';
import { csrf,matches,parseJson,readForm } from '../lib/primitives.ts';
import { allowed,path,confirmation,context,receipt,canConfirm,type Intent } from '../lib/protocol.ts';
import { tokenVerifier,validateProfile } from '../lib/tokens.ts';
const id=randomUUID(),op=randomUUID(),digest='a'.repeat(64),handle=randomBytes(32).toString('base64url');
const env={SECURITY_WEB_ISOLATED_TESTING:'1',SECURITY_WEB_ORIGIN:'https://localhost:12001',SECURITY_API_ORIGIN:'https://localhost:12002',SECURITY_BROKER_ORIGIN:'https://localhost:12003',SECURITY_CANDIDATE_ORIGIN:'https://localhost:12004',SECURITY_OIDC_ISSUER:'https://localhost:12005/realms/merchora-review-admin-'+'1'.repeat(32),SECURITY_FIXTURE_ID:'1'.repeat(32),SECURITY_OIDC_CLIENT_ID:'fixture-review-security-web-v2',SECURITY_OIDC_CLIENT_SECRET:'2'.repeat(64),SECURITY_CSRF_KEY:'3'.repeat(64),SECURITY_API_CA:import.meta.filename,SECURITY_SERVICE_PFX:import.meta.filename,SECURITY_SERVICE_PASSWORD:'4'.repeat(64)};
const config=readSettings(env);
const f={contractVersion:'2' as const,enrollmentId:id,generation:'1',revision:'9007199254740993',authorityBindingDigest:digest,targetAlias:'Generated reviewer',scopeAlias:'Generated review scope',capabilityCodes:['review.read']};
const intent:Intent={command:{contractVersion:'2',operationId:op,generation:'1',expectedRevision:f.revision,authorityBindingDigest:digest,action:'ValidateMfa',reasonCode:'fixture_lifecycle',identityAttestationRef:null,mfaAttestationRef:handle},confirmation:f,state:'Prepared'};
test('security profile is off by default and independent of business/session credentials',()=>{
  assert.throws(()=>readSettings({}));for(const patch of [{SECURITY_WEB_ORIGIN:config.api},{SECURITY_CANDIDATE_ORIGIN:config.broker},{SECURITY_OIDC_CLIENT_ID:'fixture-review-web-v2'},{REVIEW_SESSION_KEY:config.key},{SECURITY_SERVICE_PFX:'relative.pfx'},{SECURITY_OIDC_ISSUER:config.issuer+'/'},{SECURITY_WEB_ORIGIN:'https://localhost:443'}])assert.throws(()=>readSettings({...env,...patch}));assert.notEqual(names.session,'__Host-merchora-review-v2');
});
test('only three exact security GET forms and one transition POST are permitted',()=>{
  for(const kind of ['context','confirmation','receipt','transition'] as const){const value=path(id,kind,kind==='receipt'?op:undefined);assert.ok(allowed(kind==='transition'?'POST':'GET',value));
    for(const invalid of [value+'?x=1',value+'/',value.replace(id,id.toUpperCase()),value.replace('/api/','/API/'),value.replace(id,encodeURIComponent('../'+id)),value+'#fragment'])assert.equal(allowed(kind==='transition'?'POST':'GET',invalid),false);assert.equal(allowed(kind==='transition'?'GET':'POST',value),false);}
  assert.equal(allowed('GET','/api/admin/v2/seller-verifications/'+id+'/cases/'+op+'/review-context'),false);assert.throws(()=>path(id,'context',op));
});
test('confirmation fields are closed, sorted and bounded with exact 64-bit revision text',()=>{
  assert.deepEqual(confirmation(f),f);assert.throws(()=>confirmation({...f,subject:'private'}));assert.throws(()=>confirmation({...f,revision:9007199254740993}));assert.throws(()=>confirmation({...f,capabilityCodes:['review.read','review.read']}));assert.throws(()=>confirmation({...f,targetAlias:'\nprivate'}));assert.throws(()=>confirmation({...f,capabilityCodes:['review.read','review.complete']}));
});
test('transition context uses closed action/proof policy without trusting arbitrary criteria',()=>{
  const c={contractVersion:'2',enrollmentId:id,generation:'1',revision:'0',state:'Requested',authorityBindingDigest:digest,actions:[{action:'BindIdentity',reasonCodes:['fixture_lifecycle'],identityProofRequired:true,mfaProofRequired:false}],reconciliation:'NotRequired'};
  assert.deepEqual(context(c),c);assert.throws(()=>context({...c,actions:[{...c.actions[0],mfaProofRequired:true}]}));assert.throws(()=>context({...c,actions:[{...c.actions[0],reasonCodes:['production']}]}));
});
test('an opaque placeholder never enables confirmation before private proof acquisition',()=>{
  assert.equal(canConfirm(intent),false);assert.equal(canConfirm({...intent,state:'Ready'}),true);assert.equal(canConfirm({...intent,state:'Unknown'}),false);assert.equal(canConfirm({...intent,command:{...intent.command,action:'Revoke',mfaAttestationRef:null}}),true);
});
test('original receipt validates exact operation, target, generation and large revision',()=>{
  const value={contractVersion:'2',kind:'Lifecycle',receipt:{eventId:randomUUID(),operationId:op,enrollmentId:id,generation:'1',revision:'9007199254740994',recordedAt:'2026-12-18T01:00:00.123456Z'}};assert.deepEqual(receipt(value,intent),value);
  for(const patch of [{operationId:randomUUID()},{enrollmentId:randomUUID()},{generation:'2'},{revision:'9007199254740995'},{recordedAt:'bad'}])assert.throws(()=>receipt({...value,receipt:{...value.receipt,...patch}},intent));assert.throws(()=>receipt({...value,privateToken:'secret'},intent));
});
test('action CSRF cannot be reused for another purpose, cookie, operation or action',()=>{
  const token=csrf(config.key,handle,'confirm:'+handle);assert.ok(matches(token,token));for(const candidate of [csrf(config.key,handle,'retry:'+handle),csrf(config.key,randomBytes(32).toString('base64url'),'confirm:'+handle),csrf('9'.repeat(64),handle,'confirm:'+handle),'invalid'])assert.equal(matches(token,candidate),false);
});
test('forms and provider JSON reject duplicate, escaped-key and oversized input',async()=>{
  for(const input of ['{"state":"a","state":"b"}','{"st\\u0061te":"a"}'])assert.throws(()=>parseJson(Buffer.from(input)));
  for(const body of ['action=a&action=b','%61ction=a','id='+ 'a'.repeat(4096)])await assert.rejects(readForm(new Request(config.origin,{method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},body})));
});
const now=Math.floor(Date.now()/1000);
const payload={iss:config.issuer,sub:randomUUID(),aud:'merchora-review-security-api-v2',azp:config.clientId,typ:'Bearer',acr:'urn:merchora:admin:mfa',sid:randomUUID(),iat:now,auth_time:now,exp:now+240,scope:'openid',resource_access:{'merchora-review-security-api-v2':{roles:['review.enrollment.manage']}}};
test('security access profile rejects business/candidate purpose, stale assurance, service grants and malformed sessions',()=>{
  assert.ok(validateProfile(payload,config,false,''));for(const patch of [{aud:'merchora-review-api-v2'},{azp:'fixture-review-enrollment-v2'},{acr:'0'},{sid:' private '},{auth_time:now-301},{gty:'password'},{sub:'service-account-fixture'},{resource_access:{'merchora-review-security-api-v2':{roles:['review.read']}}}])assert.throws(()=>validateProfile({...payload,...patch},config,false,''));
  assert.throws(()=>validateProfile({...payload,aud:config.clientId,typ:'ID',nonce:'wrong'},config,true,'expected'));
});
test('access and ID signatures are independently verified against exact issuer keys',async()=>{
  const key=await generateKeyPair('RS256'),jwk=await exportJWK(key.publicKey);jwk.kid='owned';jwk.alg='RS256';
  const verify=tokenVerifier(config,async input=>{assert.equal(String(input),config.issuer+'/protocol/openid-connect/certs');return Response.json({keys:[jwk]});});
  const sign=(p:Record<string,unknown>)=>new SignJWT(p).setProtectedHeader({alg:'RS256',typ:'JWT',kid:'owned'}).sign(key.privateKey);
  assert.equal((await verify(await sign(payload),false,'')).session,payload.sid);
  assert.equal((await verify(await sign({...payload,aud:config.clientId,typ:'ID',nonce:'known'}),true,'known')).subject,payload.sub);
  await assert.rejects(verify(await sign({...payload,iss:config.issuer+'-foreign'}),false,''));
  const wrong=await generateKeyPair('RS256');await assert.rejects(verify(await new SignJWT(payload).setProtectedHeader({alg:'RS256',typ:'JWT',kid:'owned'}).sign(wrong.privateKey),false,''));
});
