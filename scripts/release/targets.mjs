import {readFileSync} from 'node:fs';
import {isDeepStrictEqual} from 'node:util';

export const objectives=JSON.parse(readFileSync(new URL('./objectives.json',import.meta.url)));
const positive=n=>Number.isFinite(n)&&n>0;

export function meetsTargets(report,limits){
  if(!isDeepStrictEqual(limits,objectives)||report.errors!==0)return false;
  const {seconds,concurrentUsers,requestsPerSecond,reads,writes}=report;
  if(!positive(seconds)||seconds<limits.seconds||!Number.isSafeInteger(concurrentUsers)||
     concurrentUsers<limits.concurrentUsers||!positive(requestsPerSecond)||
     requestsPerSecond<limits.requestsPerSecond||![reads,writes,reads+writes].every(Number.isSafeInteger)||
     writes<=0||reads!==4*writes||(reads+writes)/seconds<requestsPerSecond)return false;
  for(const field of ['p95Ms','restoreSeconds','dataLossSeconds']){
    if(!Number.isFinite(report[field])||report[field]<0||report[field]>limits[field]||
       (field!=='dataLossSeconds'&&report[field]===0))return false;
  }
  if(!Array.isArray(report.devices))return false;
  const required=new Set(['seller-ios','seller-android','customer-ios','customer-android']);
  for(const sample of report.devices){
    if(!sample||!Object.hasOwn(limits.minimumOS,sample.os)||!Number.isSafeInteger(sample.major)||
       sample.major<limits.minimumOS[sample.os]||!['seller','customer'].includes(sample.app)||
       sample.physical!==true||!positive(sample.coldStartMs)||sample.coldStartMs>limits.coldStartMs||
       !positive(sample.screenResponseMs)||sample.screenResponseMs>limits.screenResponseMs)return false;
    required.delete(sample.app+'-'+sample.os);
  }
  return required.size===0;
}
