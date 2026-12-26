import test from 'node:test';
import assert from 'node:assert/strict';
import {defaults,mapped} from '../lib/marketplace.ts';
import type {Product} from '../lib/export.ts';
const product:Product={revision:1,listingRevision:3,title:'Canvas bag',description:'Canvas',photo:2,mode:'ready-stock',
  attributes:{category:'Bags',brand:'Sky',model:'M1'},variants:[{sku:'P1',size:'M',color:'Blue',price:'10.00',currency:'USD',stock:4}]};
test('destination mappings leave confirmed values intact and reject missing shipping',()=>{
  const m=defaults(product);
  assert.throws(()=>mapped(product,m));
  const fields={...m,brand:'123',category:'789',attribute:'Series',shipping:'Parcel',weight:'200'};
  const result=mapped(product,fields);
  assert.equal(result.properties[0].value,'M1');
  assert.equal(result.shipping.grams,200);
  assert.equal(product.attributes.brand,'Sky');
  for(const weight of ['-1','0','1e3','1.2']) assert.throws(()=>mapped(product,{...fields,weight}));
  assert.throws(()=>mapped(product,{...fields,category:'  '}));
});
