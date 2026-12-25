import test from 'node:test';
import assert from 'node:assert/strict';
import { detailIssue, validGtin, validSku, factChanges, type Facts } from '../lib/draft-facts.ts';

test('Specifications validate units, category compatibility and claim evidence',()=>{
  const entry=(value:string)=>({value,confirm:false,replaceConfirmed:false});
  assert.match(detailIssue({},{weight:entry('4 cm')}),/Weight/);
  assert.match(detailIssue({},{tags:entry('Red, red')}),/tags/);
  assert.match(detailIssue({},{strapDrop:entry('5 in')}),/Bags|bags/);
  assert.match(detailIssue({},{care:entry('Wash')}),/source/);
  assert.equal(detailIssue({},{category:entry('Bags'),strapDrop:entry('4.5 in'),
    care:{...entry('Hand wash'),confirm:true,evidence:'Inner label'}}),'');
  assert.deepEqual(factChanges({}, {brand:{...entry('Demo'),origin:'OCR'}}),
    [{field:'brand',...entry('Demo'),origin:'OCR'}]);
});

test('GTINs preserve their exact digits and require an explicit confirmation',()=>{
  for (const value of ['96385074','036000291452','4006381333931','10012345000017','00036000291452']) {
    assert.ok(validGtin(value),value);
    assert.ok(!validGtin(value.slice(0,-1)+(Number(value.at(-1))+1)%10));
    assert.deepEqual(factChanges({}, {gtin:{value,confirm:false,replaceConfirmed:false}}),
      [{field:'gtin',value,confirm:false,replaceConfirmed:false}]);
  }
  for (const bad of ['00000000','9638507','963850740','９6385074','9638 5074','96385074\n','000360002914520'])
    assert.ok(!validGtin(bad));
});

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
