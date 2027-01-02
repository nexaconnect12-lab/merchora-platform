import {execFileSync} from 'node:child_process';
import {mkdirSync,writeFileSync,readFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {candidate} from './stores.mjs';
import {revision} from './freeze.mjs';
import {objectives} from './targets.mjs';
import {digest,hex} from './evidence.mjs';

const common=['authorizedEmptyInstallation','verifiedSignedBuild','privateTls','coldStart',
  'signInCallback','cancelSignIn','otherAppIsolation','permissionDenialAndRetry',
  'backgroundResume','networkLossAndRetry','coldRestart','sessionExpiry','logout',
  'secondAccountIsolation','privateDiagnostics','appSwitcherPrivacy'];
const workflows={
  seller:['sellerSetup','privateStoreSettings','restartPreservesSettings'],
  customer:['privateCatalog','stockChange','duplicateSafeCheckout','tracking']
};
const cleanup=['serverSessionRevoked','fixtureDataDisposed','installationRemoved','trustUnchanged','blockersRetested'];
const frozen=path=>execFileSync('git',['--no-lazy-fetch','show',revision+':'+path],{encoding:'utf8',windowsHide:true});

export function prepare(read=frozen){
  const rows=[];
  for(const app of ['seller','customer']){
    const {id,version}=candidate(app,read);
    const root='apps/'+app+'-mobile/';
    const gradle=read(root+'android/app/build.gradle.kts');
    const plist=read(root+'ios/Runner/Info.plist').replace(/\s/g,'');
    if(!gradle.includes('manifestPlaceholders["appAuthRedirectScheme"] = "'+id+'"')||
       !plist.includes('<key>CFBundleURLSchemes</key><array><string>'+id+'</string></array>'))
      throw Error('Callback scheme mismatch');
    const vault=digest(read(root+'integration_test/platform_storage_test.dart'));
    for(const os of ['ios','android']){
      const checks=[...common,os==='ios'?'keychain':'keystore',...workflows[app],...cleanup];
      rows.push({app,os,id,version,vaultTestSha256:vault,minimumMajor:objectives.minimumOS[os],
        model:null,osVersion:null,testerRole:null,testedUtc:null,buildSha256:null,physical:null,
        coldStartMs:null,screenResponseMs:null,checks:Object.fromEntries(checks.map(k=>[k,'deferred']))});
    }
  }
  return {schema:1,revision,decision:'HOLD',hardwareAuthorized:false,distribution:false,
    coldStartLimitMs:objectives.coldStartMs,screenResponseLimitMs:objectives.screenResponseMs,rows};
}

// Structural checks only. A passing worksheet never authorizes installation or release.
export function inspect(packet,expected,pins){
  const gaps=[];
  if(Object.keys(packet).some(k=>!Object.hasOwn(expected,k))||
    Object.keys(expected).some(k=>k!=='rows'&&expected[k]!==packet[k]))throw Error('Changed worksheet header');
  if(packet.revision!==revision||packet.schema!==1||!Array.isArray(packet.rows)||packet.rows.length!==4)
    throw Error('Invalid device matrix');
  const used=new Set();
  for(const row of expected.rows){
    const key=row.app+'-'+row.os;
    const entries=packet.rows.filter(r=>r.app===row.app&&r.os===row.os);
    if(entries.length!==1)throw Error('Missing or duplicate pairing');
    const r=entries[0];
    if(Object.keys(r).some(k=>!Object.hasOwn(row,k))||
       Object.keys(r.checks).some(k=>!Object.hasOwn(row.checks,k)))throw Error('Unexpected evidence fields');
    if(r.minimumMajor!==row.minimumMajor||r.id!==row.id||r.version!==row.version||r.vaultTestSha256!==row.vaultTestSha256||
       !hex(r.buildSha256)||r.buildSha256!==pins?.[key]||used.has(r.buildSha256))gaps.push(key+'.build');
    used.add(r.buildSha256);
    if(r.physical!==true||typeof r.osVersion!=='string'||!/^\d{1,2}(\.\d{1,3}){0,2}$/.test(r.osVersion)||
       Number.parseInt(r.osVersion,10)<row.minimumMajor||typeof r.model!=='string'||!r.model.trim()||/emulator|simulator/i.test(r.model)||
       r.testerRole!=='mobile-qa'||typeof r.testedUtc!=='string'||!r.testedUtc.endsWith('Z')||
       !Number.isFinite(Date.parse(r.testedUtc))||Date.parse(r.testedUtc)>Date.now())gaps.push(key+'.device');
    for(const field of ['coldStartMs','screenResponseMs']){
      if(!Number.isFinite(r[field])||r[field]<=0||r[field]>objectives[field])gaps.push(key+'.'+field);
    }
    for(const check of Object.keys(row.checks))if(r.checks[check]!=='pass')gaps.push(key+'.'+check);
  }
  return {decision:'HOLD',gaps};
}

if(process.argv[1]===fileURLToPath(import.meta.url)){
  const expected=prepare();
  const dir='.artifacts/devices/'+revision;
  if(process.argv[2]==='--check'){
    const read=name=>JSON.parse(readFileSync(dir+'/'+name+'.json'));
    const result=inspect(read('results'),expected,read('build-pins'));
    console.log(JSON.stringify(result));
    if(result.gaps.length)process.exitCode=2;
  }else{
    mkdirSync(dir,{recursive:true});
    // Only the generated blank template is refreshed. Operator results stay separate.
    writeFileSync(dir+'/template.json',JSON.stringify(expected,null,2)+'\n');
    console.log(dir+'/template.json',expected.rows.length,'deferred pairings. HOLD');
  }
}
