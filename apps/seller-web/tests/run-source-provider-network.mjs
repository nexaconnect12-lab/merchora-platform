// Genuine owned Keycloak browser MFA/service grants -> isolated source service.
import http from 'node:http';
import https from 'node:https';
import { spawn, spawnSync } from 'node:child_process';
import { createInterface } from 'node:readline';
import { randomBytes,randomUUID,createHash,createPublicKey,X509Certificate } from 'node:crypto';
import { readFileSync,writeFileSync } from 'node:fs';
import { join } from 'node:path';
import assert from 'node:assert/strict';
import { chromium } from '@playwright/test';
import { createLocalJWKSet,jwtVerify } from 'jose';
import { createFixturePki } from './ios-native-pki.mjs';
import { request } from './ios-native-fixture.mjs';
import { startAdminPostgres,docker } from './admin-postgres-fixture.mjs';
import { protectArtifactDirectory,root } from '../../../scripts/lib/development-tls.mjs';
import { removeAdminArtifacts } from './admin-fixture-cleanup.mjs';
import { sourcePurposes,sourceClient,sourceAudience,sourceRealmName,sourceProviderRealm,allowsSourceProviderAdmin } from './source-provider-contract.mjs';
import { assurance,totp,uniqueTokenJson } from './admin-mfa-contract.mjs';

