// Disposable S5 browser host. Only the parent owns provider credentials and private RPC.
import https from 'node:https';
import { randomBytes, createCipheriv, createDecipheriv } from 'node:crypto';
import { readFileSync, writeFileSync, renameSync } from 'node:fs';
import { join } from 'node:path';
import { once } from 'node:events';
import { root } from '../../../scripts/lib/development-tls.mjs';

const nonce = () => randomBytes(32).toString('hex');
const actions = {
  start: ['Operator', 'prepare', 'Select generated candidate'],
  declined: ['Candidate', 'reconsider', 'Review again'],
  selected: ['Candidate', 'confirm', 'Confirm my consent'],
  consented: ['Operator', 'admit', 'Confirm admission'],
  admissionPending: ['Operator', 'recover', 'Recover original admission'],
  admitted: ['Candidate', 'preview', 'Review withdrawal'],
  previewed: ['Candidate', 'withdraw', 'Confirm withdrawal'],
  withdrawalPending: ['Candidate', 'retry', 'Retry original withdrawal']
};
const messages = {
  start: 'No candidate selected.',
  selected: 'Candidate consent required.',
  declined: 'Consent declined. No admission requested.',
  consented: 'Consent recorded. Review the selection before admission.',
  admissionPending: 'Admission outcome unknown. Check the original operation.',
  admitted: 'Admission recorded. Reviewer activation is off.',
  previewed: 'Withdraw consent for this candidate only. Future use stops immediately. Audit history remains.',
  withdrawalPending: 'Withdrawal outcome unknown. Only the original request can be retried.',
  withdrawn: 'Consent withdrawn. Further use is blocked.',
  denied: 'Access denied. No receipt is available.'
};
const escape = text => text.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;');
const checked = new Set(['confirm','admit','withdraw']);
const alt = { selected: ['decline','Decline consent'], previewed: ['cancel','Keep consent'] };

async function start(config) {
  const { id, key, binding, policy, sessions, port, resume } = config;
  const directory = join(root, '.artifacts/admin-mfa', id);
  if (!/^[0-9a-f]{32}$/.test(id) || readFileSync(join(directory,'owner'),'utf8') !== id) throw Error();
  const journal = join(directory,'consent.bin');
  const aad = Buffer.from(JSON.stringify([id, binding, policy, sessions]));
  function save(state, withdrawal = null) {
    const currentIv = randomBytes(12);
    const cipher = createCipheriv('aes-256-gcm', Buffer.from(key,'hex'), currentIv);
    cipher.setAAD(aad);
    const data = Buffer.concat([cipher.update(JSON.stringify({ state, withdrawal, csrf: nonce() })), cipher.final()]);
    writeFileSync(journal+'.next', Buffer.concat([currentIv,cipher.getAuthTag(),data]), { mode:0o600, flag:'wx', flush:true });
    renameSync(journal+'.next',journal);
    return read();
  }
  function read() {
    const data = readFileSync(journal);
    const decipher = createDecipheriv('aes-256-gcm',Buffer.from(key,'hex'),data.subarray(0,12));
    decipher.setAAD(aad);
    decipher.setAuthTag(data.subarray(12,28));
    return JSON.parse(Buffer.concat([decipher.update(data.subarray(28)),decipher.final()]));
  }
  let view = resume ? read() : save('start');
  const rpc = async (action, withdrawal = null) => {
    const reply = once(process,'message', {signal: AbortSignal.timeout(18000)});
    process.send({ action, withdrawal, binding });
    const [result] = await reply;
    if (result.error) throw Error();
    return result;
  };
  function page(role) {
    const {state,csrf} = view;
    const [required,action,label] = actions[state] ?? [];
    const form = (value,title) => '<form method="post" action="/consent">' +
      '<input type="hidden" name="csrf" value="'+csrf+'"><input type="hidden" name="action" value="'+value+'">' +
      (checked.has(value) ? '<label><input type="checkbox" name="agree" value="yes" required> I understand and confirm this action.</label>' : '') +
      '<button>'+title+'</button></form>';
    const options = role === required ? form(action,label) + (alt[state] ? form(...alt[state]) : '') : '';
    return '<!doctype html><html lang="en"><meta charset="utf-8"><title>Reviewer consent</title>' +
      '<main><h1>'+role+' review</h1><h2>Generated candidate · Reviewer workspace</h2><p>'+escape(policy)+'</p>' +
      '<p role="status">'+messages[state]+'</p>'+options+'</main></html>';
  }
  let busy = false;
  const server = https.createServer({ key: readFileSync(join(directory,'server.key')), cert:readFileSync(join(directory,'server.pem')),
    minVersion:'TLSv1.2' }, async (req,res) => {
    res.setHeader('Cache-Control','no-store');
    res.setHeader('Referrer-Policy','same-origin');
    res.setHeader('Content-Security-Policy',"default-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'");
    res.setHeader('X-Content-Type-Options','nosniff');
    const deny = () => res.writeHead(403).end();
    const host = '127.0.0.1:'+server.address().port;
    const role = Object.keys(sessions).find(r => req.headers.cookie === '__Host-s5='+sessions[r].handle);
    if (req.headers.host!==host || req.url!=='/consent' || !role || Date.now()>=sessions[role].until) return deny();
    if (req.method==='GET') return res.writeHead(200,{'Content-Type':'text/html; charset=utf-8'}).end(page(role));
    if (busy || req.method!=='POST' || req.headers.origin!=='https://'+host ||
        req.headers['content-type']!=='application/x-www-form-urlencoded' || !(Number(req.headers['content-length'])<=512)) return deny();
    busy = true;
    try {
      let body = '';
      for await (const chunk of req) { body+=chunk; if (body.length>512) return deny(); }
      const action = new URLSearchParams(body).get('action');
      const [required,expected] = actions[view.state] ?? [];
      if (role!==required || (action!==expected && action!==alt[view.state]?.[0]) ||
          body!=='csrf='+view.csrf+'&action='+action+(checked.has(action)?'&agree=yes':'')) return deny();
      if (Date.now()>=sessions[role].until) return deny();
      const previous = view;
      view = save(view.state,view.withdrawal);
      if (action==='decline') view=save('declined');
      else if (action==='reconsider') view=save('selected');
      else if (action==='cancel') view=save('admitted');
      else {
        if (action==='admit') view=save('admissionPending');
        if (action==='withdraw') view=save('withdrawalPending',previous.withdrawal);
        const result = await rpc(action,previous.withdrawal);
        if (result.lost) return res.destroy();
        if (result.denied) view=save('denied');
        else if (!result.uncertain) {
          const next = {prepare:'selected',confirm:'consented',admit:'admitted',recover:'admitted',
            preview:'previewed',withdraw:'withdrawn',retry:'withdrawn'}[action];
          view=save(next,result.withdrawal);
        }
      }
      res.writeHead(303,{Location:'/consent'}).end();
    } catch { res.writeHead(503).end(); }
    finally { busy=false; }
  });
  server.listen(port,'127.0.0.1');
  await once(server,'listening');
  process.send({port:server.address().port});
}
process.once('message',config=>start(config).catch(()=>process.exit(1)));
process.on('disconnect',()=>process.exit(0));
