import { test } from 'node:test';
import assert from 'node:assert/strict';
import { mkdtempSync, readFileSync, rmSync, realpathSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, sep } from 'node:path';
import { generateKeyPair, exportJWK, SignJWT, CompactSign } from 'jose';
import { readSettings, names, sameOrigin } from '../lib/config.ts';
import { allowedApi, apiPath, csrf, matches, readForm, readCsrf, parseJson, boundedJson, type Target } from '../lib/security.ts';
import { projection, revision } from '../lib/protocol.ts';
import { readApi, ApiFailure } from '../lib/api.ts';
import { storageKey, sessionDeadline, type ReviewSession } from '../lib/store.ts';
import { tokenVerifier, uniqueJson, validateProfile } from '../lib/tokens.ts';
import { SessionStore } from '../../../packages/web-session/session-store.ts';
const id = (n: number) => '00000000-0000-0000-0000-' + String(n).padStart(12, '0');
const env = { REVIEW_WEB_ISOLATED_TESTING: '1', REVIEW_WEB_ORIGIN: 'https://localhost:14443', REVIEW_API_ORIGIN: 'https://localhost:15443', REVIEW_FIXTURE_ID: 'a'.repeat(32),
  REVIEW_OIDC_ISSUER: 'https://localhost:18443/realms/merchora-review-admin-'+'a'.repeat(32), REVIEW_OIDC_CLIENT_ID: 'fixture-review-web-v2', REVIEW_OIDC_CLIENT_SECRET: 'synthetic-secret',
  REVIEW_SESSION_KEY: 'b'.repeat(64), REVIEW_SESSION_DATABASE: join(tmpdir(), 'review-v2-sessions.sqlite') };
