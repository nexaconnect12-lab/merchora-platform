import {formContext} from '../../../../../../../../lib/setup-server.ts';
import {isId,matchesToken} from '../../../../../../../../lib/setup-validation.ts';
import {sameOrigin} from '../../../../../../../../lib/config.ts';
import {settings} from '../../../../../../../../lib/server.ts';

const extensions=new Map([['image/png','png'],['image/jpeg','jpg'],['image/webp','webp'],['application/pdf','pdf']]);
const empty=(status:number)=>new Response(null,{status,headers:{'Cache-Control':'private, no-store'}});

async function transfer(request:Request,{params}:{params:Promise<{tenantId:string;storeId:string}>}){
  const {tenantId,storeId}=await params;
  const query=new URL(request.url).searchParams;
  const draft=query.get('draft')??'', id=query.get('id')??'';
  if(![tenantId,storeId,draft,id].every(isId)) return empty(404);
  const path=`/api/tenants/${tenantId}/stores/${storeId}/studio/drafts/${draft}/sourcing/documents`;
  const auth=await formContext(path);
  if(!auth) return empty(401);
  const config=settings();
  const headers=new Headers({Authorization:'Bearer '+auth.session.accessToken});
  try {
    let body:ArrayBuffer|undefined;
    if(request.method==='PUT'){
      const h=request.headers;
      if(!sameOrigin(request,config)||!matchesToken(auth.csrf,h.get('x-csrf')??undefined)) return empty(403);
      const length=Number(h.get('content-length'));
      if(!Number.isSafeInteger(length)||length<12||length>10_000_000) return empty(413);
      if(!extensions.has(h.get('content-type')??'')) return empty(415);
      if(!isId(h.get('x-shop-id')??'')||!['receipt','supporting','authenticity'].includes(h.get('x-document-kind')??'')) return empty(400);
      for(const key of ['x-shop-revision','x-source-revision','x-draft-revision']){
        const value=h.get(key)??'';
        if(!/^[1-9]\d{0,9}$/.test(value)) return empty(400);
        headers.set(key,value);
      }
      for(const key of ['content-type','x-shop-id','x-document-kind']) headers.set(key,h.get(key)!);
      body=await request.arrayBuffer();
      if(body.byteLength!==length) return empty(400);
    }else if(request.method!=='GET') return empty(405);
    const response=await fetch(config.api+path+'/'+id,{method:request.method,headers,body,
      cache:'no-store',redirect:'error',signal:AbortSignal.timeout(30000)});
    if(!response.ok || request.method==='PUT'){
      await response.body?.cancel();
      return empty(response.status);
    }
    const type=response.headers.get('content-type')??'';
    const ext=extensions.get(type);
    if(!ext){await response.body?.cancel();return empty(503);}
    return new Response(response.body,{headers:{
      'Content-Type':type,'Content-Disposition':'attachment; filename="evidence.'+ext+'"',
      'Cache-Control':'private, no-store','X-Content-Type-Options':'nosniff',
      'Content-Security-Policy':"sandbox; default-src 'none'",'Cross-Origin-Resource-Policy':'same-origin'
    }});
  }catch{return empty(503);}
}
export {transfer as GET,transfer as PUT};
