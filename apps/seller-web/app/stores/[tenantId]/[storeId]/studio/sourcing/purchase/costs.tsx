'use client';

import {useState} from 'react';
import {calculate,wholeCurrency,type Prices,type Purchase} from '../../../../../../../lib/purchase.ts';

const blank=(currency:string):Prices=>({currency,retail:'',discounted:'',cost:''});

export default function Costs({initial,shopCurrency,currencies,save}:{
  initial:Purchase|null;shopCurrency:string;currencies:string[];
  save:(input:Prices,revision:number)=>Promise<Purchase|number>;
}){
  const [saved,setSaved]=useState(initial);
  const [prices,setPrices]=useState<Prices>(initial??blank(shopCurrency));
  const [busy,setBusy]=useState(false);
  const [message,setMessage]=useState('');
  const [error,setError]=useState('');
  const {currency}=prices;
  const preview=calculate(prices);
  const whole=wholeCurrency(currency);
  function change(next:Prices){
    setMessage('');
    setError('');
    setPrices(next);
  }
  function field(key:'retail'|'discounted'|'cost',label:string){
    return <label className="field">{label}
      <input required maxLength={whole?12:15} inputMode={whole?'numeric':'decimal'} autoComplete="off"
        disabled={busy} value={prices[key]} onChange={e=>change({...prices,[key]:e.target.value})}/>
    </label>;
  }
  const uncertain='Save could not be confirmed. Reload to check saved amounts before retrying.';
  return <form className="form-panel" onSubmit={async event=>{
    event.preventDefault();
    if(busy || preview.error) return;
    setBusy(true);
    setMessage('');
    setError('');
    try{
      const {retail,discounted,cost}=prices;
      const result=await save({currency,retail,discounted,cost},saved?.revision??0);
      if(typeof result==='number'){
        setError(result===409?'The draft, source shop or costs changed. Reload before editing.':
          result===400?'Check all amounts and the currency.':
          [401,403,404].includes(result)?'Purchase cost access is unavailable. Return to sourcing.':uncertain);
      }else{
        setSaved(result);
        setPrices(result);
        setMessage('Private purchase costs saved.');
      }
    }catch{setError(uncertain);}
    finally{setBusy(false);}
  }}>
    <h2>Unit costs</h2>
    {saved && <p>Saved purchase cost · {saved.currency} {saved.cost}</p>}
    <label className="field">Purchase currency
      <select disabled={busy} value={currency} onChange={e=>change(blank(e.target.value))}>
        {currencies.map(code=><option key={code}>{code}</option>)}
      </select>
    </label>
    <p className="help">Changing currency clears all three inputs. No conversion is performed.
      {whole?' Use whole amounts.':' Use up to two decimal places.'} Enter up to 12 digits before the decimal point.</p>
    {field('retail','Original retail price')}
    {field('discounted','Discounted purchase price')}
    <button type="button" className="secondary" disabled={busy||!prices.retail}
      onClick={()=>change({...prices,discounted:prices.retail})}>No discount</button>
    <p aria-live="polite">{preview.amount!==undefined ?
      'Discount · '+currency+' '+preview.amount+' ('+preview.percent+'%)':'Discount · —'}</p>
    {field('cost','Actual purchase cost')}
    <button type="button" className="secondary" disabled={busy||preview.amount===undefined}
      onClick={()=>change({...prices,cost:prices.discounted})}>Use discounted price</button>
    <p className="help">Record the amount paid per unit. This may differ from the discounted price.</p>
    {preview.error && <p className="help">{preview.error}</p>}
    <button disabled={busy||!!preview.error}>Save purchase costs</button>{' '}
    <button type="button" className="secondary" disabled={busy}
      onClick={()=>change(saved??blank(shopCurrency))}>Reset changes</button>
    <p role="status">{busy?'Saving…':message}</p>
    {error && <p role="alert">{error} <a className="text-link" href="">Reload costs</a></p>}
  </form>;
}
