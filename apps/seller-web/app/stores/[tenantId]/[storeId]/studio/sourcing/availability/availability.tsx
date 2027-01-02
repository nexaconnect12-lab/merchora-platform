'use client';

import {useEffect,useState} from 'react';

const modes={'ready-stock':'Ready stock','pre-order':'Pre-order','personal-shopper':'Personal shopper'};
const purchases={'not-purchased':'Not purchased',ordered:'Ordered · awaiting receipt',purchased:'Purchased',returned:'Returned'};
const checks={unknown:'Unverified',available:'Available',unavailable:'Unavailable'};
type Selection={mode:keyof typeof modes;purchaseStatus:keyof typeof purchases;availability:keyof typeof checks};
export type Edit=Selection & {checkedNow:boolean;purchaseConfirmed:boolean};
export type Configuration=Selection & {revision:number;lastCheckedAt:number|null;expiresAt:number|null;
  contextChanged:boolean;checkCurrent:boolean;eligibleForInventoryReview:boolean};

function formValues(saved:Configuration|null):Edit{
  return {mode:saved?.mode??'pre-order',purchaseStatus:saved && !saved.contextChanged?saved.purchaseStatus:'not-purchased',
    availability:saved?.availability??'unknown',checkedNow:false,purchaseConfirmed:false};
}

function stamp(seconds:number){
  return new Date(seconds*1000).toISOString().slice(0,19).replace('T',' ')+' UTC';
}

function Summary({saved}:{saved:Configuration}){
  const [expired,setExpired]=useState(false);
  useEffect(()=>{
    if(!saved.checkCurrent || !saved.expiresAt) return;
    const remaining=saved.expiresAt*1000-Date.now();
    const refresh=()=>{if(Date.now()>=saved.expiresAt!*1000) setExpired(true);};
    refresh();
    const timer=setTimeout(()=>setExpired(true),Math.max(0,Math.min(remaining,86400000)));
    document.addEventListener('visibilitychange',refresh);
    return ()=>{clearTimeout(timer);document.removeEventListener('visibilitychange',refresh);};
  },[saved]);
  const current=saved.checkCurrent&&!expired&&!saved.contextChanged;
  return <section aria-label="Saved availability">
    <h2>Saved configuration</h2>
    <strong>{modes[saved.mode]} · {purchases[saved.purchaseStatus]}</strong>
    {saved.contextChanged && <p>The draft or source changed. These are previous details. Review the purchase and check availability again.</p>}
    <p>{saved.mode==='ready-stock'?'Physical availability':'Source availability'} · {current?checks[saved.availability]:'Unverified'}</p>
    {saved.lastCheckedAt!==null && <p className="help">Last seller check · {stamp(saved.lastCheckedAt)}</p>}
    {current && saved.expiresAt && <p className="help">Check expires · {stamp(saved.expiresAt)}</p>}
    {!current && !saved.contextChanged && saved.expiresAt && <p>This check is no longer current.</p>}
    <p>{current && saved.eligibleForInventoryReview?'Eligible for inventory review.':'No confirmed inventory.'}</p>
  </section>;
}

export default function Availability({initial,save}:{initial:Configuration|null;
  save:(edit:Edit,revision:number)=>Promise<Configuration|number>}){
  const [saved,setSaved]=useState(initial);
  const [edit,setEdit]=useState(()=>formValues(initial));
  const [busy,setBusy]=useState(false);
  const [message,setMessage]=useState('');
  const [error,setError]=useState('');
  const ready=edit.mode==='ready-stock';
  const purchased=edit.purchaseStatus==='purchased';
  const needsCheck=edit.availability!=='unknown';
  const allowed=(!purchased||edit.purchaseConfirmed) && (!needsCheck||edit.checkedNow) &&
    !(ready && !purchased && edit.availability==='available');
  function change(next:Partial<Edit>){
    setMessage('');
    setError('');
    setEdit({...edit,...next});
  }
  const uncertain='Save could not be confirmed. Reload to check the saved configuration before retrying.';
  return <div className="form-panel studio">
    {saved?<Summary key={saved.revision} saved={saved}/>:<p>No saved configuration. No confirmed inventory.</p>}
    <form onSubmit={async event=>{
      event.preventDefault();
      if(busy||!allowed) return;
      setBusy(true);setMessage('');setError('');
      try{
        const result=await save(edit,saved?.revision??0);
        if(typeof result==='number'){
          setError(result===409?'The product, shop or configuration changed. Reload to review current details.':
            result===400?'Check your purchase and availability selections.':
            [401,403,404].includes(result)?'Access unavailable. Return to sourcing.':uncertain);
        }else{
          setSaved(result);setEdit(formValues(result));setMessage('Private availability saved.');
        }
      }catch{setError(uncertain);}
      finally{setBusy(false);}
    }}>
      <fieldset disabled={busy}>
        <legend>Fulfilment settings</legend>
        <label className="field">Fulfilment mode<select value={edit.mode} onChange={e=>change({
          mode:e.target.value as Edit['mode'],availability:'unknown',checkedNow:false,purchaseConfirmed:false})}>
          {Object.entries(modes).map(([value,title])=><option key={value} value={value}>{title}</option>)}
        </select></label>
        <p className="help">{ready?'Check items physically in your possession. Only purchased items can be marked available.':
          edit.mode==='pre-order'?'Confirm source availability and final price before accepting a pre-order.':
          'Check the shop for each request. Confirm the item and final price with the buyer before purchase.'}</p>
        <label className="field">Purchase status<select value={edit.purchaseStatus} onChange={e=>change({
          purchaseStatus:e.target.value as Edit['purchaseStatus'],availability:'unknown',checkedNow:false,purchaseConfirmed:false})}>
          {Object.entries(purchases).map(([value,title])=><option key={value} value={value}>{title}</option>)}
        </select></label>
        {purchased && <label><input type="checkbox" checked={edit.purchaseConfirmed}
          onChange={e=>change({purchaseConfirmed:e.target.checked})}/> I confirm this item has been purchased.</label>}
        <label className="field">Availability check<select value={edit.availability}
          onChange={e=>change({availability:e.target.value as Edit['availability'],checkedNow:false})}>
          {Object.entries(checks).map(([value,title])=><option key={value} value={value}
            disabled={value==='available'&&ready&&!purchased}>{title}</option>)}
        </select></label>
        {needsCheck && <label><input type="checkbox" checked={edit.checkedNow}
          onChange={e=>change({checkedNow:e.target.checked})}/>
          {ready?' I checked physical availability just now.':' I checked availability at the source shop just now.'}</label>}
        <p className="help">A seller check lasts up to 24 hours. Saving as unverified clears the current result.</p>
        <button disabled={!allowed}>Save availability</button>{' '}
        <button type="button" className="secondary" onClick={()=>change(formValues(saved))}>Reset changes</button>
      </fieldset>
      <p role="status">{busy?'Saving…':message}</p>
      {error && <p role="alert">{error} <a className="text-link" href="">Reload availability</a></p>}
    </form>
  </div>;
}
