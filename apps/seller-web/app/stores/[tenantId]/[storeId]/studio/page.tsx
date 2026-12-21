import { randomUUID } from 'node:crypto';
import { redirect, notFound } from 'next/navigation';
import { headers } from 'next/headers';
import { ApiFailure, sellerApi, sellerCommand, settings } from '../../../../../lib/server.ts';
import { formContext } from '../../../../../lib/setup-server.ts';
import { matchesToken } from '../../../../../lib/setup-validation.ts';
import { allowedApiRequest } from '../../../../../lib/api-policy.ts';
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
  let rows: Pick<Draft, 'id'|'name'|'revision'>[];
  let current: Draft | null;
  try {
    rows = await sellerApi(list, auth.session);
    current = draft ? await sellerApi<Draft>(path, auth.session) : null;
  } catch (error) {
    if (error instanceof ApiFailure && error.status === 401) redirect('/');
    if (error instanceof ApiFailure && [403,404].includes(error.status)) notFound();
    return <main>Studio unavailable. <a href={store}>Back to store</a></main>;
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
      return error instanceof ApiFailure ? error.status : 503;
    }
  }

  return <main>
    <a className="text-link" href={store}>← Back to store</a>
    <header className="form-heading"><p className="eyebrow">PRIVATE · PRODUCT STUDIO</p>
      <h1>{current ? 'Edit draft' : 'New product draft'}</h1>
      <p>Only store editors can access these drafts. Saving never publishes a product.</p></header>
    <Editor key={id} id={id} initial={current} save={save} originalToken={originalAuth.csrf}/>
    <section className="form-heading"><h2>Saved drafts ({rows.length})</h2>
      {current && <a className="text-link" href="?">+ New draft</a>}
      {rows.map(row => <p key={row.id}><a className="text-link" href={'?draft='+row.id}>{row.name} · v{row.revision}</a></p>)}
    </section>
  </main>;
}
