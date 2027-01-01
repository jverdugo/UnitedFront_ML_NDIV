import {localPath,child,saveText} from '../local-paths.mjs'
import {axes,linkAxes,exfilPads} from './axes.mjs'
// Node 22+. Supply a local NDIV directory and an output directory outside the game.
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import {spawnSync} from 'node:child_process'
import {createHash} from 'node:crypto'
import {network} from './network.mjs'
import {findSites} from './sites.mjs'
import {compile,evidence} from './evidence.mjs'
import {probe} from './probe.mjs'
const [game,destination,...args]=process.argv.slice(2)
if(!game||!destination)throw Error('Usage: node scan.mjs GAME_DIR OUTPUT_DIR [--curated] [--probe] [--zone=ZONE] [--refresh] [--inventory|--surface]')
const read=p=>JSON.parse(fs.readFileSync(p,'utf8').replace(/^\uFEFF/,''))
const save=(p,x)=>saveText(p,JSON.stringify(x,null,2))
const hash=x=>createHash('sha256').update(JSON.stringify(x)).digest('hex')
const source=localPath(game),out=localPath(destination)
if(!path.relative(source,out)||(!path.isAbsolute(path.relative(source,out))&&path.relative(source,out).split(path.sep)[0]!=='..'))throw Error('Use a separate output directory')
fs.mkdirSync(out,{recursive:true})

const dir=child(source,'MISSION_KIT','operations')
const charts=read(new URL('../../Engine/terrain.json',import.meta.url))
const surface=args.includes('--surface')
if(surface&&(args.includes('--inventory')||args.includes('--curated')))throw Error('Run --surface separately from stock inventory and curated surveys')
const pack=new URL('../../Optional/uf_surface/',import.meta.url)
const packFiles=['mod.json',...['city_lab','hive'].flatMap(id=>['data/missions/open_'+id+'.json','data/sorties/zones/'+id+'.json'])]
const curated=args.includes('--curated')
const profiles=new Set(fs.readdirSync(new URL('../../Engine/maps/',import.meta.url)).filter(n=>n.endsWith('.json'))
 .map(n=>{const m=read(new URL('../../Engine/maps/'+n,import.meta.url));return m.zone+'/'+m.base}))
