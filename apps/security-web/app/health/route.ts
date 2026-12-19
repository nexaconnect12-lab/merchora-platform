import { readSettings } from '../../lib/config.ts';
export function GET(){readSettings();return Response.json({status:'live'});}
