// Owned generated realms only; never imported by a runtime application.
import { fixtureRealm, assurance } from './admin-mfa-contract.mjs';
export const sourcePurposes = Object.freeze(['Operator','Candidate','Source','Incident']);
export const sourceAudience = purpose => 'merchora-source-'+purpose.toLowerCase()+'-api';
export const sourceClient = purpose => 'merchora-source-'+purpose.toLowerCase()+'-client';
export const sourceRealmName = (id,purpose) => {
  if(!/^[a-f0-9]{32}$/.test(id)||!sourcePurposes.includes(purpose))throw Error('Owned source purpose required.');
  return 'merchora-source-'+purpose.toLowerCase()+'-'+id;
};
export function sourceProviderRealm({id,purpose,callback,password,seed,secret,certificate}) {
  const name=sourceRealmName(id,purpose), service=purpose==='Source', audience=sourceAudience(purpose), clientId=sourceClient(purpose), role='source.'+purpose.toLowerCase();
  if(!/^[a-f0-9]{64}$/.test(certificate)||!secret||!password||!seed)throw Error('Exact source fixture profile required.');
  const realm=fixtureRealm({name:'merchora-mfa-admin-'+id,callback,password,seed,secret,privileged:true});
  realm.id=purpose[0].toLowerCase()+'-'+id;realm.realm=name;realm.accessTokenLifespan=120;
  const client=realm.clients[0];client.clientId=clientId;client.attributes['access.token.lifespan']='120';
  client.standardFlowEnabled=!service;client.serviceAccountsEnabled=service;client.defaultClientScopes=service?['basic']:['acr','basic'];
  if(service){delete client.attributes['minimum.acr.value'];delete client.attributes['default.acr.values'];client.redirectUris=[];}
  const claim=(name,value,type='String')=>({name:'fixture-'+name,protocol:'openid-connect',protocolMapper:'oidc-hardcoded-claim-mapper',config:{'claim.name':name,'claim.value':value,'jsonType.label':type,'access.token.claim':'true','id.token.claim':'false','userinfo.token.claim':'false'}});
  client.protocolMappers=[
    {name:'fixture-audience',protocol:'openid-connect',protocolMapper:'oidc-audience-mapper',config:{'included.custom.audience':audience,'access.token.claim':'true','id.token.claim':'false'}},
    {name:'fixture-roles',protocol:'openid-connect',protocolMapper:'oidc-usermodel-client-role-mapper',config:{'usermodel.clientRoleMapping.clientId':audience,'claim.name':`resource_access.${audience}.roles`,multivalued:'true','jsonType.label':'String','access.token.claim':'true','id.token.claim':'false'}},
    claim('purpose',purpose),claim('role',role),claim('gty',service?'client_credentials':'authorization_code'),claim('cnf',JSON.stringify({'x5t#S256':Buffer.from(certificate,'hex').toString('base64url')}),'JSON')];
  realm.clients=[client,{clientId:audience,enabled:true,protocol:'openid-connect',bearerOnly:true,standardFlowEnabled:false,directAccessGrantsEnabled:false,serviceAccountsEnabled:false}];
  realm.roles={client:{[audience]:[{name:role}]}};realm.clientScopeMappings={[audience]:[{client:clientId,roles:[role]}]};
  realm.users=service?[{username:'service-account-'+clientId,serviceAccountClientId:clientId,enabled:true,clientRoles:{[audience]:[role]},requiredActions:[],credentials:[]}]:
    [{...realm.users[0],username:'generated-'+purpose.toLowerCase(),clientRoles:{[audience]:[role]}}];
  if(!service&&client.attributes['minimum.acr.value']!==assurance)throw Error('MFA required.');
  return realm;
}
export function allowsSourceProviderAdmin(method,path,body,id){
  const realms=sourcePurposes.map(p=>sourceRealmName(id,p));
  if(method==='POST')return path==='/realms'&&realms.includes(body?.realm);
  if(method!=='GET')return false;
  return path==='/serverinfo'||realms.some(realm=>new RegExp(`^/realms/${realm}/users\\?username=[a-z-]+&exact=true$`).test(path));
}
