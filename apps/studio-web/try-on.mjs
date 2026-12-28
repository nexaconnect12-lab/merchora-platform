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

export function setupTryOn(){
  const $=id=>document.getElementById(id);
  const dialog=$('fitting'),g=$('portrait').getContext('2d');
  let visible=true;
  function draw(){
    const id=$('person').value,kind=$('kind').value;
    illustrate(g,id);
    $('compareFit').textContent=visible?'Show without':'Show with';
    if(!visible)return;
    const points=anchors(id,kind,{scale:+$('fitScale').value,dx:+$('fitX').value,
      dy:+$('fitY').value,rotation:+$('fitAngle').value});
    for(const p of points){
      g.save();
      g.translate(p.x,p.y);
      g.rotate(p.radians);
      g.scale(p.width,p.width);
      sample(g,kind);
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
    $('person').value='oval';
    $('kind').value='glasses';
    reset();
    dialog.showModal();
  };
  dialog.oninput=()=>{visible=true;draw();};
  $('kind').onchange=reset;
  $('fitReset').onclick=reset;
  $('fitClose').onclick=()=>dialog.close();
  $('compareFit').onclick=()=>{visible=!visible;draw();};
  dialog.onclose=()=>g.clearRect(0,0,480,540);
}
