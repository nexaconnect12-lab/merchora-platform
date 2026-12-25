import {createHash} from 'node:crypto';
import type {Settings} from './config.ts';

// A persistent namespace only. Never use this browser-readable value for API authorization.
export function quickScope(issuer:string,subject:string,tenant:string,store:string) {
  return createHash('sha256').update(JSON.stringify(['studio-local-v1',issuer,subject,tenant,store])).digest('hex');
}

export function syncCookie(config:Settings,value='') {
  return {name:'studio-transfer',value,path:'/quick/sync',secure:config.secure,sameSite:'strict' as const,
    httpOnly:true,maxAge:value?1800:0};
}

export function quickCookie(config:Settings,value='') {
  return {name:'studio-local',value,path:'/quick',secure:config.secure,sameSite:'strict' as const,
    httpOnly:false,maxAge:value?86400:0};
}
