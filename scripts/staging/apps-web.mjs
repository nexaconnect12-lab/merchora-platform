import {createRequire} from 'node:module';
import {execFileSync,spawn} from 'node:child_process';
import {createHash,randomBytes,X509Certificate} from 'node:crypto';
import {join,resolve} from 'node:path';
import {once} from 'node:events';
import {tmpdir} from 'node:os';
import {mkdtempSync,readFileSync,writeFileSync,rmSync} from 'node:fs';
import net from 'node:net';
import http from 'node:http';
import https from 'node:https';
import {domain,until} from './stack.mjs';
import {verify} from './identity.mjs';

export const {chromium}=createRequire(resolve('apps/seller-web/package.json'))('@playwright/test');
export const origin='https://127.0.0.1:15886';
export const pin=cert=>createHash('sha256').update(new X509Certificate(cert).publicKey.export({type:'spki',format:'der'})).digest('base64');

export async function sellerWeb(stack,clientSecret,user,edgePin,action,manual=false){
  const dir=mkdtempSync(join(tmpdir(),'merchora-web-'));
  const key=join(dir,'key.pem'),cert=join(dir,'cert.pem'),ca=join(dir,'ca.pem');
  let web,browser,front;
  const tunnel=net.createServer(local=>{
    const remote=net.connect(stack.port,'127.0.0.1');
    remote.on('error',()=>local.destroy());
    local.on('error',()=>remote.destroy());
    local.pipe(remote).pipe(local);
  });
  try{
    execFileSync('C:/Program Files/Git/usr/bin/openssl.exe',['req','-x509','-newkey','rsa:2048','-nodes',
      '-keyout',key,'-out',cert,'-days','1','-subj','/CN=localhost','-addext','subjectAltName=IP:127.0.0.1'],{stdio:'ignore',windowsHide:true});
    writeFileSync(ca,stack.ca+'\n');
    tunnel.listen(443,'127.0.0.1');
    await once(tunnel,'listening');
    front=https.createServer({key:readFileSync(key),cert:readFileSync(cert)},(req,res)=>{
      if(req.headers.host!=='127.0.0.1:15886'){res.writeHead(400).end();return;}
      const proxy=http.request({host:'127.0.0.1',port:15885,method:req.method,path:req.url,
        headers:{...req.headers,'x-forwarded-proto':'https','x-forwarded-host':req.headers.host}},reply=>{
          res.writeHead(reply.statusCode,reply.headers);
          reply.pipe(res);
        });
      proxy.on('error',()=>res.writeHead(502).end());
      req.pipe(proxy);
    });
    front.listen(15886,'127.0.0.1');
    await once(front,'listening');
    web=spawn(process.execPath,['--require',resolve('scripts/staging/seller-dns.cjs'),
      'node_modules/next/dist/bin/next','start','-H','127.0.0.1','-p','15885'],{
      cwd:resolve('apps/seller-web'),windowsHide:true,stdio:'ignore',env:{...process.env,
        NODE_EXTRA_CA_CERTS:ca,NODE_ENV:'production',NEXT_TELEMETRY_DISABLED:'1',
        SELLER_WEB_ORIGIN:origin,SELLER_API_ORIGIN:'https://'+domain,SELLER_OIDC_ISSUER:stack.issuer+'seller',
        SELLER_OIDC_CLIENT_ID:'merchora-seller-web',SELLER_OIDC_CLIENT_SECRET:clientSecret,
        SELLER_SESSION_DATABASE:join(dir,'session.sqlite'),SELLER_SESSION_KEY:randomBytes(32).toString('hex')}});
    await until('Seller web',async()=>web.exitCode===null && (await fetch('http://127.0.0.1:15885/health')).ok);
    browser=await chromium.launch({headless:!manual,args:['--host-resolver-rules=MAP '+domain+' 127.0.0.1',
      '--ignore-certificate-errors-spki-list='+edgePin+','+pin(readFileSync(cert)),'--no-proxy-server']});
    const userList=user;
    async function signIn(user){
      const page=await browser.newPage({viewport:Array.isArray(userList)?null:{width:390,height:844}});
      page.setDefaultTimeout(15000);
      await page.goto(origin);
      await page.getByRole('button',{name:/Sign in to your workspace/}).click();
      await page.locator('#username').waitFor();
      verify(page.url().startsWith(stack.issuer+'seller/'),'Unexpected Seller issuer');
      await page.locator('#username').fill(user.username);
      await page.locator('#password').fill(user.credentials[0].value);
      await page.locator('#kc-login').click();
      await page.waitForURL(origin+'/dashboard');
      verify((await page.context().cookies(origin)).some(c=>c.name==='__Host-merchora-seller'&&c.secure&&c.httpOnly),'Missing secure session');
      console.log('Seller web Keycloak callback and HTTPS session passed');
      return page;
    }
    if(Array.isArray(userList)){
      const pages=[];
      for(const account of userList)pages.push(await signIn(account));
      await action(pages,browser);
    }else await action(await signIn(user));
  }finally{
    await browser?.close();
    front?.closeAllConnections();
    front?.close();
    if(web && web.exitCode===null){const ended=once(web,'exit');web.kill();await ended;}
    tunnel.close();
    rmSync(dir,{recursive:true,force:true,maxRetries:3});
  }
}
