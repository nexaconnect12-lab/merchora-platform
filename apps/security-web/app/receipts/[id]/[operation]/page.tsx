import { current } from '../../../../lib/session.ts';
import { originalReceipt,Failure } from '../../../../lib/transport.ts';
import { isId } from '../../../../lib/primitives.ts';
export const dynamic='force-dynamic';
export default async function Original({params}:{params:Promise<{id:string;operation:string}>}){const{id,operation}=await params,{session}=await current();if(!isId(id)||!isId(operation))return <p>Invalid known reference.</p>;
  try{const{receipt:r}=await originalReceipt(session,id,operation);return <main><h1>Original lifecycle receipt</h1><p>Enrollment {r.enrollmentId}; generation {r.generation}</p><p>Original operation {r.operationId}</p><p>Recorded event {r.eventId}; revision {r.revision}; time {r.recordedAt}</p><a href="/workspace">Workspace</a></main>;}
  catch(e){if(e instanceof Failure&&e.status===404)return <main><h1>Original receipt unavailable</h1><p>No original receipt is currently visible. This does not establish noncommit.</p><a href="/workspace">Workspace</a></main>;throw e;}}
