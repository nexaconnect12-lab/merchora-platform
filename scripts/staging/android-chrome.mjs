import {domain} from './stack.mjs';

const file='/data/local/tmp/chrome-command-line';
export const chrome='com.android.chrome';
const prefix='chrome --no-first-run --disable-fre --no-default-browser-check --remote-debugging-socket-name=chrome_devtools_remote --host-resolver-rules="MAP '+domain+' 127.0.0.1:18443" --ignore-certificate-errors-spki-list=';
const conflict=()=>{throw Error('Existing Chrome debug state does not match this launcher. Nothing will be overwritten.')};

export function chromeCommand(pin){
  if(!/^[A-Za-z0-9+/]{43}=$/.test(pin)||Buffer.from(pin,'base64').toString('base64')!==pin)
    throw Error('Invalid staging certificate pin');
  return prefix+pin;
}

// Read exact bytes, including the final newline. Never follow a link or read an arbitrary large file.
function read(shell){
  const data=shell(`if [ -L ${file} ]; then echo unsafe; elif [ ! -e ${file} ]; then echo absent; elif [ -f ${file} ] && [ "$(stat -c %s ${file})" = ${prefix.length+45} ]; then base64 ${file}; else echo unsafe; fi`);
  const app=shell('settings','get','global','debug_app');
  const wait=shell('settings','get','global','wait_for_debugger');
  if(!['null','0'].includes(wait)||!['null',chrome].includes(app))conflict();
  if(data==='absent'){
    if(app!== 'null')conflict();
    return null;
  }
  const bytes=Buffer.from(data,'base64');
  const pin=bytes.toString().slice(prefix.length,-1);
  if(!bytes.toString().startsWith(prefix)||!bytes.equals(Buffer.from(chromeCommand(pin)+'\n')))conflict();
  return {app,pin};
}

function clear(shell,pin){
  const state=read(shell);
  if(!state)return;
  if(state.pin!==pin)conflict();
  shell('am','force-stop',chrome);
  if(state.app===chrome)shell('am','clear-debug-app');
  // Retain the identifying file if clearing failed, so the next boot can recover.
  const after=read(shell);
  if(after?.app!=='null'||after.pin!==pin)conflict();
  shell('rm','-f',file);
  if(read(shell))conflict();
}

export function prepareChrome(shell,device,avd,manual){
  const state=read(shell);
  if(!state)return;
  if(!manual||device!=='emulator-5562'||avd!=='MerchoraManual14')conflict();
  clear(shell,state.pin);
  console.log('Recovered interrupted MerchoraManual14 Chrome setup');
}

export function installChrome(shell,pin){
  const command=chromeCommand(pin);
  if(read(shell))conflict();
  shell('am','force-stop',chrome);
  // The file identifies the owner even if setup stops before set-debug-app.
  shell("set -C; echo '"+command+"' > "+file);
  try{
    if(read(shell)?.pin!==pin)conflict();
    shell('am','set-debug-app','--persistent',chrome);
    const state=read(shell);
    if(state?.app!==chrome||state.pin!==pin)conflict();
    return ()=>clear(shell,pin);
  }catch(error){
    clear(shell,pin);
    throw error;
  }
}
