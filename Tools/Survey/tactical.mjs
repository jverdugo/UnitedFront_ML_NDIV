// Offline only. A traversable sample is a hypothesis, never a movement probe.
const dist=([x,z],[u,v])=>Math.hypot(x-u,z-v)
const land=new Set(['grass','dirt','asphalt'])
const azimuth=([x,z],[u,v])=>(Math.round(Math.atan2(u-x,z-v)*180/Math.PI)+360)%360

function grid(s,wide){
 const rows=wide?s.wide:s.surface,n=wide?481:401,d=wide?50:10
 if((wide?s.wide_step:s.step)!==d||rows?.length!==n||rows.some(r=>r.length!==2*n))throw Error('Unexpected terrain resolution')
 const [cx,cz]=wide?[0,0]:s.center,m=(n-1)/2,N=n*n
 const height=new Float64Array(N),blocked=new Uint8Array(N),top=new Float64Array(N),build=new Uint16Array(N),trees=new Uint16Array(N),road=new Uint8Array(N)
 const point=i=>[cx+(i%n-m)*d,cz+(Math.floor(i/n)-m)*d]
 function cell([x,z]){
  let a=Math.round((x-cx)/d)+m,b=Math.round((z-cz)/d)+m
  return a<0||b<0||a>=n||b>=n?-1:b*n+a
 }
 for(let i=0;i<N;i++){
  const row=rows[Math.floor(i/n)],j=i%n*2,h=row[j]/10,k=s.kinds[row[j+1]]
  if(!Number.isFinite(h)||typeof k!=='string')throw Error('Invalid sample')
  height[i]=top[i]=h
  blocked[i]=+(h<1||!land.has(k)||i%n===0||i%n===n-1||i<n||i>=N-n)
  road[i]=+(k==='asphalt')
 }
 for(const [x,z,u,v,kind,y] of s.bounds){
  let i=cell([(x+u)/2,(z+v)/2])
  if(i>=0){if(kind===1)build[i]++;else if(kind===0)trees[i]++}
  const r=wide?d/2:14
  let l=Math.max(0,Math.ceil((x-r-cx)/d)+m),right=Math.min(n-1,Math.floor((u+r-cx)/d)+m)
  for(let b=Math.max(0,Math.ceil((z-r-cz)/d)+m);b<=Math.min(n-1,Math.floor((v+r-cz)/d)+m);b++)
   for(let a=l;a<=right;a++){
    let j=b*n+a
    if(!wide||kind===1||kind===2)blocked[j]=1
    top[j]=Math.max(top[j],y??height[j])
   }
 }
 for(const [x,z,u,v] of s.lanes){
  const count=Math.max(1,Math.ceil(Math.hypot(u-x,v-z)/d*2))
  for(let t=0;t<=count;t++){
   let i=cell([x+(u-x)*t/count,z+(v-z)*t/count])
   if(i>=0)road[i]=1
  }
 }
 const slope=new Float64Array(N)
 for(let i=n+1;i<N-n-1;i++){
  for(let k of [i-1,i+1,i-n,i+n])slope[i]=Math.max(slope[i],Math.abs(height[i]-height[k])/d)
  if(slope[i]>(wide ? .25 : .18))blocked[i]=1
 }
 // Manhattan distance to the nearest excluded sample, for relative widths.
 const width=Uint16Array.from(blocked,v=>v?0:n)
 for(let i=n;i<N;i++)width[i]=Math.min(width[i],width[i-1]+1,width[i-n]+1)
 for(let i=N-n-1;i>=0;i--)width[i]=Math.min(width[i],width[i+1]+1,width[i+n]+1)
 function ray(a,b){
  const start=cell(a),end=cell(b)
  if(start<0||end<0)return null
  let visible=true,clear=true,bottleneck=Infinity,grade=0
  const steps=Math.max(1,Math.ceil(dist(a,b)*2/d))
  let prev=start
  for(let t=0;t<=steps;t++){
   const f=t/steps,i=cell([a[0]+f*(b[0]-a[0]),a[1]+f*(b[1]-a[1])])
   if(blocked[i])clear=false
   if(i%n!==prev%n&&Math.floor(i/n)!==Math.floor(prev/n)){
    if(blocked[prev+i%n-prev%n]||blocked[i+prev%n-i%n])clear=false
   }
   if(i!==start&&i!==end&&top[i]>height[start]*(1-f)+height[end]*f+8)visible=false
   grade=Math.max(grade,slope[i])
   bottleneck=Math.min(bottleneck,width[i]*d)
   prev=i
  }
  return {visible,clear,bottleneck,grade:Math.ceil(100*grade)}
 }
 function describe(at){
  const i=cell(at)
  if(i<0)throw Error('Outside survey')
  let buildings=0,cover=0,paving=0,low=Infinity,high=-Infinity,count=0,open=0
  const r=Math.floor(300/d)
  for(let a=-r;a<=r;a++)for(let b=-r;b<=r;b++){
   if(a*a+b*b>r*r||i%n+a<0||i%n+a>=n)continue
   let j=i+a+b*n
   if(j<0||j>=N)continue
   buildings+=build[j];cover+=trees[j];paving+=road[j];count++;open+=!blocked[j]
   low=Math.min(low,height[j]);high=Math.max(high,height[j])
  }
  const relief=Math.round(high-low)
  const type=buildings>=6?'settlement':cover>=35?'cover':height[i]-low>=18?'ridge':
   high-height[i]>=18?'valley':paving>=3?'road':open/count>=.8?'open':'broken'
  return {type,height:Math.round(height[i]),grade:Math.ceil(100*slope[i]),relief,buildings,cover,road:paving>=3,open:Math.round(100*open/count)}
 }
 return {cell,point,n,N,d,blocked,width,ray,describe,road}
}

