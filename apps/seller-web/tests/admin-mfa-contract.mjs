// Test-only provider contract. Never imported by a Seller/Admin runtime host.
import { createHmac } from 'node:crypto';
import { createLocalJWKSet, jwtVerify } from 'jose';

export const assurance = 'urn:merchora:admin:mfa';
export const adminClient = 'fixture-admin-web';
export const adminAudience = 'merchora-admin-api';
export const ownedRealm = name => typeof name === 'string' && /^merchora-mfa-(admin|public)-[a-f0-9]{32}$/.test(name);

export function allowsFixtureAdmin(method, path, body, realms) {
  if (!Array.isArray(realms) || realms.length !== 2 || !realms.every(ownedRealm)) return false;
  if (typeof path !== 'string' || path.length > 2048 || /[%\\#\u0000-\u0020\u007f]/.test(path) || path.includes('//') ||
      path.split('?')[0].split('/').some(segment => segment === '.' || segment === '..')) return false;
  if (path === '/serverinfo') return method === 'GET';
  if (path === '/realms') return method === 'POST' && realms.includes(body?.realm);
  if (method === 'POST') return realms.some(name => name.startsWith('merchora-mfa-admin-') && path === `/realms/${name}/components` &&
    JSON.stringify(body) === JSON.stringify(fixtureSigningKey(name)));
  return ['GET', 'PUT'].includes(method) && realms.some(name => path === `/realms/${name}` || path.startsWith(`/realms/${name}/`));
}

export function fixtureSigningKey(realm) {
  if (!ownedRealm(realm) || !realm.startsWith('merchora-mfa-admin-')) throw Error('Signing fixture scope denied.');
  return { name: 'fixture-signing-rollover', providerId: 'rsa-generated', providerType: 'org.keycloak.keys.KeyProvider', parentId: 'a-' + realm.slice(-32),
    config: { priority: ['200'], enabled: ['true'], active: ['true'], keySize: ['2048'], algorithm: ['RS256'] } };
}

export function totp(seed, milliseconds = Date.now()) {
  const counter = Buffer.alloc(8); counter.writeBigUInt64BE(BigInt(Math.floor(milliseconds / 30000)));
  const hash = createHmac('sha1', Buffer.from(seed, 'utf8')).update(counter).digest();
  const offset = hash[19] & 15;
  return String((hash.readUInt32BE(offset) & 0x7fffffff) % 1000000).padStart(6, '0');
}

export function fixtureRealm({ name, callback, password, seed, secret, privileged = true, bffOrigin, commands = false }) {
  if (!ownedRealm(name) || !/^https:\/\/localhost:\d+\/callback$/.test(callback)) throw Error('Invalid owned fixture.');
  if (bffOrigin !== undefined && !/^https:\/\/localhost:\d+$/.test(bffOrigin)) throw Error('Invalid owned BFF origin.');
  if (commands && (!privileged || !bffOrigin || !name.startsWith('merchora-mfa-admin-'))) throw Error('Command fixture scope denied.');
  const flow = 'fixture-full-mfa';
  const apiAudience = privileged ? adminAudience : 'merchora-api';
  const reviewerRoles = commands ? ['verification.read', 'verification.decide', 'verification.suspend', 'verification.reopen'] : ['verification.read'];
  const execution = (authenticator, priority, authenticatorConfig) => ({ authenticator, priority, authenticatorConfig,
    requirement: 'REQUIRED', authenticatorFlow: false, userSetupAllowed: false });
  const client = (clientId, minimum) => ({ clientId, enabled: true, protocol: 'openid-connect', publicClient: false,
    secret, standardFlowEnabled: true, directAccessGrantsEnabled: false, implicitFlowEnabled: false, serviceAccountsEnabled: false,
    fullScopeAllowed: false, redirectUris: [callback, ...(bffOrigin ? [bffOrigin + '/auth/callback'] : [])], webOrigins: [], defaultClientScopes: ['acr', 'basic'], optionalClientScopes: [],
    attributes: { 'pkce.code.challenge.method': 'S256', 'access.token.lifespan': privileged && !bffOrigin ? '10' : '300', 'use.refresh.tokens': 'false',
      ...(bffOrigin ? { 'post.logout.redirect.uris': bffOrigin + '/?signedout=1' } : {}),
      ...(minimum ? { 'minimum.acr.value': assurance, 'default.acr.values': assurance } : {}) },
    protocolMappers: [{ name: 'fixture-audience', protocol: 'openid-connect', protocolMapper: 'oidc-audience-mapper',
      config: { 'included.custom.audience': apiAudience, 'access.token.claim': 'true', 'id.token.claim': 'false' } },
      { name: 'fixture-api-roles', protocol: 'openid-connect', protocolMapper: 'oidc-usermodel-client-role-mapper', config: {
        'usermodel.clientRoleMapping.clientId': apiAudience, 'claim.name': `resource_access.${apiAudience}.roles`, 'multivalued': 'true',
        'jsonType.label': 'String', 'access.token.claim': 'true', 'id.token.claim': 'false' } }] });
  return { id: (name.startsWith('merchora-mfa-admin-') ? 'a-' : 'p-') + name.slice(-32), realm: name, enabled: true, sslRequired: 'all', registrationAllowed: false, resetPasswordAllowed: false,
    rememberMe: false, loginWithEmailAllowed: false, accessTokenLifespan: 300, ssoSessionIdleTimeout: 600, ssoSessionMaxLifespan: 1800,
    otpPolicyType: 'totp', otpPolicyAlgorithm: 'HmacSHA1', otpPolicyDigits: 6, otpPolicyPeriod: 30, otpPolicyLookAheadWindow: 1,
    otpPolicyCodeReusable: false, eventsEnabled: false, adminEventsEnabled: false,
    attributes: { 'acr.loa.map': JSON.stringify({ [assurance]: 2, 'urn:merchora:password': 1 }) },
    ...(privileged ? { browserFlow: flow,
      authenticatorConfig: [1, 2].map(level => ({ alias: `fixture-level-${level}`, config: { 'loa-condition-level': String(level), 'loa-max-age': '0' } })),
      authenticationFlows: [{ alias: flow, providerId: 'basic-flow', topLevel: true, builtIn: false,
        authenticationExecutions: [1, 2].map(level => ({ flowAlias: `fixture-level-${level}`, requirement: 'CONDITIONAL',
          priority: level * 10, authenticatorFlow: true, userSetupAllowed: false })) },
      ...[1, 2].map(level => ({ alias: `fixture-level-${level}`, providerId: 'basic-flow', topLevel: false, builtIn: false,
        authenticationExecutions: [execution('conditional-level-of-authentication', 10, `fixture-level-${level}`),
          execution(level === 1 ? 'auth-username-password-form' : 'auth-otp-form', 20)] })),
      { alias: 'fixture-password-only', providerId: 'basic-flow', topLevel: true, builtIn: false,
        authenticationExecutions: [execution('auth-username-password-form', 10)] }] } : {}),
    roles: { client: { [apiAudience]: reviewerRoles.map(name => ({ name })) } },
    clientScopeMappings: { [apiAudience]: [adminClient, 'fixture-alternate'].map(client => ({ client, roles: client === adminClient ? reviewerRoles : ['verification.read'] })) },
    clients: [client(adminClient, privileged), client('fixture-alternate', false), { clientId: apiAudience, enabled: true, protocol: 'openid-connect', bearerOnly: true,
      standardFlowEnabled: false, directAccessGrantsEnabled: false, serviceAccountsEnabled: false }],
    users: ['reviewer', 'unenrolled', ...(commands ? ['fixture-reader'] : [])].map(username => ({ username, enabled: true, emailVerified: true,
      firstName: 'Generated', lastName: 'Fixture', email: `${username}@example.invalid`, requiredActions: [], clientRoles: { [apiAudience]: username === 'reviewer' ? reviewerRoles : ['verification.read'] },
      credentials: [{ type: 'password', value: password, temporary: false }, ...(['reviewer', 'fixture-reader'].includes(username) ? [{ type: 'otp',
        secretData: JSON.stringify({ value: seed }), credentialData: JSON.stringify({ subType: 'totp', digits: 6, counter: 0, period: 30, algorithm: 'HmacSHA1' }) }] : [])] })) };
}

// JSON.parse alone silently accepts duplicate claim names. Reject duplicates in every object
// before JOSE verification, including escaped aliases; all material stays bounded and in memory.
export function uniqueTokenJson(token) {
  if (typeof token !== 'string' || token.length > 32768 || token.split('.').length !== 3) throw Error('Invalid token.');
  for (const segment of token.split('.').slice(0, 2)) {
    const json = Buffer.from(segment, 'base64url').toString('utf8'); const stack = [];
    for (let i = 0; i < json.length; i++) {
      if (json[i] === '{') { stack.push(new Set()); if (stack.length > 16) throw Error('Invalid token.'); }
      else if (json[i] === '}') stack.pop();
      else if (json[i] === '"') {
        const start = i++;
        while (i < json.length && json[i] !== '"') { if (json[i] === '\\') i++; i++; }
        const key = JSON.parse(json.slice(start, i + 1)); let next = i + 1;
        while (/\s/.test(json[next] ?? '') && next < json.length) next++;
        if (json[next] === ':' && stack.length) {
          if (stack.at(-1).has(key)) throw Error('Ambiguous token.'); stack.at(-1).add(key);
        }
      }
    }
    JSON.parse(json);
  }
}

export async function verifyFixtureToken(token, jwks, { issuer, client = adminClient, audience = adminAudience, nonce,
  idToken = false, now = Date.now() } = {}) {
  uniqueTokenJson(token);
  const { payload, protectedHeader } = await jwtVerify(token, createLocalJWKSet(jwks), {
    issuer, audience: idToken ? client : audience, algorithms: ['RS256'], clockTolerance: 30, currentDate: new Date(now),
    requiredClaims: ['sub', 'iat', 'exp', 'auth_time', 'acr', 'azp'] });
  const seconds = now / 1000;
  if (protectedHeader.typ !== 'JWT' || payload.typ !== (idToken ? 'ID' : 'Bearer') || payload.azp !== client ||
      payload.acr !== assurance || typeof payload.sub !== 'string' || !payload.sub || payload.sub.length > 200 ||
      ![payload.auth_time, payload.iat, payload.exp].every(Number.isSafeInteger) || payload.exp <= payload.iat ||
      payload.exp - payload.iat > 300 || payload.iat > seconds + 30 || payload.auth_time > seconds + 30 ||
      payload.auth_time > payload.iat + 30 || seconds - payload.auth_time > 330 || (idToken && payload.nonce !== nonce))
    throw Error('Invalid privileged assurance.');
  return payload;
}
