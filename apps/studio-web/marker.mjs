// Two contrasting squares establish translation, roll and relative scale.
export function locate({width,height,data}){
  if(data.length!==width*height*4)return null;
  const boxes=[0,1].map(()=>({left:width,right:0,top:height,bottom:0,count:0}));
  for(let i=0;i<data.length;i+=4){
    const [r,g,b]=[data[i],data[i+1],data[i+2]];
    if(data[i+3]<200||b<145||Math.abs(r-g)<95||b-Math.min(r,g)<95||Math.max(r,g)<145)continue;
    const box=boxes[r>g?0:1];
    const x=(i/4)%width,y=Math.floor(i/4/width);
    box.left=Math.min(box.left,x);
    box.right=Math.max(box.right,x);
    box.top=Math.min(box.top,y);
    box.bottom=Math.max(box.bottom,y);
    box.count++;
  }
  for(const box of boxes){
    const w=box.right-box.left+1,h=box.bottom-box.top+1;
    if(Math.min(w,h)<4||Math.max(w,h)>1.5*Math.min(w,h)||box.count<0.48*w*h||
      box.left===0||box.top===0||box.right===width-1||box.bottom===height-1)return null;
    box.x=(box.left+box.right+1)/2;
    box.y=(box.top+box.bottom+1)/2;
  }
  const [a,b]=boxes;
  const dx=b.x-a.x,dy=b.y-a.y;
  const span=Math.hypot(dx,dy);
  if(Math.max(a.count,b.count)>2*Math.min(a.count,b.count)||
    boxes.some(box=>span<3*Math.sqrt(box.count)||span>9*Math.sqrt(box.count)))return null;
  return {x:(a.x+b.x)/2/width,y:(a.y+b.y)/2/height,roll:Math.atan2(dy,dx),span:span/width};
}
