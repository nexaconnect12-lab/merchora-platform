import { NextRequest, NextResponse } from 'next/server';
import { sameOrigin } from '../../../lib/config.ts';
import { settings, sessions, sellerApi, sellerCommand, ApiFailure } from '../../../lib/server.ts';
import { formContext } from '../../../lib/setup-server.ts';
import { commandInfo, readForm, matchesToken, validateSetup, FormFailure } from '../../../lib/setup-validation.ts';
import type { SellerProfile, StoreSummary } from '../../../lib/models.ts';
export const runtime = 'nodejs';
export async function POST(request: NextRequest, context: { params: Promise<{command:string[]}> }) {
  const config = settings();
  if (!sameOrigin(request, config)) return new NextResponse('Request denied.', { status: 403 });
  const parts = (await context.params).command, info = commandInfo(parts);
  if (!info) return new NextResponse('Action unavailable.', { status: 404 });
  const auth = await formContext(info.action);
  if (!auth) return NextResponse.redirect(config.origin + '/', 303);
  let submitted: Record<string, string>;
  try { submitted = await readForm(request, info.fields); }
  catch (error) { return new NextResponse('Invalid setup request.', { status: error instanceof FormFailure ? error.status : 400 }); }
  if (!matchesToken(auth.csrf, submitted._csrf)) return new NextResponse('Request denied.', { status: 403 });
  const values = Object.fromEntries(info.fields.map(field => [field, submitted[field] ?? '']));
  const feedback = (code: string) => {
    try {
      const id = sessions().create('form', { binding: auth.csrf, action: info.action, code, values }, Date.now() + 5 * 60_000);
      return NextResponse.redirect(config.origin + info.back + '?draft=' + id, 303);
    } catch { return new NextResponse('Setup is temporarily unavailable. Please try again.', { status: 503 }); }
  };
  const input = validateSetup(info.operation, values);
  if (!input) return feedback('invalid');
  try {
    if (info.operation === 'profile') {
      await sellerCommand('/api/account/profile', auth.session, 'POST');
      return NextResponse.redirect(config.origin + '/onboarding', 303);
    }
    if (info.operation === 'seller') {
      await sellerCommand('/api/seller/onboarding', auth.session, 'POST', input);
      return NextResponse.redirect(config.origin + '/stores/new', 303);
    }
    if (info.operation === 'store') {
      const seller = await sellerApi<SellerProfile>('/api/seller/profile', auth.session);
      const store = await sellerCommand<StoreSummary>(`/api/tenants/${seller.tenantId}/stores`, auth.session, 'POST', input);
      return NextResponse.redirect(config.origin + `/stores/${store.tenantId}/${store.id}/settings?created=1`, 303);
    }
    await sellerCommand(`/api/tenants/${parts[1]}/stores/${parts[2]}/configuration`, auth.session, 'PUT', input);
    return NextResponse.redirect(config.origin + info.back + '?saved=1', 303);
  } catch (error) {
    if (error instanceof ApiFailure && error.status === 401) return NextResponse.redirect(config.origin + '/?signin=failed', 303);
    return feedback(error instanceof ApiFailure ? error.status === 409 ? info.operation === 'settings' ? 'stale' : 'conflict'
      : [403,404].includes(error.status) ? 'denied' : error.status === 400 ? 'invalid' : 'unavailable' : 'unavailable');
  }
}
