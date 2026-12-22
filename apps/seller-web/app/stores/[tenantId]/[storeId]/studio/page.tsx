import { randomUUID } from 'node:crypto';
import { redirect, notFound } from 'next/navigation';
import { headers } from 'next/headers';
import { ApiFailure, sellerApi, sellerCommand, settings } from '../../../../../lib/server.ts';
import { formContext } from '../../../../../lib/setup-server.ts';
import { matchesToken } from '../../../../../lib/setup-validation.ts';
import { allowedApiRequest } from '../../../../../lib/api-policy.ts';
import { reviewQuery, type DraftReference, defaults, galleryQuery, type GalleryFilters } from '../../../../../lib/gallery.ts';
import Gallery, { type GalleryPage, type ReviewResult } from './gallery';
import Editor, { type Draft, type Save } from './editor';

export const dynamic = 'force-dynamic';

export default async function Studio({ params, searchParams }: {
  params: Promise<{tenantId:string; storeId:string}>;
  searchParams: Promise<{draft?:string}>;
}) {
  const { tenantId, storeId } = await params;
  const { draft } = await searchParams;
  const store = `/stores/${tenantId}/${storeId}`;
  const list = `/api/tenants/${tenantId}/stores/${storeId}/studio/drafts`;
  const id = draft ?? randomUUID();
  const path = list + '/' + id;
  if (typeof id !== 'string' || !allowedApiRequest('PUT', path)) notFound();
  const auth = await formContext(path);
  if (!auth) redirect('/');
  const token = auth.csrf;
  const originalAuth = await formContext(path + '/original');
  if (!originalAuth) redirect('/');
  const gallery = list + '/gallery';
  let first: GalleryPage;
  let current: Draft | null;
  try {
    first = await sellerCommand(gallery, auth.session, 'POST', galleryQuery(1,defaults));
    current = draft ? await sellerApi<Draft>(path, auth.session) : null;
  } catch (error) {
    if (error instanceof ApiFailure && error.status === 401) redirect('/');
    if (error instanceof ApiFailure && [403,404].includes(error.status)) notFound();
    return <main>Studio unavailable. <a href={store}>Back to store</a></main>;
  }

  async function browse(page:number, filters:GalleryFilters):Promise<GalleryPage | null> {
    'use server';
    const request = await headers();
    const active = await formContext(path);
    if (request.get('origin') !== settings().origin || request.get('sec-fetch-site') === 'cross-site' ||
        !active || !matchesToken(active.csrf, token)) return null;
    const query = galleryQuery(page,filters);
    try {
      return await sellerCommand<GalleryPage>(gallery, active.session, 'POST', query);
    } catch (error) {
      if (error instanceof ApiFailure && [401,403,404].includes(error.status)) return null;
      throw new Error('Gallery unavailable.');
    }
  }

  async function review(items:DraftReference[]):Promise<ReviewResult> {
    'use server';
    const request = await headers();
    const active = await formContext(path);
    if (request.get('origin') !== settings().origin || request.get('sec-fetch-site') === 'cross-site' ||
        !active || !matchesToken(active.csrf, token)) return 'denied';
    try {
      return await sellerCommand<GalleryPage['items']>(gallery+'/review', active.session, 'POST', reviewQuery(items));
    } catch (error) {
      if (error instanceof ApiFailure && [401,403,404].includes(error.status)) return 'denied';
      if (error instanceof ApiFailure && error.status === 409) return 'stale';
      throw new Error('Review unavailable.');
    }
  }

  async function save(input: Save) {
    'use server';
    const request = await headers();
    const active = await formContext(path);
    if (request.get('origin') !== settings().origin || request.get('sec-fetch-site') === 'cross-site' ||
        !active || !matchesToken(active.csrf, token)) return 403;
    try {
      await sellerCommand(path, active.session, 'PUT', input);
      return 200;
    } catch (error) {
      return error instanceof ApiFailure ? error.duplicateIdentifier ?? error.status : 503;
    }
  }

  return <main>
    <a className="text-link" href={store}>← Back to store</a>
    <div className="form-heading"><p className="eyebrow">PRIVATE · PRODUCT STUDIO</p>
      <h1>{current ? 'Edit draft' : 'New product draft'}</h1>
      <p>Only store editors can access these drafts. Saving never publishes a product.</p><a className="text-link" href="#gallery">Browse Studio Gallery ↓</a></div>
    <Editor key={id} id={id} initial={current} save={save} originalToken={originalAuth.csrf}/>
    <Gallery first={first} browse={browse} review={review} editing={!!current}/>
  </main>;
}
