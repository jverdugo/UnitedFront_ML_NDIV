import fs from 'node:fs'
import {createHash} from 'node:crypto'
import {localPath,child,saveText} from '../local-paths.mjs'
import {assess} from './assess.mjs'
import {tactical} from './tactical.mjs'

// Compile against the shipped flight axes, never silently replace an observed MBT lane.
const source=localPath(process.argv[2]),dest=localPath(process.argv[3])
if(!dest.endsWith('.json'))throw Error('Choose a JSON destination')
const read=f=>JSON.parse(fs.readFileSync(f,'utf8').replace(/^\uFEFF/,''))
const charts=read(new URL('../../Engine/terrain.json',import.meta.url))
const result={}
const sha=value=>createHash('sha256').update(JSON.stringify(value)).digest('hex')
const index=read(child(source,'index.json'))
for(const [zone,chart] of Object.entries(charts)){
 const dir=child(source,'zone-'+zone)
 const r=read(child(dir,'network.json')),s=read(child(dir,'terrain.survey'))
 if(s.zone!==zone||r.zone!==zone||r.surveyHash!==sha(s)||String(s.center)!==String(chart.center))throw Error('Stale survey '+zone)
 if(!index.inventory.some(i=>i.zone===zone&&i.key===r.key))throw Error('Unindexed or mixed survey '+zone)
 const t=tactical(s,chart,r.side)
 result[zone]={survey:r.surveyHash,build:sha(index.build),...t}
 console.log(zone,t.sectors.filter(x=>x.usable).length+'/'+t.sectors.length,'axes',t.paths.length,'approaches',t.corridors.length,'reserve routes',t.roads.length,'road networks')
}
// Optional validation directories. Reward witnessed deployment a little, never
// claim successful traversal or amplify repeated imports of the same report.
for(const folder of process.argv.slice(4).map(localPath)){
 for(const item of read(child(folder,'validation.json'))){
  if(!item.ok||!item.flight)continue
  const dir=child(folder,item.folder)
  const bytes=fs.readFileSync(child(dir,'mission.json'))
  if(createHash('sha256').update(bytes).digest('hex')!==item.sha256)throw Error('Edited simulation input')
  const op=JSON.parse(bytes),data=read(child(dir,'simulation.json'))
  assess(op,data)
  const zone=result[op.zone]
  if(!zone)continue
  for(const wave of data.waves){
   if(!/^sector[012]$/.test(wave.set)||!Array.isArray(wave.from)||!Array.isArray(wave.to))continue
   const spawn=op.changes.place.add[wave.set].at,target=op.changes.director.sets[wave.set].toward
   if(Math.hypot(spawn[0]-wave.from[0],spawn[1]-wave.from[1])>100||String(target)!==String(wave.to))continue
   const path=zone.paths.find(p=>String(p.from)===String(spawn)&&String(p.to)===String(target))
   if(path)path.observed=op.base
  }
 }
}
if(!Object.keys(result).length)throw Error('No verified surveys')
saveText(dest,'{\n'+Object.entries(result).map(([k,v])=>'  '+JSON.stringify(k)+': '+JSON.stringify(v)).join(',\n')+'\n}\n')
