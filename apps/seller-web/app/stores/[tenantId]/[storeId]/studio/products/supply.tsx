import {Editor,type Save,type Variant,type Workspace} from './products';

export function Supply({item,save,verified,view}:{view:Workspace;item:Variant;save:Save;verified:boolean}){
  const stock=item.stock!;
  const base={id:item.id,variantRevision:item.revision,expectedRevision:stock.revision};
  return <>
    {stock.reorderAt!=null && verified && item.available<=stock.reorderAt &&
      <p role="alert">Low stock · {item.available} available · Reorder at {stock.reorderAt}</p>}
    <details><summary>Low stock alert</summary>
      <Editor action="supply" save={save} label="Save threshold"
        build={f=>({...base,action:'threshold',units:Number(f.get('units')),confirmed:f.has('confirm')})}>
        <label>Alert at or below<input name="units" type="number" required min={0} max={1000000} defaultValue={stock.reorderAt??0}/></label>
        <label><input type="checkbox" name="confirm" required/> Apply to this SKU</label>
      </Editor>
    </details>
    {verified && view.listings?.canApprove && <details><summary>Adjust sellable inventory</summary>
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
        {lot.outstanding>0 && verified && view.listings?.canApprove && <Editor action="supply" save={save} label="Receive stock"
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
