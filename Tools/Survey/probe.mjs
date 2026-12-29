export function probe(op,corridors,seed=82000078){
 const add={},events=[]
 for(const [i,c] of corridors.entries()){
  const name='lane'+i,type=i===2?'truck':'mbt'
  const face={east:270,north:180,south:0,west:90}[op.front.safe_side]
  add[name]={kind:'ally',type,count:type==='truck'?1:4,face,orders:'hold',from:c.from,at:c.at,reserve:true}
  let prev='release'+i
  events.push({id:prev,when:{t:2+i},do:[['ally_spawn','op_'+name]]})
  for(const [label,t] of [['depart',0],['mid',.5],['arrive',1]]){
   let at=c.from.map((v,j)=>Math.round(v+(c.at[j]-v)*t)),id=label+i
   events.push({id,after:[prev],when:{enter:{who:'ally:op_'+name,at,r:t===.5?85:45}},do:[['say','cp_op_hold_line']]})
   prev=id
  }
 }
 events.push({id:'done',after:corridors.map((_,i)=>'arrive'+i),when:{t:1},do:[['win']]})
 return {format:'ndiv.variant.1',title:'UF route survey '+op.zone,base:op.base,zone:op.zone,grade:op.grade,seed,changes:{place:{add},events}}
}
