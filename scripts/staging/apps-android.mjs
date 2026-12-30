import {execFileSync} from 'node:child_process';
import {setTimeout as delay} from 'node:timers/promises';
import {chromium} from './apps-web.mjs';
import {domain,until} from './stack.mjs';
import {verify} from './identity.mjs';

const device=process.argv[2],pkg='dev.merchora.customer',chrome='com.android.chrome';
const adb=(...args)=>execFileSync('adb',['-s',device,...args],{encoding:'utf8',windowsHide:true,timeout:45000,stdio:['ignore','pipe','pipe']}).trim();
const shell=(...args)=>adb('shell',...args);
function write(path,data){
  execFileSync('adb',['-s',device,'shell','run-as',pkg,'tee','cache/'+path],{input:data,windowsHide:true,stdio:['pipe','ignore','pipe']});
}
const pause=()=>shell('am','force-stop',pkg);
const start=()=>shell('am','start','-W','-n',pkg+'/.MainActivity');
function state(){try{return shell('run-as',pkg,'cat','cache/state');}catch{return '';}}
async function wait(name){
  for(let i=0;i<130;i++){
    if(state()===name){console.log('Android · '+name);return;}
    await delay(450);
  }
  throw Error('Android timeout '+name);
}
async function login(user,issuer,port,manual=false){
  await until('Chrome CDP',async()=> (await fetch('http://127.0.0.1:'+port+'/json/version')).ok);
  let browser;
  for(let i=0;i<6;i++){
    if(manual && state()==='catalog')return;
    try{
      browser=await chromium.connectOverCDP('http://127.0.0.1:'+port,{timeout:5000});
      break;
    }catch{await delay(500);}
  }
  verify(browser,'Android Chrome debugging connection unavailable');
  try{
    for(let i=0;i<90;i++){
      if(manual && state()==='catalog')return;
      for(const page of browser.contexts().flatMap(c=>c.pages())){
        if(!page.url().startsWith(issuer+'/')||!await page.locator('#username').isVisible())continue;
        const query=new URL(page.url()).searchParams;
        verify(query.get('client_id')==='merchora-customer-mobile' && query.get('redirect_uri')==='dev.merchora.customer:/oauthredirect'
          && query.get('code_challenge_method')==='S256' && query.get('state'),'Customer auth binding');
        await page.locator('#username').fill(user.username);
        await page.locator('#password').fill(user.credentials[0].value);
        await page.locator('#kc-login').evaluate(button=>button.form.requestSubmit(button));
        console.log('Android Chrome submitted Keycloak PKCE sign-in');
        return;
      }
      await delay(400);
    }
    throw Error('Android Keycloak page unavailable');
  }finally{await browser.close();}
}

export async function android(stack,user,edgePin,action,manual=null){
  const expected=manual?/^MerchoraManual14$/:/^MerchoraFull[A-Za-z0-9]+$/;
  verify(/^emulator-\d+$/.test(device)&&expected.test(adb('emu','avd','name').split(/\s/)[0])
    && shell('getprop','ro.kernel.qemu')==='1'&&shell('getprop','sys.boot_completed')==='1','Dedicated MerchoraFull AVD required');
  verify((manual||!shell('pm','list','packages',pkg))&&!adb('reverse','--list').includes('tcp:18443'),'Use an empty staging emulator');
  verify(!shell('if [ -e /data/local/tmp/chrome-command-line ]; then echo present; fi') &&
    ['null',''].includes(shell('settings','get','global','debug_app')),'Existing Chrome debug state');
  let installed=false,mapped=false,debug=false,port;
  try{
    verify(adb('install','-t',...(manual?['-r']:[]),manual?'.artifacts/manual/customer.apk':'apps/customer-mobile/build/app/outputs/flutter-apk/app-debug.apk').includes('Success'),'APK installation');
    installed=true;
    if(manual){
      shell('run-as',pkg,'rm','-f','cache/state','cache/manual-verify');
      if(manual.verify)write('manual-verify','1');
    }
    write('stage.crt',stack.ca+'\n');
    adb('reverse','tcp:18443','tcp:'+stack.port);
    mapped=true;
    if(!manual||manual.verify)port=adb('forward','tcp:0','localabstract:chrome_devtools_remote');
    shell('am','force-stop',chrome);
    shell('am','set-debug-app','--persistent',chrome);
    debug=true;
    shell("echo 'chrome --no-first-run --disable-fre --no-default-browser-check --remote-debugging-socket-name=chrome_devtools_remote --host-resolver-rules=\"MAP "+domain+" 127.0.0.1:18443\" --ignore-certificate-errors-spki-list="+edgePin+"' > /data/local/tmp/chrome-command-line");
    shell('am','start','-a','android.intent.action.VIEW','-d','about:blank',chrome);
    await delay(3000);
    start();
    if(manual?.verify)await delay(5000);
    if(!manual||manual.verify&&state()!=='catalog')await login(user,stack.issuer+'customer',port,!!manual);
    if(manual?.verify)await wait('catalog');
    await action({wait,start,pause,done:name=>write(name+'.done','ok')});
  }finally{
    const errors=[];
    for(const clean of [()=>port&&adb('forward','--remove','tcp:'+port),()=>mapped&&adb('reverse','--remove','tcp:18443'),
      ()=>installed&&(manual?pause():adb('uninstall',pkg)),()=>installed&&manual&&shell('run-as',pkg,'rm','-f','cache/manual-verify'),()=>debug&&shell('am','force-stop',chrome),()=>debug&&shell('am','clear-debug-app'),
      ()=>debug&&shell('rm','-f','/data/local/tmp/chrome-command-line')]){
      try{clean();}catch{errors.push('cleanup');}
    }
    if(errors.length)throw Error('Check Android cleanup');
  }
}
