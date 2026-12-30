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
 const {changes:c,zone,base,grade}=JSON.parse(fs.readFileSync(child(dir,file)))
 const tier=Number(file.at(-6)),seconds=600+tier*300
 const units=c.place.add,events=new Map(c.events.map(e=>[e.id,e]))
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
   assert.ok(e.when.t>=seconds||e.after?.includes('extract'),file+' premature win '+e.id)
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
  assert.deepEqual(events.get('clearance').after,['extract'])
  assert.deepEqual(events.get('rear_extract').after,['salvaged','extract'])
  assert.equal(events.get('withdraw').when.t,seconds+90)
  assert.deepEqual(events.get('withdraw').do,[['lose']])
 }
 const {flank,vanguard,...sectors}=c.director.sets
 const sets=Object.values(c.director.sets)
 const pool=sets.reduce((sum,s)=>sum+s.size*Math.min(s.waves,5,Math.ceil(s.max_alive/s.size)+1),0)
 assert.ok(sets.length<=6&&pool<=4000,file+' formation budget '+pool)
 assert.ok(sets.every(s=>s.max_total>0&&s.max_total<=6000))
 assert.equal(c.lasers??true,true)
 assert.equal(flank.lasers,2+tier)
 assert.equal(flank.toward,'flight')
 assert.deepEqual(units.flank_gate.at,units.screen_gate.at)
 assert.equal(vanguard.mix,'heavy')
 assert.ok(vanguard.speed>=flank.speed)
 const parity=(flank.first-vanguard.first-8)/vanguard.every
 assert.ok(parity===0||parity===1)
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
 const wall=base==='seawall'
 assert.deepEqual(units.bodyguard.at,units[wall?'lookout':'battery'].at)
 assert.equal(units.bodyguard.orders,'hold')
 assert.equal(events.get('guard_in').when.t+8,events.get(wall?'hunt_in':'battery_in').when.t)
 assert.equal(Object.keys(sectors).length,3)
 const points=[]
 for(let i=0;i<3;i++){
  let event=events.get('phase'+i),set=c.director.sets['sector'+i]
  assert.equal(event.when.t,12+i*seconds/3)
  assert.ok(set.every>=10&&set.every<=30)
  assert.ok(set.waves*set.every>=seconds/3)
  assert.ok(event.do.length<=4)
  if(i){
   const retire=events.get('retire'+i)
   assert.equal(retire.when.t,event.when.t-1)
   assert.deepEqual(retire.do,[['waves','sector'+(i-1),'off']])
  }
  assert.equal(units['sector'+i].pace,'sector'+i)
  assert.ok(event.do.some(a=>a[0]==='waves'&&a[1]==='sector'+i))
  const mark=event.do.find(a=>a[0]==='mark')
  assert.equal(!!mark,scripted)
  if(mark)assert.deepEqual(mark[1],set.toward)
  points.push(String(set.toward))
 }
 assert.equal(new Set(points).size,3,file)
 const start=units.insertion?.at
 const mode=!start?'native':c.insertion??'ground'
 if(start){
  assert.ok(charts[zone].axes.some(a=>String(a.start)===String(start)))
  for(const [key,v] of Object.entries(units)){
   if(key==='insertion')continue
   const min=['herd','laser','fort','spawn'].includes(v.kind)?1200:200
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
console.log('PASS',files.length,'variants on',seen.size,'zones with',profiles.size,'zone/launch combinations')
