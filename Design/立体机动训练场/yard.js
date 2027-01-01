// Map pixels are also simulation units. A tile measures 16 px.
const $=id=>document.getElementById(id), canvas=$('field'), ctx=canvas.getContext('2d');
ctx.imageSmoothingEnabled=false;
const decks=[
  {name:'北台', lesson:'双索起飞', x:240,y:110,z:16,span:46},
  {name:'东台', lesson:'斜向转场', x:363,y:189,z:24,span:41},
  {name:'西台', lesson:'长距跨越', x:117,y:189,z:24,span:41}
];
const anchors=decks.flatMap((d,id)=>[-1,1].map(s=>({id,x:d.x+d.span*s,y:d.y,z:d.z+45})));
const images={},land=document.createElement('canvas');
land.width=480;land.height=288;
let c=ctx,seed=279;
const round=Math.round, rand=n=>Math.floor(((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296)*n);
function box(x,y,w,h,color){c.fillStyle=color;c.fillRect(round(x),round(y),w,h)}
function oval(x,y,w,h,color){
  for(let j=-h;j<=h;j++){let r=round(w*Math.sqrt(1-(j/(h+.3))**2));box(x-r,y+j,2*r+1,1,color)}
}
function line(x,y,u,v,col,r=1){
  let n=Math.max(1,Math.ceil(Math.max(Math.abs(u-x),Math.abs(v-y))));
  for(let i=0;i<=n;i++)box(x+(u-x)*i/n,y+(v-y)*i/n,r,r,col);
}
function img(name,x,y,index=0,w=images[name].width,h=images[name].height){
  c.drawImage(images[name],index*w,0,w,h,round(x),round(y),w,h)
}
function tree(x,y){img('Trees',x-32,y-78,rand(7)<2?1:0,64,80)}
const dark='#452533', shadow='#243f3466';
function fieldArt(){
  c=land.getContext('2d');c.imageSmoothingEnabled=false;
  const dots=[[240,282,240,96],[240,227,120,185],[240,227,360,185],[116,190,240,107],[364,190,240,107]];
  function dist(x,y,[a,b,u,v]){
    let t=Math.max(0,Math.min(1,((x-a)*(u-a)+(y-b)*(v-b))/((u-a)**2+(v-b)**2)));
    return Math.hypot(x-a-(u-a)*t,y-b-(v-b)*t)
  }
  for(let y=0;y<288;y+=2)for(let x=0;x<480;x+=2){
    let d=Math.min(...dots.map(path=>dist(x,y,path)))-Math.sin(x*.1+y*.15)*2-rand(5);
    let f=Math.sin(x/16)*Math.cos(y/12)+Math.sin(x/5+y/17)*.35;
    let col=d<14?['#df9d52','#efb767','#f3be70'][rand(11)<2?0:f>0?2:1]:
      d<17?'#d4ae51':f>.54?'#abcd52':f<-.7?'#74aa42':'#95bf49';
    box(x,y,2,2,col);
    if(d>19&&rand(40)==0){box(x,y,2,1,'#659939');box(x+1,y-2,1,2,'#c2dc61')}
    if(d<13&&rand(22)==0)box(x,y,2,1,'#ffe195')
  }
  for(let i=0;i<120;i++){
    let x=rand(480),y=rand(288);
    if(dots.every(p=>dist(x,y,p)>32))img('Meadow',x-8,y-8,rand(3),16,16)
  }
  for(let row=0;row<2;row++)for(let x=-12;x<520;x+=32)tree(x+rand(12),18+row*26+rand(7));
  for(let x=11;x<460;x+=32)img('Fence',x,42);
  for(let x=50;x<450;x+=96)img('Pennant',x,21);
  for(let y=85;y<330;y+=30){tree(9+rand(12),y);tree(460+rand(15),y)}
  img('Tent',15,37);img('Crate',47,95);img('Bedrolls',92,99,0,32,16);
  img('Tent',340,34);img('Crate',418,95);img('Bedrolls',355,98,1,32,16);
  for(let x of [14,53,92,130,169,312,354,398,440,478])tree(x,310+rand(22));
  for(let x=43;x<=405;x+=32)if(x<205||x>260)img('Fence',x,240);
  for(let x of [206,269])img('Pennant',x,220);
  for(let x of [26,415])img('Boulder',x,206);
  for(let y of [214,220]){line(234,y,240,y-3,'#ffefb0',2);line(240,y-3,246,y,'#ffefb0',2)}
  for(let d of decks)oval(d.x+3,d.y+4,39,13,shadow);
  for(let a of anchors)oval(a.x,a.y,12,4,shadow);
  c=ctx;
}
function beam(x,y,w,h){
  box(x,y,w,h,dark);box(x+1,y+1,w-2,h-2,'#90402a');
  box(x+1,y+1,w-3,h-3,'#bd6836');box(x+1,y+1,w>h?w-3:2,w>h?2:h-3,'#f3af58')
}
function tower(a,active,lit,time){
  let {x,y,z}=a,t=y-z;
  for(let s of [-1,1]){
    line(x+s*7-2,y-5,x+s*2-2,t+4,dark,5);
    line(x+s*7-1,y-5,x+s*2-1,t+4,'#b46531',3);
    for(let j=7;j<z-12;j+=17){
      line(x+s*5-1,t+j,x-s*6-1,t+j+16,dark,3);
      line(x+s*5,t+j,x-s*6,t+j+16,'#ed9851',1);
    }
    beam(x+s*7-4,y-8,9,8)
  }
  for(let j=4;j<z-8;j+=18)beam(x-9,t+j,19,4);
  beam(x-8,t-7,17,14);
  let color=lit?'#b7ffff':active?'#ffdb54':'#c58444';
  oval(x,t,6,6,dark);oval(x,t,5,5,color);oval(x,t,3,3,dark);box(x-1,t-1,3,3,lit?'#58e5ff':'#845035');
  if(active||lit){
    const r=9+round(Math.sin(time*5)*1.5);
    for(let i of [-1,1])for(let j of [-1,1]){
      line(x+i*r,t+j*r,x+i*(r-4),t+j*r,color);
      line(x+i*r,t+j*r,x+i*r,t+j*(r-4),color);
    }
  }
}
const numbers=['010110010010111','111001111100111','111001111001111','001011110100000'];
function platform(d,i,active,done,time){
  let {x,y,z}=d,t=y-z;
  const col=done?'#66e5b4':active?'#ffdf61':'#d4ae7a';
  for(let s of [-1,1])beam(x+s*24-3,t+1,7,z+6);
  beam(x-30,t+6,61,7);
  for(let j=-3;j<=2;j++){
    let w=27+Math.floor((j+3)/2);
    beam(x-w,t+j*4,2*w+1,5);
    for(let k=-1;k<=1;k++)box(x+((j*7)%5)+k*15,t+j*4+2,3,1,'#a75730')
  }
  for(let s of [-1,1]){
    for(let j of [-1,1]){
      line(x+s*23,t+j*8,x+s*17,t+j*8,col,2);
      line(x+s*23,t+j*8,x+s*23,t+j*4,col,2)
    }
  }
  oval(x,t,9,7,dark);oval(x,t,8,6,done?'#207055':active?'#9d3621':'#75492f');
  numbers[done?3:i].split('').forEach((v,k)=>{if(v==='1')box(x-2+k%3*2,t-5+Math.floor(k/3)*2,2,2,col)});
  if(active){
    let u=t-23+round(Math.sin(time*4)*2);
    for(let j=0;j<6;j++)box(x-6+j,u+j,13-2*j,2,dark);
    for(let j=0;j<5;j++)box(x-5+j,u+j,11-2*j,1,'#ffeb79')
  }
}
const sprite=[
'      hhhhh     ',
'    hhaaabbhh   ',
'   haaaaabbbbh  ',
'   haababbbcbh  ',
'  hbbbbbbbccch  ',
'  hbbcbbccccch  ',
'  hccccccccchh  ',
'   hccchcccch   ',
'    hhhhhhhh    ',
'   hggggggggh   ',
'  hgfffffffggh  ',
'  hggfgffggggh  ',
'  hgfgffgggfgh  ',
' hmhgggggggghmh ',
' hshhgghhgghhsh ',
' hshwwhhhhwwhsh ',
' hshhwhhhhwhhsh ',
' hmhbbwhhwbbhmh ',
' hhhbbbhhbbbhhh ',
'    hhhh hhhh   '];
const ink={h:'#211829',a:'#f4a965',b:'#a45c3b',c:'#673239',g:'#16473f',f:'#41956a',s:'#bfd7d2',m:'#5f7180',w:'#ffe1b9'};
function pilot(p,time){
  let x=round(p.x),y=round(p.y-p.z),flying=p.z>1,run=Math.hypot(p.vx,p.vy)>12;
  const lean=Math.max(-4,Math.min(4,p.vx/35));
  if(p.burn)for(let s of [-1,1])for(let k=1;k<12;k++){
    let j=k+((time*45)%4);
    box(x+s*(6+j*.5)-j*p.vx/130,y-6+j*(1-p.vy/130),2,3,k<5?'#ffffde':'#d6f6f4a0')
  }
  sprite.forEach((row,j)=>row.split('').forEach((v,i)=>{
    if(v===' ')return;
    const step=j>=16&&run?(flying?(i<8?-1:1):round(Math.sin(time*15)*(i<8?1:-1))):0;
    box(x-8+i+lean*(10-j)/10+step,y-20+j+(j>15?step:0),1,1,ink[v])
  }))
}
function render(p,ropes,stage,time,pointer){
  c.drawImage(land,0,0);
  const floor=decks.find(d=>onDeck(d,p)&&p.z>=d.z);
  function drawShadow(){oval(p.x,p.y-(floor?floor.z:0),8,3,'#35223b75')}
  if(!floor)drawShadow();
  decks.forEach((d,i)=>platform(d,i,i===stage,i<stage,time));
  if(floor)drawShadow();
  anchors.forEach(a=>tower(a,a.id===stage||a===pointer,ropes.includes(a),time));
  if(!p.ground){
    const q=landing(p),hit=q.z>0&&decks[stage]&&onDeck(decks[stage],q);
    const tint=hit?'#69fff2':'#fff4b7';
    for(let i=0;i<12;i++){
      const angle=i*Math.PI/6+time*.85;
      let x=q.x+Math.cos(angle)*10,y=q.y-q.z+Math.sin(angle)*6;
      box(x-1,y-1,3,3,'#453235');box(x,y,2,1,tint);
    }
  }
  ropes.forEach((a,i)=>{
    if(!a)return;
    const x=p.x+(i?6:-6),y=p.y-p.z-6;
    line(x,y,a.x,a.y-a.z,'#162c35',2);line(x,y,a.x,a.y-a.z,i?'#fff7cc':'#a8fafa')
  });
  pilot(p,time)
}
async function prepare(){
  await Promise.all(['Tilesheets/Trees','Tilesheets/Boulder','Tilesheets/Meadow','Buildings/Tent',
    'Decorations/Fence','Decorations/Pennant','Decorations/Crate','Decorations/Bedrolls'].map(async path=>{
      let im=new Image();im.src='../../content/Base/assets/'+path+'.png';
      images[path.split('/')[1]]=im;await im.decode()
    }));
  fieldArt()
}
