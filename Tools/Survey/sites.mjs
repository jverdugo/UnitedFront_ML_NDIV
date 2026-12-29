export function findSites(s,side){
 const {zone,center:[cx,cz],surface,kinds,bounds}=s
 const xy=(x,z)=>side==='east'?[cx-z,cz+x]:side==='west'?[cx+z,cz-x]:side==='north'?[cx-x,cz+z]:[cx+x,cz-z]
 const occupied=bounds.filter(([x,z,X,Z])=>X>cx-2100&&x<cx+2100&&Z>cz-2100&&z<cz+2100)
 const index=new Map()
 for(const box of occupied){
  for(let i=Math.floor(box[0]/100);i<=Math.floor(box[2]/100);i++)
  for(let j=Math.floor(box[1]/100);j<=Math.floor(box[3]/100);j++){
   let key=i*10000+j;if(!index.has(key))index.set(key,[]);index.get(key).push(box)
  }
 }
 function height(x,z){let i=Math.round((x-cx)/10)+200,j=Math.round((z-cz)/10)+200
  return i>=0&&i<=400&&j>=0&&j<=400?surface[j][2*i]/10:NaN}
 function clear(x,z,r){
  if(!Number.isFinite(height(x,z))||height(x,z)<1)return false
  for(let i=Math.floor((x-r)/100);i<=Math.floor((x+r)/100);i++)
  for(let j=Math.floor((z-r)/100);j<=Math.floor((z+r)/100);j++){
   for(const [l,t,h,b] of index.get(i*10000+j)||[])if(x+r>=l&&x-r<=h&&z+r>=t&&z-r<=b)return false
  }
  for(let dx of [-r,0,r])for(let dz of [-r,0,r]){
   let y=height(x+dx,z+dz)
   if(!(y>=1&&Math.abs(y-height(x,z))<=Math.max(1,r*.13)))return false
  }
  return true
 }

 const used=[],sites={},warnings=[]
 const dist=(a,b)=>Math.hypot(a[0]-b[0],a[1]-b[1])
 for(let [key,x,z,r] of [['front',0,180,22],['rear',0,-1250,22],['relay',-620,-100,18],['armor',-180,zone==='seawall'?190:45,28],['guns',120,-450,22],['support',-185,-105,28],['garrison',210,180,14],['scout',760,-100,14],['cluster',1050,600,18]]){
  const target=xy(x,z)
  let best=null,score=Infinity
  for(let radius of [r]){
   for(let i=-55;i<=55;i++)for(let j=-55;j<=55;j++){
    let p=[target[0]+10*i,target[1]+10*j],cost=Math.hypot(i,j)*10
    if(cost>=score||cost>550||used.some(a=>dist(a,p)<95)||!clear(...p,radius))continue
    best={at:p,clearance:radius,height:height(...p)};score=cost
   }
   if(best)break
  }
  if(best){used.push(best.at);sites[key]=best}
  else warnings.push(key)
 }

 return {sites,warnings}
}
