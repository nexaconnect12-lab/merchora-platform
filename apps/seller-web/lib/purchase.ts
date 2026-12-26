export type Prices={currency:string;retail:string;discounted:string;cost:string};
export type Purchase=Prices & {revision:number;discountAmount:string;discountPercent:string};

export function wholeCurrency(currency:string){
  return currency==='JPY'||currency==='VND';
}

function units(text:string,whole:boolean){
  if(!(whole?/^[0-9]{1,12}$/:/^[0-9]{1,12}(?:\.[0-9]{1,2})?$/).test(text)) return null;
  const [integer,fraction='']=text.split('.');
  return BigInt(integer)*100n+BigInt(fraction.padEnd(2,'0'));
}

function fixed(value:bigint){
  return String(value/100n)+'.'+String(value%100n).padStart(2,'0');
}

// Preview in integer hundredths. The API independently calculates the saved result.
export function calculate(prices:Prices){
  const whole=wholeCurrency(prices.currency);
  const retail=units(prices.retail,whole);
  const discounted=units(prices.discounted,whole);
  const cost=units(prices.cost,whole);
  if(retail===null || retail===0n) return {error:'Enter an original retail price above zero.'};
  if(discounted===null) return {error:'Enter the discounted purchase price, or the retail price if there is no discount.'};
  if(discounted>retail) return {error:'Discounted price cannot exceed retail price.'};
  const amount=retail-discounted;
  const percent=(amount*10000n+retail/2n)/retail;
  return {amount:whole?String(amount/100n):fixed(amount),percent:fixed(percent),
    error:cost===null?'Enter the actual purchase cost.':''};
}
