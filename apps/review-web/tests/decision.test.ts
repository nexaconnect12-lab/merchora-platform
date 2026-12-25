import {test} from 'node:test';
import assert from 'node:assert/strict';
import {mkdtempSync,rmSync,readFileSync} from 'node:fs';
import {join} from 'node:path';
import {tmpdir} from 'node:os';
import {DatabaseSync} from 'node:sqlite';
import {SessionStore} from '../../../packages/web-session/session-store.ts';
import {DecisionIntentStore} from '../lib/decision-intent-store.ts';
import {IntentStore as CompletionIntentStore} from '../lib/intent-store.ts';
import {DecisionWorkflow} from '../lib/decision-workflow.ts';
import {decisionApi,type DecisionApi} from '../lib/decision-api.ts';
import {selectionDigest,commandBody,receiptValue,decisionResponse,compatible,type Selection,type Command} from '../lib/decision-contracts.ts';
import {projection,type DecisionReceipt} from '../lib/protocol.ts';
import {ApiFailure} from '../lib/api.ts';
import type {Settings} from '../lib/config.ts';
import type {ReviewSession} from '../lib/store.ts';
const id=(n:number)=>'00000000-0000-0000-0000-'+String(n).padStart(12,'0');
function selection():Selection {const binding={sellerRevision:'9007199254740993',inputRevision:'9007199254740997',policyId:id(3),policyVersion:'1',selectionRevision:'1',policyDigest:'a'.repeat(64),bundleDigest:'b'.repeat(64)};return {
  context:{contractVersion:'2',sellerId:id(1),caseId:id(2),status:'PendingVerification',binding,criteria:[{criterionCode:'fixture_identity',evidenceRef:id(4),allowedOutcomes:['Satisfied']}],completionRequired:true,decisionOptions:[{command:'Reject',reasonCodes:['fixture_reject']}]},
  completion:{contractVersion:'2',sellerId:id(1),caseId:id(2),completionId:id(5),state:'Effective',binding:{...binding},decisionOptions:[{command:'Approve',reasonCodes:['fixture_approve']}]}};}
function fixture(){const dir=mkdtempSync(join(tmpdir(),'review-decision-')),path=join(dir,'review-v2-sessions.sqlite'),sessions=new SessionStore(path,'a'.repeat(64));let store=new DecisionIntentStore(path,'b'.repeat(64));
  const owner=sessions.create('session',{accessToken:'unit-private-token',subject:'unit-private-actor'},Date.now()+120000),value=selection();let calls=0,saved:DecisionReceipt|undefined;
  const api:DecisionApi={selection:async(_s,_c,completion)=>({...structuredClone(value),completion:completion===null?null:structuredClone(value.completion)}),receipt:async()=>{if(!saved)throw new ApiFailure(404);return saved;},decide:async p=>{calls++;saved={contractVersion:'2',kind:'Decision',receipt:{eventId:id(8),operationId:p.operationId,sellerId:p.sellerId,caseId:p.caseId,revision:(BigInt(p.binding.sellerRevision)+1n).toString(),decidedAt:'2026-12-17T00:00:00.123456Z'}};return saved;}};
  return {path,dir,sessions,owner,value,api,get calls(){return calls;},get store(){return store;},prepare(command:Command='Approve'){return store.prepare(owner,{...value,completion:command==='Approve'?value.completion:null},command,'fixture_'+command.toLowerCase(),Date.now()+120000);},
    workflow(){return new DecisionWorkflow(store,api,owner);},restart(){store.close();store=new DecisionIntentStore(path,'b'.repeat(64));},close(){store.close();sessions.close();rmSync(dir,{recursive:true,force:true});}};
}
test('Decision preparation binds the explicitly selected completion and displayed context without sending',async()=>{const f=fixture();try{
  await assert.rejects(f.workflow().prepare(id(1),id(2),'Approve','fixture_approve',id(5),'wrong',Date.now()+10000));
  const p=await f.workflow().prepare(id(1),id(2),'Approve','fixture_approve',id(5),selectionDigest(f.value),Date.now()+10000);assert.equal(f.calls,0);assert.equal(p.completionId,id(5));
  f.value.completion!.completionId=id(6);assert.equal(f.prepare().completionId,id(5));assert.equal(f.prepare('Reject').operationId,p.operationId);assert.equal(f.store.get(p.id,'z'.repeat(43)),null);
}finally{f.close();}});
test('Missing stale withdrawn or unoffered approval never becomes an automatically selected completion',()=>{for(const state of ['Stale','Expired','Withdrawn']){const f=fixture();try{f.value.completion!.state=state;assert.throws(()=>f.prepare());}finally{f.close();}}
  const f=fixture();try{f.value.completion=null;assert.throws(()=>f.prepare());}finally{f.close();}});
