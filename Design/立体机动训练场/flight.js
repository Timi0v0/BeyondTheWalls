const dt=1/120, keys=new Set(), held=new Map(), mouseHeld=new Set();
const onDeck=(d,p)=>Math.abs(p.x-d.x)<=28&&Math.abs(p.y-d.y)<=11;
const clamp=(a,b,v)=>Math.min(b,Math.max(a,v));
const newPlayer=()=>({x:240,y:235,z:0,vx:0,vy:0,vz:0,gas:100,burn:false,ground:true});
let p=newPlayer(),ropes=[null,null],stage=0,paused=false,demo=false,elapsed=0,hover=null;
let phase=0,wait=0,backup=null,message='',until=0;
const target=()=>decks[stage];
function ready(){
  if(!target()||p.z<=target().z||!onDeck(target(),p)||Math.abs(p.vy)>22||Math.abs(p.vx)>43)return false;
  const q=landing(p);
  return Math.abs(q.x-target().x)<20&&Math.abs(q.y-target().y)<7&&q.z===target().z
}
const linked=()=>ropes.filter(Boolean).length;
function announce(s){message=s;until=elapsed+1.1}
function clear(){keys.clear();held.clear();mouseHeld.clear();ropes=[null,null];hover=null}
function reset(){
  p=newPlayer();stage=0;paused=false;demo=false;backup=null;wait=phase=until=0;clear();
}
function toggleDemo(){
  if(demo){
    ({p,stage}=backup);backup=null;demo=false;paused=false;until=0;clear()
  }else{
    backup={p,stage};clear();paused=false;demo=true;stage=0;p=newPlayer();wait=.7;phase=until=0
  }
}
function togglePause(){
  paused=!paused;
}
function autoPilot(){
  if(wait>0){wait-=dt;return}
  if(stage===decks.length){toggleDemo();return}
  if(phase===0){
    ropes=anchors.slice(stage*2,stage*2+2);phase=1
  }else if(phase===1&&ready()){phase=2;wait=.48}
  else if(phase===2){ropes=[null,null];phase=3}
  else if(phase===3&&p.ground){phase=0;wait=.6}
}
function move(){
  if(paused)return;
  elapsed+=dt;
  if(demo)autoPilot();
  const deck=integrate(p,ropes,keys);
  if(!linked()&&deck&&deck===target()){
    stage++;announce(deck.name+' 着陆成功')
  }
}
const noInput=new Set();
function landing(player){
  const q={...player};
  for(let i=0;i<240&&!q.ground;i++)integrate(q,[],noInput);
  return q
}
function integrate(p,ropes,keys){
  const n=(ropes[0]?1:0)+(ropes[1]?1:0);
  let dx=+keys.has('KeyD')-keys.has('KeyA'),dy=+keys.has('KeyS')-keys.has('KeyW');
  const norm=Math.max(1,Math.hypot(dx,dy));dx/=norm;dy/=norm;
  const brake=keys.has('ShiftLeft')||keys.has('ShiftRight');
  p.burn=!!n&&!brake&&p.gas>0&&keys.has('Space');
  if(p.burn)p.gas=Math.max(0,p.gas-32*dt);
  else if(!n&&p.ground)p.gas=Math.min(100,p.gas+38*dt);
  let ax=0,ay=0,az=-150;
  // Each cable only pulls. Radial damping leaves the tangential velocity intact.
  for(const a of ropes){
    if(!a)continue;
    const x=a.x-p.x,y=a.y-p.y,z=a.z-p.z-6;
    let len=Math.max(1,Math.hypot(x,y,z));
    let closing=(x*p.vx+y*p.vy+z*p.vz)/len;
    let f=clamp(0,530,(len-29)*13-closing*3.4);
    if(p.burn)f+=210;
    ax+=f*x/len;ay+=f*y/len;az+=f*z/len
  }
  if(n&&p.ground&&p.z<40)p.vz=Math.max(56,p.vz);
  const walking=!n&&p.ground, drag=brake?11:walking?11:n===2?3.3:n?1.25:.65;
  const force=walking?610:n?195:120;
  p.vx+=(dx*force+ax-p.vx*drag)*dt;p.vy+=(dy*force+ay-p.vy*drag)*dt;
  let max=p.burn?218:154,scale=Math.max(1,Math.hypot(p.vx,p.vy)/max);
  p.vx/=scale;p.vy/=scale;
  p.vz=clamp(-132,124,p.vz+(az-p.vz*(n?3.5:brake?5:.65))*dt);
  p.x+=p.vx*dt;p.y+=p.vy*dt;
  let prev=p.z;p.z+=p.vz*dt;
  if(p.x<52||p.x>428){p.x=clamp(52,428,p.x);p.vx=0}
  if(p.y<81||p.y>245){p.y=clamp(81,245,p.y);p.vy=0}
  const limit=Math.min(70,p.y-23);
  if(p.z>limit){p.z=limit;p.vz=Math.min(0,p.vz)}
  // A deck catches a descending player only when crossing it from above.
  const deck=decks.find(d=>onDeck(d,p)&&prev>=d.z&&p.z<=d.z);
  p.ground=!!deck||p.z<=0;
  if(p.ground){
    p.z=deck?deck.z:0;p.vz=0;
  }
  return deck
}
function text(id,value){const el=$(id);if(el.textContent!==value)el.textContent=value}
$('list').innerHTML=decks.map((d,i)=>'<li><b></b><span>'+d.name+' · '+d.lesson+'</span><i>'+d.z/16+' 格</i></li>').join('');
function hud(){
  const n=linked(),d=target(),over=ready();
  text('gas',Math.round(p.gas)+'%');$('fill').style.width=p.gas+'%';
  text('alt',(p.z/16).toFixed(1));text('link',p.burn?'喷射中':['未挂索',ropes[0]?'左索牵引':'右索牵引','双索牵引'][n]);
  text('mode',demo?'示范飞行':'基础训练');text('count',stage+' / 3');
  text('title',d?d.lesson:'训练完成');
  text('instructions',d?['从南门起飞，在正前方的 1 号木台着陆。','从北台转向右下方，落在更高的 2 号木台。','飞过整个训练场，落在最西边的 3 号木台。'][stage]:'已抵达全部木台。可以用鼠标自由挂索，或按 R 再飞一次。');
  text('hintTitle',paused?'训练暂停':over&&n?'现在松索':n===1?'单索摆荡':n?'观察落点':'动作提示');
  text('hint',paused?'按 Esc 或点继续，恢复训练。':over&&n?'松开所有按键，等待角色落到木台。':n===1?'用 W A S D 绕柱移动，也可以挂上另一根索。':n?'虚线圈预测松索后的落点。等它变成青色并出现提示，再松开双索。':d?'同时按住 Q 和 E，自动挂向'+d.name+'两侧的金色铜环。':'按住鼠标左键挂索，移动到下一个铜环再按住右键。');
  text('pause',paused?'继续':'暂停');text('demo',demo?'退出示范':'▶ 观看示范');
  text('notice',paused?'已暂停':!d?'三台着陆完成':until>elapsed?message:over&&n?(demo?'示范 · 松开双索':'松开双索，落在木台上'):demo?'示范 · '+d.name+(n?'牵引中':'准备着陆'):'');
  [...$('list').children].forEach((li,i)=>{
    li.className=i<stage?'done':i===stage?'active':'';
    li.firstChild.textContent=i<stage?'✓':i+1
  })
}
function hook(side,a){
  if(!a){announce('将鼠标对准木塔顶端的铜环');return}
  if(ropes[1-side]===a){announce('两根钢索需要不同的锚点');return}
  ropes[side]=a
}
function down(k){
  if(paused||demo)return;
  keys.add(k);
  if(k==='KeyQ'||k==='KeyE'){
    let s=+(k==='KeyE');
    hook(s,anchors[(stage%3)*2+s])
  }
}
function up(k){
  keys.delete(k);
  if(demo)return;
  if(k==='KeyQ'||k==='KeyE'){
    const s=+(k==='KeyE');
    if(!mouseHeld.has(s))ropes[s]=null
  }
}
$('demo').onclick=toggleDemo;$('pause').onclick=togglePause;$('reset').onclick=reset;
window.addEventListener('keydown',e=>{
  if(e.ctrlKey||e.altKey||e.metaKey)return;
  if(!['KeyQ','KeyE','KeyR','KeyW','KeyA','KeyS','KeyD','Space','Escape','ShiftLeft','ShiftRight'].includes(e.code))return;
  e.preventDefault();if(e.repeat)return;
  if(e.code==='Escape')togglePause();
  else if(e.code==='KeyR')reset();
  else down(e.code)
});
window.addEventListener('keyup',e=>up(e.code));
function aim(e){
  const r=canvas.getBoundingClientRect(),x=(e.clientX-r.left)*480/r.width,y=(e.clientY-r.top)*288/r.height;
  hover=anchors.find(a=>Math.hypot(x-a.x,y-(a.y-a.z))<17)
}
canvas.onpointermove=aim;canvas.onpointerleave=()=>hover=null;canvas.oncontextmenu=e=>e.preventDefault();
canvas.onmousedown=e=>{
  if(paused||demo||![0,2].includes(e.button))return;
  e.preventDefault();aim(e);
  const s=e.button/2;
  if(hover&&ropes[1-s]!==hover)mouseHeld.add(s);
  hook(s,hover)
};
window.addEventListener('mouseup',e=>{
  const s=e.button/2;
  if(!demo&&mouseHeld.delete(s)&&!keys.has(s?'KeyE':'KeyQ'))ropes[s]=null
});
for(const btn of document.querySelectorAll('[data-key]')){
  btn.onpointerdown=e=>{btn.setPointerCapture(e.pointerId);held.set(e.pointerId,btn.dataset.key);down(btn.dataset.key)};
  btn.onlostpointercapture=e=>{up(held.get(e.pointerId));held.delete(e.pointerId)}
}
window.addEventListener('blur',()=>{if(!demo)clear();if(!paused)togglePause()});
let prevTime=0,acc=0;
function frame(t){
  acc+=Math.min(.1,(t-prevTime)/1000);prevTime=t;
  while(acc>=dt){move();acc-=dt}
  render(p,ropes,stage,elapsed,hover);hud();requestAnimationFrame(frame)
}
prepare().then(()=>requestAnimationFrame(frame)).catch(()=>text('notice','场景加载失败，请保留项目目录结构。'))
