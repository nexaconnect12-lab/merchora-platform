import test from 'node:test';
import assert from 'node:assert/strict';
import { factChanges, type Facts } from '../lib/draft-facts.ts';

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
