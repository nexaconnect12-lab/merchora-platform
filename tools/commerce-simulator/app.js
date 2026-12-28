const $=id=>document.getElementById(id);
const node=(tag,text,parent)=>{
  const el=document.createElement(tag);el.textContent=text;parent.append(el);return el;
};
let state,busy=false;
async function run(action,value=0,id){
  if(busy)return;
  busy=true;
  document.body.inert=true;
  try{
    const result=await fetch(action?'/simulate':'/state',action?{method:'POST',
      headers:{'Content-Type':'application/json','X-Simulation':'local'},
      body:JSON.stringify({version:state.version,action,value,id})}:{});
    if(!result.ok){
      $('notice').textContent=result.status===409?'State changed. Refresh before retrying.':'Action declined. Check quantities, available stock and order status.';
      return;
    }
    state=await result.json();
    render();
    $('notice').textContent=action?'Simulation updated.':'';
  }catch{$('notice').textContent='Simulator unavailable. Refresh to check the result.';}
  finally{busy=false;document.body.inert=false;}
}
function input(parent,title,value,max){
  const label=node('label',title+' ',parent);
  const field=node('input','',label);
  Object.assign(field,{type:'number',min:1,max,value,required:true});
  return field;
}
function button(parent,title,fn,primary=false){
  const element=node('button',title,parent);
  if(primary)element.className='main';
  element.onclick=fn;
}
const money=value=>'S$'+Number(value).toFixed(2);
function render(){
  const {stock,orders,products,minutes}=state;
  $('time').textContent='T + '+minutes+' min';
  const p=stock.position;
  $('units').value=p.onHand;
  for(const key of ['metrics','products','orders','history'])$(key).replaceChildren();
  for(const [key,value] of Object.entries({'On hand':p.onHand,Held:p.held,Available:p.available,Shortage:p.shortage}))
    node('b',value,node('div',key,$('metrics')));
  $('balance').textContent=p.shortage?'Shortage — restore stock or release holds.':
    stock.balanced?'Reconciled · '+stock.shipped+' shipped':'Mismatch — inspect counts.';
  node('p','Opening '+stock.opening+' + adjustments ('+stock.adjustments+') − shipped '+stock.shipped+
    ' = '+p.onHand+' physical · '+stock.outstanding+' outstanding',$('history'));
  for(const row of stock.history)node('p','Revision '+row.revision+' · '+row.before+' → '+row.after,$('history'));
  for(const [i,product] of products.entries()){
    const item=node('article','',$('products'));
    node('h3',product.title,item);
    node('p',product.mode+' · '+money(product.price)+(i?' estimate':''),item);
    const qty=input(item,'Qty',1,99);
    button(item,i?'Request pre-order':'Reserve stock',()=>qty.reportValidity()&&run(i?'preorder':'ready',qty.valueAsNumber),true);
  }
  if(!orders.length)node('p','Place a test order to see its next actions and history.',$('orders'));
  orders.forEach((order,index)=>{
    const card=node('article','',$('orders'));
    const line=order.lines[0];
    node('h3','#'+(orders.length-index)+' · '+line.title+' × '+line.input.quantity,card);
    node('strong',order.status+' · '+money(order.quote??order.total),card);
    if(order.tracking)node('p',order.tracking,card);
    node('p',order.history.map(h=>h.status).join(' → '),card);
    const actions=node('div','',card);actions.className='actions';
    const act=(action,title,main=false)=>button(actions,title,()=>run(action,0,order.id),main);
    switch(order.status){
      case 'Requested':
        if(order.mode==='ready-stock')act('reserve','Seller · Confirm',true);
        else{
          const amount=input(actions,'Final total (cents)',Math.round(order.total*100),99999999);
          button(actions,'Seller · Quote',()=>amount.reportValidity()&&run('quote',amount.valueAsNumber,order.id),true);
        }
        act('decline','Seller · Decline');break;
      case 'Quoted':act('accept','Buyer · Accept quote',true);act('decline','Seller · Decline');break;
      case 'Accepted':act('pay','Buyer · Mock pay',true);break;
      case 'Paid (mock)':act('pack','Seller · Pack',true);act('refund','Seller · Mock refund');break;
      case 'Packing':act('ship','Seller · Ship',true);act('refund','Seller · Mock refund');break;
      case 'Shipped':act('deliver','Seller · Deliver',true);break;
    }
    if(['Requested','Quoted','Accepted'].includes(order.status))act('cancel','Buyer · Cancel');
  });
}
$('advance').onclick=()=>run('advance');
$('count').onclick=()=>{if($('units').reportValidity())run('count',$('units').valueAsNumber);};
$('refresh').onclick=()=>run();
$('reset').onclick=()=>{if(confirm('Clear the entire local simulation and restore opening stock?'))run('reset');};
run();