// Route reserve herds through the local grid, never smooth across excluded cells.
export function corridors(s,side){
 const {cell,point,n,N,d,blocked,width,ray,road}=grid(s,false)
 const [dx,dz]=({east:[1,0],west:[-1,0],north:[0,-1],south:[0,1]})[side]??[]
 if(dx===undefined)return []
 const center=cell(s.center),prev=new Int32Array(N).fill(-1),queue=new Int32Array(N)
 let tail=0
 for(let i=0;i<N;i++)if(width[i]>=2&&dist(point(i),s.center)<=140){prev[i]=i;queue[tail++]=i}
 for(let head=0;head<tail;head++){
  const i=queue[head]
  for(const k of [i+1,i-1,i+n,i-n])if(prev[k]<0&&!blocked[k]){prev[k]=i;queue[tail++]=k}
 }
 const result=[]
 for(const lateral of [-1300,0,1300]){
  const preferred=center+Math.round((lateral*dz-1400*dx)/d)+n*Math.round((lateral*dx-1400*dz)/d)
  let candidates=[]
  for(let i=0;i<N;i++)if(prev[i]>=0&&width[i]>=5&&dist(point(i),point(preferred))<680&&dist(point(i),s.center)>1050)candidates.push(i)
  candidates.sort((a,b)=>dist(point(a),point(preferred))-dist(point(b),point(preferred)))
  for(const from of candidates.slice(0,60)){
   let trace=[from]
   while(prev[trace.at(-1)]!==trace.at(-1))trace.push(prev[trace.at(-1)])
   const route=[]
   let i=0,metres=0,narrow=Infinity,paved=0
   while(i<trace.length-1&&route.length<8){
    let j=trace.length-1,a=point(trace[i])
    while(j>i&&!ray(a,point(trace[j])).clear)j--
    if(j===i)break
    const b=point(trace[j]),segment=ray(a,b)
    metres+=dist(a,b);narrow=Math.min(narrow,segment.bottleneck)
    for(let t=0;t<1;t+=10/dist(a,b))paved+=road[cell([a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t])]
    route.push(b);i=j
   }
   if(i!==trace.length-1||metres>2900)continue
   const at=point(from)
   result.push({at,route,metres:Math.round(metres),seconds:Math.ceil(metres/10),bearing:azimuth(s.center,at),narrow,paved:Math.min(100,Math.round(paved*1000/metres)),clearance:width[from]*d})
   break
  }
 }
 return result
}

