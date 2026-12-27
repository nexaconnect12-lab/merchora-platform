import {gates} from './assessment.mjs';

export const stages=[
  {id:'P9-C1',title:'Freeze candidate and budgets',owner:'Release owner',gates:[]},
  {id:'P9-C2',title:'Accept both apps on hardware',owner:'Mobile QA',gates:['iphone','android']},
  {id:'P9-C3',title:'Qualify security and dependencies',owner:'Independent reviewer',gates:['security']},
  {id:'P9-C4',title:'Qualify private production infrastructure',owner:'Operations owner',gates:['production','performance']},
  {id:'P9-C5',title:'Prepare stores and authorize private distribution',owner:'Distribution owner',gates:['testflight','appStore','googlePlay']},
  {id:'P9-C6',title:'Run consented trials and retests',owner:'Product owner',gates:['sellerBeta','feedback']},
  {id:'P9-C7',title:'Decide and verify launch',owner:'Release owner',gates:['launch']}
];

export function validate(plan=stages){
  const ids=plan.flatMap(s=>s.gates);
  if(plan.length!==7||plan.some((s,i)=>s.id!=='P9-C'+(i+1)||!s.title||!s.owner)||
    plan[0].gates.length||plan.slice(1).some(s=>!s.gates.length)||
    ids.length!==Object.keys(gates).length||new Set(ids).size!==ids.length||
    ids.some(id=>!Object.hasOwn(gates,id))||ids.at(-1)!=='launch')
    throw Error('Invalid Phase 9 coverage');
  return plan.map(s=>({...s,requirements:s.gates.map(id=>gates[id])}));
}
