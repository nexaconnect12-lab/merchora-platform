import { chromium } from '@playwright/test';
import { spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { mkdirSync, rmSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { createInterface } from 'node:readline';
import { DatabaseSync } from 'node:sqlite';
import assert from 'node:assert/strict';

const required = name => { if (!process.env[name]) throw Error('Missing fixture setting'); return process.env[name]; };
const origin = required('WEB_TEST_ORIGIN'), issuer = required('WEB_TEST_ISSUER');
const directory = resolve(required('WEB_TEST_DIRECTORY')); mkdirSync(directory, {recursive:true});
const nextEnv = Object.fromEntries(Object.entries(process.env).filter(([key]) => !key.startsWith('WEB_TEST_') && !key.startsWith('MERCHORA_LIVE_') && !key.startsWith('SELLER_')));
Object.assign(nextEnv, { NODE_ENV:'production', NEXT_TELEMETRY_DISABLED:'1', SELLER_WEB_ORIGIN:origin, SELLER_API_ORIGIN:required('WEB_TEST_API'), SELLER_OIDC_ISSUER:issuer, SELLER_OIDC_CLIENT_ID:required('WEB_TEST_CLIENT'), SELLER_OIDC_CLIENT_SECRET:required('WEB_TEST_SECRET'), SELLER_SESSION_KEY:randomBytes(32).toString('hex'), SELLER_SESSION_DATABASE:join(directory,'sessions.sqlite') });
const child = spawn(process.execPath, ['node_modules/next/dist/bin/next','start','--hostname','127.0.0.1','--port',new URL(origin).port], {cwd:process.cwd(),env:nextEnv,stdio:'ignore',windowsHide:true});
const lines = createInterface({input:process.stdin}); const iterator = lines[Symbol.asyncIterator]();
async function control(signal) { console.log(signal); const line = await iterator.next(); assert.equal(line.value,'continue'); }
let browser, page, phase='startup';
try {
  for (let i=0;i<100;i++) { try { if ((await fetch(origin+'/health')).ok) break; } catch {} await new Promise(r=>setTimeout(r,100)); if(i===99) throw Error('Startup timeout'); }
  browser = await chromium.launch({headless:true}); const context = await browser.newContext({viewport:{width:1440,height:1000}}); page = await context.newPage();
  page.setDefaultTimeout(15000);
  const forbiddenRequests = []; context.on('request', request => { if (new URL(request.url()).origin === required('WEB_TEST_API') || request.headers().authorization) forbiddenRequests.push(true); });
  const check = (value, message) => assert.ok(value,message);
  phase='anonymous and CSRF';
  const anonymousPage = await page.goto(origin+'/dashboard'); assert.equal(new URL(page.url()).pathname,'/');
  const policy = anonymousPage.headers()['content-security-policy']; check(policy.includes("'nonce-") && policy.includes("'strict-dynamic'") && policy.includes("frame-ancestors 'none'"),'Missing nonce CSP');
  assert.equal((await context.request.post(origin+'/auth/login',{maxRedirects:0})).status(),403);
  assert.equal((await context.request.post(origin+'/auth/login',{headers:{origin:'https://evil.invalid'},maxRedirects:0})).status(),403);
  assert.equal((await context.request.get(origin+'/auth/login')).status(),405);
  async function signIn(expected, tamper) {
    await page.goto(origin+'/');
    if (tamper) {
      const response = await context.request.post(origin+'/auth/login',{headers:{origin},maxRedirects:0}); assert.equal(response.status(),303);
      const url = new URL(response.headers().location); tamper(url); await page.goto(url.href);
    } else await page.getByRole('button',{name:'Sign in to your workspace'}).click();
    await Promise.race([page.locator('#username').waitFor({state:'visible'}),page.waitForURL(url=>url.origin===origin && (url.pathname==='/dashboard'||url.searchParams.has('signin')))]);
    if (await page.locator('#username').isVisible()) {
      await page.locator('#username').fill('web-owner'); await page.locator('#password').fill(required('WEB_TEST_PASSWORD')); await page.locator('#kc-login').click();
    }
    await page.waitForURL(url=>url.origin===origin && expected(url));
  }
  phase='tampered callback';
  await signIn(url=>url.searchParams.get('signin')==='failed', url=>url.searchParams.set('state','invalid'));
  check(!(await context.cookies(origin)).some(c=>c.name==='merchora-seller-local'),'Tampered state created a session');
  phase='wrong nonce';
  await signIn(url=>url.searchParams.get('signin')==='failed', url=>url.searchParams.set('nonce','invalid'));
  phase='wrong PKCE';
  await signIn(url=>url.searchParams.get('signin')==='failed', url=>url.searchParams.set('code_challenge',randomBytes(32).toString('base64url')));
  let callback=''; page.on('request', request=> { if(request.url().startsWith(origin+'/auth/callback?')) callback=request.url(); });
  phase='real login and private dashboard';
  await signIn(url=>url.pathname==='/dashboard');
  await page.getByRole('heading',{name:'Good things, in store.'}).waitFor();
  let session = (await context.cookies(origin)).find(c=>c.name==='merchora-seller-local'); check(session,'Missing session');
  check(session.httpOnly && session.sameSite==='Lax' && !session.secure,'Invalid local cookie attributes'); check(/^[A-Za-z0-9_-]{43}$/.test(session.value),'Cookie contains more than an opaque handle');
  assert.equal(await page.evaluate(()=>document.cookie.includes('merchora-seller-local')),false);
  const html = await page.content(); check(!html.includes('private-policy-web-marker'),'Policy text leaked'); check(!/eyJ[a-zA-Z0-9_-]+\.eyJ/.test(html),'JWT leaked');
  check((await page.locator('.stats strong').allTextContents()).join(',')==='21,1,20','Wrong dashboard counts');
  assert.equal(await page.locator('.store-card').count(),20);
  await page.getByRole('link',{name:'More stores'}).click(); assert.equal(await page.locator('.store-card').count(),1);
  await page.getByRole('link',{name:'Back to first page'}).click(); assert.equal(await page.locator('.store-card').count(),20);
  const ids = JSON.parse(required('WEB_TEST_STORE'));
  await page.goto(origin+`/stores/${ids.tenantId}/${ids.storeId}`); await page.getByRole('heading',{name:'Fixture store',exact:true}).waitFor();
  await page.goto(origin+`/stores/${ids.foreignTenantId}/${ids.foreignStoreId}`); await page.getByRole('heading',{name:'Store unavailable.'}).waitFor();
  await page.goto(origin+'/dashboard?afterSlug=UPPER'); await page.waitForURL(origin+'/dashboard');
  assert.equal((await context.request.get(callback,{maxRedirects:0})).status(),303);
  await page.goto(origin+'/dashboard'); await page.getByRole('heading',{name:'Good things, in store.'}).waitFor();
  assert.equal((await context.request.post(origin+'/auth/logout',{headers:{origin:'https://evil.invalid'},maxRedirects:0})).status(),403);
  phase='responsive layout';
  await page.screenshot({path:join(directory,'dashboard-desktop.png'),fullPage:true});
  await page.setViewportSize({width:390,height:844}); await page.screenshot({path:join(directory,'dashboard-mobile.png'),fullPage:true});
  check(await page.evaluate(()=>document.documentElement.scrollWidth<=window.innerWidth),'Mobile layout overflows');
  phase='dependency outage';
  await control('WEB_OUTAGE'); await page.reload(); await page.getByRole('heading',{name:'Your workspace is temporarily unavailable.'}).waitFor();
  await control('WEB_RECOVER'); await page.reload(); await page.getByRole('heading',{name:'Good things, in store.'}).waitFor();
  phase='revoked store';
  await control('WEB_REVOKE'); await page.reload();
  check((await page.locator('.stats strong').allTextContents()).join(',')==='20,0,20','Revoked store still counted');
  await page.goto(origin+`/stores/${ids.tenantId}/${ids.storeId}`); await page.getByRole('heading',{name:'Store unavailable.'}).waitFor();
  phase='expired server session';
  const sessionDb = new DatabaseSync(join(directory,'sessions.sqlite')); sessionDb.exec("UPDATE records SET expires=0 WHERE kind='session'"); sessionDb.close();
  await page.goto(origin+'/dashboard'); assert.equal(new URL(page.url()).pathname,'/');
  await signIn(url=>url.pathname==='/dashboard'); session=(await context.cookies(origin)).find(c=>c.name==='merchora-seller-local'); check(session,'Missing replacement session');
  phase='logout';
  await page.goto(origin+'/dashboard'); await page.getByRole('button',{name:'Sign out',exact:true}).click();
  // Keycloak asks for confirmation when no ID token hint is sent. Tokens stay off browser URLs.
  await page.locator('#kc-logout').click(); await page.waitForURL(url=>url.origin===origin && url.searchParams.get('signedout')==='1');
  check(!(await context.cookies(origin)).some(c=>c.name==='merchora-seller-local'),'Logout retained cookie');
  const replay = await context.request.get(origin+'/dashboard',{headers:{cookie:`merchora-seller-local=${session.value}`},maxRedirects:0}); assert.equal(replay.status(),307);
  await page.goto(origin+'/dashboard'); assert.equal(new URL(page.url()).pathname,'/');
  check(forbiddenRequests.length===0,'Browser received bearer-authenticated API access');
  await context.close(); console.log('Seller web Chromium checks passed: login, PKCE/state, callbacks, session cookies, pagination, responsive UI, outage, revocation and logout.');
} catch (error) { if(page) await page.screenshot({path:join(directory,'failure.png'),fullPage:true}).catch(()=>{}); console.error('Seller web Chromium check failed at: '+phase+' ['+(error?.name ?? 'Error')+'] '+(page ? new URL(page.url()).pathname : '')); process.exitCode=1; }
finally {
  if(browser) await browser.close(); lines.close();
  const stopped = new Promise(resolve=>child.once('exit',resolve)); child.kill(); await Promise.race([stopped,new Promise(r=>setTimeout(r,3000))]);
  if(child.exitCode===null) child.kill('SIGKILL');
  rmSync(join(directory,'sessions.sqlite'),{force:true});
}
