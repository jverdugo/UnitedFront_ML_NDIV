// Inspect a Director --self-test checks directory. Optional output is a
// Mission Kit stress fixture only. Never install it as a campaign mission.
import fs from 'node:fs'
import assert from 'node:assert/strict'
import {localPath,child} from '../Tools/local-paths.mjs'
const dir=localPath(process.argv[2])
const charts=JSON.parse(fs.readFileSync(new URL('../Engine/terrain.json',import.meta.url)))
const files=fs.readdirSync(dir).filter(f=>/^(laser|rank|variant|route|hunt)-.*[.]json$/.test(f))
let maxGroups=0,maxEvents=0,sample,largest=0,pads
function openPads(op){
 const axes=charts[op.zone].axes
 const points=[...axes.map(a=>a.start),...axes.flatMap(a=>[a.screen,a.ridge,a.gate])]
 const used=Object.values(op.changes.place.add).map(u=>u.at)
 const free=[]
 for(const p of points){
  if(used.some(q=>Math.hypot(p[0]-q[0],p[1]-q[1])<300))continue
  used.push(p)
  free.push(p)
 }
 return free
}
for(const file of files){
 const op=JSON.parse(fs.readFileSync(child(dir,file)))
 if(op.base==='black_marrow'){
  assert.equal(op.zone,'hive_spire')
  for(const key of ['place','director','active_cap','insertion','takeover'])assert.ok(!(key in op.changes),file)
  continue
 }
 const {place:{add},events}=op.changes
 const groups=Object.values(add)
 const flights=groups.filter(g=>g.kind==='flight')
 assert.ok(groups.length<=58&&events.length<=116&&flights.length<=1,file)
 for(const [key,g] of Object.entries(add)){
  if(g.kind==='flight')assert.ok(g.count>=2&&g.count<=4&&!g.reserve,file)
  if(g.kind!=='ally')continue
  assert.ok(g.count>=1&&g.count<=12,file)
  if(g.reserve)assert.equal(events.flatMap(e=>e.do).filter(a=>a[0]==='ally_spawn'&&a[1]==='op_'+key).length,1,file)
 }
 maxGroups=Math.max(maxGroups,groups.length)
 maxEvents=Math.max(maxEvents,events.length)
 if(op._uf.rank==='S'&&op._uf.pattern&&flights.length&&add.rockets&&add.armor?.reserve&&groups.length>largest){
  const free=openPads(op)
  if(free.length<6)continue
  pads=free
  sample=op
  largest=groups.length
 }
}
assert.ok(sample,'Need a fully supported S-rank dispatch')
console.log('PASS',files.length,'missions. Minimum free placements',64-maxGroups,'events',128-maxEvents,'AI flights 1')
if(process.argv[3]){
 const {place:{add},events}=sample.changes
 sample.title='UF capacity test only'
 add.testwing={kind:'flight',count:4,at:pads.shift(),orders:'hold'}
 for(let i=0;i<5;i++){
  const id='testreserve'+i
  add[id]={kind:'ally',type:'ifv',count:2,at:pads.shift(),orders:'hold',reserve:true}
  events.push({id,after:['contact'],when:{t:15+i*20},do:[['ally_spawn','op_'+id]]})
  events.push({id:id+'_check',after:[id],when:{t:1},do:[['packsay','HQ','Reserve '+(i+1)+' deployed']]})
 }
 for(let i=0;i<2;i++)events.push({id:'testwing'+i,after:['contact'],when:{t:5+i*100},do:[['packsay','HQ','Support flight check']]})
 console.log('Stress fixture',sample.base,Object.keys(add).length,'placements',events.length,'events')
 fs.writeFileSync(localPath(process.argv[3]),JSON.stringify(sample),{flag:'wx'})
}
