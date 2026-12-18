import { current } from '../../lib/session.ts';
import { csrf } from '../../lib/primitives.ts';
import { readSettings } from '../../lib/config.ts';
export const dynamic='force-dynamic';
export default async function Workspace(){const{cookie}=await current(),c=readSettings();return <main><h1>Security workspace</h1>
  <p>Supply a known generated reviewer enrollment. This workspace does not list identities or enroll reviewers.</p>
  <form action="/action" method="post"><input type="hidden" name="action" value="inspect"/><input type="hidden" name="_csrf" value={csrf(c.key,cookie,'inspect:')}/><label>Enrollment ID <input name="id" required maxLength={36}/></label><button>Inspect enrollment</button></form>
  <p>A fresh authorized session may read your known original receipt. It cannot adopt or retry an earlier session's intent.</p>
  <form action="/action" method="post"><input type="hidden" name="action" value="inspect-receipt"/><input type="hidden" name="_csrf" value={csrf(c.key,cookie,'inspect-receipt:')}/><label>Enrollment ID <input name="id" required maxLength={36}/></label><label>Original operation ID <input name="operation" required maxLength={36}/></label><button>Read known original receipt</button></form>
  <form action="/auth/logout" method="post"><input type="hidden" name="_csrf" value={csrf(c.key,cookie,'logout')}/><button>End security session</button></form></main>;}
