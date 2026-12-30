import {profile} from './identity.mjs';
import {origin} from './apps-web.mjs';

export function appRealms(sessions){
  const [seller,customer]=['seller','customer'].map(role=>{
    const realm=profile(role);
    realm.accessTokenLifespan=600;
    realm.clients.push({clientId:role==='seller'?'merchora-api':'merchora-customer-api',
      protocol:'openid-connect',secret:sessions[role],publicClient:false,standardFlowEnabled:false,
      implicitFlowEnabled:false,directAccessGrantsEnabled:false,serviceAccountsEnabled:false});
    return realm;
  });
  seller.clients.push({...seller.clients[0],clientId:'merchora-seller-web',publicClient:false,
    secret:sessions.web,redirectUris:[origin+'/auth/callback'],attributes:{'pkce.code.challenge.method':'S256',
      'post.logout.redirect.uris':origin+'/?signedout=1'}});
  return [seller,customer];
}
