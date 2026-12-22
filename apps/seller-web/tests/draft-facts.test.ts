import test from 'node:test';
import assert from 'node:assert/strict';
import { validSku, factChanges, type Facts } from '../lib/draft-facts.ts';

test('SKU edits preserve codes and require individual confirmation and replacement',()=>{
  for (const value of ['',' 001-B_2.a/X ','x'.repeat(64)]) assert.ok(validSku(value));
  for (const value of ['-X','x y','x'.repeat(65),'#']) assert.ok(!validSku(value));
  const change = {value:' 001-B ',confirm:true,replaceConfirmed:false};
  assert.deepEqual(factChanges({sellerSku:{value:'old',source:'UserConfirmed'}},
    {sellerSku:change,manufacturerSku:change}),[{...change,field:'manufacturerSku',value:'001-B'}]);
});

const facts:Facts = {brand:{value:'Example',source:'UserConfirmed'},model:{value:'M01',source:'UserEntered'}};
const edit = {value:'Other',confirm:false,replaceConfirmed:false};

test('Omitted, locked and unchanged detail fields never become replacements',()=>{
  assert.deepEqual(factChanges(facts,{}),[]);
  assert.deepEqual(factChanges(facts,{brand:edit,model:{...edit,value:' M01 '}}),[]);
  assert.deepEqual(factChanges(facts,{brand:{...edit,value:'Example',replaceConfirmed:true}}),[]);
});

test('Confirmation and explicit clearing stay scoped to their fields',()=>{
  assert.deepEqual(factChanges(facts,{
    brand:{...edit,value:'',confirm:true,replaceConfirmed:true},
    model:{...edit,value:'M01',confirm:true},category:{...edit,value:' Home '}
  }),[
    {field:'brand',value:'',confirm:false,replaceConfirmed:true},
    {field:'category',value:'Home',confirm:false,replaceConfirmed:false},
    {field:'model',value:'M01',confirm:true,replaceConfirmed:false}
  ]);
});
