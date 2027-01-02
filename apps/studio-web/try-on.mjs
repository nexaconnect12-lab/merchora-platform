import {anchors,portrait} from './accessories.mjs';

function illustrate(g,id){
  const p=portrait(id);
  g.fillStyle=p.background;
  g.fillRect(0,0,480,540);
  g.save();
  g.translate(240,0);
  g.scale(p.width,1);
  function oval(x,y,w,h,color){
    g.fillStyle=color;
    g.beginPath();g.ellipse(x,y,w,h,0,0,Math.PI*2);g.fill();
  }
  function path(d,color){
    g.fillStyle=color;
    g.fill(new Path2D(d));
  }
  oval(0,196,146,173,p.hair);
  if(id==='broad'){
    for(let i=0;i<=12;i++)oval(137*Math.cos(i*Math.PI/12),177-136*Math.sin(i*Math.PI/12),32,35,p.hair);
  }
  if(id==='narrow')oval(0,65,83,62,p.hair);
  path('M-225 540 Q-219 420 -110 404 L0 380 L110 404 Q219 420 225 540Z',p.shirt);
  path('M-57 296 L-61 373 Q-65 394 -108 404 Q0 560 108 404 Q65 394 61 373 L57 296Z',p.skin);
  path('M-58 320 L-60 370 Q-10 410 59 341 L56 296Z',p.shade);
  for(const x of [-117,117])oval(x,235,18,37,p.skin);
  path('M-117 173 Q-119 68 0 62 Q119 68 117 173 L110 256 Q96 320 30 351 Q0 365 -30 351 Q-96 320 -110 256Z',p.skin);
  path(id==='narrow'?'M-119 178 Q0 162 65 80 L119 166 Q108 32 0 43 Q-126 37 -119 178Z':
    'M-119 175 Q-90 82 -48 96 Q61 130 119 165 Q111 40 0 44 Q-112 43 -119 175Z',p.hair);
  for(const side of [-1,1]){
    g.save();g.scale(side,1);
    path('M22 185 Q53 160 89 184 Q53 174 22 191Z',p.hair);
    path('M28 210 Q52 191 77 209 Q54 222 28 210Z','#fff7e9');
    oval(52,208,9,9,p.hair);
    oval(49,205,2,2,'white');
    path('M26 212 Q49 186 81 206 Q56 197 26 212Z',p.hair);
    oval(73,247,21,10,'#bd48332b');
    g.restore();
  }
  path('M0 214 L-12 258 Q0 266 13 257 L-4 255Z',p.shade);
  path('M-34 289 Q-15 281 0 285 Q15 281 34 289 Q0 320 -34 289Z','#903d42');
  path('M-28 290 Q2 295 28 290 Q0 300 -28 290Z','#ffceb0');
  g.restore();
}

function sample(g,kind){
  g.lineWidth=0.026;
  g.strokeStyle='#efbf58';
  g.fillStyle='#155c51';
  if(kind==='glasses'){
    g.strokeStyle='#202c36';
    g.fillStyle='#a9f0fa33';
    for(const x of [-0.24,0.24]){
      g.beginPath();g.roundRect(x-0.207,-0.14,0.414,0.28,0.105);g.fill();g.stroke();
    }
    g.stroke(new Path2D('M-.04 -.03 Q0 -.06 .04 -.03 M-.5 -.07 L-.445 -.05 M.5 -.07 L.445 -.05'));
  }else if(kind==='earrings'){
    g.lineWidth=0.09;
    g.beginPath();g.arc(0,0,0.14,0,Math.PI*2);g.fill();g.stroke();
    g.beginPath();g.ellipse(0,0.95,0.43,0.74,0,0,Math.PI*2);g.stroke();
  }else{
    g.stroke(new Path2D('M-.5 0 Q0 .99 .5 0'));
    g.beginPath();g.arc(0,0.57,0.08,0,Math.PI*2);g.fill();g.stroke();
  }
}

