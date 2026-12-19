import https from 'node:https';
import { readFileSync } from 'node:fs';
import { parseJson,isHandle } from './primitives.ts';
import { allowed,path,context,confirmation,receipt,knownReceipt,type Intent } from './protocol.ts';
import { readSettings } from './config.ts';
export class Failure extends Error {constructor(readonly status:number){super('Security operation unavailable.');}}
export type Session={accessToken:string;localHash:string;expires:number};
// Only server modules call this transport; all destinations and methods are fixed below.
async function send(origin:string,url:string,method:string,body?:unknown,session?:Session,bearer?:string):Promise<unknown>{
  const c=readSettings();const bytes=body===undefined?undefined:Buffer.from(JSON.stringify(body));
  return await new Promise((resolve,reject)=>{
    const outgoing=https.request(origin+url,{method,ca:readFileSync(c.ca),pfx:readFileSync(c.pfx),passphrase:c.passphrase,agent:false,timeout:10000,
      headers:{...(bytes?{'content-type':'application/json','content-length':bytes.length}:{}),...(session?{authorization:'Bearer '+session.accessToken,'X-Merchora-Private-Session':session.localHash}:bearer?{authorization:'Bearer '+bearer}:{})}},incoming=>{
      const chunks:Buffer[]=[];let count=0;incoming.on('data',(chunk:Buffer)=>{count+=chunk.length;if(count>32768)incoming.destroy(Error());else chunks.push(chunk);});incoming.on('error',()=>reject(new Failure(503)));incoming.on('end',()=>{try{
        if(incoming.statusCode!==200)throw new Failure(incoming.statusCode??503);
        if(incoming.headers['cache-control']!=='no-store'||incoming.headers['content-type']?.split(';')[0]!=='application/json')throw new Failure(503);
        resolve(parseJson(Buffer.concat(chunks),12));}catch(e){reject(e instanceof Failure?e:new Failure(503));}});
    });outgoing.on('error',()=>reject(new Failure(503)));outgoing.on('timeout',()=>outgoing.destroy());outgoing.end(bytes);
  });
}
export async function rpc(action:'login-create'|'login-take'|'session-create'|'session-load'|'session-revoke'|'intent-create'|'intent-get'|'intent-put',cookie:string,extra:Record<string,unknown>={},bearer?:string){
  if(!isHandle(cookie))throw new Failure(403);const result=await send(readSettings().api,'/private/security-web','POST',{action,cookie,...extra},undefined,bearer) as {value:unknown};
  if(!result||Object.keys(result).join(',')!=='value')throw new Failure(503);return result.value;
}
export async function load(cookie:string){const value=await rpc('session-load',cookie) as Session;
  if(!value||Object.keys(value).sort().join(',')!=='accessToken,expires,localHash'||typeof value.accessToken!=='string'||!/^[a-f0-9]{64}$/.test(value.localHash)||!Number.isSafeInteger(value.expires)||value.expires<=Date.now())throw new Failure(403);return value;
}
export async function api(session:Session,id:string,kind:'context'|'confirmation'|'receipt'|'transition',intent?:Intent){
  const url=path(id,kind,kind==='receipt'?intent?.command.operationId:undefined),method=kind==='transition'?'POST':'GET';if(!allowed(method,url))throw new Failure(400);
  const value=await send(readSettings().api,url,method,kind==='transition'?intent!.command:undefined,session);
  return kind==='context'?context(value):kind==='confirmation'?confirmation(value):receipt(value,intent!);
}
export async function originalReceipt(session:Session,id:string,operation:string){const url=path(id,'receipt',operation);if(!allowed('GET',url))throw new Failure(400);
  return knownReceipt(await send(readSettings().api,url,'GET',undefined,session),id,operation);}
export async function broker(session:Session,intent:Intent,challenge?:string,replace=false){
  if(challenge!==undefined&&!isHandle(challenge))throw new Failure(400);
  const route=challenge?'/private/candidate-broker/challenges/'+challenge+'/steps':'/private/candidate-broker/enrollments/'+intent.confirmation.enrollmentId+'/challenges';
  const result=await send(readSettings().broker,route,'POST',challenge?{replace}:intent.command,session) as Record<string,unknown>;
  const name=challenge?'mfaAttestationRef':'challenge';if(!result||Object.keys(result).sort().join(',')!==['contractVersion',name].sort().join(',')||result.contractVersion!=='2'||!isHandle(result[name] as string))throw new Failure(503);return result[name] as string;
}
