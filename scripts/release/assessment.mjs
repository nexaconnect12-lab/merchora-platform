import {execFileSync} from 'node:child_process';
import {pathToFileURL} from 'node:url';

export const gates = Object.freeze({
  iphone:'Physical device and Keychain evidence for both apps',
  android:'Physical Android lifecycle, permission and Keystore evidence',
  testflight:'Signed archive and approved private distribution',
  appStore:'Reviewed Apple metadata, privacy disclosures and support',
  googlePlay:'Signed bundle, data safety and support review',
  production:'Production identity, durable commerce, restore and rollback',
  security:'Independent review of the release candidate',
  performance:'Representative load and device budgets',
  sellerBeta:'Approved cohort and observed onboarding',
  feedback:'Consented customer trials and triage',
  launch:'Owner authorization and publication permission'
});

export function assess(revision, dirty) {
  if (!/^[0-9a-f]{40}$/.test(revision) || typeof dirty !== 'boolean') throw Error('Invalid source identity');
  return {revision, dirty, decision:'HOLD', publication:false, paidAI:false,
    pending:Object.entries(gates).map(([id,requirement])=>({id,requirement}))};
}

if (process.argv[1] && import.meta.url===pathToFileURL(process.argv[1]).href) {
  const git=(...args)=>execFileSync('git',args,{encoding:'utf8'}).trim();
  console.log(JSON.stringify(assess(git('rev-parse','HEAD'),!!git('status','--porcelain')),null,2));
  if(process.argv[2]!=='--report')process.exitCode=2;
}
