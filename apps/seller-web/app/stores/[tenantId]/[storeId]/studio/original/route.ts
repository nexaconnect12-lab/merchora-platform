import { formContext } from '../../../../../../lib/setup-server.ts';
import { isId, matchesToken } from '../../../../../../lib/setup-validation.ts';
import { sameOrigin } from '../../../../../../lib/config.ts';
import { settings } from '../../../../../../lib/server.ts';

type Context = { params: Promise<{ tenantId:string; storeId:string }> };
const limit = 10_000_000;
const types = new Map([['image/png','png'],['image/jpeg','jpg'],['image/webp','webp']]);
const empty = (status:number) => new Response(null,{status,headers:{'Cache-Control':'private, no-store'}});

async function original(request:Request, context:Context) {
  const { tenantId, storeId } = await context.params;
  const draft = new URL(request.url).searchParams.get('draft') ?? '';
  if (![tenantId,storeId,draft].every(isId)) return empty(404);
  const angle=new URL(request.url).searchParams.get('angle');
  if (angle!==null && (request.method!=='GET' || !/^[0-5]$/.test(angle))) return empty(400);
  const path = `/api/tenants/${tenantId}/stores/${storeId}/studio/drafts/${draft}/`+(angle===null?'original':'angles/'+angle);
  const auth = await formContext(path);
  if (!auth) return empty(401);
  const config = settings();
  const headers = new Headers({Authorization:'Bearer '+auth.session.accessToken});
  let body:ArrayBuffer|undefined;
  if (request.method === 'PUT') {
    if (!sameOrigin(request,config) || !matchesToken(auth.csrf,request.headers.get('x-csrf') ?? undefined)) return empty(403);
    const revision = request.headers.get('x-draft-revision') ?? '';
    const type = request.headers.get('content-type') ?? '';
    const length = Number(request.headers.get('content-length'));
    if (!types.has(type) || !/^[1-9]\d{0,9}$/.test(revision)) return empty(400);
    if (!Number.isSafeInteger(length) || length < 1 || length > limit) return empty(413);
    body = await request.arrayBuffer();
    if (body.byteLength !== length) return empty(400);
    headers.set('Content-Type',type);
    headers.set('X-Draft-Revision',revision);
  } else if (request.method !== 'GET') return empty(405);
  try {
    const response = await fetch(config.api+path,{method:request.method,headers,body,
      cache:'no-store',redirect:'error',signal:AbortSignal.timeout(20000)});
    if (!response.ok || request.method === 'PUT') {
      await response.body?.cancel();
      return empty(response.status);
    }
    const type = response.headers.get('content-type') ?? '';
    const ext = types.get(type);
    if (!ext) { await response.body?.cancel(); return empty(503); }
    return new Response(response.body,{headers:{
      'Content-Type':type,'Content-Disposition':'attachment; filename="original.'+ext+'"',
      'Cache-Control':'private, no-store','X-Content-Type-Options':'nosniff',
      'Cross-Origin-Resource-Policy':'same-origin'
    }});
  } catch { return empty(503); }
}

export { original as GET, original as PUT };
