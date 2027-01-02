const id = '[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}';
export function allowedApiRequest(method: string, path: string) {
  if ((method==='GET'||method==='POST') && new RegExp(`^/api/commerce/simulation/${id}/stores/${id}/(split-payments|alerts)$`).test(path)) return true;
  if (method==='GET' && new RegExp(`^/api/commerce/simulation/${id}/stores/${id}/analytics/(7|30)$`).test(path)) return true;
  const drafts = `/api/tenants/${id}/stores/${id}/studio/drafts`;
  if ((method==='GET'||method==='POST') && new RegExp(`^${drafts}/catalog/rehearsals$`).test(path)) return true;
  if (method==='POST' && new RegExp(`^${drafts}/catalog/rehearsals/decision$`).test(path)) return true;
  if (method==='POST' && new RegExp(`^${drafts}/catalog/(search|batch|preview)$`).test(path)) return true;
  if (method==='GET' && new RegExp(`^${drafts}/${id}/merchandising$`).test(path)) return true;
  if (method==='POST' && new RegExp(`^${drafts}/${id}/merchandising/(variant|stock|promotion|supply|returns|price|quote|convert|listing)$`).test(path)) return true;
  if (method==='GET' && new RegExp(`^${drafts}/${id}/sourcing/documents$`).test(path)) return true;
  if (method==='POST' && new RegExp(`^${drafts}/${id}/sourcing/documents/archive$`).test(path)) return true;
  if ((method === 'GET' || method === 'POST') && new RegExp(`^${drafts}/${id}/sourcing(/purchase|/availability)?$`).test(path)) return true;
  if (method === 'POST' && new RegExp(`^${drafts}/${id}/sourcing/shops$`).test(path)) return true;
  if ((method === 'GET' || method === 'POST') && new RegExp(`^${drafts}/${id}/photo-approvals$`).test(path)) return true;
  if (method==='POST' && new RegExp(`^${drafts}/${id}/versions/restore$`).test(path)) return true;
  if ((method === 'GET' || method === 'POST') && new RegExp(`^${drafts}/${id}/versions$`).test(path)) return true;
  if (method === 'GET' && new RegExp(`^${drafts}/${id}/versions/([1-9]|[1-4][0-9]|50)(/thumbnail)?$`).test(path)) return true;
  if (method === 'POST' && new RegExp(`^${drafts}/retry-transfer$`).test(path)) return true;
  if (method === 'POST' && new RegExp(`^${drafts}/gallery(/review)?$`).test(path)) return true;
  if ((method === 'GET' || method === 'PUT') && new RegExp(`^${drafts}/${id}$`).test(path)) return true;
  if (method === 'GET' && new RegExp(`^${drafts}$`).test(path)) return true;
  if (method === 'GET') return /^\/api\/(account\/profile|seller\/(profile|stores(?:\?[^#]*)?|dashboard))$/.test(path) || new RegExp(`^/api/tenants/${id}/stores/${id}(/configuration)?$`).test(path);
  if (method === 'POST') return ['/api/account/profile', '/api/seller/onboarding'].includes(path) || new RegExp(`^/api/tenants/${id}/stores$`).test(path);
  return method === 'PUT' && new RegExp(`^/api/tenants/${id}/stores/${id}/configuration$`).test(path);
}
