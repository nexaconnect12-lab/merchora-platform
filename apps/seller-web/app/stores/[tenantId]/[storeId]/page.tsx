import { redirect, notFound } from 'next/navigation';
import { currentSession, sellerApi, ApiFailure } from '../../../../lib/server.ts';
export const dynamic = 'force-dynamic';
export default async function StorePage({ params }: { params: Promise<{tenantId:string; storeId:string}> }) {
  const session = await currentSession(); if (!session) redirect('/');
  const { tenantId, storeId } = await params;
  if (![tenantId, storeId].every(id => /^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/.test(id))) notFound();
  let store: {name:string; slug:string; publicationStatus:string};
  try { store = await sellerApi(`/api/tenants/${tenantId}/stores/${storeId}`, session); }
  catch (error) { if (error instanceof ApiFailure && error.status === 401) redirect('/?signin=failed'); if (error instanceof ApiFailure && [403,404].includes(error.status)) notFound(); return <main><h1>Store details are temporarily unavailable.</h1><a href="/dashboard">Back to your stores</a></main>; }
  return <main><a className="text-link" href="/dashboard">← Your stores</a><div className="detail"><p className="eyebrow">PRIVATE STORE</p><h1>{store.name}</h1><p className="lead">/{store.slug}</p><span className="badge">{store.publicationStatus}</span><p>Your store is private. Publishing is not available.</p><a className="text-link" href={`/stores/${tenantId}/${storeId}/settings`}>Edit private settings →</a><p><a className="text-link" href={`/stores/${tenantId}/${storeId}/studio`}>Open Product Studio →</a></p><p><a className="text-link" href={`/stores/${tenantId}/${storeId}/analytics`}>Commerce dashboard →</a></p></div><form action="/auth/logout" method="post"><button className="secondary">Sign out</button></form></main>;
}
