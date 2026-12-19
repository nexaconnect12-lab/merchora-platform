import { current, apiRead, reviewCase, readFailure, ApiFailure, settings, type ReviewCase } from '../../lib/server.ts';
import { csrf } from '../../lib/security.ts';
export const dynamic = 'force-dynamic';
export default async function Reviews({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const { handle, session } = await current(), query = await searchParams, after = query.after;
  let items: ReviewCase[] = [], next: string | null = null, unavailable = false, restart = false;
  try {
    if (Object.keys(query).some(key => key !== 'after') || (after !== undefined && (typeof after !== 'string' || !/^[A-Za-z0-9_-]{1,2048}$/.test(after)))) throw new ApiFailure(400);
    const page = await apiRead('/api/admin/seller-verifications?pageSize=' + settings().pageSize + (after ? '&after=' + after : ''), session) as {items: unknown[]; nextCursor: unknown};
    if (!page || Object.keys(page).sort().join(',') !== 'items,nextCursor' || !Array.isArray(page.items) || page.items.length > settings().pageSize ||
        !(page.nextCursor === null || typeof page.nextCursor === 'string' && /^[A-Za-z0-9_-]{1,2048}$/.test(page.nextCursor))) throw Error();
    items = page.items.map(reviewCase); next = page.nextCursor as string | null;
  } catch (error) { readFailure(error, handle); restart = error instanceof ApiFailure && error.status === 400; unavailable = true; }
  return <main><div className="heading"><div><p className="eyebrow">PRIVATE WORKSPACE</p><h1>Verification cases</h1><p className="lead">A current view of cases available for review.</p></div><form action="/auth/logout" method="post"><input type="hidden" name="_csrf" value={csrf(settings().key, handle, '/auth/logout')}/><button className="secondary">Sign out</button></form></div>
    <div className="section-heading"><h2>Review queue</h2><span className="badge">Read-only review</span></div>
    {unavailable ? <section className="empty"><h2>{restart ? 'Start a fresh view.' : 'Review data is temporarily unavailable.'}</h2><p>{restart ? 'This page is no longer available. Return to the beginning to continue.' : 'Please try again in a moment.'}</p><a href="/reviews">{restart ? 'Return to first page' : 'Try again'}</a></section> : items.length === 0 ? <section className="empty"><h2>Nothing to review here.</h2><p>There are no cases available on this page.</p><a href="/reviews">Refresh queue</a></section> : <section className="cards">{items.map(item => <a className="case-card" key={item.caseId} href={'/reviews/' + item.sellerId}><span className="badge">{item.status === 'PendingVerification' ? 'Pending verification' : item.status}</span><h2>{item.businessName}</h2><p className="muted">Case {item.caseId.slice(0, 8)} · Revision {item.revision}</p><span className="text-link">View case →</span></a>)}</section>}
    <nav aria-label="Review pages">{after && <a href="/reviews">Back to first page</a>}{next && <a href={'/reviews?after=' + next}>More cases →</a>}</nav><p className="note">This workspace displays review information. Verification decisions and store publication are separate.</p></main>;
}