const id=randomUUID().replaceAll('-',''),directory=join(root,'.artifacts/admin-mfa',id),label='merchora.source-provider-fixture',name='merchora-source-provider-'+id;
const consumers=process.argv.includes('--consumers');
const informed=consumers||process.argv.includes('--consent');
const contexts=new Map();
let consentOrigin,consumerReport;
const cutover=process.argv.includes('--cutover');
assert.ok(!(informed && cutover));
const expectedPhases=consumers?12:informed||cutover?9:8;
const image='quay.io/keycloak/keycloak:26.4.7@sha256:9409c59bdfb65dbffa20b11e6f18b8abb9281d480c7ca402f51ed3d5977e6007';
const password=randomBytes(32).toString('hex'),bootstrapPassword=randomBytes(32).toString('hex'),certificatePassword=randomBytes(32).toString('hex');
const secrets=Object.fromEntries(sourcePurposes.map(p=>[p,randomBytes(32).toString('hex')])),seeds=Object.fromEntries(sourcePurposes.map(p=>[p,randomBytes(20).toString('hex')]));
const privateValues=[password,bootstrapPassword,certificatePassword,...Object.values(secrets),...Object.values(seeds)];
let phase='preflight',passed=0,providerAttempted=false,backend,edge,origin,database,browser,host,hostEnded=false,interrupted=false,diagnostic='',privacyFailure=false;
const queue=[],waiters=[],children=new Set(),lastOtp=new Map();
let unexpectedBrowser=0;
const audit=value=>{diagnostic=(diagnostic+String(value)).slice(-65536);if(/eyJ[A-Za-z0-9_-]+\.eyJ/.test(diagnostic)||privateValues.some(v=>diagnostic.includes(v)))privacyFailure=true;};
const delay=ms=>new Promise((resolve,reject)=>setTimeout(()=>interrupted?reject(Error()):resolve(),ms));
const pass=title=>{passed++;console.log('SOURCE_PROVIDER_PASS: '+title);};
for(const signal of ['SIGINT','SIGTERM'])process.on(signal,()=>{interrupted=true;for(const c of children)c.kill();process.exitCode=1;});
async function json(url,options={}){const r=await request(url,options);if(r.status<200||r.status>=300){console.error('SOURCE_PROVIDER_HTTP_STATUS: '+r.status);throw Error();}return r.text?JSON.parse(r.text):null;}
function receive(){if(queue.length)return Promise.resolve(queue.shift());return new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(Error()),45000);waiters.push(v=>{clearTimeout(timer);v===null?reject(Error()):resolve(v);});if(hostEnded){clearTimeout(timer);reject(Error());}});}
async function control(command,admissions=1,withdrawals=0){host.stdin.write(JSON.stringify({command,admissions,withdrawals})+'\n');const response=await receive();assert.equal(response.kind,'ok');return response;}
async function stop(child){if(!child||child.exitCode!==null||child.signalCode!==null)return;child.kill();await Promise.race([new Promise(r=>child.once('exit',r)),delay(3000)]);if(child.exitCode===null&&child.signalCode===null){child.kill('SIGKILL');await new Promise(r=>child.once('exit',r));}}
try{
  protectArtifactDirectory(directory);writeFileSync(join(directory,'owner'),id,{mode:0o600});
  const openssl=process.platform==='win32'?join(process.env.ProgramFiles||'C:/Program Files','Git/usr/bin/openssl.exe'):'openssl';
  createFixturePki(directory,openssl);
  const ca=readFileSync(join(directory,'ca.pem')),tls={key:readFileSync(join(directory,'server.key')),cert:readFileSync(join(directory,'server.pem')),minVersion:'TLSv1.2'};
  const pins={},peers={};
  for(const purpose of sourcePurposes){const stem='peer-'+purpose.toLowerCase();
    const run=args=>{assert.equal(spawnSync(openssl,args,{cwd:directory,windowsHide:true,stdio:'ignore',env:{...process.env,MERCHORA_SOURCE_PFX_PASSWORD:certificatePassword}}).status,0);};
    run(['req','-newkey','rsa:2048','-nodes','-sha256','-subj','/CN=merchora-source-peer-'+purpose.toLowerCase()+'-'+id,'-keyout',stem+'.key','-out',stem+'.csr']);
    writeFileSync(join(directory,stem+'.ext'),'basicConstraints=critical,CA:FALSE\nkeyUsage=critical,digitalSignature\nextendedKeyUsage=clientAuth\n',{mode:0o600});
    run(['x509','-req','-in',stem+'.csr','-CA','ca.pem','-CAkey','ca.key','-CAcreateserial','-days','1','-sha256','-extfile',stem+'.ext','-out',stem+'.pem']);
    run(['pkcs12','-export','-inkey',stem+'.key','-in',stem+'.pem','-out',stem+'.pfx','-passout','env:MERCHORA_SOURCE_PFX_PASSWORD']);
    pins[purpose]=createHash('sha256').update(new X509Certificate(readFileSync(join(directory,stem+'.pem'))).raw).digest('hex');peers[purpose]=readFileSync(join(directory,stem+'.pfx'));
  }
  const realms=sourcePurposes.map(p=>sourceRealmName(id,p));
  edge=https.createServer(tls,(incoming,response)=>{
    const own='localhost:'+response.socket.localPort;
    if(incoming.headers.host!==own||typeof incoming.url!=='string'||incoming.url.length>8192){response.writeHead(404).end();return;}
    if(incoming.url.startsWith('/callback?')){response.writeHead(200,{'content-type':'text/plain','cache-control':'no-store','referrer-policy':'no-referrer','content-security-policy':"default-src 'none'; frame-ancestors 'none'"}).end('Owned callback.');return;}
    if(![...realms.map(r=>'/realms/'+r+'/'),'/resources/'].some(p=>incoming.url.startsWith(p))){response.writeHead(404).end();return;}
    if(!backend){response.writeHead(503).end();return;}
    const headers={...incoming.headers,host:own,'x-forwarded-host':own,'x-forwarded-proto':'https','x-forwarded-port':String(response.socket.localPort),'x-forwarded-for':'127.0.0.1'};delete headers.forwarded;
    const upstream=http.request(backend+incoming.url,{method:incoming.method,headers,timeout:15000},r=>{response.writeHead(r.statusCode,{...r.headers,'cache-control':'no-store'});r.pipe(response);});
    let size=0;incoming.on('data',c=>{size+=c.length;if(size>65536)upstream.destroy();});incoming.on('aborted',()=>upstream.destroy());upstream.on('timeout',()=>upstream.destroy());upstream.on('error',()=>{if(!response.headersSent)response.writeHead(502);response.end();});incoming.pipe(upstream);
  });
  await new Promise((resolve,reject)=>{edge.once('error',reject);edge.listen(0,'127.0.0.1',resolve);});origin='https://localhost:'+edge.address().port;
  phase='owned-provider-start';providerAttempted=true;
  assert.equal((await docker(['run','--detach','--name',name,'--label',label+'='+id,'--publish','127.0.0.1::8080',...['KC_BOOTSTRAP_ADMIN_USERNAME','KC_BOOTSTRAP_ADMIN_PASSWORD','KC_HOSTNAME','KC_PROXY_HEADERS','KC_LOG_LEVEL','JAVA_OPTS_APPEND'].flatMap(k=>['--env',k]),image,'start-dev','--hostname-strict=true'],
    {...process.env,KC_BOOTSTRAP_ADMIN_USERNAME:'fixture-bootstrap',KC_BOOTSTRAP_ADMIN_PASSWORD:bootstrapPassword,KC_HOSTNAME:origin,KC_PROXY_HEADERS:'xforwarded',KC_LOG_LEVEL:'warn',JAVA_OPTS_APPEND:'-Xms64m -Xmx512m'})).code,0);
  const port=await docker(['port',name,'8080/tcp']);const match=/^127\.0\.0\.1:(\d+)\s*$/.exec(port.text);assert.ok(match);backend='http://127.0.0.1:'+match[1];
  for(let n=0;;n++){try{if((await request(backend+'/realms/master',{timeout:2000,headers:{host:new URL(origin).host,'x-forwarded-proto':'https'}})).status===200)break;}catch{}if(n>=120)throw Error();await delay(500);}
  phase='owned-provider-bootstrap';
  const bootstrap=await json(backend+'/realms/master/protocol/openid-connect/token',{method:'POST',headers:{host:new URL(origin).host,'x-forwarded-proto':'https','content-type':'application/x-www-form-urlencoded'},body:new URLSearchParams({grant_type:'password',client_id:'admin-cli',username:'fixture-bootstrap',password:bootstrapPassword}).toString()});privateValues.push(bootstrap.access_token);
  async function admin(method,path,body){assert.ok(allowsSourceProviderAdmin(method,path,body,id));return json(backend+'/admin'+path,{method,maxBytes:path==='/serverinfo'?2097152:262144,headers:{host:new URL(origin).host,'x-forwarded-proto':'https',authorization:'Bearer '+bootstrap.access_token,'content-type':'application/json'},body:body===undefined?undefined:JSON.stringify(body)});}
  phase='owned-provider-version';assert.equal((await admin('GET','/serverinfo')).systemInfo.version,'26.4.7');
  for(const purpose of sourcePurposes){phase='owned-realm-import-'+purpose.toLowerCase();await admin('POST','/realms',sourceProviderRealm({id,purpose,callback:origin+'/callback',password,seed:seeds[purpose],secret:secrets[purpose],certificate:pins[purpose]}));}
  phase='scoped-discovery';const discovery={},jwks={},subjects={},profiles=[];
  for(const purpose of sourcePurposes){const issuer=origin+'/realms/'+sourceRealmName(id,purpose);discovery[purpose]=await json(issuer+'/.well-known/openid-configuration',{ca});assert.equal(discovery[purpose].issuer,issuer);
    for(const [key,suffix] of [['authorization_endpoint','auth'],['token_endpoint','token'],['jwks_uri','certs']])assert.equal(discovery[purpose][key],issuer+'/protocol/openid-connect/'+suffix);
    jwks[purpose]=await json(discovery[purpose].jwks_uri,{ca});await assert.rejects(request(discovery[purpose].jwks_uri));
    const username=purpose==='Source'?'service-account-'+sourceClient(purpose):'generated-'+purpose.toLowerCase();const users=await admin('GET',`/realms/${sourceRealmName(id,purpose)}/users?username=${username}&exact=true`);assert.equal(users.length,1);subjects[purpose]=users[0].id;privateValues.push(users[0].id);
  }pass('owned-four-purpose-realms-discovery-jwks-and-scoped-ca');
  const spki=createHash('sha256').update(new X509Certificate(tls.cert).publicKey.export({type:'spki',format:'der'})).digest('base64');
  browser=await chromium.launch({headless:true,args:[`--ignore-certificate-errors-spki-list=${spki}`,'--host-resolver-rules=MAP localhost 127.0.0.1']});
  async function verified(purpose,tokens,nonce){uniqueTokenJson(tokens.access_token);const keyset=createLocalJWKSet(jwks[purpose]);const issuer=discovery[purpose].issuer;
    const access=await jwtVerify(tokens.access_token,keyset,{issuer,audience:sourceAudience(purpose),algorithms:['RS256']});
    assert.equal(access.protectedHeader.typ,'JWT');assert.equal(access.payload.typ,'Bearer');assert.equal(access.payload.sub,subjects[purpose]);assert.equal(access.payload.azp,sourceClient(purpose));assert.deepEqual([access.payload.aud].flat(),[sourceAudience(purpose)]);
    assert.equal(access.payload.purpose,purpose);assert.equal(access.payload.role,'source.'+purpose.toLowerCase());assert.equal(access.payload.cnf['x5t#S256'],Buffer.from(pins[purpose],'hex').toString('base64url'));
    assert.deepEqual(access.payload.resource_access,{[sourceAudience(purpose)]:{roles:['source.'+purpose.toLowerCase()]}});assert.ok(access.payload.exp-access.payload.iat<=120);assert.equal(tokens.refresh_token,undefined);
    if(purpose!=='Source'){const identity=await jwtVerify(tokens.id_token,keyset,{issuer,audience:sourceClient(purpose),algorithms:['RS256']});assert.equal(identity.payload.nonce,nonce);assert.equal(identity.payload.sub,access.payload.sub);assert.equal(identity.payload.typ,'ID');if(consumers&&purpose==='Candidate')assert.equal(identity.payload.sid,access.payload.sid);assert.equal(access.payload.acr,assurance);assert.equal(access.payload.gty,'authorization_code');}
    else{assert.equal(access.payload.acr,undefined);assert.equal(access.payload.gty,'client_credentials');assert.equal(tokens.id_token,undefined);}
    privateValues.push(tokens.access_token,...(tokens.id_token?[tokens.id_token]:[]));return {...tokens,claims:access.payload,kid:access.protectedHeader.kid};
  }
  async function login(purpose,wrongOtp=false){const nonce=randomBytes(24).toString('base64url'),state=randomBytes(24).toString('base64url'),verifier=randomBytes(32).toString('base64url');const context=await browser.newContext(),page=await context.newPage();page.setDefaultTimeout(15000);
    await context.route('**/*',route=>{const url=new URL(route.request().url());if((url.origin!==origin&&url.origin!==consentOrigin)||route.request().headers().authorization){unexpectedBrowser++;return route.abort();}return route.continue();});
    try{const url=new URL(discovery[purpose].authorization_endpoint);url.search=new URLSearchParams({client_id:sourceClient(purpose),redirect_uri:origin+'/callback',response_type:'code',scope:'openid',nonce,state,code_challenge:createHash('sha256').update(verifier).digest('base64url'),code_challenge_method:'S256',prompt:'login',max_age:'0',acr_values:wrongOtp?'urn:merchora:password':assurance}).toString();
      const started=Math.floor(Date.now()/1000);await page.goto(url.href);await page.locator('#username').fill('generated-'+purpose.toLowerCase());await page.locator('#password').fill(password);await page.locator('#kc-login').click();await page.locator('#otp').waitFor();
      if(wrongOtp){const valid=new Set([-1,0,1,2].map(n=>totp(seeds[purpose],Date.now()+n*30000)));let wrong='000000';while(valid.has(wrong))wrong=String(Number(wrong)+1).padStart(6,'0');await page.locator('#otp').fill(wrong);await page.locator('#kc-login').click();await page.locator('#otp').waitFor();assert.notEqual(new URL(page.url()).pathname,'/callback');}
      if(lastOtp.get(purpose)===totp(seeds[purpose]))await delay(30250-Date.now()%30000);const otp=totp(seeds[purpose]);lastOtp.set(purpose,otp);await page.locator('#otp').fill(otp);await page.locator('#kc-login').click();
      await page.waitForURL(u=>u.origin===origin&&u.pathname==='/callback');const returned=new URL(page.url());assert.equal(returned.searchParams.get('state'),state);assert.equal(returned.searchParams.get('iss'),discovery[purpose].issuer);assert.ok(returned.searchParams.get('code'));
      const body=new URLSearchParams({grant_type:'authorization_code',client_id:sourceClient(purpose),client_secret:secrets[purpose],redirect_uri:origin+'/callback',code_verifier:verifier,code:returned.searchParams.get('code')}).toString();
      const tokens=await json(discovery[purpose].token_endpoint,{ca,method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},body});const result=await verified(purpose,tokens,nonce);assert.ok(result.claims.auth_time>=started);
      // Keycloak can invalidate the authenticated session after a reused code.
      // Keep the S6 target and independent control intact for live postcondition checks.
      if (!consumers || purpose==='Incident') assert.equal((await request(discovery[purpose].token_endpoint,{ca,method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},body})).status,400);
      const storage=await page.evaluate(()=>JSON.stringify([Object.entries(localStorage),Object.entries(sessionStorage)]));assert.ok(!privateValues.some(v=>storage.includes(v)));assert.ok(!(await page.content()).includes(tokens.access_token));if(informed&&['Candidate','Operator'].includes(purpose))contexts.set(purpose,context);return result;
    }finally{if(contexts.get(purpose)!==context)await context.close();}}
  phase='genuine-human-mfa';const tokens={};for(const purpose of ['Operator','Candidate','Incident'])tokens[purpose]=await login(purpose,purpose==='Operator');pass('three-genuine-password-totp-pkce-nonce-and-code-replay-ceremonies');
  phase='source-client-credentials';const grant=new URLSearchParams({grant_type:'client_credentials',client_id:sourceClient('Source'),client_secret:secrets.Source}).toString();tokens.Source=await verified('Source',await json(discovery.Source.token_endpoint,{ca,method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},body:grant}));
  for(const purpose of ['Operator','Candidate','Incident']){const r=await request(discovery[purpose].token_endpoint,{ca,method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},body:new URLSearchParams({grant_type:'client_credentials',client_id:sourceClient(purpose),client_secret:secrets[purpose]}).toString()});assert.ok([400,401].includes(r.status));}
  for(const purpose of sourcePurposes){const r=await request(discovery[purpose].token_endpoint,{ca,method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},body:new URLSearchParams({grant_type:'password',client_id:sourceClient(purpose),client_secret:secrets[purpose],username:'generated-'+purpose.toLowerCase(),password}).toString()});assert.ok([400,401].includes(r.status));assert.equal(JSON.parse(r.text).access_token,undefined);}
  const badSecret=await request(discovery.Source.token_endpoint,{ca,method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},body:grant.replace(secrets.Source,randomBytes(32).toString('hex'))});assert.equal(badSecret.status,401);pass('dedicated-service-grant-and-human-service-grant-isolation');
  for(const purpose of sourcePurposes){const jwk=jwks[purpose].keys.find(k=>k.kid===tokens[purpose].kid);assert.ok(jwk);profiles.push({Purpose:sourcePurposes.indexOf(purpose),Issuer:discovery[purpose].issuer,Audience:sourceAudience(purpose),Client:sourceClient(purpose),KeyId:jwk.kid,PublicKey:createPublicKey({key:jwk,format:'jwk'}).export({type:'spki',format:'der'}).toString('base64'),CertificateSha256:pins[purpose],ProviderIssued:true});}
  phase='private-postgres-service';database=await startAdminPostgres();privateValues.push(database.connection,database.connection.match(/Password=([^;]+)/)[1]);
  host=spawn('dotnet',[join(root,'tests/Merchora.AdminReadGate/bin/Release/net10.0/Merchora.AdminReadGate.dll'),'--serve-source-provider'],{cwd:root,windowsHide:true,stdio:['pipe','pipe','pipe']});children.add(host);host.stderr.on('data',data=>{audit(data);for(const stage of ['buffer','metadata','signature','identifiers','times','provider-role-scope','grant'])if(String(data).includes('SOURCE_PROVIDER_HOST_AUTH_STAGE: '+stage))console.error('SOURCE_PROVIDER_HOST_AUTH_STAGE: '+stage);for(const auth of ['Operator','Candidate','Source','Incident'])if(String(data).includes('SOURCE_PROVIDER_HOST_AUTH_PURPOSE: '+auth))console.error('SOURCE_PROVIDER_HOST_AUTH_PURPOSE: '+auth);for(const m of String(data).matchAll(/SOURCE_PROVIDER_HOST_LINE: ([A-Za-z]+\.cs:[0-9]+)/g))console.error('SOURCE_PROVIDER_HOST_LINE: '+m[1]);for(const category of ['missing-host-artifact','host-io','argument','host-configuration','assertion','fixture-operation'])if(String(data).includes('ADMIN_READ_API_DIAGNOSTIC: '+category))console.error('SOURCE_PROVIDER_HOST_CATEGORY: '+category);});host.on('error',()=>{});host.once('exit',()=>{children.delete(host);hostEnded=true;while(waiters.length)waiters.shift()(null);});
  createInterface({input:host.stdout}).on('line',line=>{try{const value=JSON.parse(line);if(!['ready','ok'].includes(value.kind)){audit(line);return;}if(waiters.length)waiters.shift()(value);else queue.push(value);}catch{audit(line);}});
  host.stdin.write(JSON.stringify({id,informed,consumers,origin,ca:ca.toString('base64'),database:database.connection,directory,certificatePassword,profiles,tokens:Object.fromEntries(sourcePurposes.map(p=>[p,tokens[p].access_token]))})+'\n');
  const metadata=await receive();assert.equal(metadata.kind,'ready');const serverCa='-----BEGIN CERTIFICATE-----\n'+metadata.serverCertificate.match(/.{1,64}/g).join('\n')+'\n-----END CERTIFICATE-----\n';
  async function api(command,body,{purpose='Operator',token=tokens[purpose].access_token,certificate=purpose,trust=true}={}){
    return new Promise((resolve,reject)=>{const req=https.request(metadata.origin+'/private/source-service/'+command,{method:'POST',ca:trust?serverCa:undefined,pfx:certificate?peers[certificate]:undefined,passphrase:certificatePassword,timeout:15000,headers:{'content-type':'application/json',...(token?{authorization:'Bearer '+token}:{})}},response=>{let text='';response.on('data',chunk=>{text+=chunk;if(text.length>32768)req.destroy(Error());});response.on('error',reject);response.on('end',()=>{try{resolve({status:response.statusCode,headers:response.headers,text,body:text?JSON.parse(text):null});}catch{reject(Error());}});});req.on('error',reject);req.on('timeout',()=>req.destroy(Error()));req.end(body);});
  }
  async function check(command,body,options={},expected=200){const r=await api(command,body,options);assert.equal(r.status,expected);assert.equal(r.headers['cache-control'],'no-store');assert.ok(!privateValues.some(v=>r.text.includes(v)));assert.ok(!/eyJ[A-Za-z0-9_-]+\.eyJ/.test(r.text));return r.body;}
  await assert.rejects(api('prepare',metadata.prepare,{trust:false}));await assert.rejects(api('prepare',metadata.prepare,{certificate:null}));await check('prepare',metadata.prepare,{certificate:'Candidate'},401);
  await check('prepare',metadata.prepare,{token:tokens.Operator.id_token},401);const tampered=tokens.Operator.access_token.split('.');tampered[2]=(tampered[2][0]==='A'?'B':'A')+tampered[2].slice(1);await check('prepare',metadata.prepare,{token:tampered.join('.')},401);
  for(const purpose of ['Candidate','Incident','Source'])await check('prepare',metadata.prepare,{purpose},403);await control('verify',0,0);pass('private-tls-genuine-signature-purpose-and-id-token-denials');
  if(informed){
    const {acceptConsent}=await import('./source-consent-browser.mjs');
    const delivery=consumers ? (await import('./source-consumers.mjs')).ownedConsumers({
      id,directory,origin,ca,control,pass,children,stop,phase:value=>{phase=value;},
      tokens:{Candidate:tokens.Candidate,Operator:tokens.Operator},
      secrets:{Candidate:secrets.Candidate,Operator:secrets.Operator},
      discovery:{Candidate:discovery.Candidate,Operator:discovery.Operator}
    }) : null;
    try {
    await acceptConsent({delivery,id,directory,tokens,contexts,metadata,api,check,control,withdrawal,children,stop,pass,
      phase:value=>{phase=value;},privateValues,allow:value=>{consentOrigin=value;}});
    consumerReport=await delivery?.reconcile();
    } finally { await delivery?.close(); }
  }else{
  phase='genuine-source-admission';await check('prepare',metadata.prepare);await check('acquire',metadata.acquire);await check('admit',metadata.acquire);const replay=await check('admit',metadata.acquire);assert.equal(replay.Replayed,true);await control('verify');pass('genuine-operator-admission-and-original-operation-replay');
  phase='provider-session-and-grant-replacement';const fresh=await login('Operator');assert.notEqual(fresh.claims.sid,tokens.Operator.claims.sid);await check('admit',metadata.acquire,{token:fresh.access_token},403);
  const serviceAgain=await verified('Source',await json(discovery.Source.token_endpoint,{ca,method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},body:grant}));assert.notEqual(serviceAgain.claims.jti,tokens.Source.claims.jti);await check('withdrawal-preview',metadata.sourcePreview,{purpose:'Source',token:serviceAgain.access_token},403);
  await control('deny-reader');await check('admit',metadata.acquire,{},503);await control('restore-reader');await check('admit',metadata.acquire);await control('revoke-operator');await check('admit',metadata.acquire,{},403);await control('verify');pass('fresh-provider-session-service-token-and-current-database-authority-denials');
  }
  function withdrawal(purpose,selection){return JSON.stringify({PermitId:metadata[purpose.toLowerCase()+'Permit'],Request:{Format:'merchora-review-source/withdrawal/1',OperationId:randomUUID(),EventId:randomUUID(),Root:selection.Root,ExpectedRevision:selection.Revision,ExpectedEpoch:selection.Epoch,ReasonCode:purpose==='Candidate'?'fixture_consent_withdrawal':'fixture_withdrawal',EffectiveAt:new Date().toISOString().replace('Z','000Z'),Manifest:selection.Manifest},Confirmed:true});}
  if(!informed){
  phase='independent-incident-rollback-replay';const incidentSelection=await check('withdrawal-preview',metadata.incidentPreview,{purpose:'Incident'}),incidentBody=withdrawal('Incident',incidentSelection);
  await control('audit-fail');await check('withdraw',incidentBody,{purpose:'Incident'},503);await control('verify',1,0);await control('audit-restore');await check('withdraw',incidentBody,{purpose:'Incident'});assert.equal((await check('withdraw',incidentBody,{purpose:'Incident'})).Replayed,true);await control('verify',1,1);pass('genuine-incident-audit-rollback-exact-retry-and-replay');
  phase='candidate-and-source-self-denial';const candidateBody=withdrawal('Candidate',await check('withdrawal-preview',metadata.candidatePreview,{purpose:'Candidate'}));await check('withdraw',candidateBody,{purpose:'Candidate'});await check('withdraw',candidateBody,{purpose:'Candidate'},403);
  const sourceBody=withdrawal('Source',await check('withdrawal-preview',metadata.sourcePreview,{purpose:'Source'}));await check('withdraw',sourceBody,{purpose:'Source'});await check('withdraw',sourceBody,{purpose:'Source'},403);await check('withdraw',incidentBody,{purpose:'Incident'},403);await control('verify',1,3);pass('genuine-candidate-consent-and-source-generation-self-denial-without-replay-bypass');
  if(cutover){phase='staged-all-path-cutover';await control('stage-cutover');await check('admit',metadata.acquire,{},403);await check('withdraw',sourceBody,{purpose:'Source'},403);await control('verify',1,3);pass('staged-all-dep-path-credential-route-fences-managed-scopes-off');}
  }
  assert.equal(unexpectedBrowser,0);assert.equal(privacyFailure,false);assert.equal(passed,expectedPhases);console.log('SOURCE_PROVIDER_VERSIONS: Keycloak=26.4.7 PostgreSQL=17.7 Chromium='+browser.version());
 }catch(error){
  if(consumers) for (const line of String(error?.stack).matchAll(/source-(consumers|delivery)\.mjs:(\d+):/g)) console.error('CONSUMER_CASE_LINE: '+line[1]+':'+line[2]);
  if(informed) for (const line of String(error?.stack).matchAll(/source-consent-browser\.mjs:(\d+):/g)) console.error('CONSENT_CASE_LINE: '+line[1]);
  console.error('SOURCE_PROVIDER_FAILED_PHASE: '+phase);console.error('SOURCE_PROVIDER_FAILURE: '+(error?.code==='ERR_ASSERTION'?'assertion':error?.name==='TimeoutError'?'browser-timeout':'owned-operation'));process.exitCode=1;
}finally{
  try{await browser?.close();}catch{console.error('SOURCE_PROVIDER_BROWSER_CLEANUP_FAILED');process.exitCode=1;}
  try{if(host&&host.exitCode===null&&host.signalCode===null){host.stdin.end('{"command":"stop"}\n');await Promise.race([new Promise(r=>host.once('exit',r)),new Promise(r=>setTimeout(r,10000))]);if(host.exitCode!==0)throw Error();}else if(host&&host.exitCode!==0)throw Error();}catch{console.error('SOURCE_PROVIDER_HOST_CLEANUP_FAILED');process.exitCode=1;}
  try{await stop(host);}catch{console.error('SOURCE_PROVIDER_PROCESS_CLEANUP_FAILED');process.exitCode=1;}
  if(edge){edge.closeAllConnections();await new Promise(r=>edge.close(r));}
  try{await database?.close();}catch{console.error('SOURCE_PROVIDER_DATABASE_CLEANUP_FAILED');process.exitCode=1;}
  if(providerAttempted)try{const owner=await docker(['inspect','--format',`{{index .Config.Labels "${label}"}}`,name]);if(owner.code===0){assert.equal(owner.text.trim(),id);assert.equal((await docker(['rm','--force',name])).code,0);}else assert.match(owner.text,/no such (object|container)/i);}catch{console.error('SOURCE_PROVIDER_CONTAINER_CLEANUP_FAILED');process.exitCode=1;}
  try{removeAdminArtifacts(root,directory,id);}catch{console.error('SOURCE_PROVIDER_ARTIFACT_CLEANUP_FAILED');process.exitCode=1;}
  if(privacyFailure){console.error('SOURCE_PROVIDER_DIAGNOSTIC_PRIVACY_FAILED');process.exitCode=1;}
  if(process.exitCode!==1&&passed===expectedPhases&&consumers)
    console.log('SOURCE_CONSUMER_REPORT: '+JSON.stringify({...consumerReport,cleanup:'passed'}));
  if(process.exitCode!==1&&passed===expectedPhases)console.log('SOURCE_PROVIDER_CLEANUP_PASS: owned browser hosts containers and private artifacts removed');
}
