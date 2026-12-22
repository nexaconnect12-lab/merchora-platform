import test from 'node:test';
import assert from 'node:assert/strict';
import {canStage,reviewedText,targets} from '../lib/label-text.ts';

test('OCR cannot replace saved or pending confirmations even after unlocking manual edits',()=>{
  for (const key of targets) {
    assert.ok(canStage(key,{}, {},false));
    assert.equal(canStage(key,{[key]:{value:'safe',source:'UserConfirmed'}},{[key]:{replaceConfirmed:true}},false),false);
    assert.equal(canStage(key,{}, {[key]:{confirm:true}},true),false);
  }
  for (const key of ['gtin','sellerSku','manufacturerSku']) assert.equal(canStage(key,{}, {},false),false);
});

test('Reviewed OCR requires a bounded field value without silent truncation',()=>{
  assert.equal(reviewedText('description',' A\r\nB '),'A\nB');
  assert.equal(reviewedText('model',' 001X '),'001X');
  for (const text of ['','A\nB','A\x00B','x'.repeat(121),'A\u202eB']) assert.equal(reviewedText('brand',text),null);
  assert.equal(reviewedText('description','x'.repeat(2001)),null);
});
