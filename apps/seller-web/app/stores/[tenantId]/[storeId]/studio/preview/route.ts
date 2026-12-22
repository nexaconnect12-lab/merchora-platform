import { currentSession, settings } from '../../../../../../lib/server.ts';
import { isId } from '../../../../../../lib/setup-validation.ts';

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
  if (query.size !== 2 || ![tenantId,storeId,id].every(isId) || (size !== 'thumbnail' && size !== 'preview')) return empty(404);
  const session = await currentSession();
  if (!session) return empty(401);
  const path = `/api/tenants/${tenantId}/stores/${storeId}/studio/drafts/${id}/${size}`;
  try {
    const response = await fetch(settings().api+path, {
      headers:{Authorization:'Bearer '+session.accessToken}, cache:'no-store', redirect:'error', signal:AbortSignal.timeout(5000)
    });
    if (response.status !== 200 || response.headers.get('content-type') !== 'image/png') {
      await response.body?.cancel();
      return empty([401,403,404,429].includes(response.status) ? response.status : 503);
    }
    return new Response(response.body,{headers:{...headers,'Content-Type':'image/png'}});
  } catch { return empty(503); }
}
