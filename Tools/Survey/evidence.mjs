export function evidence(m,r){
 if(m.base!==r.base||m.seed!==r.seed||m.zone!==r.zone||r.title!==m.title)throw Error('Mismatched result')
 return Object.values(m.changes.place.add).map(({type,count,from,at},i)=>{
  let times=['depart','mid','arrive'].map(name=>r.events.find(e=>e.id===name+i)?.at_s?.[0]??null)
  const passed=times.every(Number.isFinite)&&times[0]<times[1]&&times[1]<times[2]&&times[2]-times[0]<=180
  return {from,at,type,count,times,passed,convoyApproved:false}
 })
}
export function compile(record){
 if(!record.side||record.warnings.length||!record.operations.some(o=>['candidate','observed','stationary'].includes(o.status)))return null
 const lanes=[]
 for(const op of record.operations)if(op.status==='observed')for(const r of op.results??[]){
  if(!r.passed||r.type!=='mbt'||r.count!==4)continue
  const [start,mid,end]=r.times
  lanes.push({operation:op.base,from:r.from,at:r.at,midpoint_seconds:+(mid-start).toFixed(2),travel_seconds:+(end-start).toFixed(2)})
 }
 return {center:record.center,sites:record.sites,lines:record.lines,axes:record.axes,lanes,exfil:record.exfil}
}
