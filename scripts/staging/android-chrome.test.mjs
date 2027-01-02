import test from 'node:test';
import assert from 'node:assert/strict';
import {chrome,chromeCommand,installChrome,prepareChrome} from './android-chrome.mjs';

const old=Buffer.alloc(32,1).toString('base64'),fresh=Buffer.alloc(32,2).toString('base64');
const legacy='chrome --no-first-run --disable-fre --no-default-browser-check --remote-debugging-socket-name=chrome_devtools_remote --host-resolver-rules="MAP stage.merchora.invalid 127.0.0.1:18443" --ignore-certificate-errors-spki-list='+old+'\n';
const manual=['emulator-5562','MerchoraManual14',{}];

function fixture(file=null,app='null',wait='0'){
  const state={file,app,wait,writes:[]};
  state.shell=(...args)=>{
    const [cmd,action]=args;
    if(cmd.startsWith('if [ -L'))return state.file===null?'absent':Buffer.from(state.file).toString('base64');
    if(cmd==='settings')return args[3]==='debug_app'?state.app:state.wait;
    state.writes.push(cmd==='am'?action:cmd);
    if(cmd.startsWith('set -C;')){
      assert.equal(state.file,null);
      state.file=cmd.split("'")[1]+'\n';
    }else if(action==='set-debug-app'){
      assert.ok(state.file);
      state.app=chrome;
      if(state.interrupt)throw Error('interrupted');
    }else if(action==='clear-debug-app'){
      if(!state.failedClear)state.app='null';
    }else if(cmd==='rm')state.file=null;
    else assert.equal(action,'force-stop');
  };
  return state;
}

test('manual recovery accepts the exact previous launcher format and rotates the pin',()=>{
  assert.equal(chromeCommand(old)+'\n',legacy);
  for(const app of [chrome,'null']){
    const s=fixture(legacy,app);
    prepareChrome(s.shell,...manual);
    assert.equal(s.file,null);
    assert.equal(s.app,'null');
    const release=installChrome(s.shell,fresh);
    assert.equal(s.file,chromeCommand(fresh)+'\n');
    assert.equal(s.app,chrome);
    release();
    release();
    assert.equal(s.file,null);
    assert.equal(s.app,'null');
  }
});

test('no mutation for other devices, profiles, debug apps or mismatched files',()=>{
  for(const args of [['emulator-5554',manual[1],{}],[manual[0],'Other',{}],[manual[0],manual[1],null]]){
    const s=fixture(legacy,chrome);
    assert.throws(()=>prepareChrome(s.shell,...args));
    assert.deepEqual(s.writes,[]);
  }
  for(const s of [fixture(null,chrome),fixture(legacy,'other'),fixture(legacy,chrome,'1'),
    fixture(legacy.trim()),fixture(legacy+'extra'),fixture(legacy.replace('stage.','other.')),
    fixture(legacy.replace(old,'not-a-pin')),fixture(''),fixture('other flags')]){
    assert.throws(()=>prepareChrome(s.shell,...manual));
    assert.deepEqual(s.writes,[]);
  }
});

test('failed setup rolls back and failed clearing leaves recoverable ownership evidence',()=>{
  const s=fixture();
  prepareChrome(s.shell,...manual);
  assert.deepEqual(s.writes,[]);
  s.interrupt=true;
  assert.throws(()=>installChrome(s.shell,fresh),/interrupted/);
  assert.equal(s.file,null);
  assert.equal(s.app,'null');
  s.interrupt=false;
  const release=installChrome(s.shell,fresh);
  s.failedClear=true;
  assert.throws(release);
  assert.ok(s.file);
  s.failedClear=false;
  prepareChrome(s.shell,...manual);
  assert.equal(s.file,null);
});

test('cleanup refuses a changed pin and another debug owner',()=>{
  for(const change of [{file:legacy},{app:'other'},{file:null}]){
    const s=fixture();
    const release=installChrome(s.shell,fresh);
    Object.assign(s,change);
    s.writes=[];
    assert.throws(release);
    assert.deepEqual(s.writes,[]);
  }
});
