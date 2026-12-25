import { cookies } from 'next/headers';
import { redirect } from 'next/navigation';
import { names } from '../lib/config.ts';
import { settings } from '../lib/server.ts';
import { activeSession } from '../lib/store.ts';
import { csrf } from '../lib/security.ts';
export const dynamic = 'force-dynamic';
export default async function Home({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const jar = await cookies(), query = await searchParams; if (activeSession(jar.get(names.session)?.value)) redirect('/workspace'); const challenge = jar.get(names.challenge)?.value;
  return <main className="welcome"><p className="eyebrow">BUSINESS REVIEW</p><h1>Review with<br/><em>context.</em></h1><p className="lead">Sign in with your administrator account and authenticator to inspect a known business review reference.</p>
    <form action="/auth/login" method="post"><input type="hidden" name="_csrf" value={challenge ? csrf(settings().key, challenge, '/auth/login') : ''}/><button>Sign in with MFA</button></form>
    {query.signin === 'failed' && <p role="alert">Sign-in could not be completed. Please try again.</p>}{query.notice && <p role="status">Your session or access has ended. Sign in again to continue.</p>}
    {query.signedout === '1' && <p role="status">You’re signed out of the review workspace.</p>}<p className="note">Case information is private. Keep reference identifiers within your authorized workflow.</p></main>;
}
