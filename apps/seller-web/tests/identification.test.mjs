import test from 'node:test';
import assert from 'node:assert/strict';
import {collect,resolveReview,withoutReference} from '../lib/identification.ts';

test('Equivalent scans preserve the first spelling, decision and current editor value in either order',()=>{
  for (const digits of ['2000000000022','036000291452','96385074']) {
    const padded=digits.padStart(14,'0');
    for (const [first,second] of [[digits,padded],[padded,digits]]) {
      const review=collect({},'gtin',first,'');
      assert.deepEqual(review.gtin.options,[first]);
      assert.equal(collect(review,'gtin',second,''),review);
      review.gtin.choice=first;
      assert.equal(collect(review,'gtin',second,''),review);
      assert.deepEqual(resolveReview(review,()=>true).edits,{gtin:first});
      assert.deepEqual(collect({},'gtin',second,first),{});
    }
  }
});

test('A distinct package GTIN still requires review and malformed values cannot mask valid scans',()=>{
  const first='02000000000022';
  assert.deepEqual(collect({},'gtin','96385074','096385074').gtin.options,['96385074']);
  const review=collect({},'gtin',first,'');
  review.gtin.choice=first;
  assert.equal(collect(review,'gtin','02000000000023',''),review);
  const changed=collect(review,'gtin','12000000000029','');
  assert.deepEqual(changed.gtin.options,[first,'12000000000029']);
  assert.equal(resolveReview(changed,()=>true).pending,1);
});

test('Changed lookup evidence drops old reference choices and preserves manual alternatives',()=>{
  const updated=withoutReference({
    category:{options:['Drinkware'],choice:'Drinkware'},
    model:{options:['OM-01','Other'],choice:'OM-01'},
    gtin:{options:['96385074'],choice:'96385074'}
  },{'category|Drinkware':'Mock DEMO-01','model|OM-01':'Mock DEMO-01'});
  assert.equal(updated.category,undefined);
  assert.deepEqual(updated.model.options,['Other']);
  assert.equal(resolveReview(updated,()=>true).pending,1);
  assert.deepEqual(resolveReview(updated,key=>key!=='model').edits,{gtin:'96385074'});
});

test('New evidence resets only its own choice and blocks partial application',()=>{
  const start={model:{options:['AB'],choice:'AB'},brand:{options:['Demo'],choice:'Demo'}};
  const next=collect(start,'model','CD','old');
  assert.deepEqual(next.model.options,['AB','CD']);
  assert.deepEqual(resolveReview(next,()=>true),{pending:1,edits:{}});
  next.model.choice=null;
  assert.deepEqual(resolveReview(next,()=>true).edits,{brand:'Demo'});
  next.model.choice='CD';
  assert.deepEqual(resolveReview(next,k=>k!=='brand').edits,{model:'CD'});
});

test('Matches, duplicates, invalid values and fabricated selections cannot change the editor',()=>{
  const start=collect({},'gtin','036000291452','');
  assert.equal(collect(start,'gtin','036000291452',''),start);
  assert.equal(collect(start,'gtin','036000291453',''),start);
  assert.equal(collect(start,'model','A','A'),start);
  assert.equal(collect(start,'sellerSku','/bad',''),start);
  start.gtin.choice='96385074';
  assert.equal(resolveReview(start,()=>true).pending,1);
  start.gtin.choice='036000291452';
  assert.deepEqual(resolveReview(start,()=>true).edits,{gtin:'036000291452'});
});
