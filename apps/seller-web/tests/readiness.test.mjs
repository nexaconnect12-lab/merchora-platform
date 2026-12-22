import test from 'node:test';
import assert from 'node:assert/strict';
import {identifierKey,readiness} from '../lib/readiness.ts';

const empty={initial:null,name:'',confirm:false,edits:{}};
const initial={name:'Cup',revision:2,confirmed:true,facts:Object.fromEntries(
  ['brand','model','category','description','sellerSku'].map(key=>[key,{value:'Demo',source:'UserConfirmed'}]))};
const saved={...empty,name:'Cup',initial};

test('Missing facts and absent identifiers are advisory and distinct',()=>{
  assert.equal(readiness(empty).missing,5);
  const result=readiness({...empty,name:'Cup'});
  assert.equal(result.missing,4);
  assert.equal(result.validCount,0);
  assert.equal(result.ready,false);
  assert.equal(readiness(saved).ready,true);
  assert.equal(readiness(saved,{},'Check save').ready,false);
});

test('Changed, pending and removed facts never inherit saved confirmation',()=>{
  const result=readiness({...saved,name:'Other',confirm:true,edits:{
    brand:{value:'',replaceConfirmed:true},sellerSku:{value:'ABC',confirm:true,replaceConfirmed:true}
  }});
  assert.equal(result.ready,false);
  assert.equal(result.unsaved,true);
  assert.equal(result.missing,1);
  assert.equal(result.unresolved,1);
  assert.deepEqual(result.rows.filter(r=>r.pending).map(r=>r.key),['name','sellerSku']);
  assert.equal(readiness(saved).ready,true);
});

test('Invalid details and unconfirmed additional identifiers block readiness',()=>{
  const result=readiness({...saved,edits:{gtin:{value:'96385073'},manufacturerSku:{value:'/bad'},model:{value:'Bad\tname'}}});
  assert.equal(result.warnings,3);
  assert.equal(result.unresolved,2);
  assert.equal(result.ready,false);
  const additional=readiness({...saved,edits:{gtin:{value:'96385074'}}});
  assert.equal(additional.complete,true);
  assert.equal(additional.ready,false);
});

test('Duplicate warnings follow equivalent codes and clear for corrected values',()=>{
  const input={...saved,edits:{gtin:{value:'036000291452'}}};
  const conflicts={gtin:identifierKey(input,'gtin'),sellerSku:identifierKey(input,'sellerSku')};
  const result=readiness({...saved,edits:{gtin:{value:'00036000291452'},sellerSku:{value:'DEMO'}}},conflicts);
  assert.equal(result.validCount,0);
  assert.equal(result.warnings,2);
  assert.equal(readiness({...saved,edits:{sellerSku:{value:'New'}}},conflicts).warnings,0);
  assert.equal(readiness(saved,{sku:identifierKey(saved,'sku')}).ready,false);
});
