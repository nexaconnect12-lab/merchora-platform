import { redirect, notFound } from 'next/navigation';
import { sellerApi, ApiFailure } from '../../../../../lib/server.ts';
import { formContext, formDraft, formMessage } from '../../../../../lib/setup-server.ts';
import { isId, countries, currencies, languages } from '../../../../../lib/setup-validation.ts';
import type { StoreConfiguration, StoreSummary } from '../../../../../lib/models.ts';
export const dynamic = 'force-dynamic';
const codeLabels: Record<string,Intl.DisplayNames> = {
  businessCountry:new Intl.DisplayNames(['en'],{type:'region'}),
  defaultCurrency:new Intl.DisplayNames(['en'],{type:'currency'}),
  preferredLanguage:new Intl.DisplayNames(['en'],{type:'language'})
};
export default async function Settings({params,searchParams}:{params:Promise<{tenantId:string;storeId:string}>;searchParams:Promise<Record<string,string|string[]|undefined>>}) {
  const {tenantId,storeId} = await params; if (![tenantId,storeId].every(isId)) notFound();
  const action = `/actions/settings/${tenantId}/${storeId}`, canonical = `/stores/${tenantId}/${storeId}/settings`;
  const auth = await formContext(action); if (!auth) redirect('/');
  let config: StoreConfiguration, store: StoreSummary;
  try { [config,store] = await Promise.all([sellerApi<StoreConfiguration>(`/api/tenants/${tenantId}/stores/${storeId}/configuration`,auth.session),sellerApi<StoreSummary>(`/api/tenants/${tenantId}/stores/${storeId}`,auth.session)]); }
  catch(error) { if (error instanceof ApiFailure && error.status === 401) redirect('/?signin=failed'); if (error instanceof ApiFailure && [403,404].includes(error.status)) notFound(); return <main><h1>Store settings are temporarily unavailable.</h1><a href="/dashboard">Back to your stores</a></main>; }
  if (!Number.isSafeInteger(config.revision) || config.revision >= Number.MAX_SAFE_INTEGER) return <main><h1>This version cannot be edited in the web app.</h1><a href="/dashboard">Back to your stores</a></main>;
  const query = await searchParams, draft = formDraft(query.draft,action,auth.csrf);
  const values = draft?.values ?? { ...config, expectedRevision:String(config.revision) };
  const select = (label:string,name:string,options:string[]) => <div className="field"><label htmlFor={name}>{label}</label><select id={name} name={name} required defaultValue={String(values[name as keyof typeof values] ?? '')}><option value="">Choose an option</option>{options.map(value=><option key={value} value={value}>{codeLabels[name].of(value)} ({value})</option>)}</select></div>;
  return <main><a className="text-link" href="/dashboard">← Your stores</a><div className="form-heading"><p className="eyebrow">STORE SETTINGS</p><h1>{store.name}</h1><p className="lead">Private settings for /{store.slug}. All fields are saved together.</p><span className="badge">{store.publicationStatus}</span></div>
    {query.saved === '1' && !draft && <p className="success" role="status">Settings saved. Your store is still unpublished.</p>}
    {query.created === '1' && !draft && <p className="success" role="status">Your private store has been created. Choose its settings below.</p>}
    {draft && <div className="notice" role="alert"><p>{formMessage(draft.code)}</p>{draft.code === 'stale' && <p>Latest saved revision: {config.revision}. <a className="text-link" href={canonical} target="_blank" rel="noopener noreferrer">Compare latest in a new tab</a>. <a className="text-link" href={canonical}>Discard these edits and load latest settings</a>.</p>}</div>}
    {query.draft && !draft && <p className="notice" role="alert">This form draft is unavailable or expired. The latest saved settings are shown.</p>}
    <form className="form-panel" action={action} method="post"><input type="hidden" name="_csrf" value={auth.csrf}/><input type="hidden" name="expectedRevision" value={String(values.expectedRevision)}/>
      <div className="field"><label htmlFor="description">Description</label><textarea id="description" name="description" maxLength={2000} rows={4} defaultValue={String(values.description ?? '')}/></div>
      <div className="form-columns">{select('Business country','businessCountry',countries)}{select('Default currency','defaultCurrency',currencies)}{select('Preferred language','preferredLanguage',languages)}</div>
      <p className="help">These are the currently supported codes. Country, currency and language are independent preferences.</p>
      {(['deliveryPolicy','returnPolicy','cancellationPolicy'] as const).map((field,index)=><div className="field" key={field}><label htmlFor={field}>{['Delivery policy','Return policy','Cancellation policy'][index]}</label><textarea id={field} name={field} maxLength={4000} rows={4} defaultValue={String(values[field] ?? '')}/></div>)}
      <p className="help">Description: up to 2,000 characters. Each policy: up to 4,000. Policies are plain text you provide, not verified legal terms. Empty optional fields are cleared on save. Settings do not change verification, permissions or publication.</p><div className="form-actions"><button>Save private settings</button><a href={`/stores/${tenantId}/${storeId}`}>Cancel</a></div>
    </form>
  </main>;
}