// Join adjoining road endpoints on a 10 m lattice. These are road hints,
// never proof that a four-tank formation or a convoy can follow a bend.
export function roads(lanes){
 const nodes=new Map()
 const key=(x,z)=>[Math.round(x/10)*10,Math.round(z/10)*10].join(',')
 function link(a,b){
  if(!nodes.has(a))nodes.set(a,new Set())
  nodes.get(a).add(b)
 }
 for(const [x,z,u,v] of lanes){
  const a=key(x,z),b=key(u,v)
  if(a!==b){link(a,b);link(b,a)}
 }
 const seen=new Set(),parts=[]
 for(const start of nodes.keys()){
  if(seen.has(start))continue
  const q=[start],junctions=[]
  let metres=0
  seen.add(start)
  for(let j=0;j<q.length;j++){
   const a=q[j],point=a.split(',').map(Number)
   if(nodes.get(a).size>=3)junctions.push(point)
   for(const b of nodes.get(a)){
    if(a<b)metres+=dist(point,b.split(',').map(Number))
    if(!seen.has(b)){q.push(b);seen.add(b)}
   }
  }
  parts.push({metres:Math.round(metres),junctions:junctions.length,sites:junctions.slice(0,6)})
 }
 return parts.sort((a,b)=>b.metres-a.metres).slice(0,5)
}

export function tactical(s,chart,side){
 const wide=grid(s,true)
 const pads=new Set(s.pads.map(p=>String(p)))
 const sectors=chart.axes.map(a=>{
  const legs=[a.start,a.screen,a.ridge,a.gate]
  const sight=wide.ray(a.ridge,a.screen)
  const usable=legs.every(p=>pads.has(String(p))&&!s.bounds.some(([l,t,r,b])=>p[0]+135>=l&&p[0]-135<=r&&p[1]+45>=t&&p[1]-45<=b))
  return {usable,start:a.start,gate:a.gate,screen:a.screen,ridge:a.ridge,
   bearing:azimuth(s.center,a.gate),metres:Math.round(legs.slice(1).reduce((sum,b,i)=>sum+dist(legs[i],b),0)),
   view:sight.visible,terrain:wide.describe(a.ridge),screenGround:wide.describe(a.screen),landing:wide.describe(a.start),
   spawn:wide.describe(a.gate),clear:sight.clear}
 })
 const targets=[...chart.axes.flatMap(a=>[a.screen,a.ridge,a.gate]),...Object.values(chart.sites).map(p=>p.at),...(chart.lines??[]).map(l=>l.supply.points.at(-1))]
 const paths=[],seen=new Set()
 for(const a of chart.axes)for(const from of [a.gate,a.ridge,a.screen]){
  for(const to of targets){
   const id=from.join()+':'+to.join()
   if(seen.has(id))continue
   seen.add(id)
   const length=dist(from,to)
   if(length<950||length>6500)continue
   const r=wide.ray(from,to)
   if(r?.clear)paths.push({from,to,metres:Math.round(length),...r})
  }
 }
 // Only the curated chart supplies this fallback. Require a common dominant
 // friendly direction on every screened axis, or omit the reserve approach.
 const inferred=!side&&sectors.length>=2&&sectors.every(a=>a.usable&&
   a.start[1]-a.gate[1]>=Math.max(3000,Math.abs(a.start[0]-a.gate[0])))?'south':null
 return {center:s.center,side:side??inferred,orientation:side?'sheet':inferred?'axes':'unknown',
  sectors,paths,corridors:corridors(s,side??inferred),roads:roads(s.lanes)}
}
