// The grid is sampled by Survey.gd. Exclude solid footprints across the whole flight.
export function axes(s,side){
 const [cx,cz]=s.center
 const dx=side==='east'?1:side==='west'?-1:0,dz=side==='north'?-1:side==='south'?1:0
 const valid=(s.pads??[]).filter(([x,z])=>Math.hypot(x-cx,z-cz)<10500&&
   !s.bounds.some(([l,t,r,b])=>x+135>=l&&x-135<=r&&z+45>=t&&z-45<=b))
 const result=[]
 for(let lateral of [-7000,-3900,-1700,1700,3900,7000]){
  let used=[]
  function choose(offset,depth,range){
   let best
   for(const p of valid){
    let x=p[0]-cx,z=p[1]-cz
    let error=Math.hypot(x-offset*dz-depth*dx,z-offset*dx-depth*dz)
    if(error>=range||used.some(q=>Math.hypot(p[0]-q[0],p[1]-q[1])<950))continue
    if(used.length===0&&(x*dx+z*dz<1500||result.some(r=>String(r.start)===String(p))))continue
    best=p;range=error
   }
   if(best)used.push(best)
   return best
  }
  const start=choose(lateral,3200,2700)
  if(!start)continue
  const screen=choose(lateral*.72,600,2300),ridge=choose(lateral*.6,-1700,2400),gate=choose(lateral*.4,-3500,2600)
  if(screen&&ridge&&gate)result.push({start,screen,ridge,gate})
 }
 return linkAxes(result)
}

// Pair the nearest distinct surveyed approach with a usable cross-front lane.
// Distances are for flight navigation, never evidence of a drivable road.
export function linkAxes(routes){
 const distance=(a,b)=>Math.hypot(a[0]-b[0],a[1]-b[1])
 return routes.map(({start,screen,ridge,gate},i)=>{
  const axis={start,screen,ridge,gate}
  let best=Infinity
  routes.forEach((other,j)=>{
   const cross=distance(screen,other.ridge)
   if(i===j||cross<950||cross>6500||distance(ridge,other.ridge)<1200||
      distance(start,other.gate)<2000||distance(gate,other.gate)<1000)return
   if(cross<best){axis.alternate=j;best=cross}
  })
  return axis
 })
}

// Exfil zones are flight waypoints. Retain surveyed flat landing pads on the
// friendly side, away from structures and the outer edge of the survey.
export function exfilPads(s,side){
 const [cx,cz]=s.center
 const valid=(s.pads??[]).filter(([x,z])=>{
  const depth=side==='east'?x-cx:side==='west'?cx-x:side==='north'?cz-z:z-cz
  return depth>=1500&&Math.max(Math.abs(x),Math.abs(z))<=11500&&Math.hypot(x-cx,z-cz)>=4500
 })
 const structures=s.bounds.filter(b=>b[4]===1||b[4]===2)
 const clear=valid.filter(([x,z])=>!structures.some(([l,t,r,b])=>x+180>=l&&x-180<=r&&z+180>=t&&z-180<=b))
 const pads=[]
 for(const p of clear.sort(([x,z],[a,b])=>Math.hypot(a-cx,b-cz)-Math.hypot(x-cx,z-cz))){
  if(pads.every(([x,z])=>Math.hypot(x-p[0],z-p[1])>=1250))pads.push(p)
 }
 return pads
}
