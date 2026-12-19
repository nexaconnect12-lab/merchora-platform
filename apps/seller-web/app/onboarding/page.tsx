import { redirect } from 'next/navigation';
import { sellerApi, ApiFailure } from '../../lib/server.ts';
import { formContext, formDraft, formMessage } from '../../lib/setup-server.ts';
import type { SellerProfile } from '../../lib/models.ts';
export const dynamic = 'force-dynamic';
export default async function Onboarding({ searchParams }: { searchParams:Promise<Record<string,string|string[]|undefined>> }) {
  const profileForm = await formContext('/actions/profile'); if (!profileForm) redirect('/');
  const sellerForm = (await formContext('/actions/seller'))!;
  const query = await searchParams;
  let profile = false, seller: SellerProfile|null = null;
  try {
    try { await sellerApi('/api/account/profile', profileForm.session); profile = true; } catch(error) { if (!(error instanceof ApiFailure && error.status === 404)) throw error; }
    if (profile) try { seller = await sellerApi<SellerProfile>('/api/seller/profile', profileForm.session); } catch(error) { if (!(error instanceof ApiFailure && error.status === 404)) throw error; }
  } catch(error) { if (error instanceof ApiFailure && error.status === 401) redirect('/?signin=failed'); return <main><h1>Account setup is temporarily unavailable.</h1><a href="/onboarding">Try again</a></main>; }
  const draft = formDraft(query.draft, profile ? '/actions/seller' : '/actions/profile', profile ? sellerForm.csrf : profileForm.csrf);
  return <main><a className="text-link" href="/dashboard">← Your workspace</a><div className="form-heading"><p className="eyebrow">A PRIVATE START</p><h1>Set up your seller workspace.</h1><p className="lead">Choose each step. Signing in does not create a seller account or publish a store.</p></div>
    {draft && <p className="notice" role="alert">{formMessage(draft.code)}</p>}
    <section className="form-panel"><h2>1. Your Merchora account</h2>{profile ? <p className="success">Your shared account is ready.</p> : <><p>Link this signed-in identity to a Merchora account. This does not create a business or grant store access.</p><form action="/actions/profile" method="post"><input type="hidden" name="_csrf" value={profileForm.csrf}/><button>Set up my account</button></form></>}</section>
    {profile && <section className="form-panel"><h2>2. Your seller workspace</h2>{seller ? <><p>{seller.businessName}</p><span className="badge">{seller.verificationStatus === 'PendingVerification' ? 'Pending verification' : seller.verificationStatus}</span><p>Your workspace exists. Verification is separate from store setup and publishing.</p><a className="text-link" href="/stores/new">Create a private store →</a></> : <form action="/actions/seller" method="post"><input type="hidden" name="_csrf" value={sellerForm.csrf}/><label>Business display name<input name="businessName" maxLength={160} required defaultValue={draft?.values.businessName ?? ''}/></label><p className="help">Up to 160 characters. This is an unverified display name, not proof of legal identity. Your seller status starts pending verification.</p><button>Create my seller workspace</button></form>}</section>}
  </main>;
}
