import { cookies } from 'next/headers';
import { names } from '../lib/config.ts';
import { settings } from '../lib/server.ts';
import { csrf } from '../lib/security.ts';
export const dynamic = 'force-dynamic';
export default async function Home({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const challenge = (await cookies()).get(names.challenge)?.value, query = await searchParams;
  return <main className="welcome"><p className="eyebrow">MERCHORA ADMIN</p><h1>A considered view.<br/><em>A clearer review.</em></h1><p className="lead">Sign in to view the verification cases available to you.</p>
    <form action="/auth/login" method="post"><input type="hidden" name="_csrf" value={challenge ? csrf(settings().key, challenge, '/auth/login') : ''}/><button>Sign in with MFA</button></form>
    {query.signin === 'failed' && <p role="alert">Sign-in could not be completed. Please try again.</p>}
    {query.notice && <p role="status">Your session or access has ended. Sign in again to continue.</p>}
    {query.signedout === '1' && <p role="status">You’re signed out of the review workspace.</p>}
    <p className="note">Use your administrator account and authenticator.</p></main>;
}
