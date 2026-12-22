import test from 'node:test';
import assert from 'node:assert/strict';
import {canStage,reviewedText,targets,suggestFields} from '../lib/label-text.ts';

test('OCR cannot replace saved or pending confirmations even after unlocking manual edits',()=>{
  for (const key of targets) {
    assert.ok(canStage(key,{}, {},false));
    assert.equal(canStage(key,{[key]:{value:'safe',source:'UserConfirmed'}},{[key]:{replaceConfirmed:true}},false),false);
    assert.equal(canStage(key,{}, {[key]:{confirm:true}},true),false);
  }
  for (const key of ['gtin','sku','unknown']) assert.equal(canStage(key,{}, {},false),false);
});

test('Reviewed OCR requires a bounded field value without silent truncation',()=>{
  assert.equal(reviewedText('description',' A\r\nB '),'A\nB');
  assert.equal(reviewedText('model',' 001X '),'001X');
  for (const text of ['','A\nB','A\x00B','x'.repeat(121),'A\u202eB']) assert.equal(reviewedText('brand',text),null);
  assert.equal(reviewedText('description','x'.repeat(2001)),null);
});

test('Label suggestions preserve case, SKU ownership and leading zeros without approval',()=>{
  const rows=suggestFields('DEMO MUG\r\nBrand: Demo\nModel No.: X7\nSeller SKU: 001-A\nMfr SKU = 05/B');
  assert.deepEqual(Object.fromEntries(rows.map(r=>[r.key,r.text])),
    {name:'DEMO MUG',brand:'Demo',model:'X7',sellerSku:'001-A',manufacturerSku:'05/B'});
  assert.ok(rows.every(row=>!row.approved));
  assert.equal(suggestFields('SKU: 000123')[0].key,'sku');
});

test('Conflicts, invalid SKUs and ambiguous headings remain manual',()=>{
  assert.deepEqual(suggestFields('Model: A\nModel: B\nSKU: /abc\nBrand: A\nBrand: B\nGTIN: 123'),[]);
  assert.deepEqual(suggestFields('Name: Cup\nPRODUCT NAME: Cup\nBrand: Z\nBrand: Z').map(r=>r.text),['Cup','Z']);
  assert.deepEqual(suggestFields('SKU: A\nSeller SKU: X').map(r=>r.key),['sellerSku']);
  assert.equal(reviewedText('manufacturerSku','/bad'),null);
  assert.equal(reviewedText('sellerSku','a'.repeat(65)),null);
  assert.deepEqual(suggestFields('name: '+'a'.repeat(8000)),[]);
});
