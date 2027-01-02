// Loaded only in the disposable Next process. TLS still verifies the staging DNS name.
const dns=require('node:dns');
const lookup=dns.lookup;
dns.lookup=function(host,options,cb){
  if(host!=='stage.merchora.invalid')return lookup.apply(this,arguments);
  if(typeof options==='function')cb=options;
  if(options?.all)return queueMicrotask(()=>cb(null,[{address:'127.0.0.1',family:4}]));
  queueMicrotask(()=>cb(null,'127.0.0.1',4));
};
