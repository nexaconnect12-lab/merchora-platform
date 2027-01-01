import {Editor,type Save,type Variant} from './products';

export function Supply({item,save,verified}:{item:Variant;save:Save;verified:boolean}){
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
  </>;
}
