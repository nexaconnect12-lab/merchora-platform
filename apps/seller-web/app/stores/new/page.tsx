import { redirect } from 'next/navigation';
import { sellerApi, ApiFailure } from '../../../lib/server.ts';
import { formContext, formDraft, formMessage } from '../../../lib/setup-server.ts';
import type { SellerProfile } from '../../../lib/models.ts';
export const dynamic = 'force-dynamic';
export default async function NewStore({searchParams}:{searchParams:Promise<Record<string,string|string[]|undefined>>}) {
  const auth = await formContext('/actions/store'); if (!auth) redirect('/');
  let seller: SellerProfile;
  try { seller = await sellerApi<SellerProfile>('/api/seller/profile', auth.session); }
  catch(error) { if (error instanceof ApiFailure && error.status === 401) redirect('/?signin=failed'); if (error instanceof ApiFailure && error.status === 404) redirect('/onboarding'); return <main><h1>Store setup is temporarily unavailable.</h1><a href="/dashboard">Back to your workspace</a></main>; }
  const draft = formDraft((await searchParams).draft, '/actions/store', auth.csrf);
  return <main><a className="text-link" href="/dashboard">← Your workspace</a><div className="form-heading"><p className="eyebrow">{seller.businessName}</p><h1>Create a private store.</h1><p className="lead">Your new store stays unpublished. This step does not approve your business or activate selling.</p><span className="badge">{seller.verificationStatus === 'PendingVerification' ? 'Pending verification' : seller.verificationStatus}</span></div>
    {draft && <p className="notice" role="alert">{formMessage(draft.code)}</p>}
    <form className="form-panel" action="/actions/store" method="post"><input type="hidden" name="_csrf" value={auth.csrf}/><label>Store name<input name="name" required maxLength={160} defaultValue={draft?.values.name ?? ''}/></label><label>Store address slug<input name="slug" required minLength={3} maxLength={63} pattern="[a-zA-Z0-9]+(-[a-zA-Z0-9]+)*" defaultValue={draft?.values.slug ?? ''}/></label><p className="help">3–63 letters, digits and single interior hyphens. Converted to lowercase. This reserves an address; it does not create a public storefront.</p><button>Create private store</button></form>
  </main>;
}
