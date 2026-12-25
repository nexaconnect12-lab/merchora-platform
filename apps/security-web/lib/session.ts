import 'server-only';
import { cookies } from 'next/headers';
import { redirect } from 'next/navigation';
import { names } from './config.ts';
import { isHandle } from './primitives.ts';
import { load } from './transport.ts';
export async function current(){const cookie=(await cookies()).get(names.session)?.value;if(!isHandle(cookie))redirect('/');return{cookie,session:await load(cookie)};}
