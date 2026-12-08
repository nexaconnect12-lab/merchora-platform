const id = '[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}';
export function allowedApiRequest(method: string, path: string) {
  if (method === 'GET') return /^\/api\/(account\/profile|seller\/(profile|stores(?:\?[^#]*)?|dashboard))$/.test(path) || new RegExp(`^/api/tenants/${id}/stores/${id}(/configuration)?$`).test(path);
  if (method === 'POST') return ['/api/account/profile', '/api/seller/onboarding'].includes(path) || new RegExp(`^/api/tenants/${id}/stores$`).test(path);
  return method === 'PUT' && new RegExp(`^/api/tenants/${id}/stores/${id}/configuration$`).test(path);
}