async function cutout(preview,white){
  if(!/^data:image\/(webp|png);base64,/.test(preview))throw Error('Use a local Studio preview.');
  const image=new Image();
  image.src=preview;
  await image.decode();
  const w=image.naturalWidth,h=image.naturalHeight;
  if(Math.max(w,h)>720)throw Error('Preview too large.');
  const canvas=document.createElement('canvas');
  canvas.width=w;
  canvas.height=h;
  const ctx=canvas.getContext('2d');
  ctx.drawImage(image,0,0);
  const pixels=ctx.getImageData(0,0,w,h),data=pixels.data;
  let left=w,top=h,right=-1,bottom=-1;
  for(let i=0;i<data.length;i+=4){
    if(white&&Math.min(data[i],data[i+1],data[i+2])>=238)data[i+3]=0;
    if(data[i+3]<32)continue;
    const x=i/4%w,y=Math.floor(i/4/w);
    left=Math.min(left,x);right=Math.max(right,x);
    top=Math.min(top,y);bottom=Math.max(bottom,y);
  }
  if(right<=left||bottom<=top)throw Error('No visible product. Check the background option or choose another photo.');
  ctx.putImageData(pixels,0,0);
  return {canvas,left,top,w:right-left+1,h:bottom-top+1};
}

export function setupTryOn(getPhotos){
  const $=id=>document.getElementById(id);
  const dialog=$('fitting'),g=$('portrait').getContext('2d');
  let visible=true,product=null,request=0;
  const source=$('fitPhoto');
  async function loadPhoto(){
    const token=++request;
    product=null;
    visible=true;
    const photo=getPhotos().find(item=>item.id===source.value);
    $('fitOptions').hidden=!photo;
    $('fitStatus').textContent=photo?'Preparing preview…':'';
    draw();
    if(!photo)return;
    try{
      const result=await cutout(photo.preview,$('fitWhite').checked);
      if(token!==request||!dialog.open)return;
      product=result;
      $('fitStatus').textContent='Product ready';
      draw();
    }catch{
      if(token===request&&dialog.open)$('fitStatus').textContent='No usable product. Check the background option or choose another photo.';
    }
  }
  function draw(){
    const id=$('person').value,kind=$('kind').value;
    illustrate(g,id);
    $('compareFit').textContent=visible?'Show without':'Show with';
    $('fitHelp').textContent=kind==='earrings'?'Use one earring. It appears on both ears.':'Use a front view with a transparent or plain white background.';
    $('compareFit').disabled=!!source.value&&!product;
    if(!visible||$('compareFit').disabled)return;
    const points=anchors(id,kind,{scale:+$('fitScale').value,dx:+$('fitX').value,
      dy:+$('fitY').value,rotation:+$('fitAngle').value});
    for(const p of points){
      g.save();
      g.translate(p.x,p.y);
      g.rotate(p.radians);
      g.scale(p.width,p.width);
      if(product){
        const {canvas,left,top,w,h}=product;
        const limit=kind==='earrings'?2.8:kind==='glasses'?0.65:0.95;
        const width=Math.min(1,limit*w/h),height=width*h/w;
        g.drawImage(canvas,left,top,w,h,-width/2,-height*p.pivot,width,height);
      }else sample(g,kind);
      g.restore();
    }
  }
  function reset(){
    $('fitScale').value=100;
    $('fitX').value=$('fitY').value=$('fitAngle').value=0;
    visible=true;
    draw();
  }
  $('tryOn').onclick=()=>{
    source.replaceChildren(new Option('Sample accessory',''));
    getPhotos().forEach((photo,i)=>source.add(new Option('Project photo '+(i+1),photo.id)));
    $('fitWhite').checked=false;
    $('fitOptions').hidden=true;
    $('fitStatus').textContent='';
    $('person').value='oval';
    $('kind').value='glasses';
    reset();
    dialog.showModal();
  };
  dialog.oninput=e=>{
    if(e.target!==source&&e.target!==$('fitWhite')){visible=true;draw();}
  };
  source.onchange=$('fitWhite').onchange=loadPhoto;
  $('kind').onchange=reset;
  $('fitReset').onclick=reset;
  $('fitClose').onclick=()=>dialog.close();
  $('compareFit').onclick=()=>{visible=!visible;draw();};
  dialog.onclose=()=>{
    request++;
    product=null;
    source.replaceChildren();
    g.clearRect(0,0,480,540);
  };
}
