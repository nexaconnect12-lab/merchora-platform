import assert from 'node:assert/strict';
import { request } from './ios-native-fixture.mjs';
import { fork } from 'node:child_process';
import { createHash, randomBytes } from 'node:crypto';
import { once } from 'node:events';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

export async function acceptConsent({delivery,id, directory, tokens, contexts, metadata, api, check, control, withdrawal,
  children, stop, pass, phase, privateValues, allow}) {
  const random = () => randomBytes(32).toString('hex');
  const digest = s => createHash('sha256').update(s).digest('hex');
  const sessions = Object.fromEntries(['Candidate','Operator'].map(role =>
    [role,{handle:random(),until:tokens[role].claims.exp*1000}]));
  const key = random();
  const {policy,binding} = metadata;
  assert.match(binding,/^[a-f0-9]{64}$/);
  assert.match(policy,/Policy 1, text 2/);
  const sensitive = [...privateValues,key,binding,metadata.candidatePermit,...Object.values(sessions).map(s=>s.handle)];
  let child,port=0,url,withdrawalHash,failed=false;
  let admissionLost=false,preview;
  async function dispatch(message) {
    assert.equal(message.binding,binding);
    const candidate = {purpose:'Candidate'};
    switch (message.action) {
      case 'prepare':
        await check('prepare',metadata.prepare);
        preview=(await control('preview-informed')).preview;
        assert.match(preview,/^[a-f0-9]{64}$/);
        sensitive.push(preview);
        break;
      case 'confirm':
        assert.equal((await control('confirm-'+preview)).accepted,true);
        break;
      case 'admit':
        await check('acquire',metadata.acquire);
        assert.equal((await check('admit',metadata.acquire)).Replayed,false);
        admissionLost=true;
        return {lost:true};
      case 'recover':
        assert.equal((await check('admit',metadata.acquire)).Replayed,true);
        break;
      case 'preview': {
        const selected = await check('withdrawal-preview',metadata.candidatePreview,candidate);
        const body = withdrawal('Candidate',selected);
        withdrawalHash = digest(body);
        return {withdrawal:body};
      }
      case 'withdraw':
      case 'retry': {
        assert.equal(digest(message.withdrawal),withdrawalHash);
        const result = await api('withdraw',message.withdrawal,candidate);
        assert.equal(result.headers['cache-control'],'no-store');
        if (result.status===503) return {uncertain:true};
        if (result.status===403) return {denied:true};
        assert.equal(result.status,200);
        assert.equal(result.body.OperationId,JSON.parse(message.withdrawal).Request.OperationId);
        break;
      }
      default: throw Error();
    }
    return {};
  }
  async function close() {
    if (!child) return;
    await stop(child);
    children.delete(child);
    child=null;
  }
  async function start(probeWrongKey=false) {
    await close();
    child = fork(new URL('./source-consent-host.mjs',import.meta.url),[],{
      windowsHide:true,stdio:['ignore','ignore','ignore','ipc'],env:{},execArgv:[]
    });
    children.add(child);
    if (probeWrongKey) {
      const exited=once(child,'exit',{signal:AbortSignal.timeout(5000)});
      child.send({id,key:random(),binding,policy,sessions,port,resume:true});
      assert.equal((await exited)[0],1);
      return;
    }
    const ready = once(child,'message',{signal:AbortSignal.timeout(10000)});
    child.send({id,key,binding,policy,sessions,port,resume:port!==0});
    const [reply] = await ready;
    if (port) assert.equal(reply.port,port);
    port=reply.port;
    assert.ok(Number.isInteger(port) && port>1024);
    const current=child;
    current.on('message',async message=>{
      try { current.send(await dispatch(message)); }
      catch (error) {
        failed=true;
        for (const line of String(error.stack).matchAll(/source-consent-browser\.mjs:(\d+):/g))
          console.error('CONSENT_RPC_LINE: '+line[1]);
        if(current.connected) current.send({error:true});
      }
    });
    url='https://127.0.0.1:'+port+'/consent';
    allow(new URL(url).origin);
  }
  const pages = {};
  async function visit(role,expected) {
    const p=pages[role];
    const res=await p.goto(url);
    assert.equal(res.status(),200);
    assert.equal(res.headers()['cache-control'],'no-store');
    assert.ok((await p.content()).includes(policy));
    assert.match(await p.getByRole('status').innerText(),expected);
    const visible=await p.content()+await p.evaluate(()=>JSON.stringify([localStorage,sessionStorage,document.cookie]));
    assert.ok(!sensitive.some(s=>visible.includes(s)) && !/eyJ[\w-]+\.eyJ/.test(visible));
    assert.equal(failed,false);
  }
  const click=async(role,label,confirm=false)=>{
    const p=pages[role];
    if (confirm) {
      assert.equal(await p.getByRole('checkbox').isChecked(),false);
      await p.getByRole('checkbox').check();
    }
    const lost=label==='Confirm admission';
    const posted=lost ? null
      : p.waitForResponse(r=>r.url()===url && r.request().method()==='POST');
    await p.getByRole('button',{name:label,exact:true}).click();
    if (!lost) {
      const status=(await posted).status();
      if (status!==303) console.error('CONSENT_FORM_STATUS: '+status);
      assert.equal(status,303);
    }
    assert.equal(failed,false);
  };
  async function reject(role,body,origin=new URL(url).origin) {
    const res=await request(url,{ca:readFileSync(join(directory,'ca.pem')),method:'POST',body,headers:{'content-length':Buffer.byteLength(body),cookie:'__Host-s5='+sessions[role].handle,origin,'content-type':'application/x-www-form-urlencoded'}});
    assert.equal(res.status,403);
  }
  try {
    phase('informed-selection');
    await control('stage-informed');
    await start();
    for(const role of Object.keys(sessions)) {
      const context=contexts.get(role);
      await context.addCookies([{name:'__Host-s5',value:sessions[role].handle,url,secure:true,httpOnly:true,sameSite:'Strict'}]);
      pages[role]=await context.newPage();
      pages[role].setDefaultTimeout(12000);
    }
    await visit('Operator',/No candidate/);
    await visit('Candidate',/No candidate/);
    assert.equal(await pages.Candidate.locator('form').count(),0);
    await control('verify',0,0);
    await click('Operator','Select generated candidate');
    await visit('Candidate',/consent required/);
    assert.equal((await control('confirm-'+random())).accepted,false);
    assert.equal((await control('confirm-'+binding)).accepted,false);
    await click('Candidate','Decline consent');
    await visit('Operator',/Consent declined/);
    assert.equal(await pages.Operator.locator('form').count(),0);
    await control('verify',0,0);
    await click('Candidate','Review again');
    const csrf=await pages.Candidate.locator('[name=csrf]').first().inputValue();
    const post='csrf='+csrf+'&action=confirm';
    await reject('Candidate',post);
    await reject('Candidate',post+'&agree=yes&scope=other');
    await reject('Candidate',post+'&agree=yes','https://invalid.test');
    await reject('Operator',post+'&agree=yes');
    await control('verify',0,0);
    const blocked=await api('acquire',metadata.acquire);
    assert.ok([403,503].includes(blocked.status));
    await check('admit',metadata.acquire,{},403);
    pass('explicit-selection-policy-session-and-csrf-denials');
    phase('informed-confirmation');
    await click('Candidate','Confirm my consent',true);
    await reject('Candidate',post+'&agree=yes');
    assert.equal((await control('confirm-'+preview)).accepted,false);
    await visit('Operator',/Consent recorded/);
    await control('verify',0,0);
    pass('candidate-confirmation-without-auto-admission');
    phase('informed-admission-recovery');
    await click('Operator','Confirm admission',true);
    assert.ok(admissionLost);
    await control('verify',1,0);
    await start();
    await visit('Operator',/Admission outcome unknown/);
    await control('verify',1,0);
    const recoverToken=await pages.Operator.locator('[name=csrf]').inputValue();
    await click('Operator','Recover original admission');
    await visit('Candidate',/Admission recorded/);
    await control('verify',1,0);
    pass('lost-admission-response-process-restart-exact-recovery');
    await delivery?.enroll(binding,sessions,url,contexts);
    phase('informed-withdrawal');
    await click('Candidate','Review withdrawal');
    await click('Candidate','Keep consent');
    await control('verify',1,0);
    await click('Candidate','Review withdrawal');
    await visit('Candidate',/Withdraw consent/);
    await control('audit-fail');
    await click('Candidate','Confirm withdrawal',true);
    await visit('Candidate',/Withdrawal outcome unknown/);
    await control('verify',1,0);
    const journal=readFileSync(join(directory,'consent.bin'));
    assert.ok(![...sensitive,policy,'withdrawalPending'].some(value=>journal.includes(value)));
    await control('audit-restore');
    await start(true);
    assert.ok(journal.equals(readFileSync(join(directory,'consent.bin'))));
    await start();
    await visit('Candidate',/Withdrawal outcome unknown/);
    await control('verify',1,0);
    await click('Candidate','Retry original withdrawal');
    await visit('Candidate',/Consent withdrawn/);
    await control('verify',1,1);
    pass('withdrawal-cancellation-rollback-restart-and-original-retry');
    phase('informed-current-denial');
    await reject('Operator','csrf='+recoverToken+'&action=recover');
    await check('admit',metadata.acquire,{},403);
    await check('withdrawal-preview',metadata.candidatePreview,{purpose:'Candidate'},403);
    await start();
    await visit('Operator',/Consent withdrawn/);
    await visit('Candidate',/Consent withdrawn/);
    assert.equal(await pages.Candidate.locator('form').count(),0);
    assert.equal(await pages.Operator.locator('form').count(),0);
    await control('verify',1,1);
    pass('withdrawn-consent-current-denial-and-off-marker');
  } finally { await close(); }
}