const selected=args.find(x=>x.startsWith('--zone='))?.slice(7)
if(selected!==undefined&&!/^[a-zA-Z0-9_-]{1,64}$/.test(selected))throw Error('Invalid zone')
const runtime=['NDIV.exe','NDIV.pck',...fs.readdirSync(source).filter(n=>/^(NDIV_patch\.pck|swarm_native.*\.dll)$/i.test(n)).sort()]
function fingerprint(file){
 const digest=createHash('sha256'),buffer=Buffer.allocUnsafe(1024*1024)
 const fd=fs.openSync(file,'r')
 try{let n;while((n=fs.readSync(fd,buffer,0,buffer.length,null)))digest.update(buffer.subarray(0,n))}
 finally{fs.closeSync(fd)}
 return digest.digest('hex')
}
const build=runtime.map(n=>[n,fingerprint(child(source,n))])
const version=hash([build,surface?packFiles.map(f=>read(new URL(f,pack))):null,...['Survey.gd','sites.mjs','network.mjs','axes.mjs','probe.mjs','evidence.mjs','scan.mjs'].map(n=>fs.readFileSync(new URL(n,import.meta.url),'utf8'))])
const groups=new Map(),failures=[]
function failure(file,message){failures.push({file,message});console.error(file,message)}
const valid=s=>typeof s==='string'&&/^[a-zA-Z0-9_-]{1,64}$/.test(s)
const pair=a=>Array.isArray(a)&&a.length===2&&a.every(x=>Number.isFinite(x)&&Math.abs(x)<1e6)
if(surface){
 for(const zone of ['city_lab','hive']){
  if(selected&&zone!==selected)continue
  const file='data/missions/open_'+zone+'.json'
  const mission=read(new URL(file,pack))
  if(mission.zone!==zone||mission.id!=='open_'+zone||mission.sortie!=='open_map')throw Error('Invalid surface profile '+zone)
  groups.set(zone,[{file,reference:false,op:{zone,base:mission.id,grade:'B',front:{safe_side:'south',home:charts[zone].center}}}])
 }
}
if(!surface)for(const file of fs.readdirSync(dir).filter(x=>x.endsWith('.json')).sort()){
 try{
  let op=read(child(dir,file))
  if(selected&&selected!==op.zone)continue
  if(op.category==='training'||op.simulation||op.tutorial||/^training(?:_|$)/.test(op.base))continue
  if(curated&&!Object.hasOwn(charts,op.zone)&&op.base!=='black_marrow')continue
  if(!valid(op.zone)||!valid(op.base))throw Error('Unknown operation identity')
  if(!groups.has(op.zone))groups.set(op.zone,[])
  groups.get(op.zone).push({op,file,reference:op.base.startsWith('open_')||file.startsWith('open_')})
 }catch{failure(file,'Unsupported sheet')}
}
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'uf-survey-'))
let ready=false
const local=n=>child(tmp,n)
function stage(){
 if(!ready){
  for(const [file,digest] of build){
   fs.copyFileSync(child(source,file),local(file),fs.constants.COPYFILE_EXCL)
   if(fingerprint(local(file))!==digest)throw Error('Game changed during survey staging. Retry after update.')
  }
  fs.copyFileSync(new URL('Survey.gd',import.meta.url),local('Survey.gd'))
  if(surface)for(const file of packFiles){
   const dest=child(tmp,'mods','uf_surface',...file.split('/'))
   fs.mkdirSync(path.dirname(dest),{recursive:true})
   fs.copyFileSync(new URL(file,pack),dest,fs.constants.COPYFILE_EXCL)
  }
  ready=true
 }
}
function launch(mission,request){
 stage()
 const survey=!!request,output=local(survey?'result.survey':'test.json')
 fs.rmSync(output,{force:true})
 fs.writeFileSync(local('override.cfg'),survey?'[autoload]\nSurvey="res://Survey.gd"\n':'[autoload]\n')
 if(survey)save(local('request.json'),request)
 save(local('operation.json'),mission)
 const log=fs.openSync(local('run.log'),'w')
 let result
 try{
  result=spawnSync(local('NDIV.exe'),['--headless','--fixed-fps','60','--render-thread','safe','--audio-driver','Dummy','--quit-after',survey?'1000':'24000','--','--op-file='+local('operation.json'),'--op-watch','--op-test='+local('test.json'),'--op-minutes=3',surface?'--mods=uf_surface':'--no-mods'],{
   cwd:tmp,env:{...process.env,APPDATA:local('profile'),LOCALAPPDATA:local('profile'),OPENROUTER_API_KEY:''},windowsHide:true,stdio:['ignore',log,log],timeout:survey?300000:900000})
 }finally{fs.closeSync(log)}
 if(result.status!==0||!fs.existsSync(output)||/ERROR: --op-file|SCRIPT ERROR/.test(fs.readFileSync(local('run.log'),'utf8')))throw Error('Game rejected operation, timed out or produced no data')
 const data=read(output)
 if(data.zone!==mission.zone)throw Error('Wrong runtime map')
 return data
}
function analyze(zone,entries){
 entries.sort((a,b)=>Number(a.reference)-Number(b.reference))
 // Prefer the actual registered base in curated mode. Other sheets can supply
 // orientation, but do not probe unrelated native missions in this mode.
 const primary=entries[0].op,front=primary.front??{}
 if(curated)entries=entries.filter(e=>profiles.has(zone+'/'+e.op.base))
 if(!entries.length)throw Error('Missing registered operation sheet')
 const side=front.safe_side,known=['north','south','east','west'].includes(side)
 const vec=({north:[0,-1],south:[0,1],east:[1,0],west:[-1,0]})[side]??[0,0]
 const center=charts[zone]?.center??(pair(front.line)?front.line.map((x,j)=>Math.round(x+450*vec[j])):[front.home,primary.flight_start].find(pair)?.map(Math.round)??[0,0])
 const folder=child(out,'zone-'+zone)
 fs.mkdirSync(folder,{recursive:true})
 const surveyKey=hash([build,entries,center,fs.readFileSync(new URL('Survey.gd',import.meta.url),'utf8')])
 const key=hash([version,entries,front,charts[zone],args.includes('--probe'),curated])
 const output=child(folder,'network.json')
 if(!args.includes('--refresh')&&fs.existsSync(output)){
  try{const prior=read(output);if(prior.key===key&&!prior.retry&&hash(read(child(folder,'terrain.survey')))===prior.surveyHash)return prior}catch{}
 }
 let s,sheet,unavailable=[]
 const raw=child(folder,'terrain.survey')
 if(!args.includes('--refresh')&&fs.existsSync(output)&&fs.existsSync(raw)){
  try{
   const prior=read(output)
   if(prior.surveyKey===surveyKey&&!prior.unavailable.length){
    const data=read(raw)
    if(data.zone===zone&&hash(data)===prior.surveyHash){s=data;sheet=prior.sheet}
   }
  }catch{}
 }
 for(const {op,file} of entries){
  if(s)break
  try{
   s=launch({format:'ndiv.variant.1',title:'UF Survey',base:op.base,zone,grade:op.grade,seed:1,changes:{}},{zone,center})
   sheet=file;break
  }catch{unavailable.push(file);failure(file,'Survey unavailable')}
 }
 if(!s||!pair(s.center)||String(s.center)!==String(center))throw Error('No matching survey')
 saveText(child(folder,'terrain.survey'),JSON.stringify(s))
 const {sites,warnings}=findSites(s,known?side:'south')
 const graph=network(s,known?side:'south',sites)
 const record={zone,key,surveyKey,surveyHash:hash(s),unavailable,sheet,center,side:known?side:null,sites,warnings,buildings:s.buildings,roadSegments:s.lanes.length,kinds:s.kinds,...graph,axes:axes(s,known?side:'south'),exfil:exfilPads(s,known?side:'south'),operations:[],retry:unavailable.length>0}
 if(surface){
  // Keep approaches close to the urban district, and off the Hive monument.
  if(zone==='hive')record.axes=axes({...s,pads:s.pads.filter(([,z])=>z>=1500)},'south')
  if(zone==='city_lab')record.axes=linkAxes(record.axes.filter(a=>Math.abs(a.start[0])<=4000))
  if(record.axes.length<2)throw Error('Too few clear surface approaches')
 }
 for(const {op,file,reference} of entries){
  if(reference||unavailable.includes(file))continue
  const item={file,base:op.base,status:'candidate'}
  record.operations.push(item)
  if(!known||op.front?.safe_side!==side||warnings.length||entries.find(e=>e.file===sheet)?.reference){item.status='review';continue}
  if(!graph.corridors.length){item.status='stationary';continue}
  if(!args.includes('--probe'))continue
  try{
   const mission=probe(op,graph.corridors)
   const report=launch(mission)
   item.results=evidence(mission,report)
   item.status=item.results.some(x=>x.type==='mbt'&&x.passed)?'observed':'stationary'
  }catch{item.status='failed';record.retry=true;failure(file,'Probe failed')}
 }
 save(output,record)
 return record
}
function inventory(){
 if(selected||curated)throw Error('Run --inventory on the entire installation without zone filters')
 stage()
 fs.copyFileSync(new URL('Inventory.gd',import.meta.url),local('Inventory.gd'))
 fs.writeFileSync(local('override.cfg'),'[autoload]\nSurvey="res://Inventory.gd"\n')
 const first=groups.values().next().value?.[0]?.op
 if(!first)throw Error('No Mission Kit operations')
 save(local('operation.json'),{format:'ndiv.variant.1',title:'UF Inventory',base:first.base,zone:first.zone,grade:first.grade,seed:1,changes:{}})
 const run=spawnSync(local('NDIV.exe'),['--headless','--render-thread','safe','--audio-driver','Dummy','--fixed-fps','60','--quit-after','60','--','--op-file='+local('operation.json'),'--op-watch','--no-mods'],{
  cwd:tmp,env:{...process.env,APPDATA:local('profile'),LOCALAPPDATA:local('profile'),OPENROUTER_API_KEY:''},windowsHide:true,stdio:'pipe',timeout:300000})
 if(run.status!==0||!fs.existsSync(local('inventory.json')))throw Error('No runtime inventory')
 const {zones,missions,terrain}=read(local('inventory.json'))
 if(!zones.length||!missions.length)throw Error('Empty game inventory')
 const root=new URL('../../Engine/',import.meta.url)
 const catalog=dir=>fs.readdirSync(new URL(dir+'/',root)).filter(n=>n.endsWith('.json')).map(n=>read(new URL(dir+'/'+n,root)))
 const maps=catalog('maps'),scenarios=catalog('scenarios')
 const routes=new Set()
 for(const scenario of scenarios)for(const node of Object.values(scenario.nodes)){
  const map=maps.find(m=>m.id===node.map_id)
  for(const id of [map.id,...map.attacks,...map.defenses])routes.add(id)
 }
 const playable=new Set([...missions.flatMap(m=>m.zones),...groups.keys()])
 const coverage=[...playable].sort().map(zone=>{
  const sheets=(groups.get(zone)??[]).map(e=>e.op.base)
  const matches=maps.filter(m=>routes.has(m.id)&&m.zone===zone&&sheets.includes(m.base))
  const entries=matches.filter(m=>m.base==='black_marrow'||charts[zone]).map(m=>m.id)
  const paused=zone==='hive_spire'&&sheets.includes('black_marrow')
  if(paused&&entries.length)failure(zone,'Black Marrow must stay out of campaign rotation')
  if(!paused&&!entries.length)failure(zone,'No reachable operation with a matching kit sheet and terrain support')
  return {zone,status:paused?'paused':entries.length?'active':'missing',sheets,entries,missions:missions.filter(m=>m.zones.includes(zone)).map(m=>m.id)}
 })
 const unassigned=zones.filter(zone=>!playable.has(zone))
 const records=unassigned.map(id=>({id,...terrain[id],status:['city_lab','hive'].includes(id)?'optional uf_surface':'no operation sheet',survey:terrain[id].layout?'tunnel layout':'surface candidate'}))
 save(child(out,'coverage.json'),{build,coverage,unassigned,records,failures})
 console.log(coverage.filter(m=>m.status==='active').length,'active zones,',coverage.filter(m=>m.status==='paused').length,'paused,',records.length,'unassigned terrain records,',failures.length,'issues')
 if(failures.length)process.exitCode=1
}
try{
 if(args.includes('--inventory'))inventory()
 else {
 const inventory=[],compiled=Object.create(null)
 for(const [zone,entries] of groups){
  try{
   if(zone==='hive_spire'&&entries.some(e=>e.op.base==='black_marrow')){
    inventory.push({zone,native:'black_marrow',status:'paused',operations:0})
    console.log(zone,'native tunnel layout, skipping surface probes')
    continue
   }
   const r=analyze(zone,entries)
   const chart=compile(r)
   if(chart)compiled[zone]=chart
   inventory.push({zone,key:r.key,lines:r.lines.length,corridors:r.corridors.length,operations:r.operations.length})
   console.log(zone,r.lines.length,'lines',r.corridors.length,'corridors')
  }catch(e){failure(zone,e.message)}
 }
 save(child(out,selected?'terrain-'+selected+'.json':'terrain.json'),compiled)
 save(child(out,selected?'index-'+selected+'.json':'index.json'),{version,build,inventory,failures})
 if(failures.length||!inventory.length)process.exitCode=1
 }
} finally {fs.rmSync(tmp,{recursive:true,force:true})}
