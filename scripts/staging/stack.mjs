import {spawnSync} from 'node:child_process';
import {randomBytes} from 'node:crypto';
import {readFileSync} from 'node:fs';
import https from 'node:https';
import {resolve} from 'node:path';
import {setTimeout as sleep} from 'node:timers/promises';

export const domain='stage.merchora.invalid';
export const secret=()=>randomBytes(24).toString('hex');
const runtime='mcr.microsoft.com/dotnet/aspnet:10.0';
const owner='merchora-stage-'+secret().slice(0,12);
const label='merchora.stage';
const containers=[];
const durable=new Set();
const network=owner+'-internal';
let created=false;

export function docker(args,input,env={},binary=false){
  const p=spawnSync('docker',args,{input,env:{...process.env,...env},encoding:binary?'buffer':'utf8',
    windowsHide:true,timeout:120000,maxBuffer:4*1024*1024});
  if(p.status!==0)throw Error('Docker '+args[0]+' failed');
  return binary?p.stdout:p.stdout.trim();
}

export function start(name,image,args=[],options=[],environment={}){
  const id=docker(['run','-d','--pull=never','--name',owner+'-'+name,'--label',label+'='+owner,
    '--security-opt','no-new-privileges','--pids-limit','512','--network',network,'--network-alias',name,...options,...Object.keys(environment).flatMap(k=>['-e',k]),image,...args],undefined,environment);
  if(!/^[0-9a-f]{64}$/.test(id))throw Error('Container ID unavailable');
  containers.push(id);
  if(options.some(value=>value.startsWith('type=volume,source=merchora-manual-')))durable.add(id);
  return id;
}
export async function until(name,probe){
  for(let i=0;i<90;i++){
    try{if(await probe())return;}catch{}
    await sleep(1000);
  }
  throw Error(name+' did not become ready');
}

export function sql(id,statement,database='merchora'){
  return docker(['exec','-i',id,'psql','-X','-qAt','-v','ON_ERROR_STOP=1','-U','postgres','-d',database],statement);
}

export async function database(name,mount=[]){
  const id=start(name,'postgres:17-alpine',[],mount,{POSTGRES_DB:'merchora',POSTGRES_PASSWORD:secret()});
  await until(name,()=>docker(['exec',id,'pg_isready','-h','127.0.0.1','-U','postgres']).includes('accepting'));
  return id;
}

const gatewayConfig=`{
  admin off
  auto_https disable_redirects
  skip_install_trust
}
https://media.${domain} {
  tls internal
  reverse_proxy objects:9000
}
https://copy.${domain} {
  tls internal
  reverse_proxy copy:9000
}
https://${domain} {
  tls internal
  header {
    -Server
    X-Content-Type-Options nosniff
    Referrer-Policy no-referrer
    Cache-Control no-store
  }
  @identity path /realms/* /resources/*
  reverse_proxy @identity identity:8080
  reverse_proxy /health/* api:8080
  reverse_proxy /api/* gateway:8080
  handle_path /recovered/* {
    reverse_proxy recovered:8080
  }
  @closed not path /realms/* /resources/* /health/* /api/* /recovered/*
  respond @closed 404
}`;

export function networkStart(){
  docker(['network','create','--internal','--label',label+'='+owner,network]);
  created=true;
}

export function transport(port,ca){
  return (path,{method='GET',token,body,type='application/json',revision}={})=>new Promise((resolve,reject)=>{
    const req=https.request({host:'127.0.0.1',port,path,servername:domain,ca,method,agent:false,
      headers:{Host:domain,...(revision?{'X-Draft-Revision':revision}:{}),...(token?{Authorization:'Bearer '+token}:{}),...(body?{'Content-Type':type}:{})}},res=>{
      const chunks=[];let size=0;
      res.on('data',chunk=>{chunks.push(chunk);size+=chunk.length;if(size>1048576)res.destroy(Error('Oversize'));});
      res.on('error',reject);
      res.on('end',()=>resolve({status:res.statusCode,headers:res.headers,bytes:Buffer.concat(chunks),text:Buffer.concat(chunks).toString(),cert:res.socket.getPeerCertificate()}));
    });
    req.on('error',reject);
    req.setTimeout(6000,()=>req.destroy(Error('Timeout')));
    req.end(body);
  });
 }

