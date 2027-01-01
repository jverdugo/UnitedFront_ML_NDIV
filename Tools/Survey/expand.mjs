import {localPath,child,saveText} from '../local-paths.mjs'
// Stage the known operation profiles without replacing measured armor routes.
import fs from 'node:fs'
import path from 'node:path'
import {axes} from './axes.mjs'
import {network} from './network.mjs'
import {findSites} from './sites.mjs'
const source=localPath(process.argv[2]), dest=localPath(process.argv[3])
if(path.extname(dest)!=='.json')throw Error('Select a JSON output file')
const comparison=process.argv[4]?localPath(process.argv[4]):null
const read=f=>JSON.parse(fs.readFileSync(f))
let charts=read(new URL('../../Engine/terrain.json',import.meta.url))
for(const zone of ['asagiri','ashfall','coast','dustbowl','hive_naval','kitayama','kunihara','sado','sakaigawa','seawall','takane']){
 const f=child(source,'zone-'+zone,'terrain.survey')
 const s=read(f)
 if(s.zone!==zone||!s.pads)throw Error(zone)
 if(comparison){
  const other=read(child(comparison,'zone-'+zone,'terrain.survey'))
  if(other.zone!==zone||!Array.isArray(other.pads)||!Array.isArray(other.bounds))throw Error('Missing comparison '+zone)
  const pads=new Set(other.pads.map(String))
  s.pads=s.pads.filter(p=>pads.has(String(p)))
  s.bounds=s.bounds.concat(other.bounds)
 }
 const side=zone==='sakaigawa'?'east':'south'
 if(!charts[zone]){
  const {sites,warnings}=findSites(s,side)
  if(warnings.length)throw Error(zone+' '+warnings)
  charts[zone]={center:s.center,sites,lanes:[],lines:network(s,side,sites).lines}
 }
 const c=charts[zone]
 // Wide candidates use absolute coordinates. Retain the chart's local tactical origin.
 c.axes=axes({...s,center:c.center},side)
 console.log(zone,c.axes.length)
}
saveText(dest,JSON.stringify(charts,null,2)+'\n')
