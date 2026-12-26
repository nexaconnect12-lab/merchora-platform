import test from 'node:test';
import assert from 'node:assert/strict';
import {add,total} from '../lib/cart.ts';
const item={id:'a',draftId:'b',title:'Bag',mode:'ready-stock',revision:1,listingRevision:2,
  category:'Bags',model:'P',description:'Blue',brand:'Test',photo:1,options:[]};
const option={id:'s',size:'S',color:'Blue',available:2,price:'0.10',currency:'USD'};
test('single-store cart combines quantities with exact amounts and guards changed listings',()=>{
  const first=add([],item,option);
  const two=add(first,item,option);
  assert.equal(total(add(two,item,{...option,id:'m'})),'USD 0.30');
  assert.throws(()=>add(two,item,option));
  assert.throws(()=>add(first,{...item,listingRevision:3},option));
  assert.throws(()=>add(first,item,{...option,id:'m',currency:'THB'}));
  assert.throws(()=>add(first,{...item,mode:'pre-order'},{...option,id:'m'}));
  assert.equal(total(add([],item,{...option,price:'100',currency:'JPY'})),'JPY 100');
});
