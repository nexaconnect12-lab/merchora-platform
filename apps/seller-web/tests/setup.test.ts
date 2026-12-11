import { test } from 'node:test';
import assert from 'node:assert/strict';
import { randomBytes } from 'node:crypto';
import { csrfToken, matchesToken, commandInfo, readForm, FormFailure, validateSetup, maxFormBytes } from '../lib/setup-validation.ts';
import { allowedApiRequest } from '../lib/api-policy.ts';
import { SessionStore } from '../lib/session-store.ts';

const id = '11111111-1111-1111-1111-111111111111';
test('CSRF tokens bind the session, action/resource and server key', () => {
  const key = randomBytes(32).toString('hex'), handle = randomBytes(32).toString('base64url');
  const token = csrfToken(key,handle,'/actions/profile');
  assert.equal(matchesToken(token,token),true);
  for (const wrong of [undefined,'short','x'.repeat(43),csrfToken(key,'other','/actions/profile'),csrfToken(key,handle,'/actions/seller'),csrfToken(randomBytes(32).toString('hex'),handle,'/actions/profile')]) assert.equal(matchesToken(token,wrong),false);
  assert.notEqual(csrfToken(key,handle,`/actions/settings/${id}/${id}`),csrfToken(key,handle,`/actions/settings/${id}/22222222-2222-2222-2222-222222222222`));
});
test('command and API allowlists cannot choose arbitrary paths, methods, IDs or tenant input', () => {
  assert.deepEqual(commandInfo(['store'])?.fields,['name','slug']);
  assert.equal(commandInfo(['settings',id,id])?.operation,'settings');
  for (const parts of [['admin'],['store',id],['settings','../admin',id],['settings',id,id,'extra']]) assert.equal(commandInfo(parts),null);
  assert.equal(allowedApiRequest('POST','/api/account/profile'),true);
  assert.equal(allowedApiRequest('PUT',`/api/tenants/${id}/stores/${id}/configuration`),true);
  for (const [method,path] of [['DELETE','/api/account/profile'],['POST','/api/seller/dashboard'],['PUT',`/api/tenants/${id}/stores/${id}`],['POST','https://evil.invalid/api/account/profile'],['POST','/api/account/profile?subject=victim'],['GET',`/api/tenants/${id}/stores/${id}/configuration/../admin`]]) assert.equal(allowedApiRequest(method,path),false);
});
test('URL-encoded forms reject unknown/duplicate fields and non-form content', async () => {
  const request = (body:string,type='application/x-www-form-urlencoded') => new Request('http://localhost',{method:'POST',headers:{'content-type':type},body});
  assert.deepEqual(await readForm(request('_csrf=token&name=My+Store'),['name']),{_csrf:'token',name:'My Store'});
  for (const body of ['name=one&name=two','_csrf=one&_csrf=two','tenantId=victim','publicationStatus=Published','__proto__=unsafe']) await assert.rejects(readForm(request(body),['name']),error=>error instanceof FormFailure && error.status===400);
  await assert.rejects(readForm(request('{}','application/json'),[]),error=>error instanceof FormFailure && error.status===415);
});
test('form streams are byte-bounded even without a trusted content length', async () => {
  const request = new Request('http://localhost',{method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},body:'description='+ 'x'.repeat(maxFormBytes)});
  await assert.rejects(readForm(request,['description']),error=>error instanceof FormFailure && error.status===413);
});
test('seller/store validation normalizes explicit input without accepting empty/control names or invalid slugs', () => {
  assert.deepEqual(validateSetup('seller',{businessName:' My business '}),{businessName:'My business'});
  assert.deepEqual(validateSetup('store',{name:' Shop ',slug:'MY-SHOP'}),{name:'Shop',slug:'my-shop'});
  for (const name of ['','  ','bad\nname','x'.repeat(161)]) assert.equal(validateSetup('seller',{businessName:name}),null);
  for (const slug of ['ab','-shop','shop--one','shop/one','x'.repeat(64)]) assert.equal(validateSetup('store',{name:'Shop',slug}),null);
});
test('configuration validation preserves precision, full-replacement clearing, bounds and supported values', () => {
  const values = {expectedRevision:'0',businessCountry:'sg',defaultCurrency:'sgd',preferredLanguage:'EN',description:' First\r\nSecond '};
  assert.deepEqual(validateSetup('settings',values),{expectedRevision:0,businessCountry:'SG',defaultCurrency:'SGD',preferredLanguage:'en',description:'First\nSecond',deliveryPolicy:'',returnPolicy:'',cancellationPolicy:''});
  for (const revision of ['','-1','1.5','01','1e2','9007199254740991','9223372036854775807']) assert.equal(validateSetup('settings',{...values,expectedRevision:revision}),null);
  const invalid: Record<string,string>[] = [{businessCountry:'ZZ'},{defaultCurrency:'XXX'},{preferredLanguage:'xx'},{description:'x'.repeat(2001)},{deliveryPolicy:'x'.repeat(4001)},{returnPolicy:'bad\0text'}];
  for (const patch of invalid) assert.equal(validateSetup('settings',{...values,...patch}),null);
});
test('encrypted form drafts expire independently and cannot exhaust session capacity', () => {
  const store = new SessionStore(':memory:',randomBytes(32).toString('hex'));
  try {
    const draft = {binding:'csrf-binding',action:'/actions/store',code:'invalid',values:{name:'Private form text'}};
    const id = store.create('form',draft,Date.now()+10000);
    assert.equal(store.get(id,'session'),null); assert.deepEqual(store.get(id,'form'),draft);
    const expired = store.create('form',draft,Date.now()-1); assert.equal(store.get(expired,'form'),null);
    for (let i=1;i<100;i++) store.create('form',draft,Date.now()+10000);
    assert.throws(()=>store.create('form',draft,Date.now()+10000));
    const session = store.create('session',{accessToken:'fixture-only',subject:'subject'},Date.now()+10000);
    assert.ok(store.get(session,'session'));
  } finally { store.close(); }
});
