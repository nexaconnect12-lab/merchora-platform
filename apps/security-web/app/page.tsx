import { cookies } from 'next/headers';
import { names,readSettings } from '../lib/config.ts';
import { csrf } from '../lib/primitives.ts';
export const dynamic='force-dynamic';
export default async function Home(){const c=readSettings(),challenge=(await cookies()).get(names.challenge)?.value??'';
  return <main><h1>Isolated security workspace</h1><p>Generated reviewers and synthetic criteria only. Sign-in does not change any reviewer enrollment.</p>
    <form method="post" action="/auth/login"><input type="hidden" name="_csrf" value={csrf(c.key,challenge,'login')}/><button>Sign in with MFA</button></form>
    <p>After logout, this local session ends only when revocation is acknowledged. Provider logout may require a separate confirmation.</p></main>;}
