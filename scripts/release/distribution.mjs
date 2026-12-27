import {execFileSync} from 'node:child_process';
import {mkdirSync,readFileSync,renameSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {isDeepStrictEqual} from 'node:util';
import {candidate} from './stores.mjs';
import {revision,frozenInputs} from './freeze.mjs';
import {digest,hex} from './evidence.mjs';

const drafts={
  seller:{description:'Set up a private store and review store settings.',
    notes:'Private setup and settings evaluation with generated store data.',
    steps:['Sign in with a generated Seller account','Complete setup','Edit and reopen private store settings','Sign out'],
    data:['seller profile','private store details']},
  customer:{description:'Review your Customer account and sign out.',
    notes:'Private evaluation of sign-in and account access. No live purchasing.',
    steps:['Sign in with a generated Customer account','Review account access','Cancel and retry sign-in','Sign out'],
    data:['customer profile','test addresses','simulated orders']}
};
const channels={
  testflight:['appleTeam','provisioning','archiveValidation','exportReview','internalGroup','invitationAuthorization','installationReceipt'],
  appStore:['appleTeam','archiveValidation','exportReview','applePrivacy','ageRating','reviewerInstructions','localizedScreenshots'],
  googlePlay:['appSigning','uploadKeyCustody','signedBundle','targetCompatibility','dataSafety','contentRating','internalTrack','reviewerInstructions','localizedScreenshots']
};
const common=['identifierReservation','signingCustody','mergedPermissions','callbackRouting','brandApproval',
  'physicalAcceptance','privacyNotice','supportContact','accountDeletion','sdkReview','accessibility','releaseNotes'];
const blank=keys=>Object.fromEntries(keys.map(k=>[k,null]));

function png(bytes,size){
  if(bytes.length<24||bytes.subarray(0,8).toString('hex')!=='89504e470d0a1a0a'||
    bytes.toString('ascii',12,16)!=='IHDR'||bytes.readUInt32BE(16)!==size||bytes.readUInt32BE(20)!==size)
    throw Error('Unexpected icon header');
  return digest(bytes);
}

export function prepare(read){
  const packets=[];
  for(const app of Object.keys(drafts)){
    const root='apps/'+app+'-mobile/';
    const text=path=>read(path).toString('utf8');
    const meta=candidate(app,text);
    const config=text(root+'lib/config.dart');
    const entitlement=text(root+'ios/Runner/Runner.entitlements');
    const gradle=text(root+'android/app/build.gradle.kts');
    const plist=text(root+'ios/Runner/Info.plist').replace(/\s/g,'');
    if(!entitlement.includes('$(AppIdentifierPrefix)'+meta.id+'</string>')||
       !gradle.includes('manifestPlaceholders["appAuthRedirectScheme"] = "'+meta.id+'"')||
       !plist.includes('<key>CFBundleURLSchemes</key><array><string>'+meta.id+'</string></array>')||
       !['oauthredirect','logout'].every(p=>config.includes("'"+meta.id+':/'+p+"'")))
      throw Error('Review app identity and callback configuration');
    const iconRoot=root+'ios/Runner/Assets.xcassets/AppIcon.appiconset/';
    const marketing=JSON.parse(text(iconRoot+'Contents.json')).images.filter(i=>i.idiom==='ios-marketing');
    if(marketing.length!==1||marketing[0].size!=='1024x1024'||marketing[0].scale!=='1x'||
       !/^[\w@.-]+\.png$/.test(marketing[0].filename))throw Error('Review marketing icon');
    const iosIcon=png(read(iconRoot+marketing[0].filename),1024);
    const androidIcon=png(read(root+'android/app/src/main/res/mipmap-xxxhdpi/ic_launcher.png'),192);
    const permissions=[...text(root+'android/app/src/main/AndroidManifest.xml')
      .matchAll(/<uses-permission\b[^>]*android:name="([^"]+)"/g)].map(m=>m[1]);
    const {data,...copy}=drafts[app];
    for(const [channel,specific] of Object.entries(channels)){
      const os=channel==='googlePlay'?'android':'ios';
      packets.push({app,os,channel,...meta,iconSha256:os==='ios'?iosIcon:androidIcon,
        sourcePermissions:os==='android'?permissions:null,
        draft:{locale:'en',...copy,privacyUrl:null,supportUrl:null},
        disclosureReview:['account identity','secure session storage','diagnostics','third-party SDKs',...data]
          .map(category=>({category,...blank(['collection','purpose','retention','sharing','deletion'])})),
        evidence:blank([...common,...specific])});
    }
  }
  const sharedIcons=['ios','android'].filter(os=>new Set(packets.filter(p=>p.os===os).map(p=>p.iconSha256)).size===1);
  return {schema:1,revision,decision:'HOLD',uploads:false,invitations:false,publication:false,paidAI:false,
    sharedIcons,packets};
}

export function worksheet(plan){
  return {revision,planSha256:digest(JSON.stringify(plan)),rows:plan.packets.map(({app,channel,evidence})=>
    ({app,channel,artifact:null,evidence:{...evidence}}))};
}

// Evidence references are digests only. This check cannot certify signatures or authorize a transfer.
export function inspect(plan,results,pins){
  const expected=worksheet(plan);
  if(results.revision!==revision||results.planSha256!==expected.planSha256||
    !Array.isArray(results.rows)||results.rows.length!==expected.rows.length||
    !isDeepStrictEqual(Object.keys(results).sort(),Object.keys(expected).sort()))throw Error('Incorrect distribution scope');
  const gaps=[];
  const builds=new Set(plan.packets.map(p=>p.app+'-'+p.os));
  if(!isDeepStrictEqual(Object.keys(pins).sort(),[...builds].sort())||
    Object.values(pins).some(v=>!hex(v))||new Set(Object.values(pins)).size!==builds.size)
    throw Error('Expected four independently verified artifact digests');
  for(const {app,os,channel,evidence} of plan.packets){
    const matches=results.rows.filter(r=>r.app===app&&r.channel===channel);
    if(matches.length!==1||!isDeepStrictEqual(Object.keys(matches[0]).sort(),['app','artifact','channel','evidence']))
      throw Error('Missing or duplicate distribution row');
    const row=matches[0],key=app+'.'+channel;
    if(row.artifact!==pins[app+'-'+os])gaps.push(key+'.artifact');
    if(!isDeepStrictEqual(Object.keys(row.evidence).sort(),Object.keys(evidence).sort()))
      throw Error('Unexpected evidence fields');
    for(const field of Object.keys(evidence))if(!hex(row.evidence[field]))gaps.push(key+'.'+field);
  }
  return {decision:'HOLD',gaps};
}

export function writePreparation(dir,plan){
  for(const [name,data] of [['preparation',plan],['template',worksheet(plan)]]){
    const tmp=dir+'/'+name+'-'+process.pid+'.tmp';
    writeFileSync(tmp,JSON.stringify(data,null,2)+'\n',{flag:'wx',flush:true});
    renameSync(tmp,dir+'/'+name+'.json');
  }
}

if(process.argv[1]===fileURLToPath(import.meta.url)){
  const [pin,mode]=process.argv.slice(2);
  if(mode&&mode!=='--check')throw Error('Expected optional --check');
  frozenInputs(pin);
  const plan=prepare(path=>execFileSync('git',['--no-lazy-fetch','show',revision+':'+path],{windowsHide:true,maxBuffer:4194304}));
  const dir='.artifacts/distribution/'+revision;
  mkdirSync(dir,{recursive:true});
  if(mode){
    const read=name=>JSON.parse(readFileSync(dir+'/'+name+'.json'));
    const result=inspect(plan,read('results'),read('build-pins'));
    console.log(JSON.stringify(result));
    if(result.gaps.length)process.exitCode=2;
  }else{
    writePreparation(dir,plan);
    console.log(dir,plan.packets.length,'packets. Shared icons:',plan.sharedIcons,'HOLD');
  }
}