export async function deploy(realms,sessions=null,local=null){
  networkStart();
  const mount=name=>local?local.mount(name):[];
  const realmPassword=local?.realmPassword??secret();
  async function identityDb(host){
    const id=await database(host,mount(host));
    if(local?.ready)return id;
    sql(id,`CREATE ROLE realm_service LOGIN PASSWORD '${realmPassword}';
      ALTER DATABASE merchora OWNER TO realm_service;`);
    return id;
  }
  const realmDb=await identityDb('realm-db');
  const identitySettings=host=>({KC_DB:'postgres',KC_DB_USERNAME:'realm_service',KC_DB_PASSWORD:realmPassword,
    KC_DB_URL:'jdbc:postgresql://'+host+':5432/merchora'});
  const image='quay.io/keycloak/keycloak:26.4.7';
  const kc=start('identity',image,
    ['-c','mkdir -p /opt/keycloak/data/import; until test -f /tmp/ready; do sleep 1; done; exec /opt/keycloak/bin/kc.sh start-dev --import-realm --proxy-headers=xforwarded --hostname=https://'+domain],
    ['--entrypoint','/bin/bash'],identitySettings('realm-db'));
  if(!local?.ready)for(const realm of realms)docker(['exec','-i',kc,'/bin/bash','-c',
    'cat > /opt/keycloak/data/import/'+realm.realm+'-realm.json'],JSON.stringify(realm));
  docker(['exec',kc,'touch','/tmp/ready']);
  const proxy=start('edge','caddy:2.11.9-alpine',['-c','until test -f /tmp/config; do sleep 1; done; exec caddy run --config /tmp/config --adapter caddyfile'],
    ['--entrypoint','sh','--network-alias',domain,'--network-alias','media.'+domain,'--network-alias','copy.'+domain,'-p','127.0.0.1::443']);
  docker(['network','connect','bridge',proxy]);
  docker(['exec','-i',proxy,'sh','-c','cat > /tmp/tmpfile && mv /tmp/tmpfile /tmp/config'],gatewayConfig+'\n');
  const port=Number(docker(['port',proxy,'443/tcp']).match(/^127\.0\.0\.1:(\d+)$/)?.[1]);
  if(!port)throw Error('Expected loopback HTTPS');
  let ca;
  await until('Private CA',()=>ca=docker(['exec',proxy,'cat','/data/caddy/pki/authorities/local/root.crt']));
  const db=await database('db',mount('db'));
  if(!local?.ready)sql(db,readFileSync('.artifacts/staging/schema.sql'));
  console.log(local?.ready?'Retained schema reopened':'Isolated schema migrated');
  const http=transport(port,ca);
  const issuer='https://'+domain+'/realms/';
  const provision=id=>docker(['exec','-i',id,'sh','-c','cat >/tmp/stage.crt && touch /tmp/ready'],ca+'\n');
  const launch=(name,project,env)=>{
    const id=start(name,runtime,['-c','until test -f /tmp/ready; do sleep 1; done; exec dotnet '+project+'.dll'],
      ['--entrypoint','sh','-w','/app','--user','app','--read-only','--cap-drop','ALL',
        '--tmpfs','/tmp:rw,nosuid,nodev,size=64m,mode=1777','--mount',
        'type=bind,readonly,source='+resolve('.artifacts/staging',project)+',target=/app'],{ASPNETCORE_ENVIRONMENT:'Staging',HOME:'/tmp',DOTNET_EnableDiagnostics:'0',
      ASPNETCORE_URLS:'http://+:8080',AllowedHosts:domain+';api;gateway',Logging__LogLevel__Default:'Warning',...env});
    const settings=JSON.parse(docker(['inspect','--format','{{json .HostConfig}}',id]));
    if(!settings.ReadonlyRootfs || !settings.CapDrop.includes('ALL') ||
        !settings.SecurityOpt.some(o=>o.startsWith('no-new-privileges')))throw Error('Runtime isolation missing');
    provision(id);
    return id;
  };
  const password=local?.apiPassword??secret();
  const grant=id=>sql(id,`CREATE ROLE staging_api LOGIN PASSWORD '${password}';
    GRANT SELECT ON "__EFMigrationsHistory","UserProfiles","SellerProfiles","Tenants","TenantMembers","Stores",
      "StoreMembers","StoreMemberships","StoreConfigurations","StudioDrafts","StudioFacts","StudioEvidence",
      "StudioBlocks","StudioAngles","StudioReceipts","StudioOriginals","CommercialEvents" TO staging_api;
    GRANT INSERT,UPDATE ON "UserProfiles","SellerProfiles","Tenants","TenantMembers","Stores","StoreMembers","StudioDrafts","StudioFacts","StudioOriginals" TO staging_api;
    GRANT INSERT ON "StudioEvidence","CommercialEvents" TO staging_api;`);
  if(!local?.ready)grant(db);
  const storage={};
  for(const name of ['objects','copy']){
    const user=local?.mediaUser??secret().slice(0,18),key=local?.mediaKey??secret();
    start(name,'minio/minio:RELEASE.2025-07-23T15-54-02Z',['server','/data'],local&&name==='objects'?mount(name):['--tmpfs','/data:rw,size=96m'],
      {MINIO_ROOT_USER:user,MINIO_ROOT_PASSWORD:key});
    const mc=(args,input)=>docker(['run','--rm','-i','--pull=never','--network',network,'-e','MC_HOST_private',
      'minio/mc:RELEASE.2025-07-21T05-28-08Z',...args],input,
      {MC_HOST_private:'http://'+user+':'+key+'@'+name+':9000'},true);
    await until('Private storage',()=>{mc(['mb','--ignore-existing','private/originals']);return true;});
    storage[name]={mc,config:{StudioStorage__Endpoint:'https://'+(name==='copy'?'copy.':'media.')+domain,
      StudioStorage__Bucket:'originals',StudioStorage__AccessKey:user,StudioStorage__SecretKey:key}};
  }
  if(sessions&&!local?.ready)sql(db,`GRANT SELECT,INSERT,UPDATE ON "PhotoVersions","PhotoApprovals","SourceShops","DraftSources",
    "PurchaseCosts","SourcingAvailability","ProductVariants","CatalogProducts","PreviewOrders" TO staging_api;
    GRANT SELECT ON "SourceDocuments","OrderActivityReads" TO staging_api;`);
  if(sessions?.web&&!local?.ready)sql(db,'GRANT INSERT,UPDATE ON "OrderActivityReads" TO staging_api;');
  if(local&&!local.ready)sql(db,'GRANT INSERT,UPDATE ON "StudioBlocks","StudioAngles","SourceDocuments" TO staging_api;');
  const online=role=>sessions?{StagingSessions__Mode:'Online',StagingSessions__Purpose:role,
    StagingSessions__Secret:sessions[role],...(sessions.web&&role==='seller'?{StagingSessions__Web:'Enabled'}:{})}:{};
  const launchApi=(name,host,settings={})=>launch(name,'Merchora.Api',{
    ...online(name==='shopping'?'customer':'seller'),...settings,
    ...storage[name==='recovered'?'copy':'objects'].config,SSL_CERT_FILE:'/tmp/stage.crt',Identity__Authority:issuer+'seller',
    CustomerIdentity__Issuer:issuer+'customer',Commerce__Mode:'PrivateSimulation',
    ConnectionStrings__Platform:'Host='+host+';Database=merchora;Username=staging_api;Password='+password+';SSL Mode=Disable'});
  const api=launchApi('api','db');
  const routes=sessions?{
    ...(sessions.web?{
      ReverseProxy__Routes__reports__ClusterId:'reports',
      ReverseProxy__Routes__reports__Match__Path:'/api/commerce/simulation/{**rest}',
      ReverseProxy__Routes__reports__Order:'-2',
      ReverseProxy__Clusters__reports__Destinations__local__Address:'http://reports:8080'
    }:{}),
    ReverseProxy__Routes__customer__ClusterId:'shopping',
    ReverseProxy__Routes__customer__Match__Path:'/api/customer/{**rest}',
    ReverseProxy__Routes__customer__Order:'-1',
    ReverseProxy__Clusters__shopping__Destinations__local__Address:'http://shopping:8080'
  }:{};
  const gateway=launch('gateway','Merchora.Gateway',{...routes,ReverseProxy__Clusters__platform__Destinations__local__Address:'http://api:8080'});
  const ready=(prefix="")=>until('API readiness',async()=> (await http(prefix+'/health/ready')).status===200);
  await ready();
  const guest=sessions?'/api/account/profile':'/api/customer/account';
  await until('Gateway guest denial',async()=> (await http(guest)).status===401);
  console.log('Staging TLS, readiness and guest denial passed');
  const denied=await http(guest);
  if(denied.headers["x-content-type-options"]!=="nosniff" || denied.headers.server || denied.headers["cache-control"]!=="no-store")throw Error("Ingress privacy headers");
  console.log("Read-only runtimes, capability drops and private ingress passed");
  const stopIdentity=()=>{
    if(docker(['inspect','--format','{{index .Config.Labels "merchora.stage"}}',kc])!==owner)
      throw Error('Unknown identity container');
    docker(['stop','--time','25',kc]);
    return realmDb;
  };
  const restoreIdentity=async restore=>{
    const replacement=await identityDb('restored-realms');
    restore(replacement);
    start('restored-identity',image,['start-dev','--proxy-headers=xforwarded','--hostname=https://'+domain],
      ['--network-alias','identity'],identitySettings('restored-realms'));
    await ready();
  };
  const shopping=sessions?async(tenant,store,seller,buyer,partner)=>{
    const bindings={CustomerShopping__Mode:'Isolated',CustomerShopping__Tenant:tenant,
      CustomerShopping__Store:store,CustomerShopping__SellerIssuer:issuer+'seller',
      CustomerShopping__SellerSubject:seller,CustomerShopping__Subjects__0:buyer,
      ...(partner?{CustomerShopping__Partners__0__Tenant:partner.tenant,CustomerShopping__Partners__0__Store:partner.store,
        CustomerShopping__Partners__0__SellerIssuer:issuer+'seller',CustomerShopping__Partners__0__SellerSubject:partner.subject}:{})};
    const id=launchApi('shopping','db',{AllowedHosts:'shopping',...bindings});
    const reports=partner?launchApi('reports','db',{AllowedHosts:'reports',...bindings}):null;
    const wait=()=>until('Shopping process',async()=> (await http('/api/customer/orders')).status===401);
    await wait();
    const reportsReady=()=>until('Seller ledger',async()=>
      (await http('/api/commerce/simulation/'+tenant+'/stores/'+store+'/split-payments')).status===401);
    if(reports)await reportsReady();
    return async(all=false)=>{
      docker(['restart',id]);provision(id);await wait();
      if(all&&reports){docker(['restart',reports]);provision(reports);await reportsReady();}
    };
  }:null;
  return {shopping,ca,stopIdentity,restoreIdentity,restartApi:()=>{docker(["restart",api]);provision(api);},api,gateway,db,storage,http,port,issuer,ready,openReplica:async id=>{
    grant(id);
    launchApi('recovered','replica');
    await ready('/recovered');
  }};
}

