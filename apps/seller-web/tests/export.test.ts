import test from 'node:test';
import assert from 'node:assert/strict';
import {project,selection} from '../lib/export.ts';

const pick={id:'00000000-0000-4000-8000-000000000001',draftId:'00000000-0000-4000-8000-000000000002',revision:1};
const view={draftRevision:1,cost:{cost:'SECRET'},conversion:{ready:true,approvedPhoto:2,variantRevision:1,
  product:{...pick,snapshot:{draftRevision:1,variantRevision:1,approvedPhoto:2,attributes:{brand:'Sky',supplier:'SECRET'}}}},
  variants:[{sku:'Blue',verifiedQuantity:5,allocated:3,available:2,color:'Blue',size:'M',profit:'SECRET'}],
  listings:{channels:[{channel:'store',status:'Approved privately',revision:1,preview:{title:'Bag',description:'Canvas',mode:'ready-stock',photo:2,
    options:[{color:'Blue',size:'M',currency:'USD',price:'10.00',cost:'SECRET'}]}}]}};
const read=()=>project(view as unknown as Parameters<typeof project>[0],pick,'store');
test('manual export limits selection and projects only selling data',()=>{
  assert.equal(read().variants[0].stock,2);
  assert.ok(selection([pick],'store'));
  assert.ok(!selection([pick,pick],'store'));
  assert.ok(!selection([],'store'));
  assert.ok(!selection([pick],'publish' as never));
  assert.doesNotMatch(JSON.stringify(read()),/SECRET|draftId/);
  assert.equal(read().variants[0].price,'10.00');
  for(const [obj,key,value] of [[view.conversion.product,'archived',true],[view.conversion.product,'revision',2],
    [view.listings.channels[0],'status','Draft'],[view.listings.channels[0],'stale',true],
    [view.listings.channels[0],'blocker','Expired'],[view.conversion,'approvedPhoto',3]] as const){
    const old=Reflect.get(obj,key);
    Object.assign(obj,{[key]:value});
    try{assert.throws(read);}finally{Reflect.set(obj,key,old);}
  }
});
