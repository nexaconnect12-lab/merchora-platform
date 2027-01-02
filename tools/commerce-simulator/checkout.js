const cart=document.querySelector('#cart'), panel=document.querySelector('#review');
const notice=document.querySelector('#notice');
const money=n=>'S$'+Number(n).toFixed(2);
function add(parent,tag,text){
  const element=document.createElement(tag);
  element.textContent=text;
  parent.append(element);
  return element;
}
function render(state){
  const {review,orders,balance,products,quantities,version}=state;
  async function run(action,fields={}){
    document.body.inert=true;
    notice.textContent='';
    try{
      const response=await fetch('/checkout-action',{method:'POST',
        headers:{'Content-Type':'application/json','X-Simulation':'local'},
        body:JSON.stringify({version,action,...fields})});
      if(response.ok)render(await response.json());
      else notice.textContent=response.status===409?'Another tab changed this demo. Reload to review.':
        'Check quantities, availability and order status. Select at least one item.';
    }catch{notice.textContent='Result unknown. Reload to check before retrying.';}
    finally{document.body.inert=false;}
  }
  document.querySelector('#reset').onclick=()=>{if(confirm('Discard all checkout demo orders?'))run('reset');};
  cart.replaceChildren();
  panel.replaceChildren();
  add(cart,'h2',orders?'Inventory':'Your cart');
  const inputs=products.map((p,i)=>{
    const row=add(cart,'article','');
    add(row,'small',p.name+' · '+p.mode);
    add(row,'h3',p.title+' · '+money(p.price));
    if(p.stock)add(row,'p',p.stock.available+' available · '+p.stock.held+' held');
    if(orders)return;
    const input=add(add(row,'label','Quantity '),'input','');
    Object.assign(input,{type:'number',min:0,max:99,value:quantities[i],disabled:!!review});
    return input;
  });
  if(!review){
    add(panel,'h2','Review your cart');
    add(panel,'p','Set quantity to zero to leave an item out. Each store and fulfillment method gets its own order.');
    add(panel,'button','Review cart').onclick=()=>run('review',{units:inputs.map(i=>i.valueAsNumber)});
    return;
  }
  add(panel,'small',review.address+' · '+review.groups.length+' orders');
  const total=balance?.current??review.total;
  add(panel,'h2',((balance?.estimated??review.estimated)?'Estimate ':'Total ')+money(total));
  if(orders){
    add(panel,'p','Original cart '+money(balance.original)+' · Minute '+state.minutes);
    add(panel,'button','+15 minutes').onclick=()=>run('advance');
  }else{
    add(panel,'p','No stock held yet. Check each seller before confirming.');
  }
  review.groups.forEach((g,i)=>{
    const row=add(panel,'article','');
    const r=orders?.[i];
    add(row,'small',g.store+' · '+g.mode);
    add(row,'h3',(r?.status??'Subtotal')+' · '+money(r?.quote??r?.total??g.subtotal));
    for(const l of r?.lines??g.items){
      const line=l.input??l.line;
      add(row,'p',line.quantity+' × '+l.title+' at '+money(line.price));
    }
    if(!r)return;
    const actions=add(row,'div','');
    actions.className='actions';
    const button=(name,action,fields={})=>add(actions,'button',name).onclick=()=>run(action,{order:r.id,...fields});
    const ready=r.mode==='ready-stock';
    if(r.status==='Requested'){
      if(ready)button('Seller · Confirm','reserve');
      else button('Seller · Quote listed total','quote');
      button('Seller · Decline','decline');
    }
    if(r.status==='Quoted')button('Buyer · Accept quote','accept');
    if(r.status==='Accepted')button('Buyer · Mock pay','pay');
    if(['Requested','Quoted','Accepted'].includes(r.status)){
      if(ready&&r.lines[0].input.quantity>1)button('Buyer · Cancel one unit','reduce',{variant:r.lines[0].input.variant});
      button('Buyer · Cancel order','cancel');
    }
    if(r.status==='Paid (mock)')button('Seller · Pack','pack');
    if(['Paid (mock)','Packing'].includes(r.status))button('Seller · Mock refund','refund');
    if(r.status==='Packing')button('Seller · Ship','ship');
    if(r.status==='Shipped')button('Seller · Deliver','deliver');
  });
  if(!orders){
    add(panel,'button','Edit cart').onclick=()=>run('edit');
    const submit=add(panel,'button','Confirm orders');
    submit.className='main';
    submit.onclick=()=>run('confirm');
  }
}
fetch('/cart').then(r=>r.json()).then(render).catch(()=>notice.textContent='Unable to load demo. Reload to retry.');