test('Every decision uses exact transition/reason/completion/null and lossless next revision contracts',async()=>{const f=fixture();try{const p=f.prepare(),r=await f.api.decide(p);assert.equal(r.receipt.revision,'9007199254740994');assert.deepEqual(commandBody(p).binding,p.binding);
  for(const patch of [{completionId:null},{command:'Suspend' as const},{reasonCode:'actual_criteria'},{reasonCode:'fixture_approve\n'},{binding:{...p.binding,sellerRevision:'9223372036854775807'}},{binding:{...p.binding,inputRevision:1 as unknown as string}}])assert.throws(()=>commandBody({...p,...patch}));
  assert.throws(()=>receiptValue({...r,receipt:{...r.receipt,revision:'9007199254740993'}},p));assert.throws(()=>decisionResponse({...r,replayed:false,private:'bad'},p));
}finally{f.close();}});
test('Decision and completion receipts are distinct closed known-operation variants',async()=>{const f=fixture();try{const p=f.prepare(),r=await f.api.decide(p),target={kind:'receipt' as const,seller:p.sellerId,caseId:p.caseId,reference:p.operationId};assert.deepEqual(projection(r,target),r);
  for(const changed of [{...r,receipt:{...r.receipt,completionId:id(5)}},{...r,receipt:{...r.receipt,decidedAt:'2026-02-30T00:00:00Z'}},{...r,receipt:{...r.receipt,operationId:id(9)}}])assert.throws(()=>projection(changed,target));
  assert.throws(()=>receiptValue({contractVersion:'2',kind:'Completion',receipt:{eventId:id(8),operationId:p.operationId,sellerId:p.sellerId,caseId:p.caseId,completionId:id(5),inputRevision:'1',recordedAt:'2026-12-17T00:00:00Z'}},p));
}finally{f.close();}});
test('Concurrent confirmations and independent SQLite connections have one send lease',async()=>{const f=fixture();try{const p=f.prepare(),second=new DecisionIntentStore(f.path,'b'.repeat(64));const first=f.store.claim(p.id,f.owner,false)!;assert.equal(second.claim(p.id,f.owner,false),null);second.close();f.store.settle(first,f.owner,'Prepared');
  await Promise.all([f.workflow().send(p.id),f.workflow().send(p.id)]);assert.equal(f.calls,1);assert.equal(f.store.get(p.id,f.owner)?.phase,'Recorded');assert.equal(f.store.claim(p.id,f.owner,false),null);
}finally{f.close();}});
test('Encrypted decision intents restart separately from completion envelopes and hide every private binding',()=>{const f=fixture();try{const p=f.prepare();f.restart();assert.equal(f.store.get(p.id,f.owner)?.completionId,id(5));const other=new CompletionIntentStore(f.path,'b'.repeat(64));assert.equal(other.get(p.id,f.owner),null);other.close();
  for(const text of [p.id,p.operationId,p.completionId!,p.binding.policyDigest,'unit-private-token','unit-private-actor'])assert.ok(!readFileSync(f.path).includes(Buffer.from(text)));
}finally{f.close();}});
test('Committed response loss stays uncertain across restart and recovers receipt before changed current eligibility',async()=>{const f=fixture();try{const original=f.api.decide;f.api.decide=async p=>{await original(p);throw new ApiFailure(0);};const p=f.prepare();await f.workflow().send(p.id);assert.equal(f.store.get(p.id,f.owner)?.phase,'Uncertain');f.restart();f.value.context.status='Verified';f.value.completion!.state='Stale';
  await f.workflow().send(p.id,true);assert.equal(f.calls,1);assert.equal(f.store.get(p.id,f.owner)?.phase,'Recorded');
}finally{f.close();}});
test('Missing original receipt is not noncommit and explicit retry reuses the identical body and operation',async()=>{const f=fixture();try{const original=f.api.decide,sent:string[]=[];f.api.decide=async p=>{sent.push(JSON.stringify(commandBody(p)));if(sent.length===1)throw new ApiFailure(503);return original(p);};const p=f.prepare();await f.workflow().send(p.id);await f.workflow().check(p.id);
  assert.equal(f.store.get(p.id,f.owner)?.phase,'Uncertain');assert.equal(sent.length,1);await f.workflow().send(p.id,true);assert.equal(sent.length,2);assert.equal(sent[0],sent[1]);assert.equal(f.store.get(p.id,f.owner)?.phase,'Recorded');
}finally{f.close();}});
test('Changed selected completion or current bindings cannot rebase or dispatch an uncertain decision',async()=>{const f=fixture();try{const p=f.prepare(),lease=f.store.claim(p.id,f.owner,false)!;f.store.settle(lease,f.owner,'Uncertain');f.value.completion!.completionId=id(6);f.value.context.binding.selectionRevision='2';await f.workflow().send(p.id,true);
  assert.equal(f.calls,0);const held=f.store.get(p.id,f.owner)!;assert.equal(held.phase,'Uncertain');assert.equal(held.completionId,id(5));assert.equal(held.binding.selectionRevision,'1');assert.equal(f.prepare().operationId,p.operationId);
}finally{f.close();}});
test('Definitive conflict requires explicit discard and unavailable known completion preserves the original intent',async()=>{for(const retry of [false,true]){const f=fixture();try{const p=f.prepare();if(retry){const lease=f.store.claim(p.id,f.owner,false)!;f.store.settle(lease,f.owner,'Uncertain');}f.api.selection=async()=>{throw new ApiFailure(409);};await f.workflow().send(p.id,retry);
  assert.equal(f.store.get(p.id,f.owner)?.phase,retry?'Uncertain':'Conflict');assert.equal(f.prepare().id,p.id);assert.ok(f.store.cancel(p.id,f.owner));assert.notEqual(f.prepare().operationId,p.operationId);
}finally{f.close();}}});
test('Session loss, expired sending leases and late mutated results cannot dispatch or resurrect intent',async()=>{const f=fixture();try{const p=f.prepare(),lease=f.store.claim(p.id,f.owner,false)!;lease.binding={...lease.binding,inputRevision:'1'};f.store.settle(lease,f.owner,'Uncertain');assert.equal(f.store.get(p.id,f.owner)?.binding.inputRevision,p.binding.inputRevision);
  await assert.rejects(new DecisionWorkflow(f.store,f.api,f.owner,()=>false).send(p.id,true));assert.equal(f.calls,0);f.sessions.remove(f.owner);assert.equal(f.store.get(p.id,f.owner),null);assert.ok(!f.store.settle(lease,f.owner,'Recorded'));assert.throws(()=>f.prepare());
}finally{f.close();}});
test('Metadata tampering and key loss fail closed and capacity cannot evict unresolved decisions',()=>{const f=fixture();try{const p=f.prepare(),db=new DatabaseSync(f.path);db.prepare("UPDATE review_v2_decision_intents SET phase='Recorded'").run();db.close();assert.equal(f.store.get(p.id,f.owner),null);
  const next=f.prepare(),other=new DecisionIntentStore(f.path,'c'.repeat(64));assert.equal(other.get(next.id,f.owner),null);other.close();for(let i=10;i<30;i++)f.store.prepare(f.owner,{context:{...f.value.context,caseId:id(i)},completion:null},'Reject','fixture_reject',Date.now()+100000);
  assert.equal(f.store.list(f.owner).length,20);assert.throws(()=>f.prepare());assert.equal(f.calls,0);
}finally{f.close();}});
test('Decision transport is independently enabled and uses only exact GET references and one closed POST path',async()=>{const f=fixture();try{const p=f.prepare(),r=await f.api.decide(p),config={api:'https://localhost:14443',decisions:true} as Settings,session={accessToken:'unit-private-token'} as ReviewSession;assert.throws(()=>decisionApi({...config,decisions:false},session));
  const api=decisionApi(config,session,async(url,init)=>{assert.equal(url,config.api+`/api/admin/v2/seller-verifications/${id(1)}/cases/${id(2)}/decisions`);assert.equal(init?.method,'POST');assert.equal(init?.redirect,'error');assert.deepEqual(JSON.parse(init?.body as string),commandBody(p));return Response.json({...r,replayed:false},{headers:{'cache-control':'no-store'}});});assert.deepEqual(await api.decide(p),r);
  await assert.rejects(decisionApi(config,session,async()=>Response.json({...r,replayed:false,private:'bad'},{headers:{'cache-control':'no-store'}})).decide(p),(e:unknown)=>e instanceof ApiFailure&&e.status===0);
}finally{f.close();}});
test('Known-completion absence is a selection conflict after a currently authorized case read',async()=>{const f=fixture();try{let calls=0;const api=decisionApi({api:'https://localhost:14443',decisions:true} as Settings,{} as ReviewSession,async(_url,init)=>{calls++;assert.equal(init?.method,'GET');return calls===1?Response.json(f.value.context,{headers:{'cache-control':'no-store'}}):Response.json({error:'resource_unavailable'},{status:404,headers:{'cache-control':'no-store'}});});
  await assert.rejects(api.selection(id(1),id(2),id(5)),(e:unknown)=>e instanceof ApiFailure&&e.status===409);assert.equal(calls,2);assert.equal(compatible(f.value,f.prepare()),true);
}finally{f.close();}});
test('Expired decision send lease becomes uncertain and cannot be settled by the earlier sender',()=>{const f=fixture();try{const p=f.prepare(),lease=f.store.claim(p.id,f.owner,false)!;assert.equal(f.store.get(p.id,f.owner,lease.leaseUntil+1)?.phase,'Uncertain');assert.ok(!f.store.settle(lease,f.owner,'Prepared'));assert.equal(f.calls,0);}finally{f.close();}});
test('Completion and decision intent tables reject each other receipt families without changing original facts',async()=>{const f=fixture();let other:CompletionIntentStore|undefined;try{const p=f.prepare(),r=await f.api.decide(p);other=new CompletionIntentStore(f.path,'c'.repeat(64));const completion=other.prepare(f.owner,f.value.context,Date.now()+10000),lease=other.claim(completion.id,f.owner,false)!;
  assert.throws(()=>other!.settle(lease,f.owner,'Recorded',r as unknown as import('../lib/protocol.ts').Receipt));assert.equal(other.get(completion.id,f.owner)?.phase,'Sending');assert.equal(f.store.get(p.id,f.owner)?.completionId,id(5));
}finally{other?.close();f.close();}});
