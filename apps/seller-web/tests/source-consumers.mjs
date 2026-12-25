import assert from 'node:assert/strict';
import { request } from './ios-native-fixture.mjs';
import { sourceClient, sourceRealmName } from './source-provider-contract.mjs';

// A single RP-initiated session logout. No admin bearer, realm management or arbitrary URL.
export function providerSession({id,origin,ca,tokens,discovery,secrets}) {
  const target = tokens.Candidate;
  assert.ok(target.claims.sid && target.id_token);
  function endpoint(role,field,suffix) {
    const issuer=origin+'/realms/'+sourceRealmName(id,role);
    assert.equal(tokens[role].claims.iss,issuer);
    assert.equal(tokens[role].claims.azp,sourceClient(role));
    const url=issuer+'/protocol/openid-connect/'+suffix;
    assert.equal(discovery[role][field],url);
    return url;
  }
  const logout=endpoint('Candidate','end_session_endpoint','logout');
  const post=(url,form)=>request(url,{ca,method:'POST',timeout:5000,maxBytes:65536,
    headers:{'content-type':'application/x-www-form-urlencoded'},body:new URLSearchParams(form).toString()});
  async function active(role) {
    const result=await post(endpoint(role,'introspection_endpoint','token/introspect'),
      {client_id:sourceClient(role),client_secret:secrets[role],token:tokens[role].access_token});
    assert.equal(result.status,200);
    const body=JSON.parse(result.text);
    assert.equal(typeof body.active,'boolean');
    if(body.active) {
      assert.equal(body.sub,tokens[role].claims.sub);
      assert.equal(body.sid,tokens[role].claims.sid);
    }
    return body.active;
  }
  return {
    async before() {
      assert.ok(await active('Operator'));
      assert.ok(await active('Candidate'));
    },
    async send() {
      const result=await post(logout,{id_token_hint:target.id_token,client_id:sourceClient('Candidate')});
      assert.equal(result.status,200);
    },
    async verify() {
      assert.equal(await active('Candidate'),false);
      assert.ok(await active('Operator'));
      assert.ok(Date.now()<target.claims.exp*1000);
    }
  };
}

import { fork } from 'node:child_process';
import { once } from 'node:events';
import { randomBytes, randomUUID } from 'node:crypto';
import { join } from 'node:path';
import { Delivery, destinations, hash, mac, planFor, proof } from './source-delivery.mjs';

