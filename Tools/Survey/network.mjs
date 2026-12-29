// Grid cells are 10 m apart. Never assume the game will steer around an obstruction.
export function network(s,side,sites={}) {
 const {center:[cx,cz],surface,kinds,bounds}=s
 const N=401,S=N*N,point=i=>[cx+10*(i%N-200),cz+10*(Math.floor(i/N)-200)]
 if(s.step!==10||surface.length!==N||surface.some(r=>r.length!==802))throw Error("Unexpected grid")
 const h=new Float64Array(S),road=new Uint8Array(S),bad=new Uint8Array(S),pad=new Uint8Array(S)
 for(let i=0;i<S;i++){
  let r=surface[Math.floor(i/N)],j=2*(i%N)
  h[i]=r[j]/10
  let kind=kinds[r[j+1]]
  road[i]=+(kind==='asphalt')
  if(!(h[i]>=1)||!['grass','dirt','asphalt'].includes(kind))bad[i]=pad[i]=1
 }
 function block(arr,[x,z,X,Z],r){
  let l=Math.max(0,200+Math.ceil((x-r-cx)/10)),u=Math.min(400,200+Math.floor((X+r-cx)/10))
  if(l>u)return
  for(let y=Math.max(0,200+Math.ceil((z-r-cz)/10));y<=Math.min(400,200+Math.floor((Z+r-cz)/10));y++)arr.fill(1,y*N+l,y*N+u+1)
 }
 for(let b of bounds){block(bad,b,12);block(pad,b,30)}
 for(let {at:[x,z]} of Object.values(sites)){block(bad,[x,z,x,z],42);block(pad,[x,z,x,z],85)}
 const dir={east:1,west:-1,south:N,north:-N}[side]
 if(!dir)throw Error('Missing friendly direction')
 const cross=Math.abs(dir)===1?N:1,mid=200*N+200
 const index=(x,z)=>mid+x*cross/10+z*dir/10
 for(let i=0;i<S;i++){
  if(i%N<4||i%N>396||i<4*N||i>=397*N){bad[i]=pad[i]=1;continue}
  for(let d of [1,-1,N,-N]){
   if(Math.abs(h[i]-h[i+d])>1.5||h[i+d]<1)bad[i]=1
   if(Math.abs(h[i]-h[i+3*d])>4||h[i+3*d]<1)pad[i]=1
  }
 }
 const safe=i=>!bad[i]&&!pad[i]
 const tracks=[]
 for(let x=-1200;x<=1200;x+=20)for(let z=-300;z<=550;z+=50){
  let at=index(x,z)
  if(!safe(at))continue
  for(let drift of [0,-1,1]){
   let paved=0
   for(let j=0;j<=120;j++){
    let k=at+j*(dir+cross*drift)
    if(bad[k]||drift&&(bad[k+dir]||bad[k+cross*drift])||Math.abs(x+drift*j*10)>1750)break
    paved+=road[k]
    if(j>=50&&j%10===0&&safe(k)){
     let length=Math.round(10*j*Math.hypot(1,drift))
     if(length>1250)break
     tracks.push({from:point(k),at:point(at),length,paved:Math.round(100*paved/(j+1)),score:length+500*paved/(j+1)-Math.abs(x)*.48-Math.abs(z)*.6})
    }
   }
  }
 }
 const corridors=[]
 for(let t of tracks.sort((a,b)=>b.score-a.score)){
  if(corridors.some(p=>[0,1].some(j=>Math.abs(p[j?'at':'from'][side==='east'||side==='west'?1:0]-t[j?'at':'from'][side==='east'||side==='west'?1:0])<240)))continue
  delete t.score;corridors.push(t)
  if(corridors.length===3)break
 }
 // One reverse breadth-first tree from the release area. Use only contiguous
 // cells and forbid diagonal cuts across a blocked corner.
 const prev=new Int32Array(S).fill(-1),q=new Int32Array(S)
 let head=0,tail=0
 function nearest(x,z,ok,range){
  for(let r=0;r<=range;r+=10)for(let dx=-r;dx<=r;dx+=10)for(let dz=-r;dz<=r;dz+=10){
   if(Math.max(Math.abs(dx),Math.abs(dz))!==r)continue
   let i=index(x+dx,z+dz)
   if(ok(i))return i
  }
  return -1
 }
 for(let x of [0,-300,300,-600,600,-900,900,-1200,1200]){
  let dest=nearest(x,0,safe,250)
  if(dest>=0&&prev[dest]<0){prev[dest]=dest;q[tail++]=dest}
 }
 while(head<tail){
  let i=q[head++]
  for(let [u,v] of [[1,0],[-1,0],[0,N],[0,-N],[1,N],[1,-N],[-1,N],[-1,-N]]){
   let k=i+u+v
   if(prev[k]>=0||bad[k]||bad[i+u]||bad[i+v]||Math.abs(h[i]-h[k])>1.5)continue
   prev[k]=i;q[tail++]=k
  }
 }
 function path(i){
  let nodes=[],metres=0,last=0
  while(i!==prev[i]){
   let step=prev[i]-i
   if(step!==last)nodes.push(point(i))
   last=step;metres+=Math.abs(step)===1||Math.abs(step)===N?10:Math.SQRT2*10
   i=prev[i]
  }
  nodes.push(point(i))
  return {points:nodes,metres:Math.round(metres)}
 }
 const lines=[]
 const connected=i=>{
  if(!safe(i)||prev[i]<0)return false
  const [x,z]=point(i)
  return !corridors.some(({from:[a,b],at:[u,v]})=>{
   const t=Math.max(0,Math.min(1,((x-a)*(u-a)+(z-b)*(v-b))/((u-a)**2+(v-b)**2)))
   return Math.hypot(x-a-t*(u-a),z-b-t*(v-b))<80
  })
 }
 for(let z of [700,1250,1650]){
  for(let x of [0,400,-400,800,-800,1200,-1200]){
   let post=nearest(x,z,connected,160)
   if(post<0)continue
   let left=nearest(x-240,z,connected,80)
   let right=nearest(x+240,z,connected,80)
   if(left<0||right<0)continue
   const supply=path(post)
   let positions=[post,left,right].map(point).concat([supply.points.at(-1)])
   if(positions.some(([a,b],j)=>positions.slice(j+1).some(([c,d])=>Math.hypot(a-c,b-d)<130)))continue
   if(supply.metres<400||supply.metres>2.5*z)continue
   lines.push({post:point(post),flanks:[point(left),point(right)],supply})
   break
  }
 }
 return {corridors,lines,reachable:tail}
}
