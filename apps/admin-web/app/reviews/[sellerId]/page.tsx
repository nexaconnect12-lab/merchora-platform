import { current, apiRead, reviewCase, readFailure, ApiFailure, settings, type ReviewCase } from '../../../lib/server.ts';
import { csrf, isId } from '../../../lib/security.ts';
export const dynamic = 'force-dynamic';
export default async function Detail({ params, searchParams }: { params: Promise<{sellerId:string}>; searchParams: Promise<Record<string,string|string[]|undefined>> }) {
  const { handle, session } = await current(), { sellerId } = await params; let item: ReviewCase | undefined, missing = false;
  try { if (!isId(sellerId) || Object.keys(await searchParams).length) throw new ApiFailure(404); item = reviewCase(await apiRead('/api/admin/seller-verifications/' + sellerId, session)); }
  catch (error) { readFailure(error, handle); missing = error instanceof ApiFailure && error.status === 404; }
  return <main><div className="heading"><a href="/reviews">← Review queue</a><form action="/auth/logout" method="post"><input type="hidden" name="_csrf" value={csrf(settings().key, handle, '/auth/logout')}/><button className="secondary">Sign out</button></form></div>
    {!item ? <section className="empty"><h1>{missing ? 'Case unavailable.' : 'Review data is temporarily unavailable.'}</h1><p>Return to the queue or try again later.</p><a href="/reviews">Return to queue</a></section> : <section className="detail"><p className="eyebrow">VERIFICATION CASE</p><h1>{item.businessName}</h1><span className="badge">{item.status === 'PendingVerification' ? 'Pending verification' : item.status}</span><dl><div><dt>Case reference</dt><dd>{item.caseId}</dd></div><div><dt>Revision</dt><dd>{item.revision}</dd></div><div><dt>Created</dt><dd>{new Date(item.createdAt).toISOString().slice(0, 10)}</dd></div></dl><p className="note">Review information is private.</p>{settings().commands ? <a href={'/reviews/' + sellerId + '/decision'}>Review decision options</a> : <p className="note">This view has no decision actions.</p>}</section>}</main>;
}
