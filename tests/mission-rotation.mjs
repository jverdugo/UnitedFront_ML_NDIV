// Pass one checks-* directory written by the director self-test.
import fs from 'node:fs'
import path from 'node:path'
import assert from 'node:assert/strict'
const dir=process.argv[2]
if(!dir)throw Error('Expected director self-test output directory')
const charts=JSON.parse(fs.readFileSync(new URL('../Engine/terrain.json',import.meta.url)))
const seen=new Set(),modes=new Set(),profiles=new Set()
const distance=(a,b)=>Math.hypot(a[0]-b[0],a[1]-b[1])
const files=fs.readdirSync(dir).filter(f=>/^route-.*-[012]\.json$/.test(f))
for(const file of files){
 const {changes:c,zone,base,grade}=JSON.parse(fs.readFileSync(path.join(dir,file)))
 const tier=Number(file.at(-6)),seconds=900+tier*360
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
 const points=[]
 for(let i=0;i<3;i++){
  let event=events.get('phase'+i),set=c.director.sets['sector'+i]
  assert.equal(event.when.t,12+i*seconds/3)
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
