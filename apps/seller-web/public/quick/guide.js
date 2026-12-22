// Estimate lighting and edge strength on a small local sample. Never modify the file.
export function hints(img) {
  const canvas=document.createElement('canvas');
  canvas.width=canvas.height=128;
  const ctx=canvas.getContext('2d');
  ctx.drawImage(img,0,0,128,128);
  const pixels=ctx.getImageData(0,0,128,128).data;
  const light=new Float32Array(128*128);
  let sum=0,edges=0;
  for(let i=0;i<light.length;i++) {
    const k=i*4;
    sum+=light[i]=.299*pixels[k]+.587*pixels[k+1]+.114*pixels[k+2];
    if(i>=128 && i%128) edges+=Math.abs(light[i]-light[i-1])+Math.abs(light[i]-light[i-128]);
  }
  const mean=sum/light.length;
  const notes=[];
  if(mean<55) notes.push('Too dark? Add diffuse light.');
  if(mean>220) notes.push('Too bright? Reduce glare.');
  if(edges/(2*127*127)<4) notes.push('Possible blur or low detail. Check focus.');
  if(img.naturalWidth*img.naturalHeight>16000000 || Math.max(img.naturalWidth,img.naturalHeight)>8192)
    notes.push('Too large for sync.');
  return notes.join(' ') || 'Check focus and framing before saving.';
}

export function camera(active,accept,status) {
  const dialog=document.querySelector('#viewfinder');
  const video=dialog.querySelector('video');
  const shutter=dialog.querySelector('#shutter');
  let generation=0;
  function stop() {
    generation++;
    video.srcObject?.getTracks().forEach(t=>t.stop());
    video.srcObject=null;
    dialog.close();
  }
  dialog.oncancel=stop;
  dialog.querySelector('#closeCamera').onclick=stop;
  document.addEventListener('visibilitychange',()=>{if(document.hidden) stop();});
  return {stop,async start(index) {
    if(!active() || dialog.open) return;
    const current=++generation;
    shutter.disabled=true;
    dialog.showModal();
    try {
      const stream=await navigator.mediaDevices.getUserMedia({audio:false,video:{
        facingMode:{ideal:'environment'},width:{ideal:1920},height:{ideal:1080}}});
      if(!active() || current!==generation) {
        stream.getTracks().forEach(t=>t.stop());
        return;
      }
      video.srcObject=stream;
      await video.play();
      if(current!==generation) return;
      shutter.disabled=false;
      shutter.onclick=()=>{
        if(!active() || current!==generation || !video.videoWidth) return;
        const canvas=document.createElement('canvas');
        canvas.width=video.videoWidth;
        canvas.height=video.videoHeight;
        canvas.getContext('2d').drawImage(video,0,0);
        shutter.disabled=true;
        canvas.toBlob(blob=>{
          if(current!==generation) return;
          stop();
          if(active() && blob) void accept([blob],index);
          else if(active()) status('Capture failed. Try again.');
        },'image/jpeg',.94);
      };
    } catch {
      if(current===generation) {
        stop();
        status('Camera unavailable. Use Take photo or Choose photos.');
      }
    }
  }};
}
