import {test} from 'node:test';
import assert from 'node:assert/strict';
import {QRCodeWriter,BarcodeFormat} from '@zxing/library';
import {decodeBarcode,qrCandidate} from '../lib/barcode.ts';
import {recognitionSession,mock,limit} from '../lib/recognition.ts';

const code='2000000000015';
const path='https://id.gs1.org/01/0'+code;
const input={name:'',brand:'',model:'',capture:null,gtin:code};

test('QR accepts only check-digit GTINs and exact GS1 paths',()=>{
  assert.equal(qrCandidate(code).digits,code);
  assert.equal(qrCandidate(path).digits,'0'+code);
  for(const value of [code+'\n',' '+code,'2000000000014','00000000',path+'?redirect=x',path+'#x',
    path.replace('.org','.org.example'),path.replace('https','http'),path.replace('01/','01/%30'),
    'javascript:alert(1)','WIFI:T:WPA;','tel:'+code,'x'.repeat(10000)]) assert.equal(qrCandidate(value),null);
});

test('real QR pixels decode locally without returning unsafe payloads',()=>{
  for(const payload of [code,path,'https://example.invalid/'+code]){
    const bits=new QRCodeWriter().encode(payload,BarcodeFormat.QR_CODE,256,256,null);
    const data=new Uint8ClampedArray(256*256*4).fill(255);
    for(let i=0;i<65536;i++) if(bits.get(i%256,i>>8)) data.fill(0,i*4,i*4+3);
    assert.deepEqual(decodeBarcode({width:256,height:256,data}),qrCandidate(payload));
  }
});

test('fixture matches require evidence and expose only demo fields with qualitative confidence',()=>{
  const run=recognitionSession(mock);
  const hit=run(input);
  assert.equal(hit.reference.fields.category,'Drinkware');
  assert.match(hit.reference.fields.description,/Mock/);
  assert.equal(hit.cost,0);
  assert.equal(hit.confidence,'Medium');
  assert.equal(run({...input,gtin:'0'+code,brand:'orchard demo',model:'OM-01'}).confidence,'High');
  assert.equal(run({...input,gtin:'',name:'Harbor test tote'}).reference.id,'DEMO-02');
  for(const other of [{name:'Harbor test tote'},{model:'Other'},{brand:'Unknown'}])
    assert.equal(run({...input,...other}).state,'conflict');
  for(const gtin of ['','96385074','invalid']) {
    const result=run({...input,gtin});
    assert.equal(result.state,'unknown');
    assert.equal(result.reference,undefined);
    assert.equal(result.confidence,undefined);
  }
});

test('image cards require exact bytes and conflicting evidence withholds suggestions',()=>{
  const pixels=Buffer.alloc(196608);
  for(let i=0;i<pixels.length;i+=3) pixels[i+(i<98304?0:2)]=255;
  const capture=pixels.toString('base64');
  const run=recognitionSession(mock);
  assert.equal(run({...input,capture}).confidence,'High');
  assert.equal(run({...input,capture,gtin:'2000000000022'}).state,'conflict');
  pixels[0]=254;
  assert.equal(run({...input,gtin:'',capture:pixels.toString('base64')}).state,'unknown');
  assert.equal(run({...input,capture:'bad'}).reason,'invalid');
});

test('off, retryable failure, bounded usage and per-review cache',()=>{
  assert.equal(recognitionSession(null)(input).reason,'disabled');
  let calls=0;
  const run=recognitionSession({model:'fixture',match(value){
    if(++calls===1) throw Error('private');
    return mock.match(value);
  }});
  const failure=run(input);
  assert.equal(failure.retryable,true);
  assert.equal(failure.reason,'failed');
  assert.ok(!JSON.stringify(failure).includes('private'));
  assert.equal(run(input).cached,false);
  assert.equal(run(input).cached,true);
  for(let i=2;i<limit;i++) run({...input,name:String(i)});
  assert.equal(run({...input,name:'limit'}).reason,'limit');
  assert.equal(run(input).cached,true);
  assert.equal(calls,limit);
  assert.equal(recognitionSession(mock)(input).uses,1);
});
