import {execFileSync} from 'node:child_process';
import {mkdirSync,renameSync,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {revision,frozenInputs} from './freeze.mjs';
import {digest} from './evidence.mjs';
import {sequence,trial,options} from './beta.mjs';

const studio='apps/seller-web/app/stores/[tenantId]/[storeId]/studio/editor.tsx';
const surfaces={
  seller:['apps/seller-mobile/lib/onboarding_api.dart','apps/seller-mobile/lib/seller_controller.dart',studio],
  customer:['apps/customer-mobile/lib/discover.dart','apps/customer-mobile/lib/cart.dart','apps/customer-mobile/lib/orders.dart']
};
const common={
  consent:'Explain the purpose, what is counted, retention and withdrawal. Stop unless participation is voluntary and confirmed.',
  'sign-in':'Use a generated account. Stop if another identity or any real data appears.',
  'sign-out':'Sign out of every test surface and verify the private session has ended.'
};
const prompts={
  seller:{
    'private-store':'Complete Seller setup on mobile, find the private store, change a test setting and reopen it.',
    draft:'In Seller web, open the same private store and save a generated product as a draft.',
    review:'Reopen the draft and check that saved facts and private status were preserved.'
  },
  customer:{
    discover:'In the synthetic debug fixture, find the item and compare stock, price and the cart total.',
    'test-order':'Place one simulated order. Check the displayed result and confirm no live payment occurred.',
    tracking:'Find the simulated order status and explain what happens next without sharing any identifiers.'
  }
};

export function prepare(read){
  const guides=Object.keys(surfaces).map(role=>{
    const source=surfaces[role].map(path=>{
      const bytes=read(path);
      if(!bytes.length)throw Error('Missing frozen trial source');
      return {path,sha256:digest(bytes)};
    });
    const tasks=sequence(role).map(step=>{
      const prompt=common[step]??prompts[role][step];
      if(!prompt)throw Error('Missing moderator prompt');
      return {step,prompt};
    });
    return {role,source,tasks,scope:role==='customer'?'debug-fixture-only':'seller-mobile-and-private-web',
      question:role==='seller'?'Where did you first need help?':'Which step was unclear?',
      responseOptions:options(role),
      humanTrial:'deferred',releaseEvidence:false};
  });
  return {schema:1,revision,decision:'HOLD',outreach:false,recording:false,externalTransfers:false,
    paidAI:false,publication:false,managedScopes:false,livePayments:false,guides,
    pending:['cohort approval','facilitator','signed candidate and supported flows','consent and withdrawal procedure',
      'retention and deletion approval','incident owner','Seller report','Customer report','blocker retests','owner acceptance']};
}

// Exercises synthetic choices only. No session state or observations are persisted.
export function rehearse(plan){
  for(const {role,tasks} of plan.guides){
    const session=trial(role);
    for(const {step} of tasks){
      if(session.next()!==step)throw Error('Unexpected journey order');
      session.step(step);
    }
    if(session.next()!=='finished')throw Error('Incomplete journey');
    session.answer('prefer-not-to-answer');
    session.report('usability','major');
    if(session.debrief().next!=='retest-before-next-cohort')throw Error('Missing retest');
    session.withdraw();
    if(session.debrief()||session.summary())throw Error('Withdrawal failed');
    for(const category of ['access','privacy']){
      const stop=trial(role);
      stop.step('consent');
      stop.report(category,'minor');
      if(stop.next()!=='stop')throw Error('Missing incident stop');
      stop.withdraw();
    }
  }
}

if(process.argv[1]===fileURLToPath(import.meta.url)){
  frozenInputs(process.argv[2]);
  const plan=prepare(path=>execFileSync('git',['--no-lazy-fetch','show',revision+':'+path],{windowsHide:true}));
  rehearse(plan);
  const dir='.artifacts/beta/'+revision;
  mkdirSync(dir,{recursive:true});
  const tmp=dir+'/preparation-'+process.pid+'.tmp';
  writeFileSync(tmp,JSON.stringify(plan,null,2)+'\n',{flag:'wx',flush:true});
  renameSync(tmp,dir+'/preparation.json');
  console.log(dir+'/preparation.json','Two synthetic journeys passed. Human trials deferred. HOLD');
}
