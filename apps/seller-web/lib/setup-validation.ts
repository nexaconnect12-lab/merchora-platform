import { createHmac, timingSafeEqual } from 'node:crypto';

export const countries = 'SG MY TH ID PH VN AU GB JP US CN HK'.split(' ');
export const currencies = 'SGD MYR THB IDR PHP VND AUD GBP JPY USD EUR CNY HKD'.split(' ');
export const languages = 'en ms th id fil vi zh ja'.split(' ');
export const configurationFields = ['expectedRevision', 'description', 'businessCountry', 'defaultCurrency', 'preferredLanguage', 'deliveryPolicy', 'returnPolicy', 'cancellationPolicy'];
export const maxFormBytes = 160_000;
export const isId = (value: string) => /^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/.test(value);
export function csrfToken(key: string, handle: string, path: string) {
  return createHmac('sha256', Buffer.from(key, 'hex')).update('merchora-setup-v1\0' + handle + '\0' + path).digest('base64url');
}
export function matchesToken(expected: string, supplied: string | undefined) {
  return !!supplied && /^[A-Za-z0-9_-]{43}$/.test(supplied) && timingSafeEqual(Buffer.from(expected), Buffer.from(supplied));
}
export function commandInfo(parts: string[]) {
  if (parts.length === 1 && ['profile', 'seller', 'store'].includes(parts[0])) {
    const operation = parts[0];
    return { operation, action: '/actions/' + operation, back: operation === 'store' ? '/stores/new' : '/onboarding',
      fields: operation === 'profile' ? [] : operation === 'seller' ? ['businessName'] : ['name', 'slug'] };
  }
  if (parts.length === 3 && parts[0] === 'settings' && parts.slice(1).every(isId))
    return { operation: 'settings', action: '/actions/' + parts.join('/'), back: `/stores/${parts[1]}/${parts[2]}/settings`, fields: configurationFields };
  return null;
}
export class FormFailure extends Error {
  status: number;
  constructor(status: number) { super('Invalid setup form.'); this.status = status; }
}
export async function readForm(request: Request, allowed: string[]): Promise<Record<string, string>> {
  if (request.headers.get('content-type')?.split(';')[0].trim().toLowerCase() !== 'application/x-www-form-urlencoded') throw new FormFailure(415);
  const reader = request.body?.getReader(); if (!reader) throw new FormFailure(400);
  const chunks: Uint8Array[] = []; let size = 0;
  try {
    while (true) { const next = await reader.read(); if (next.done) break; size += next.value.length; if (size > maxFormBytes) { await reader.cancel(); throw new FormFailure(413); } chunks.push(next.value); }
  } finally { reader.releaseLock(); }
  const fields = new URLSearchParams(Buffer.concat(chunks).toString('utf8'));
  const result: Record<string, string> = {};
  for (const [key, value] of fields) {
    if (!['_csrf', ...allowed].includes(key) || fields.getAll(key).length !== 1) throw new FormFailure(400);
    result[key] = value;
  }
  return result;
}
function name(value: string | undefined) {
  return !!value?.trim() && value.length <= 160 && !/[\u0000-\u001f\u007f-\u009f]/u.test(value);
}
export function validateSetup(operation: string, values: Record<string, string>): Record<string, string | number> | null {
  if (operation === 'profile') return {};
  if (operation === 'seller') return name(values.businessName) ? { businessName: values.businessName.trim() } : null;
  if (operation === 'store') {
    const slug = values.slug?.trim().toLowerCase() ?? '';
    return name(values.name) && (values.slug?.length ?? 0) <= 63 && slug.length >= 3 && /^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(slug)
      ? { name: values.name.trim(), slug } : null;
  }
  if (operation !== 'settings' || !/^(0|[1-9]\d*)$/.test(values.expectedRevision ?? '')) return null;
  const revision = Number(values.expectedRevision);
  if (!Number.isSafeInteger(revision) || revision < 0 || revision >= Number.MAX_SAFE_INTEGER) return null;
  const country = values.businessCountry?.toUpperCase() ?? '', currency = values.defaultCurrency?.toUpperCase() ?? '', language = values.preferredLanguage?.toLowerCase() ?? '';
  if (!countries.includes(country) || !currencies.includes(currency) || !languages.includes(language)) return null;
  const result: Record<string, string | number> = { expectedRevision: revision, businessCountry: country, defaultCurrency: currency, preferredLanguage: language };
  for (const field of ['description', 'deliveryPolicy', 'returnPolicy', 'cancellationPolicy']) {
    const value = values[field] ?? '';
    if (value.length > (field === 'description' ? 2000 : 4000) || /[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f-\u009f]/u.test(value)) return null;
    result[field] = value.replace(/\r\n?/g, '\n').trim();
  }
  return result;
}
