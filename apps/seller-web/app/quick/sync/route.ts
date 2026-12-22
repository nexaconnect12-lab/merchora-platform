import {NextRequest} from 'next/server';
import {settings} from '../../../lib/server.ts';
import {sameOrigin} from '../../../lib/config.ts';
import {formContext} from '../../../lib/setup-server.ts';
import {isId,matchesToken} from '../../../lib/setup-validation.ts';
import {quickScope} from '../../../lib/quick-scope.ts';

const headers={'Cache-Control':'private, no-store'};
const empty=(status:number)=>new Response(null,{status,headers});

export async function POST(request:NextRequest) {
  const config=settings();
  const [tenant,store,csrf]=(request.cookies.get('studio-transfer')?.value ?? '').split('.');
  const draft=request.headers.get('x-draft') ?? '';
  if (!sameOrigin(request,config) || ![tenant,store,draft].every(id=>!!id && isId(id))) return empty(403);
  const root='/api/tenants/'+tenant+'/stores/'+store+'/studio/drafts';
  const auth=await formContext(root+'/gallery/quick');
  if (!auth || !matchesToken(auth.csrf,csrf)) return empty(401);
  const scope=quickScope(config.issuer,auth.session.subject,tenant,store);
  if (scope!==request.cookies.get('studio-local')?.value || scope!==request.headers.get('x-workspace')) return empty(403);
  const length=Number(request.headers.get('content-length'));
  if (request.headers.get('content-type')!=='application/json' || !Number.isSafeInteger(length) ||
      length<1 || length>1410000) return empty(400);
  try {
    const body=await request.arrayBuffer();
    if (body.byteLength!==length) return empty(400);
    const response=await fetch(config.api+root+'/'+draft+'/sync',{
      method:'POST',body,cache:'no-store',redirect:'error',signal:AbortSignal.timeout(45000),
      headers:{Authorization:'Bearer '+auth.session.accessToken,'Content-Type':'application/json'}
    });
    if (![200,409].includes(response.status)) {
      await response.body?.cancel();
      return empty(response.status);
    }
    return Response.json(await response.json(),{status:response.status,headers});
  } catch { return empty(503); }
}
