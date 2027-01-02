export type Line={returnState?:string|null;id:string;revision:number;status:string;captured:number;refunded:number;fee:number;net:number;
  settled:boolean;pending:number;matched:boolean;entries:{operation:string;action:string;cents:number;at:string}[]};
export type Report=Pick<Line,'captured'|'refunded'|'fee'|'net'|'pending'|'matched'>&{currency:'THB';lines:Line[]};
export type Command={operation:string;child:string;revision:number;action:'refund'|'settle';cents:number;confirmed:true};

export function thb(cents:number){
  if(!Number.isSafeInteger(cents)||cents<0)throw Error('Invalid amount');
  return 'THB '+Math.floor(cents/100).toLocaleString('en-US')+'.'+String(cents%100).padStart(2,'0');
}
export function refundCents(value:string){
  if(!/^(0|[1-9][0-9]{0,11})(\.[0-9]{1,2})?$/.test(value))return 0;
  const [units,minor='']=value.split('.');
  return Number(units)*100+Number(minor.padEnd(2,'0'));
}
export function terms(row:Line){
  const balance=row.captured-row.refunded;
  if((row.returnState && !['Declined','Received'].includes(row.returnState))||!row.matched||row.settled||!Number.isSafeInteger(balance)||balance<=0||balance!==row.pending||
      !['Paid (mock)','Packing','Delivered'].includes(row.status))return null;
  const fee=Math.floor((balance*2+50)/100);
  return {balance,fee,net:balance-fee,deliver:row.status==='Delivered'&&row.returnState!=='Received'};
}
export function allowed(row:Line,command:Command){
  const quote=terms(row);
  return !!quote && command.confirmed===true && command.child===row.id && command.revision===row.revision &&
    Number.isSafeInteger(command.cents) && command.cents>0 &&
    (command.action==='refund'?command.cents<=quote.balance&&(row.returnState!=='Received'||command.cents===quote.balance):
      command.action==='settle'&&quote.deliver&&command.cents===quote.net);
}
