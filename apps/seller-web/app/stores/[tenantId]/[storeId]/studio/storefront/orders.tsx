'use client';
import {useState} from 'react';
import type {Line} from '../../../../../../lib/cart.ts';
export type Receipt={id:string;status:string;revision:number;address:string;mode:string;mine:boolean;total:number;currency:string;
  quote:number|null;tracking:string;history:{status:string;at:string}[];
  lines:{title:string;size:string;color:string;input:{quantity:number;price:string}}[]};
export type Desk={orders:Receipt[];canConfirm:boolean};
export type Send=(input:object)=>Promise<number>;

export function Checkout({lines,send,storage,clear}:{lines:Line[];send:Send;storage:string;clear:()=>void}){
  const [busy,lock]=useState(false);
  const [note,say]=useState('');
  return <form onSubmit={async e=>{
    e.preventDefault();
    const data=new FormData(e.currentTarget);
    lock(true);
    try{
      const address=data.get('address');
      const items=lines.map(({product,draft,variant,listing,revision,quantity,price,currency})=>
        ({product,draft,variant,listing,revision,quantity,price,currency}));
      const key=storage+'.pending';
      const body={address,lines:items,confirmed:data.has('confirm')};
      const serialized=JSON.stringify(body);
      const prior=JSON.parse(sessionStorage.getItem(key)??'null');
      const id=prior?.serialized===serialized?prior.id:crypto.randomUUID();
      sessionStorage.setItem(key,JSON.stringify({serialized,id}));
      const status=await send({...body,id});
      if(status===200){
        sessionStorage.removeItem(key);
        clear();
        location.reload();
      }else say(status===409?'Recheck listing prices, quantities and availability. Remove outdated items and add them again.':
        'Check request history before retrying this same cart.');
    }catch{say('Check tab storage and request history before retrying.');}
    finally{lock(false);}
  }}>
    <fieldset disabled={busy}>
      <legend>Test checkout</legend>
      <label className="field">Simulated delivery address<select name="address"><option>Demo home</option><option>Demo office</option></select></label>
      <label><input type="checkbox" required name="confirm"/> I reviewed this test request. No payment or delivery will occur.</label>
      <button>Submit test request</button>
      <p role="status">{note}</p>
    </fieldset>
  </form>;
}

export function Orders({desk}:{desk:Desk}){
  return <section className="form-panel" style={{overflowWrap:'anywhere'}}>
    <h2>Test order history</h2>
    {!desk.orders.length && <p>No test requests yet.</p>}
    {desk.orders.map(r=><article key={r.id}>
      <h3>{r.status} · {r.id.slice(0,8)}</h3>
      <p>{r.mode} · {r.address}</p>
      {r.lines.map((l,i)=><p key={i}>{l.title} {l.size} {l.color} · {l.input.quantity} × {l.input.price}</p>)}
      <p>Subtotal · {r.currency} {r.total}</p>
    </article>)}
  </section>;
}
