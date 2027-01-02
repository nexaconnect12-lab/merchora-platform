import {notFound,redirect} from 'next/navigation';
import {currentSession,sellerApi,ApiFailure} from '../../../../../lib/server.ts';
import {isId} from '../../../../../lib/setup-validation.ts';
import {thb} from '../../../../../lib/split-payments.ts';
import styles from './report.module.css';

export const dynamic='force-dynamic';
export const metadata={title:'Commerce dashboard · Merchora',robots:{index:false,follow:false}};
type Sales={payments:number;gross:number;refundCount:number;refunds:number;net:number;fees:number;settled:number};
type Snapshot={
  asOf:string;openReturns:number;awaitingDispatch:number;inTransit:number;unsettled:number;
  sales:Sales&{days:(Sales&{date:string})[];products:{product:string;title:string;units:number;gross:number}[];
    balance:{captured:number;refunded:number;fees:number;settled:number;pending:number}};
  inventory:{title:string;sku:string;size:string;color:string;verified:number;held:number;
    reorderAt:number;incoming:number;daysOfCover:number|null;suggested:number|null;dispatched:number;
    damaged:number;available:number;status:string;shortage:number}[];
};
const money=(n:number)=>n<0?'−'+thb(-n):thb(n);

function Metrics({items}:{items:[string,string|number][]}){
  return <dl className={styles.metrics}>{items.map(([label,value])=>
    <div key={label}><dt>{label}</dt><dd>{value}</dd></div>)}</dl>;
}

export default async function Analytics({params,searchParams}:{
  params:Promise<{tenantId:string;storeId:string}>;searchParams:Promise<{days?:string|string[]}>}){
  const {tenantId,storeId}=await params;
  const {days='7'}=await searchParams;
  if(!isId(tenantId)||!isId(storeId)||(days!=='7'&&days!=='30'))notFound();
  const session=await currentSession();
  if(!session)redirect('/');
  const base=`/stores/${tenantId}/${storeId}`;
  const shop=base+'/studio/storefront';
  let report:Snapshot;
  try{
    report=await sellerApi<Snapshot>(`/api/commerce/simulation/${tenantId}/stores/${storeId}/analytics/${days}`,session);
  }catch(e){
    if(e instanceof ApiFailure&&e.status===401)redirect('/');
    return <main><h1>Report unavailable</h1><p>Check this store’s isolated checkout configuration and your approval access.</p>
      <a className="text-link" href={base}>Back to store</a></main>;
  }
  const {sales:s,inventory}=report;
  const {balance:b}=s;
  const peak=Math.max(1,...s.days.flatMap(day=>[day.gross,day.refunds]));
  const sum=(field:'verified'|'held'|'available'|'damaged'|'shortage')=>inventory.reduce((n,v)=>n+v[field],0);
  return <main className={styles.report}>
    <nav><a href={base}>← Store</a><a href={shop}>Orders &amp; alerts</a><a href={shop+'/payments'}>Payments</a></nav>
    <h1>Commerce dashboard</h1>
    <p>Private store simulation · THB · Updated {new Date(report.asOf).toISOString().slice(0,16).replace('T',' ')} UTC</p>
    <nav aria-label="Reporting period">{['7','30'].map(d=>
      <a key={d} aria-current={d===days?'page':undefined} href={'?days='+d}>{d} days</a>)}
      <a href={'?days='+days}>Refresh</a></nav>
    <section aria-label="Sales report">
      <h2>Sales · {s.days[0].date} – {s.days.at(-1)!.date}</h2>
      <p>Captured seller orders only. Net sales exclude settlement fees.</p>
      <Metrics items={[[ 'Net sales',money(s.net)],['Gross sales',money(s.gross)],['Refunds',money(s.refunds)],
        ['Payments',s.payments],['Refund events',s.refundCount],['Fees',money(s.fees)],['Net settled',money(s.settled)]]}/>
      <h3>Daily activity</h3>
      <p><span className={styles.green}>■</span> Gross sales &nbsp; <span className={styles.orange}>■</span> Refunds</p>
      <div className={styles.plot} aria-hidden="true">{s.days.map(d=>
        <div key={d.date} title={d.date+' · '+money(d.gross)+' gross · '+money(d.refunds)+' refunded'}>
          <i style={{height:100*d.gross/peak+'%'}}/><i style={{height:100*d.refunds/peak+'%'}}/>
        </div>)}</div>
      <div className={styles.axis}><span>{s.days[0].date}</span><span>{s.days.at(-1)!.date}</span></div>
      {!s.payments&&!s.refundCount&&<p>No captures or refunds during this period.</p>}
      <details><summary>Daily sales report</summary>
        <div className={styles.scroll}><table><thead><tr>{['UTC date','Payments','Gross','Refunds','Net sales','Fees','Settled'].map(h=><th key={h}>{h}</th>)}</tr></thead>
        <tbody>{s.days.slice().reverse().map(d=><tr key={d.date}><th>{d.date}</th><td>{d.payments}</td>
          {[d.gross,d.refunds,d.net,d.fees,d.settled].map((x,i)=><td key={i}>{money(x)}</td>)}</tr>)}</tbody></table></div>
      </details>
    </section>
    <section><h2>Product performance</h2><p>Ranked by captured sales before order-level refunds.</p>
      {!s.products.length&&<p>No products sold in this period.</p>}
      {s.products.map(p=><div className={styles.row} key={p.product}><strong>{p.title}</strong>
        <span>{p.units} units · {money(p.gross)}</span></div>)}
    </section>
    <h2>Current store position</h2><p>All recorded orders and current stock, independent of the date filter.</p>
    <Metrics items={[[ 'Pending settlement',money(b.pending)],['Unsettled orders',report.unsettled],
      ['Awaiting dispatch',report.awaitingDispatch],['In transit',report.inTransit],['Open returns',report.openReturns]]}/>
    <section><h2>Settlement reconciliation</h2>
      <Metrics items={[[ 'Captured',money(b.captured)],['Refunded',money(b.refunded)],['Fees',money(b.fees)],['Settled',money(b.settled)],['Pending',money(b.pending)]]}/>
      <p>Captured less refunds and fees equals settled plus pending.</p>
    </section>
    <section><h2>Inventory</h2>
      <Metrics items={[[ 'Verified units',sum('verified')],['Reserved',sum('held')],['Available',sum('available')],['Shortage',sum('shortage')],['Damaged',sum('damaged')]]}/>
      <p>Low stock means one or two units available. Unverified counts do not add to availability.</p>
      <p>Days of cover use dispatches during this reporting period. Suggested units restore availability above the alert threshold after incoming orders. Default threshold is two units.</p>
      {!inventory.length&&<p>No active variants.</p>}
      {inventory.map((v,i)=><div className={styles.row} key={i}>
        <div><strong>{v.title}</strong><br/>{v.sku} · {v.size} · {v.color}</div>
        <div><b className={v.status==='In stock'?styles.green:styles.orange}>{v.status}</b>
        <br/>{v.available} available · {v.held} reserved · {v.damaged} damaged{v.shortage>0?' · '+v.shortage+' short':''}
        <br/>Reorder at {v.reorderAt} · {v.incoming} incoming · {v.dispatched} dispatched
        <br/>Cover {v.daysOfCover==null?'unknown':v.daysOfCover+' days'} · Suggested {v.suggested??'verify first'}</div>
      </div>)}
    </section>
  </main>;
}
