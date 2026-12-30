import {localPath,child,saveText} from '../local-paths.mjs'
// Stage the known operation profiles without replacing measured armor routes.
import fs from 'node:fs'
import path from 'node:path'
import {axes} from './axes.mjs'
import {network} from './network.mjs'
import {findSites} from './sites.mjs'
const source=localPath(process.argv[2]), dest=localPath(process.argv[3])
if(path.extname(dest)!=='.json')throw Error('Select a JSON output file')
const read=f=>JSON.parse(fs.readFileSync(f))
let charts=read(new URL('../../Engine/terrain.json',import.meta.url))
for(const zone of ['asagiri','ashfall','coast','dustbowl','hive_naval','kitayama','kunihara','sado','sakaigawa','seawall','takane']){
 const f=child(source,'zone-'+zone,'terrain.survey')
 const s=read(f)
 if(s.zone!==zone||!s.pads)throw Error(zone)
 const side=zone==='sakaigawa'?'east':'south'
 const {sites,warnings}=findSites(s,side)
 if(warnings.length)throw Error(zone+' '+warnings)
 const c=charts[zone]??={center:s.center,sites,lanes:[],lines:network(s,side,sites).lines}
 // Wide candidates use absolute coordinates. Retain the chart's local tactical origin.
 c.axes=axes({...s,center:c.center},side)
 console.log(zone,c.axes.length)
}
saveText(dest,JSON.stringify(charts,null,2)+'\n')