export function ownedConsumers(options) {
  const {id,directory,control,children,stop,pass,phase,tokens}=options;
  const provider=providerSession(options);
  const keys=Object.fromEntries(destinations.map(d=>[d,randomBytes(32).toString('hex')]));
  const workers=new Map();
  const witness={};
  const file=join(directory,'delivery.sqlite');
  let profile,handles,plan,ledger;

  async function launch(destination,restore=false) {
    assert.ok(!workers.has(destination));
    const worker=fork(new URL('./source-session-consumer.mjs',import.meta.url),[],{
      windowsHide:true,env:{},stdio:['ignore','ignore','ignore','ipc'],execArgv:[]
    });
    children.add(worker);
    workers.set(destination,worker);
    const key=keys[destination],binding=profile.binding;
    const ready=once(worker,'message',{signal:AbortSignal.timeout(5000)});
    worker.send({id,destination,key,binding,...handles,restore});
    const [reply]=await ready;
    assert.equal(reply.ready,mac(key,[id,destination,binding,handles.candidate,handles.operator]));
  }
  async function halt(destination) {
    const worker=workers.get(destination);
    await stop(worker);
    workers.delete(destination);
    children.delete(worker);
  }
  async function call(destination,action,claim=null,badKey=false,drop=false) {
    const worker=workers.get(destination);
    const key=keys[destination];
    const eligible=action==='restore' && claim===handles.candidate &&
      (await control('consumer-eligible')).eligible===true;
    const body={action,claim,eligible,nonce:randomUUID()};
    const reply=once(worker,'message',{signal:AbortSignal.timeout(5000)});
    worker.send({body,signature:mac(badKey?keys.provider:key,body)});
    const [ack]=await reply;
    if (drop) throw Error('Lost acknowledgment');
    if (ack.denied) throw Error('Rejected command');
    assert.equal(ack.nonce,body.nonce);
    assert.equal(ack.signature,mac(key,[body.nonce,ack.result]));
    return ack.result;
  }
  const live=()=>['provider',...Array.from(workers).filter(([,w])=>w.connected && w.exitCode===null).map(([d])=>d)];
  async function current() {
    const fresh=planFor(await control('consumer-current'),profile);
    assert.deepEqual(fresh,plan);
    return fresh;
  }
  async function enroll(binding,sessions,url,contexts) {
    phase('consumer-preconditions');
    const {claims}=tokens.Candidate;
    profile={binding,dedicated:true,purpose:claims.purpose,client:claims.azp,
      session:hash([claims.iss,claims.sub,claims.sid]),instances:['east','west']};
    async function verifiedCookie(role){
      const cookie=(await contexts.get(role).cookies(url)).find(c=>c.name==='__Host-s5');
      assert.ok(cookie?.httpOnly && cookie.secure && cookie.sameSite==='Strict' && cookie.value===sessions[role].handle);
      return hash(cookie.value);
    }
    handles={candidate:await verifiedCookie('Candidate'),operator:await verifiedCookie('Operator')};
    await provider.before();
    for(const d of profile.instances) {
      await launch(d);
      assert.deepEqual(await call(d,'status'),{active:1,unrelated:1,stamp:null});
      assert.equal(await call(d,'restore',handles.candidate),true);
      assert.equal(await call(d,'restore',hash('foreign')),false);
    }
    // Withdrawal must commit even with one consumer unavailable.
    await halt('west');
  }
  async function reconcile() {
    phase('consumer-manifest');
    assert.equal((await call('east','status')).active,1);
    assert.equal(await call('east','restore',handles.candidate),false);
    plan=planFor(await control('consumer-plan'),profile);
    ledger=new Delivery(file,plan,keys,witness);
    assert.equal(ledger.status(await current(),live()).reconciliation,'Blocked');
    pass('withdrawal-materialized-offline-instance-blocks-confirmation');

    phase('consumer-keycloak-logout');
    await provider.before();
    await current();
    const providerClaim=ledger.claim('provider');
    try {
      await provider.send();
      await provider.verify();
      await current();
      ledger.settle(proof(keys.provider,providerClaim,true,true));
    } catch(error) { ledger.unknown(providerClaim); throw error; }
    assert.equal(ledger.status(plan,live()).reconciliation,'Blocked');
    pass('dedicated-keycloak-session-logout-and-independent-postconditions');

    phase('consumer-lost-ack');
    await current();
    const east=ledger.claim('east');
    await assert.rejects(call('east','deny',east,true),/Rejected command/);
    assert.equal((await call('east','status')).active,1);
    // Simulate a lost reply after the consumer committed. Never claim another send.
    await current();
    await assert.rejects(call('east','deny',east,false,true),/Lost acknowledgment/);
    ledger.unknown(east);
    await halt('east');
    ledger.close();
    ledger=new Delivery(file,plan,keys,witness);
    assert.throws(()=>ledger.claim('east'));
    await launch('west',true);
    assert.equal(await call('west','restore',handles.candidate),false);
    await launch('east',true);
    await current();
    assert.equal(ledger.status(await current(),live()).reconciliation,'Blocked');
    const probe=ledger.probe('east');
    const recovered=await call('east','probe',probe);
    await current();
    ledger.settle(recovered);
    assert.equal(ledger.status(plan,live()).reconciliation,'Pending');
    await assert.rejects(call('east','deny',{...east,plan:{...plan,generation:plan.generation+1}}),/Rejected command/);
    await current();
    const west=ledger.claim('west');
    const applied=await call('west','deny',west);
    await current();
    ledger.settle(applied);
    phase('consumer-restart-and-drain');
    for (const d of profile.instances) {
      await halt(d);
      assert.equal(ledger.status(plan,live()).reconciliation,'Blocked');
      await launch(d,true);
      const status=await call(d,'status');
      assert.equal(status.active,0);
      assert.equal(await call(d,'restore',handles.candidate),false);
      assert.equal(await call(d,'restore',handles.operator),true);
      assert.equal(status.unrelated,1);
      const claim=d==='east'?east:west;
      assert.equal(status.stamp,mac(keys[d],[plan.binding,plan.id,claim.ticket,plan.epoch,plan.generation]));
    }
    await provider.verify();
    ledger.close();
    ledger=new Delivery(file,plan,keys,witness);
    const projection=ledger.status(await current(),live());
    assert.deepEqual(projection,{reconciliation:'Confirmed',recoveryBlocked:true,managedEnabled:false});
    await control('verify',1,1);
    pass('two-durable-session-stores-lost-ack-restart-and-late-effect-fences');
    return {fixture:'generated-s6/1',...projection,instances:2,evidence:witness.checkpoint,
      activation:'Blocked',outstanding:['human-approval','custody-retention','independent-restore','shared-cutover','incident-approval']};
  }
  async function close() {
    try { ledger?.close(); }
    finally { for(const d of workers.keys()) await halt(d); }
  }
  return {enroll,reconcile,close};
}
