import test from 'node:test';
import assert from 'node:assert/strict';
import {allowedApiRequest} from '../lib/api-policy.ts';
import {allowed,terms,thb,refundCents,type Line} from '../lib/split-payments.ts';

const id='11111111-2222-3333-4444-555555555555';
const row:Line={id,status:'Delivered',revision:5,captured:200,refunded:75,fee:0,net:0,pending:125,matched:true,settled:false,entries:[]};
const command={operation:id,child:id,revision:5,confirmed:true,action:'settle',cents:122} as const;
test('payment dashboard permits only scoped reads and adjustments',()=>{
  const path='/api/commerce/simulation/'+id+'/stores/'+id+'/split-payments';
  for(const method of ['GET','POST'])assert.ok(allowedApiRequest(method,path));
  for(const extra of ['/','/refund','?admin=true'])assert.ok(!allowedApiRequest('POST',path+extra));
  assert.ok(!allowedApiRequest('PUT',path));
});
test('exact THB entry and partial refund bounds',()=>{
  assert.equal(refundCents('1.2'),120);
  assert.equal(thb(120),'THB 1.20');
  for(const value of ['1e2','1.001','-1','.2','00.01','1,000'])assert.equal(refundCents(value),0);
  assert.ok(allowed(row,{...command,action:'refund',cents:125}));
  assert.ok(!allowed(row,{...command,action:'refund',cents:126}));
});
test('only reconciled delivered balances can settle at the exact reviewed net',()=>{
  assert.deepEqual(terms(row),{balance:125,net:122,fee:3,deliver:true});
  assert.ok(allowed(row,command));
  for(const change of [{revision:6},{matched:false},{settled:true},{pending:124},{status:'Packing'}])
    assert.ok(!allowed({...row,...change},command));
  assert.ok(!allowed(row,{...command,cents:123}));
});
test('open returns block settlement and received goods require the full outstanding refund',()=>{
  for(const returnState of ['Requested','Approved','Refunded'])assert.equal(terms({...row,returnState}),null);
  const received={...row,returnState:'Received'};
  assert.ok(!allowed(received,command));
  assert.ok(!allowed(received,{...command,action:'refund',cents:124}));
  assert.ok(allowed(received,{...command,action:'refund',cents:125}));
  assert.ok(allowed({...row,returnState:'Declined'},command));
});
test('alerts accept only exact store GET and POST routes',()=>{
  const path='/api/commerce/simulation/'+id+'/stores/'+id+'/alerts';
  for(const method of ['GET','POST'])assert.ok(allowedApiRequest(method,path));
  for(const method of ['PUT','DELETE'])assert.ok(!allowedApiRequest(method,path));
  for(const suffix of ['/','?all=true','/../alerts'])assert.ok(!allowedApiRequest('POST',path+suffix));
});
test('analytics access is read-only and limited to the supported reporting windows',()=>{
  const path='/api/commerce/simulation/'+id+'/stores/'+id+'/analytics/';
  for(const days of ['7','30']){
    assert.ok(allowedApiRequest('GET',path+days));
    assert.ok(!allowedApiRequest('POST',path+days));
  }
  for(const days of ['','0','07','28','30?store=x','7/','../7'])assert.ok(!allowedApiRequest('GET',path+days));
});
