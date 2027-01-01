import {localPath,child} from '../Tools/local-paths.mjs'
// Pass one checks-* directory written by the director self-test.
import fs from 'node:fs'
import path from 'node:path'
import assert from 'node:assert/strict'
const dir=localPath(process.argv[2])
if(!dir)throw Error('Expected director self-test output directory')
const charts=JSON.parse(fs.readFileSync(new URL('../Engine/terrain.json',import.meta.url)))
const seen=new Set(),modes=new Set(),profiles=new Set()
const distance=(a,b)=>Math.hypot(a[0]-b[0],a[1]-b[1])
const files=fs.readdirSync(dir).filter(f=>/^route-.*-[012]\.json$/.test(f))
for(const file of files){
 const {changes:c,zone,base,grade,_uf}=JSON.parse(fs.readFileSync(child(dir,file)))
 assert.equal(_uf.early_clear,!c.endless&&base!=="hive_landing_horde",file)
 assert.equal(!!_uf.exfil,_uf.early_clear,file)
 if(_uf.exfil){
  assert.deepEqual(_uf.exfil,charts[zone].exfil)
  const [x,z]=c.events.find(e=>e.id==='wp2').do[0][1]
  const hazards=Object.values(c.place.add).filter(u=>['herd','laser','heavy','fort','big','spawn','generator'].includes(u.kind))
  assert.ok(_uf.exfil.some(([a,b])=>Math.hypot(a-x,b-z)>=10000&&Math.hypot(a-x,b-z)<=15000&&
   hazards.every(u=>Math.hypot(u.at[0]-a,u.at[1]-b)>=2500)),file)
 }
 const tier=Number(file.at(-6)),seconds=[600,720,900][tier]
 const units=c.place.add,events=new Map(c.events.map(e=>[e.id,e]))
 const big=Object.values(units).filter(v=>v.kind==='big')
 const count=id=>big.filter(v=>v.beta===id).length
 assert.ok(big.length<=12&&big.every(v=>!v.reserve&&!v.count),file)
 assert.equal(_uf.rank,'CBA'[tier])
 assert.ok(count('tunneler')<=1&&[0,2,3].includes(count('artillery')))
 assert.equal(new Set(big.filter(v=>v.beta!=='reaver').map(v=>v.beta)).size,[0,2,3][tier])
 assert.ok(count('spitter')<=2&&big.every(v=>v.asleep===(v.beta!=="artillery")),file)
 assert.ok(count('fort_laser')<=(tier===2?1:0))
 assert.ok([0,4].includes(count('reaver')))
 for(const [i,id,min,max] of [[1,'aberrant_alpha',30,50],[2,'aberrant_brute',20,45]]){
  assert.ok((tier===1?[1,2]:tier?[0,1,2]:[0]).includes(count(id)))
  for(let j=0;j<count(id);j++){
   const key='pack'+i+j, pack=units[key]
   assert.ok(pack.reserve&&pack.count>=min&&pack.count<=max)
   assert.deepEqual(events.get(key+'_in').do,[['release','op_'+key]])
  }
 }
 const scripted=base.startsWith('open_')||['ashfall_city','sado_island'].includes(base)
 assert.equal(events.size,c.events.length)
 assert.ok(events.size<=128&&Object.keys(units).length<=64)
 assert.ok(!Object.values(units).some(v=>v.type==='truck'))
 assert.ok(!scripted||grade==='B'&&c.hold_s===undefined&&c.events.some(e=>e.do.some(a=>a[0]==='win')))
 if(c.hold_s)assert.equal(c.hold_s,seconds+(units.raiders?90:0))
 if(units.raiders)assert.equal(events.get('fallback').when.t,seconds)
 if(events.has('extract'))assert.equal(events.get('extract').when.t,seconds)
 assert.notEqual(base,'hunt_laser_horde')
 if(events.has('hold1')){
  assert.ok(!events.get('salvaged').do.some(a=>a[0]==='win'))
  for(const e of c.events.filter(e=>e.do.some(a=>a[0]==='win'))){
   assert.ok(e.when.t>=seconds||e.after?.includes('extract')||e.after?.includes('rotation_end'),file+' premature win '+e.id)
  }
 }
 if(base!=='seawall'){
  assert.equal(units.battery.kind,'laser')
  assert.equal(units.battery.count,tier+2)
  assert.ok(events.get('battery_in').when.t<events.get('phase1').when.t)
  assert.equal(events.get('battery_down').when.loss.of,'group:op_battery')
 }
 if(/^route-(inland|valley|coast)-Attack/.test(file)){
  assert.equal(units.battery.kind,'laser')
  assert.equal(units.battery.count,tier+2)
  assert.ok(units.battery.asleep)
  assert.deepEqual(events.get('battery_in').do[0],['wake','op_battery'])
  assert.ok(events.get('battery_in').when.t<events.get('phase1').when.t)
  assert.equal(events.get('battery_down').when.loss.of,'group:op_battery')
  assert.deepEqual(events.get('clearance').after,['extract','wp3'])
  assert.deepEqual(events.get('rear_extract').after,['salvaged','extract','wp3'])
  assert.equal(events.get('withdraw').when.t,seconds+90)
  assert.deepEqual(events.get('withdraw').do,[['lose']])
 }
 const {flank,vanguard,...sectors}=c.director.sets
 const sets=Object.values(c.director.sets)
 const pool=sets.reduce((sum,s)=>sum+s.size*Math.min(s.waves,5,Math.ceil(s.max_alive/s.size)+1),0)
 assert.ok(sets.length<=6&&pool<=4000,file+' formation budget '+pool)
 assert.ok(sets.every(s=>s.max_total>0&&s.max_total+s.size+(s.lasers??0)+100<=c.active_cap))
 assert.equal(c.lasers??true,!(events.has('air_support')&&['line_cull','seawall'].includes(base)))
 assert.equal(flank.lasers,events.has('air_support')?0:2+tier)
 assert.equal(flank.toward,'flight')
 assert.deepEqual(units.flank_gate.at,units.screen_gate.at)
 assert.equal(vanguard.mix,'heavy')
 assert.ok(vanguard.speed>=flank.speed)
 const parity=(flank.first-vanguard.first-8)/vanguard.every
 assert.ok(parity===0||parity===1)
 const lastFlank=events.get('flank_on').when.t+(vanguard.waves-1)*vanguard.every
 assert.ok(seconds-lastFlank>=90&&seconds-lastFlank<90+vanguard.waves,file)
 assert.equal(flank.every,2*vanguard.every)
 assert.equal(flank.waves,Math.ceil((vanguard.waves-parity)/2))
 assert.ok(flank.waves>0)
 assert.ok(vanguard.waves-flank.waves-Number(!!units.spearhead)>=1)
 assert.equal(vanguard.lasers??0,0)
 if(units.spearhead){
  const strike=events.get('spearhead_in'),rear=events.get('rearguard_in')
  const slot=(strike.when.t-events.get('flank_on').when.t-8)/vanguard.every
  assert.ok(Number.isInteger(slot)&&slot>0&&slot<vanguard.waves-1&&slot%2!==parity)
  assert.ok([6,7,8].includes(units.spearhead.lasers))
  for(const group of [units.spearhead,units.rearguard]){
   assert.equal(group.kind,'herd')
   assert.ok(group.reserve)
   assert.equal(group.orders,'advance')
   assert.deepEqual(group.at,units.screen_gate.at)
  }
  assert.equal(units.rearguard.mix,'heavy')
  assert.equal(units.rearguard.lasers??0,0)
  assert.deepEqual(units.rearguard.route,units.spearhead.route)
  assert.deepEqual(strike.do[0],['release','op_spearhead'])
  assert.deepEqual(rear.after,['spearhead_in'])
  assert.equal(rear.when.t,10)
  assert.deepEqual(rear.do[0],['release','op_rearguard'])
 }
 for(const name of ['vanguard','flank']){
  assert.ok(events.get('flank_on').do.some(a=>a.join('/')==='waves/'+name+'/on'))
 }
 if(base==="line_cull"&&file.includes("-Defense-"))assert.ok(Math.abs(units.battery.at[1])>=4000)
 const wall=base==='seawall'
 if(wall||file.includes('-Defense-')){
  const {sector0:a,sector1:b,sector2:d}=sectors
  assert.ok(b.every>a.every&&a.every>d.every&&b.size<a.size&&a.size<d.size)
  assert.equal(b.max_alive,b.size*2)
  assert.equal(d.max_alive,d.size*3)
 }
 assert.deepEqual(units.bodyguard.at,units[wall?'lookout':'battery'].at)
 assert.equal(units.bodyguard.orders,'hold')
 assert.equal(events.get('guard_in').when.t+8,events.get(wall?'hunt_in':'battery_in').when.t)
 assert.equal(Object.keys(sectors).length,3)
 const points=[]
 for(let i=0;i<3;i++){
  let event=events.get('phase'+i),set=c.director.sets['sector'+i]
  assert.equal(event.when.t,12+i*seconds/3)
  assert.ok(set.every>=10&&set.every<=30)
  const window=seconds/3-(i===2?12:1)-(i===2&&_uf.early_clear?75:0)
  assert.equal(set.waves,Math.ceil(window/set.every)-Number(i===2&&events.has('air_support')))
  assert.equal(set.every,(wall||file.includes('-Defense-'))?[24,30,19][i]-4*tier:[30,22,17][tier]-2*i)
  if(i)assert.equal(events.get('cache'+i).when.t,event.when.t+8)
  assert.ok(event.do.length<=4)
  if(i){
   const retire=events.get('retire'+i)
   assert.equal(retire.when.t,event.when.t-1)
   assert.deepEqual(retire.do,[['waves','sector'+(i-1),'off']])
  }
  assert.equal(units['sector'+i].pace,'sector'+i)
  assert.ok(event.do.some(a=>a[0]==='waves'&&a[1]==='sector'+i))
  if(base!=="hive_landing_horde"){
   const prior=i?'wp'+i:'route',wp=events.get('wp'+(i+1))
   const mark=events.get(prior).do.find(a=>a[0]==='mark')
   assert.deepEqual(wp.after,[prior])
   assert.deepEqual(wp.when.enter,{who:'flight',at:mark[1],r:400})
   for(const e of c.events.filter(e=>e.do.some(a=>a[0]==='win')))assert.ok(e.after.includes('wp3'))
  }
  points.push(String(set.toward))
 }
 assert.equal(new Set(points).size,3,file)
 const start=units.insertion?.at
 const mode=!start?'native':c.insertion??'ground'
 if(start){
  assert.ok(charts[zone].axes.some(a=>String(a.start)===String(start)))
  for(const [key,v] of Object.entries(units)){
   if(key==='insertion')continue
   const min=['herd','laser','fort','spawn','big'].includes(v.kind)?1200:200
   assert.ok(distance(start,v.at)>=min,file+' '+key)
  }
 }
 modes.add(mode)
 seen.add(zone)
 profiles.add(zone+'/'+mode)
}
assert.equal(seen.size,11)
assert.equal(modes.size,3)
assert.equal(profiles.size,33)
assert.equal(files.length,75)
assert.ok(!seen.has('hive_spire')&&!fs.readdirSync(dir).some(f=>f.startsWith('variant-marrow-')),'Black Marrow is paused')
// The installed sheet is independent of the generator's cached clearance data.
if(process.argv[3]){
 const kit=localPath(process.argv[3])
 const herds=JSON.parse(fs.readFileSync(child(kit,'operations','line_cull.json'),'utf8').replace(/^\uFEFF/,'')).units.filter(u=>u.kind==='herd')
 assert.ok(herds.length,'Missing Line herd positions')
 let total=0,minimum=Infinity
 const roles=new Set()
 for(const file of fs.readdirSync(dir).filter(n=>/^(variant|sample|route|laser|air)-.*[.]json$/.test(n))){
  const op=JSON.parse(fs.readFileSync(child(dir,file)))
  if(op.base!=='line_cull')continue
  for(const [id,unit] of Object.entries(op.changes.place.add)){
   if(!id.startsWith('pod')&&id!=='battery')continue
   const gap=Math.min(...herds.map(h=>distance(unit.at,h.at)))
   assert.ok(gap>=1650,file+' '+id+' is only '+gap+' m from a native herd')
   if(id==='pod2'&&file.startsWith('variant-basin-'))roles.add(file)
   minimum=Math.min(minimum,gap)
   total++
  }
 }
 assert.deepEqual(roles,new Set(['variant-basin-Defense.json','variant-basin-Escort.json']))
 console.log('PASS',total,'Line batteries and pods, nearest herd',Math.round(minimum),'m')
}
const hunts=fs.readdirSync(dir).filter(f=>/^hunt-.*-[02]-[012]\.json$/.test(f))
assert.equal(hunts.length,18)
for(const file of hunts){
 const {title,changes:c}=JSON.parse(fs.readFileSync(child(dir,file)))
 const tier=Number(file.at(-6))
 assert.ok(title.includes(' Laserjagd ')&&title.length<=60)

 const u=c.place.add,e=Object.fromEntries(c.events.map(v=>[v.id,v]))
 const sites=['battery1','battery','battery3']
 assert.equal(new Set(sites.map(k=>String(u[k].at))).size,3)
 for(const [i,k] of sites.entries()){
  assert.equal(u[k].kind,'laser')
  assert.equal(u[k].count,tier+2)
  assert.ok(u[k].asleep)
  assert.deepEqual(u[k].at,c.director.sets['sector'+i].toward)
  assert.deepEqual(u[k.replace('battery','bodyguard')].at,u[k].at)
  assert.deepEqual(e[k+'_in'].do[0],['wake','op_'+k])
  assert.equal(e[k+'_in'].when.t+2,e['phase'+i].when.t)
  assert.deepEqual(e[k+'_down'].when.loss,{of:'group:op_'+k,pct:100})
  assert.ok(e.hunt_complete.after.includes(k+'_down'))
 }
 assert.ok(u.heavy.reserve&&u.heavy.kind==='heavy'&&distance(u.heavy.at,u.battery3.at)<150)
 assert.deepEqual(e.heavy_in.do[0],['raise','op_heavy'])
 assert.equal(e.heavy_down.when.loss.of,'heavy:op_heavy')
 assert.ok(e.hunt_complete.after.includes('heavy_down'))
 assert.deepEqual(e.hunt_extract.after,['hunt_complete','extract','wp3'])
 assert.equal(e.withdraw.when.t,e.extract.when.t+90)
 const big=Object.values(u).filter(v=>v.kind==='big')
 assert.ok(big.length<=12)
 assert.equal(new Set(big.map(v=>v.beta)).size,[0,2,3][tier])
}
console.log('PASS',hunts.length,'ranked Laserjagd variants')
console.log('PASS',files.length,'variants on',seen.size,'zones with',profiles.size,'zone/launch combinations')
