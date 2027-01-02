// Generated owned realm descriptions only. No shared configuration or runtime imports.
import { fixtureRealm, assurance } from './admin-mfa-contract.mjs';

export const reviewProfiles = Object.freeze({
  business: { client: 'fixture-review-web-v2', audience: 'merchora-review-api-v2', roles: ['review.read', 'review.decide'], username: 'reviewer' },
  completer: { client: 'fixture-review-web-v2', audience: 'merchora-review-api-v2', roles: ['review.read'], username: 'fixture-completer' },
  security: { client: 'fixture-review-security-web-v2', audience: 'merchora-review-security-api-v2', roles: ['review.enrollment.manage'], username: 'fixture-security' },
  candidate: { client: 'fixture-review-enrollment-v2', audience: 'merchora-review-enrollment-proof-v2', roles: [], username: 'fixture-candidate' },
  legacy: { client: 'fixture-admin-web', audience: 'merchora-admin-api', roles: ['verification.read'], username: 'fixture-legacy' },
  public: { client: 'fixture-review-public-v2', audience: 'merchora-api', roles: [], username: 'unenrolled' }
});
export const reviewSecurityProfiles = Object.freeze({ ...reviewProfiles,
  security: { ...reviewProfiles.security, roles: ['review.enrollment.manage', 'review.enrollment.approve', 'review.authority.deny'] },
  securityPeer: { client: reviewProfiles.security.client, audience: reviewProfiles.security.audience,
    roles: ['review.enrollment.manage', 'review.enrollment.approve', 'review.authority.deny'], username: 'fixture-security-peer' }
});
export const ownedReviewRealm = name => typeof name === 'string' && /^merchora-review-(admin|public)-[a-f0-9]{32}$/.test(name);
export function reviewRealm({ id, privileged, callback, password, seeds, secret, bffOrigin, candidateOrigin, candidateSecret, securityOrigin, securitySecret, completions = false, decisions = false, securityLifecycle = false }) {
  if (!/^[a-f0-9]{32}$/.test(id)) throw Error('Invalid owned fixture.');
  if (bffOrigin !== undefined && !/^https:\/\/localhost:[0-9]{4,5}$/.test(bffOrigin)) throw Error('Invalid owned review origin.');
  if(securityOrigin!==undefined&&(!securityLifecycle||!/^https:\/\/localhost:[0-9]{4,5}$/.test(securityOrigin)||!/^[a-f0-9]{64}$/.test(securitySecret??'')||[secret,candidateSecret].includes(securitySecret)))throw Error('Invalid security origin or secret.');
  if (candidateOrigin !== undefined && (!securityLifecycle || !/^https:\/\/localhost:[0-9]{4,5}$/.test(candidateOrigin) || !/^[a-f0-9]{64}$/.test(candidateSecret??'') || candidateSecret===secret)) throw Error('Invalid candidate origin or secret.');
  const base = fixtureRealm({ name: `merchora-mfa-${privileged ? 'admin' : 'public'}-${id}`, callback, password, seed: seeds.business, secret, privileged });
  // Keycloak can sample issuance and expiration across a second boundary.
  // Keep generated security tokens inside the strict 300-second host limit.
  if (securityLifecycle) base.accessTokenLifespan = 295;
  base.realm = `merchora-review-${privileged ? 'admin' : 'public'}-${id}`;
  const profiles = structuredClone(securityLifecycle ? reviewSecurityProfiles : reviewProfiles);
  if (completions) profiles.business.roles.push('review.complete');
  if (decisions) profiles.business.roles.push('review.decision.suspend','review.decision.reopen');
  const entries = Object.entries(profiles).filter(([key]) => privileged ? key !== 'public' && key !== 'completer' : key === 'public');
  const clients = entries.filter(([, profile], index) => entries.findIndex(([, other]) => other.client === profile.client) === index);
  const template = base.clients.find(c => c.clientId === 'fixture-admin-web');
  const audience = value => ({ clientId: value, enabled: true, protocol: 'openid-connect', bearerOnly: true, standardFlowEnabled: false, directAccessGrantsEnabled: false, serviceAccountsEnabled: false });
  base.clients = clients.map(([, profile]) => ({ ...structuredClone(template), clientId: profile.client,
    secret: securityOrigin&&profile.client===reviewProfiles.security.client?securitySecret:candidateOrigin && profile.client === reviewProfiles.candidate.client ? candidateSecret : template.secret,
    redirectUris: [...template.redirectUris, ...(bffOrigin && profile.client === reviewProfiles.business.client ? [bffOrigin + '/auth/callback'] : []),
      ...(candidateOrigin && profile.client === reviewProfiles.candidate.client ? [candidateOrigin + '/candidate/callback'] : []),...(securityOrigin&&profile.client===reviewProfiles.security.client?[securityOrigin+'/auth/callback']:[])],
    attributes: { ...template.attributes, 'access.token.lifespan': '300', ...(bffOrigin && profile.client === reviewProfiles.business.client ? { 'post.logout.redirect.uris': bffOrigin + '/?signedout=1' } : {}),...(securityOrigin&&profile.client===reviewProfiles.security.client?{'post.logout.redirect.uris':securityOrigin+'/?signedout=1'}:{}) },
    protocolMappers: [{ name: 'fixture-audience', protocol: 'openid-connect', protocolMapper: 'oidc-audience-mapper',
      config: { 'included.custom.audience': profile.audience, 'access.token.claim': 'true', 'id.token.claim': 'false' } },
    ...(profile.roles.length ? [{ name: 'fixture-api-roles', protocol: 'openid-connect', protocolMapper: 'oidc-usermodel-client-role-mapper', config: {
      'usermodel.clientRoleMapping.clientId': profile.audience, 'claim.name': `resource_access.${profile.audience}.roles`, multivalued: 'true', 'jsonType.label': 'String', 'access.token.claim': 'true', 'id.token.claim': 'false' } }] : [])] }));
  base.clients.push(...clients.map(([, p]) => audience(p.audience)));
  base.roles = { client: Object.fromEntries(clients.map(([, p]) => [p.audience, p.roles.map(name => ({ name }))])) };
  base.clientScopeMappings = Object.fromEntries(clients.filter(([, p]) => p.roles.length).map(([, p]) => [p.audience, [{ client: p.client, roles: p.roles }]]));
  const users = privileged ? Object.entries(profiles).filter(([key]) => key !== 'public') : [['public', profiles.public]];
  base.users = users.map(([key, profile]) => ({ username: profile.username, enabled: true, emailVerified: true, firstName: 'Generated', lastName: 'Fixture',
    email: `${profile.username}@example.invalid`, requiredActions: [], clientRoles: profile.roles.length ? { [profile.audience]: profile.roles } : {},
    credentials: [{ type: 'password', value: password, temporary: false }, ...(privileged ? [{ type: 'otp', secretData: JSON.stringify({ value: seeds[key] }),
      credentialData: JSON.stringify({ subType: 'totp', digits: 6, counter: 0, period: 30, algorithm: 'HmacSHA1' }) }] : [])] }));
  if (privileged && base.clients.some(c => !c.bearerOnly && c.attributes['minimum.acr.value'] !== assurance)) throw Error('Missing MFA boundary.');
  return base;
}
export function allowsReviewAdmin(method, path, body, id) {
  const realms = [`merchora-review-admin-${id}`, `merchora-review-public-${id}`];
  if (!/^[a-f0-9]{32}$/.test(id) || !realms.every(ownedReviewRealm)) return false;
  if (method === 'POST') return path === '/realms' && realms.includes(body?.realm);
  if (method !== 'GET') return false;
  return path === '/serverinfo' || realms.some(realm => path === `/realms/${realm}` || new RegExp(`^/realms/${realm}/users\\?username=[a-z-]+&exact=true$`).test(path));
}
