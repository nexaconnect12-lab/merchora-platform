import { currentSession, settings } from '../../../../../../lib/server.ts';
import { isId } from '../../../../../../lib/setup-validation.ts';
import { allowedApiRequest } from '../../../../../../lib/api-policy.ts';

const headers = {
  'Cache-Control':'private, no-store',
  'Cross-Origin-Resource-Policy':'same-origin',
  'X-Content-Type-Options':'nosniff'
};
const empty = (status:number) => new Response(null,{status,headers});

export async function GET(request:Request, context:{params:Promise<{tenantId:string; storeId:string}>}) {
  const { tenantId, storeId } = await context.params;
  const query = new URL(request.url).searchParams;
  const id = query.get('id') ?? '';
  const size = query.get('size');
  if (![tenantId,storeId,id].every(isId)) return empty(404);
  const root = `/api/tenants/${tenantId}/stores/${storeId}/studio/drafts/${id}`;
  const number = query.get('version');
  const thumb=number!==null && size==='thumbnail';
  const path = number === null ? root+'/'+size : root+'/versions/'+number+(thumb?'/thumbnail':'');
  if (query.size !== (thumb?3:2) || (number === null ? size !== 'thumbnail' && size !== 'preview'
    : !/^(?:[1-9]|[1-4][0-9]|50)$/.test(number) || !allowedApiRequest('GET',path))) return empty(404);
  const session = await currentSession();
  if (!session) return empty(401);
  try {
    const response = await fetch(settings().api+path, {
      headers:{Authorization:'Bearer '+session.accessToken}, cache:'no-store', redirect:'error', signal:AbortSignal.timeout(5000)
    });
    const type=response.headers.get('content-type') ?? '';
    const permitted=type==='image/png' || (!thumb && number!==null && ['image/jpeg','image/webp'].includes(type));
    if (response.status !== 200 || !permitted) {
      await response.body?.cancel();
      return empty([401,403,404,429].includes(response.status) ? response.status : 503);
    }
    return new Response(response.body,{headers:{...headers,'Content-Type':type}});
  } catch { return empty(503); }
}
