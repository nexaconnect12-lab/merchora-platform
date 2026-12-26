import test from 'node:test';
import assert from 'node:assert/strict';
import {defaults,mapped,worksheet,issues} from '../lib/marketplace.ts';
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
const entry={...product,image:'photo-1.webp',mapping:mapped(product,{...defaults(product),shipping:'Parcel',weight:'200'})};
test('TikTok Shop groups options, prices and stock under the approved product',()=>{
  assert.equal(worksheet('store',[entry]),null);
  const row=worksheet('tiktok',[entry])!.rows[0];
  assert.ok(row.skus);
  assert.equal(row.mainImages[0],entry.image);
  assert.deepEqual(row.skus[0].sellingPrice,{currency:'USD',amount:'10.00'});
  assert.equal(row.skus[0].availableStock,4);
  assert.equal(row.skus[0].options[1].value,'Blue');
});
test('Shopee builds consistent variation indexes and kilogram weights',()=>{
  const second={...entry.variants[0],sku:'P2',size:'L'};
  const row=worksheet('shopee',[{...entry,variants:[...entry.variants,second]}])!.rows[0];
  assert.ok(row.models);
  assert.deepEqual(row.models[1].tierIndex,[1,0]);
  assert.equal(row.weightKg,0.2);
  assert.throws(()=>worksheet('shopee',[{...entry,variants:[...entry.variants,{...second,size:''}]}]));
});
test('Lazada keeps fulfilment and delivery on unstocked offers without inventing quantity',()=>{
  const row=worksheet('lazada',[{...entry,mode:'pre-order',variants:[{...entry.variants[0],stock:null}]}])!.rows[0];
  assert.ok(row.offers);
  assert.equal(row.offers[0].quantity,null);
  assert.equal(row.offers[0].delivery,'Parcel');
  assert.equal(row.offers[0].sellerSku,'P1');
  assert.equal(row.attributes.name,entry.title);
});
test('per-channel reports reject duplicate normalized SKUs, incomplete tiers and invalid prices or stock',()=>{
  assert.deepEqual(issues('store',[product]),[]);
  const variant=product.variants[0];
  const other={...product,variants:[{...variant,sku:'ｐ1',stock:0,price:'0'}]};
  assert.equal(issues('tiktok',[product,other]).length,3);
  assert.match(issues('shopee',[{...product,variants:[variant,{...variant,sku:'P3',color:''}]}])[0],/tiers/);
  assert.match(issues('lazada',[{...product,mode:'pre-order'}])[0],/stock/);
});
