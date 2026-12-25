import test from 'node:test';
import assert from 'node:assert/strict';
import { bars } from './barcode-fixture.mjs';
import { decodeBarcode } from '../lib/barcode.ts';

function frame(codes,vertical=false) {
  const patterns = codes.map(bars);
  const w = (patterns[0].length+32)*3, h = 120;
  const data = new Uint8ClampedArray(w*h*4).fill(255);
  for (let y=0;y<h;y++) for (let x=0;x<w;x++) {
    const i = 4*(vertical ? x*h+y : y*w+x);
    if (patterns[Math.floor(y*codes.length/h)][Math.floor(x/3)-16]==='1') data.fill(0,i,i+3);
  }
  return {data,width:vertical?h:w,height:vertical?w:h};
}

for (const [digits,format] of [['96385074','EAN-8'],['036000291452','UPC-A'],['4006381333931','EAN-13'],['10012345000017','ITF-14']])
  test('Decode '+format+' on both axes',()=>{
    for (const vertical of [false,true]) assert.deepEqual(decodeBarcode(frame([digits],vertical)),{digits,format});
  });

test('Reject invalid, blank and ambiguous captures',()=>{
  for (const bad of ['10012345000018','96385073','4006381333932','036000291453']) assert.equal(decodeBarcode(frame([bad])),null);
  assert.equal(decodeBarcode(frame(['96385074','12345670'])),null);
  assert.equal(decodeBarcode({width:128,height:128,data:new Uint8ClampedArray(128*128*4)}),null);
});
