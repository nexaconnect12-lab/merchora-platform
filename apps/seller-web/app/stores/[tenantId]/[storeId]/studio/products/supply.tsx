import {Editor,type Save,type Variant,type Workspace} from './products';

export function Supply({item,save,verified,view}:{view:Workspace;item:Variant;save:Save;verified:boolean}){
  const stock=item.stock!;
  const listing=view.listings?.channels.find(l=>l.channel==='store');
  const campaign=stock.campaign;
  const threshold=stock.reorderAt??2;
  const base={id:item.id,variantRevision:item.revision,expectedRevision:stock.revision};
  return <>
    {verified && item.available<=threshold &&
      <p role="alert">Low stock · {item.available} available · Reorder at {threshold}</p>}
    {view.canApproveStock && <details><summary>Multi-store promotions</summary>
      <p>Private THB checkout only. One discount per SKU. Starting a campaign replaces the previous one.</p>
      {campaign && <>
        <p>Last saved · {campaign.percent}% off · {campaign.coupon||'Automatic'} · Ends {campaign.ends}
          {campaign.listingRevision!==listing?.revision?' · Listing changed':''}</p>
        <Editor action="promotion" save={save} label="End campaign"
          build={f=>({...base,listingRevision:campaign.listingRevision,percent:0,coupon:'',hours:0,stop:true,confirmed:f.has('confirm')})}>
          <label><input name="confirm" type="checkbox" required/> Stop this offer for new checkouts</label>
        </Editor>
      </>}
      {verified && listing?.status==='Approved privately' && !listing.stale && !listing.blocker &&
       listing.preview.mode==='ready-stock' && listing.preview.options.every(o=>o.currency==='THB') ?
        <Editor action="promotion" save={save} label="Start campaign" build={f=>({...base,listingRevision:listing.revision,
          percent:Number(f.get('percent')),hours:Number(f.get('hours')),coupon:f.get('coupon'),stop:false,confirmed:f.has('confirm')})}>
          <label>Discount percent<input type="number" min={1} max={90} required name="percent"/></label>
          <label>Duration in hours<input type="number" min={1} max={720} required defaultValue={24} name="hours"/></label>
          <label>Visible coupon code<input name="coupon" pattern="[A-Z0-9]{3,20}" maxLength={20}/></label>
          <p>Use 3–20 uppercase letters or digits. Leave blank for automatic savings.</p>
          <label><input name="confirm" type="checkbox" required/> Apply this discount immediately</label>
        </Editor>:<p>Verify inventory and approve a ready-stock THB store listing to start.</p>}
    </details>}
    <details><summary>Low stock alert</summary>
      <Editor action="supply" save={save} label="Save threshold"
        build={f=>({...base,action:'threshold',units:Number(f.get('units')),confirmed:f.has('confirm')})}>
        <label>Alert at or below<input name="units" type="number" required min={0} max={1000000} defaultValue={threshold}/></label>
        <label><input type="checkbox" name="confirm" required/> Apply to this SKU</label>
      </Editor>
    </details>
    {verified && view.canApproveStock && <details><summary>Adjust sellable inventory</summary>
      <Editor action="supply" save={save} label="Save adjustment"
        build={f=>({...base,action:f.get('direction'),reference:f.get('reason'),units:Number(f.get('units')),confirmed:f.has('confirm')})}>
        <label>Direction<select name="direction"><option value="decrease">Decrease</option><option value="increase">Increase</option></select></label>
        <label>Adjustment units<input name="units" type="number" min={1} max={1000000} required/></label>
        <label>Adjustment reason<input name="reason" maxLength={160} required/></label>
        <label><input type="checkbox" name="confirm" required/> I verified the correction. Returns and deliveries are recorded separately.</label>
      </Editor>
    </details>}
    <details><summary>Supplier purchase orders</summary>
      <p>Linked supplier · {view.supplier?.name??'Manage sourcing to link a shop'}</p>
      <p>Private records only. No supplier messages or stock changes on order.</p>
      {verified && view.verification && <Editor action="supply" save={save} label="Record purchase order"
        build={f=>({...base,action:'order',reference:f.get('reference'),pin:view.verification,units:Number(f.get('units')),confirmed:f.has('confirm')})}>
        <label>PO reference<input name="reference" required pattern="[A-Za-z0-9_\-]{1,40}"/></label>
        <label>Ordered units<input name="units" type="number" min={1} max={1000000} required/></label>
        <label><input type="checkbox" name="confirm" required/> I ordered these units from the linked supplier</label>
      </Editor>}
      {stock.purchases?.map(lot=><section key={lot.reference}>
        <h4>{lot.reference} · {lot.name}</h4>
        <p>{lot.ordered} ordered · {lot.received} received · {lot.closed?'Cancelled balance':lot.outstanding+' incoming'}</p>
        {lot.receipts?.map(receipt=><p key={receipt.reference}>Receipt {receipt.reference} · {receipt.units} units</p>)}
        {lot.outstanding>0 && verified && view.canApproveStock && <Editor action="supply" save={save} label="Receive stock"
          build={f=>({...base,action:'receive',reference:lot.reference,delivery:f.get('delivery'),units:Number(f.get('units')),confirmed:f.has('confirm')})}>
          <label>Delivery reference<input name="delivery" required pattern="[A-Za-z0-9_\-]{1,40}"/></label>
          <label>Received units<input name="units" type="number" min={1} max={lot.outstanding} required/></label>
          <label><input type="checkbox" name="confirm" required/> I inspected these sellable units and excluded them from previous counts</label>
        </Editor>}
        {lot.outstanding>0 && <Editor action="supply" save={save} label="Close balance"
          build={f=>({...base,action:'cancel',reference:lot.reference,units:0,confirmed:f.has('confirm')})}>
          <label><input type="checkbox" name="confirm" required/> Cancel remaining units</label>
        </Editor>}
      </section>)}
    </details>
  </>;
}
