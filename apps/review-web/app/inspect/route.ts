import { NextRequest, NextResponse } from 'next/server';
import { settings } from '../../lib/server.ts';
import { names, sameOrigin } from '../../lib/config.ts';
import { activeSession } from '../../lib/store.ts';
import { apiPath, csrf, matches, readForm, type Target } from '../../lib/security.ts';
export async function POST(request: NextRequest) {
  const config = settings(), handle = request.cookies.get(names.session)?.value;
  if (!handle || !activeSession(handle)) return NextResponse.redirect(config.origin + '/?notice=expired', 303);
  try {
    if (!sameOrigin(request, config)) return new NextResponse('Request denied.', { status: 403 });
    const form = await readForm(request), kind = form.get('kind') as Target['kind'];
    if ([...form.keys()].sort().join(',') !== (kind === 'review' ? '_csrf,caseId,kind,sellerId' : '_csrf,caseId,kind,reference,sellerId')) throw Error();
    if (!matches(csrf(config.key, handle, 'inspect:'+kind), form.get('_csrf') ?? undefined)) return new NextResponse('Request denied.', { status: 403 });
    const target: Target = { kind, seller: form.get('sellerId')!, caseId: form.get('caseId')!, ...(kind === 'review' ? {} : { reference: form.get('reference')! }) }; apiPath(target);
    return NextResponse.redirect(config.origin + `/cases/${target.seller}/${target.caseId}` + (kind === 'review' ? '' : kind === 'completion' ? `/completions/${target.reference}` : `/operations/${target.reference}`), 303);
  } catch { return NextResponse.redirect(config.origin + '/workspace?invalid=1', 303); }
}
