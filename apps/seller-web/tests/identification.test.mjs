import test from 'node:test';
import assert from 'node:assert/strict';
import {collect,resolveReview} from '../lib/identification.ts';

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