const config = readSettings(env), target: Target = { kind: 'review', seller: id(1), caseId: id(2) };
const binding = { sellerRevision:'9007199254740993', inputRevision:'7', policyId:id(4), policyVersion:'1', selectionRevision:'0', policyDigest:'a'.repeat(64), bundleDigest:'b'.repeat(64) };
const context = () => ({ contractVersion:'2', sellerId:id(1), caseId:id(2), status:'PendingVerification', binding: {...binding}, criteria:[{criterionCode:'fixture_identity', evidenceRef:id(3), allowedOutcomes:['Satisfied']}], completionRequired:true, decisionOptions:[] });
test('Review configuration requires a separate generated read-only purpose and independent storage', () => {
  assert.throws(()=>readSettings({}));
  for (const change of [{REVIEW_WEB_ISOLATED_TESTING:'0'}, {REVIEW_WEB_ORIGIN:'http://localhost:14443'}, {REVIEW_API_ORIGIN:config.origin}, {REVIEW_OIDC_ISSUER:'https://localhost:18443/realms/main'},
    {REVIEW_OIDC_CLIENT_ID:'fixture-admin-web'}, {REVIEW_WEB_COMMANDS:'1'}, {REVIEW_WEB_DECISIONS:'true'}, {ADMIN_SESSION_KEY:config.key}, {ADMIN_SESSION_DATABASE:config.database}, {REVIEW_SESSION_DATABASE:join(tmpdir(),'legacy.sqlite')}]) assert.throws(()=>readSettings({...env,...change}));
  assert.equal(config.decisions,false);assert.equal(readSettings({...env,REVIEW_WEB_DECISIONS:'1'}).decisions,true);assert.equal(readSettings({...env,REVIEW_WEB_DECISIONS:'1'}).completions,false);
  assert.notEqual(names.session,'__Host-merchora-admin'); assert.notEqual(storageKey(config.key),config.key);
});
test('Session and lookup actions require exact origin and a distinct session/action CSRF domain', async()=>{
  const h='a'.repeat(43), token=csrf(config.key,h,'inspect:review'); assert.ok(matches(token,token)); assert.ok(!matches(token,csrf(config.key,h,'inspect:receipt'))); assert.ok(!matches(token,csrf(config.key,'b'.repeat(43),'inspect:review')));
  assert.ok(sameOrigin(new Request(config.origin,{headers:{origin:config.origin}}),config)); assert.ok(!sameOrigin(new Request(config.origin,{headers:{origin:'https://wrong.invalid'}}),config));
  const form=(body:string,type='application/x-www-form-urlencoded')=>new Request(config.origin,{method:'POST',headers:{'content-type':type},body});
  assert.equal(await readCsrf(form('_csrf=ok')),'ok');
  for(const request of [form('_csrf=a&_csrf=b'),form('%5fcsrf=a'),form('_csrf=%ZZ'),form('{}','application/json'),form('_csrf='+'a'.repeat(4097))]) await assert.rejects(readForm(request));
});
test('Only exact three known-reference GET targets can be constructed',()=>{
  for(const t of [target,{...target,kind:'completion' as const,reference:id(5)},{...target,kind:'receipt' as const,reference:id(6)}]) assert.ok(allowedApi(apiPath(t)));
  for(const path of [apiPath(target)+'?scope=other',apiPath(target)+'/',apiPath(target)+'\n',apiPath(target).replace('/review-context','/decisions'),'/api/account/profile','https://wrong.invalid'+apiPath(target),apiPath(target).replace('review-context','%72eview-context')]) assert.ok(!allowedApi(path));
  assert.throws(()=>apiPath({...target,seller:id(0)})); assert.throws(()=>apiPath({...target,seller:id(1)+'\n'})); assert.throws(()=>apiPath({...target,reference:id(4)})); assert.throws(()=>apiPath({...target,kind:'receipt'}));
});
test('Closed projections preserve lossless revisions and reject trusted/private fields and invalid findings',()=>{
  assert.deepEqual(projection(context(),target),context()); assert.ok(revision('9223372036854775807')); for(const value of ['01','-1','1e3','1\n','9223372036854775808',9007199254740993]) assert.ok(!revision(value));
  for(const change of [{tenantId:id(8)}, {contractVersion:2}, {sellerId:id(9)}, {binding:{...binding,inputRevision:7}}, {criteria:[{...context().criteria[0],provenanceId:id(5)}]}, {decisionOptions:[{command:'Approve',reasonCodes:['fixture_approve']}]}]) assert.throws(()=>projection({...context(),...change},target));
});
test('Completion eligibility and original receipts remain distinct and reference-bound',()=>{
  const t={...target,kind:'completion' as const,reference:id(5)}, body={contractVersion:'2',sellerId:id(1),caseId:id(2),completionId:id(5),state:'Effective',binding,decisionOptions:[{command:'Approve',reasonCodes:['fixture_approve']}]};
  assert.deepEqual(projection(body,t),body); for(const state of ['Missing','Stale','Expired','Withdrawn']) assert.throws(()=>projection({...body,state},t));
  const r={...target,kind:'receipt' as const,reference:id(6)}, receipt={contractVersion:'2',kind:'Completion',receipt:{eventId:id(7),operationId:id(6),sellerId:id(1),caseId:id(2),completionId:id(5),inputRevision:'9007199254740993',recordedAt:'2026-12-17T00:00:00.123456Z'}};
  assert.deepEqual(projection(receipt,r),receipt); assert.throws(()=>projection(receipt,{...r,reference:id(9)})); assert.throws(()=>projection({...receipt,receipt:{...receipt.receipt,recordedAt:'2026-02-30T00:00:00Z'}},r));
});
test('Duplicate escaped malformed and oversized JSON rejects before rendering',async()=>{
  for(const text of ['{"a":1,"a":2}','{"\\u0061":1}','[[[[[[[[[0]]]]]]]]]']) assert.throws(()=>parseJson(Buffer.from(text)));
  assert.throws(()=>parseJson(Uint8Array.from([0xff]))); await assert.rejects(boundedJson(new Response(' '.repeat(16385),{headers:{'content-type':'application/json'}}),16384));
});
test('Transport sends only a server-held bearer on bounded no-store GETs',async()=>{
  const session={accessToken:'synthetic-private-token'} as ReviewSession; let calls=0;
  const transport:typeof fetch=async(input,init)=>{calls++; assert.equal(input,config.api+apiPath(target)); assert.equal(init?.method,'GET'); assert.equal(init?.redirect,'error'); assert.deepEqual(init?.headers,{authorization:'Bearer synthetic-private-token'}); assert.equal(init?.body,undefined); return Response.json(context(),{headers:{'cache-control':'no-store'}});};
  assert.deepEqual(await readApi(config,target,session,transport),context()); assert.equal(calls,1);
  await assert.rejects(readApi(config,target,session,async()=>Response.json({error:'access_denied'},{status:403,headers:{'cache-control':'no-store'}})),(error:unknown)=>error instanceof ApiFailure&&error.status===403);
  await assert.rejects(readApi(config,target,session,async()=>Response.json({error:'private-error'},{status:500,headers:{'cache-control':'no-store'}})));
});
test('Actual synthetic unit signatures bind audience client purpose nonce MFA and exact roles',async()=>{
  const keys=await generateKeyPair('RS256'), jwk=await exportJWK(keys.publicKey); jwk.kid='unit'; const now=Math.floor(Date.now()/1000);
  const payload={iss:config.issuer,sub:'unit-reviewer',aud:'merchora-review-api-v2',azp:config.clientId,typ:'Bearer',acr:'urn:merchora:admin:mfa',sid:'unit-session',scope:'openid',auth_time:now-1,iat:now,exp:now+120,resource_access:{'merchora-review-api-v2':{roles:['review.read']}}};
  const sign=(value:Record<string,unknown>)=>new SignJWT(value).setProtectedHeader({alg:'RS256',typ:'JWT',kid:'unit'}).sign(keys.privateKey);
  const verify=tokenVerifier(config,async()=>Response.json({keys:[jwk]})); assert.equal((await verify(await sign(payload),false,'nonce')).subject,'unit-reviewer');
  assert.deepEqual((await verify(await sign(payload),false,'nonce')).decisionCommands,[]);
  assert.deepEqual((await verify(await sign({...payload,resource_access:{'merchora-review-api-v2':{roles:['review.read','review.decide','review.decision.suspend','review.decision.reopen']}}}),false,'nonce')).decisionCommands,['Approve','Reject','Suspend','Reopen']);
  for(const change of [{aud:'merchora-admin-api'},{azp:'fixture-review-enrollment-v2'},{acr:'password'},{auth_time:now-400},{resource_access:{'merchora-review-api-v2':{roles:['review.read','unknown']}}},{aud:['merchora-review-api-v2','other']}]) await assert.rejects(verify(await sign({...payload,...change}),false,'nonce'));
  const id={...payload,typ:'ID',aud:config.clientId,nonce:'nonce'}; await verify(await sign(id),true,'nonce'); await assert.rejects(verify(await sign(id),true,'wrong'));
  const raw=JSON.stringify(payload).replace('"scope":','"scope":"openid","scope":'); const duplicate=await new CompactSign(Buffer.from(raw)).setProtectedHeader({alg:'RS256',typ:'JWT',kid:'unit'}).sign(keys.privateKey); assert.throws(()=>uniqueJson(duplicate));
  for(const sid of ['bad\n',' ',' padded ']) assert.throws(()=>validateProfile({...payload,sid},config,false,''));
});
test('Independent encrypted storage survives restart without sharing legacy envelopes or raw handles',()=>{
  const directory=mkdtempSync(join(tmpdir(),'review-v2-unit-')); try { const path=join(directory,'review-v2-sessions.sqlite'), key=storageKey(config.key);
    let store=new SessionStore(path,key); const value={purpose:'business-review-v2',subject:'private-unit-subject',accessToken:'private-unit-token'}; const handle=store.create('session',value,Date.now()+60000); store.close();
    const bytes=readFileSync(path); for(const text of [handle,value.subject,value.accessToken]) assert.ok(!bytes.includes(Buffer.from(text)));
    store=new SessionStore(path,key); assert.deepEqual(store.get(handle,'session'),value); store.remove(handle); assert.equal(store.replace(handle,value,Date.now()+60000),false); store.close();
    const legacy=new SessionStore(path,config.key); const old=legacy.create('session',{accessToken:'old',subject:'old'},Date.now()+60000); legacy.close(); store=new SessionStore(path,key); assert.equal(store.get(old,'session'),null); store.close();
  } finally { assert.ok(realpathSync(directory).startsWith(realpathSync(tmpdir())+sep)); rmSync(directory,{recursive:true,force:true}); }
});
test('Session validity ends at the earliest finite token MFA idle or absolute deadline',()=>{
  const value={tokenExpires:1000,authenticatedAt:0,startedAt:0,seenAt:0} as ReviewSession; assert.equal(sessionDeadline(value),1000);
  assert.equal(sessionDeadline({...value,tokenExpires:99999999}),300000); assert.equal(sessionDeadline({...value,tokenExpires:99999999,authenticatedAt:99999999,seenAt:99999999}),1800000);
});
