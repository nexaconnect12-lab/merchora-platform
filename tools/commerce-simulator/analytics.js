const report=document.querySelector('#report');
const shop=document.querySelector('#shop'), period=document.querySelector('#days');
const money=n=>(n<0?'−':'')+'S$'+Math.abs(n).toFixed(2);
function add(parent,tag,text='',cls=''){
  const node=document.createElement(tag);
  node.textContent=text;
  node.className=cls;
  parent.append(node);
  return node;
}
function draw(data){
  const metrics=add(report,'div','','metrics');
  for(const [label,value] of [['Net sales',money(data.net)],['Gross sales',money(data.gross)],
      ['Payments',data.payments],['Refunds',money(data.refunds)]]){
    add(add(metrics,'div',label),'b',value);
  }
  const chart=add(report,'section');
  add(chart,'h2','Daily sales');
  add(chart,'p','Green · mock payments   /   Orange · refunds on refund date');
  const plot=add(chart,'div');
  plot.id='plot';
  const peak=Math.max(1,...data.days.flatMap(d=>[d.gross,d.refunds]));
  for(const d of data.days){
    const group=add(plot,'div');
    group.title=d.date+' · Gross '+money(d.gross)+' · Refunds '+money(d.refunds);
    for(const n of [d.gross,d.refunds]){
      const bar=add(group,'i');
      bar.style.height=(100*n/peak)+'%';
      if(!n)bar.style.opacity='0.18';
    }
  }
  const axis=add(chart,'div','','bar');
  add(axis,'p',data.days[0].date);
  add(axis,'p',data.days.at(-1).date);
  const details=add(chart,'details');
  add(details,'summary','Daily breakdown');
  for(const d of data.days)add(details,'p',d.date+' · Gross '+money(d.gross)+' · Refunds '+money(d.refunds)+' · Net '+money(d.net));
  const grid=add(report,'div','','layout');
  const products=add(grid,'section');
  add(products,'h2','Product performance');
  add(products,'small','RANKED BY NET SALES');
  for(const p of data.products){
    const row=add(products,'article');
    add(row,'h3',p.title+' · '+money(p.net));
    add(row,'p',p.sold+' sold · '+p.refunded+' refunded');
  }
  const inventory=add(grid,'section');
  add(inventory,'h2','Ready stock');
  add(inventory,'small','CURRENT · LOW AT 1–2 AVAILABLE');
  for(const v of data.inventory){
    const row=add(inventory,'article');
    add(row,'h3',[v.title,v.size,v.color].join(' · '));
    add(row,v.status==='In stock'?'span':'strong',v.status);
    add(row,'p',v.onHand+' on hand · '+v.held+' held · '+v.available+' available');
  }
  if(!data.inventory.length)add(inventory,'p','No ready-stock variants.');
}
let request=0;
async function refresh(){
  const id=++request;
  report.replaceChildren('Loading…');
  try{
    const response=await fetch('/analytics/'+shop.value+'/'+period.value);
    if(!response.ok)throw new Error();
    const data=await response.json();
    if(id===request){report.replaceChildren();draw(data);}
  }catch{if(id===request)report.replaceChildren('Report unavailable. Try Refresh.');}
}
shop.onchange=period.onchange=document.querySelector('#refresh').onclick=refresh;
refresh();