export function cleanup(){
  if(process.exitCode){
    for(const id of containers){
      const logs=spawnSync('docker',['logs','--tail','100',id],{encoding:'utf8',windowsHide:true,timeout:5000});
      const matches=(String(logs.stdout)+String(logs.stderr)).match(/permission denied for (?:table|sequence) [A-Za-z0-9_]+|[A-Za-z0-9.]+Exception\b|AccessDenied|SignatureDoesNotMatch/g);
      if(matches)console.error([...new Set(matches)].slice(-7).join(' '));
    }
  }
  const failed=[];
  for(const id of containers.reverse()){
    try{
      if(docker(['inspect','--format','{{index .Config.Labels "merchora.stage"}}',id])!==owner)throw Error();
      if(durable.has(id))docker(['stop','--time','30',id]);
      docker(['rm','-fv',id]);
    }catch{failed.push(id.slice(0,12));}
  }
  if(created){
    try{
      if(docker(['network','inspect','--format','{{index .Labels "merchora.stage"}}',network])!==owner)throw Error();
      docker(['network','rm',network]);
    }catch{failed.push(network);}
  }
  if(failed.length)throw Error('Review owned cleanup '+failed.join(','));
  if(docker(['ps','-aq','--filter','label='+label+'='+owner]) ||
     docker(['network','ls','-q','--filter','label='+label+'='+owner]))throw Error('Residual staging resources');
  console.log('Owned staging resources removed');
}
