'use client';
import {useState} from 'react';
export type Alert={orderId:string;key:string;status:string;updated:string;tracking:string;revision:number;unread:number};
export type Ack=Pick<Alert,'key'|'orderId'|'revision'>;

export function Alerts({items,acknowledge}:{items:Alert[];acknowledge:(input:Ack)=>Promise<number>}){
  const [all,setAll]=useState(false);
  const [busy,setBusy]=useState(false);
  const [error,setError]=useState('');
  const unread=items.reduce((sum,row)=>sum+row.unread,0);
  const visible=items.filter(row=>all||row.unread>0);
  async function read({key,orderId,revision}:Alert){
    setBusy(true);
    const status=await acknowledge({key,orderId,revision}).catch(()=>503);
    if(status===200){location.reload();return;}
    setBusy(false);
    setError('Could not verify the read status. Refresh alerts before retrying.');
  }
  return <section className="form-panel" aria-label="Seller alerts">
    <h2>Order alerts · {unread} unread</h2>
    <button className="secondary" onClick={()=>location.reload()}>Refresh alerts</button>
    <label><input type="checkbox" checked={all} onChange={e=>setAll(e.target.checked)}/> Include read orders</label>
    {error&&<p role="alert">{error}</p>}
    {!visible.length&&<p>No {all?'':'unread '}order alerts.</p>}
    {visible.map(row=><details key={row.key} style={{overflowWrap:'anywhere'}}>
      <summary>{row.status} · {row.orderId.slice(0,8)} · {row.unread} unread</summary>
      <p>Updated <time>{row.updated}</time>{row.tracking&&' · '+row.tracking}</p>
      <p><a className="text-link" href={'#order-'+row.orderId}>View order history</a></p>
      {row.unread>0&&<button disabled={busy} onClick={()=>read(row)}>Mark through update {row.revision} read</button>}
    </details>)}
  </section>;
}
