import 'server-only';
import { cookies } from 'next/headers';
import { cookieNames } from './config.ts';
import { settings, sessions } from './server.ts';
import { csrfToken, matchesToken } from './setup-validation.ts';
import type { Session, FormDraft } from './session-store.ts';

export async function formContext(action: string) {
  const config = settings();
  const handle = (await cookies()).get(cookieNames(config).session)?.value;
  const session = sessions().get<Session>(handle, 'session');
  return session && handle ? { session, csrf: csrfToken(config.key, handle, action) } : null;
}
export function formDraft(id: unknown, action: string, csrf: string) {
  if (typeof id !== 'string') return null;
  const draft = sessions().get<FormDraft>(id, 'form');
  return draft?.action === action && matchesToken(csrf, draft.binding) ? draft : null;
}
export const formMessage = (code: string) => ({
  invalid: 'Please check the field limits and supported values. Your entries have not been saved.',
  conflict: 'These details conflict with an existing record. Your entries have not been saved.',
  stale: 'Another session saved changes first. Your edits are preserved below and have not been saved. Compare the latest settings before making a new edit.',
  denied: 'This action is no longer available to your account. No access has been restored.',
  unavailable: 'We could not confirm that the request completed. Refresh to check the current state before retrying. Your entries are preserved.'
}[code] ?? 'The request could not be completed.');
