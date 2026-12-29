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
 return result
}
