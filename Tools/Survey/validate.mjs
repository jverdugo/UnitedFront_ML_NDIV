import fs from 'node:fs'
import path from 'node:path'
import {fileURLToPath} from 'node:url'
import {spawnSync} from 'node:child_process'
import {createHash} from 'node:crypto'
import {localPath,child,saveText} from '../local-paths.mjs'
import {assess} from './assess.mjs'

// Only generated variant files. No changes to the real game profile or director.
const [root,source,output,...args]=process.argv.slice(2)
if(!output)throw Error('validate.mjs GAME_DIR FILE_OR_CHECKS_DIR OUTPUT_DIR [--fly|--opening] [--limit=N]')
const game=localPath(root),input=localPath(source),out=localPath(output)
const limit=Number(args.find(a=>a.startsWith('--limit='))?.slice(8)??100)
if(!Number.isInteger(limit)||limit<1||limit>200)throw Error('Expected limit from 1 to 200')
const files=fs.statSync(input).isFile()?[input]:fs.readdirSync(input).filter(n=>/^variant-[a-z0-9_-]+\.json$/i.test(n)).sort().map(f=>child(input,f)).slice(0,limit)
if(!files.length)throw Error('No generated variants')
if([game,input].some(p=>out===p||out.startsWith(p+path.sep)))throw Error('Choose a separate results directory')
fs.mkdirSync(out,{recursive:true})
if(game!==localPath(process.cwd()))throw Error('Run from your trusted game directory')
const log=[],exe=path.resolve('NDIV.exe')
for(const file of files){
 const bytes=fs.readFileSync(file),id=createHash('sha256').update(bytes).digest('hex')
 const item={file:path.basename(file),sha256:id,ok:false}
 log.push(item)
 try{
  const op=JSON.parse(bytes)
  const surface=['open_city_lab','open_hive'].includes(op.base)
  const modArgs=surface?['--mods-dir='+fileURLToPath(new URL('../../Optional/',import.meta.url)),'--mods=uf_surface']:['--no-mods']
  const tunnel=op.base==='black_marrow'&&op.zone==='hive_spire'&&op.changes?.tunnel_win==='events'
  if(op.format!=='ndiv.variant.1'||!op._uf?.mission||(!tunnel&&!op.changes?.director?.sets))throw Error('Expected a United Front operation')
  const dir=fs.mkdtempSync(child(out,id.slice(0,12)+'-')),profile=child(dir,'profile'),staged=child(dir,'mission.json')
  item.folder=path.basename(dir)
  fs.writeFileSync(staged,bytes,{flag:'wx'})
  function run(fly){
   const opening=fly&&args.includes("--opening")
   const target=child(dir,fly?'simulation.json':'check.json')
   const extra=fly?['--op-file='+staged,'--op-watch','--op-test='+target,'--op-minutes=20','--op-luck=1']:
    ['--mission-kit','--mk-operation='+staged,'--mk-result='+target]
   const fd=fs.openSync(child(dir,fly?'simulation.log':'check.log'),'wx')
   try{
    const result=spawnSync(exe,['--headless','--fixed-fps','60','--audio-driver','Dummy','--render-thread','safe','--quit-after',opening?'9600':fly?'90000':'72000','--',...extra,...modArgs],
     {cwd:game,env:{...process.env,APPDATA:profile,LOCALAPPDATA:profile,OPENROUTER_API_KEY:''},windowsHide:true,stdio:['ignore',fd,fd],timeout:fly?1800000:180000})
    if(result.error)throw result.error
    if(opening&&!fs.existsSync(target)){
     const lines=fs.readFileSync(child(dir,'simulation.log'),'utf8').split(/\r?\n/)
     if(result.status!==0||!lines.some(l=>l.startsWith('OPERATION '+op.base+' on '+op.zone+', grade '+op.grade+', seed '+op.seed+': '))||
        lines.some(l=>l.includes('SCRIPT ERROR')))throw Error('Opening did not load cleanly')
     const waves=lines.filter(l=>/^DIRECTOR [\d.]+ wave \d+ \(sector|^DIRECTOR [\d.]+ wave \d+ \((flank|vanguard)/.test(l))
     const fired=lines.flatMap(l=>l.match(/^EVENTS [\d.]+ (\w+) fires/)?.slice(1)??[])
     return {partial:true,waves,fired,flags:tunnel?(fired.includes('descent')?[]:['no tunnel objective observed']):waves.length?[]:['no custom launch observed during opening']}
    }
    if(!fs.existsSync(target))throw Error('No kit output. Review log.')
    const data=JSON.parse(fs.readFileSync(target))
    if(result.status!==0&&data.ok!==false)throw Error('NDIV exited '+result.status)
    return data
   }finally{fs.closeSync(fd)}
  }
  const check=run(false)
  item.warnings=check.warnings
  if(!check.ok||check.title!==op.title||check.events!==op.changes.events.length||check.added!==Object.keys(op.changes.place?.add??{}).length){
   item.problems=check.problems
   throw Error('Rejected or changed by Mission Kit')
  }
  if(args.includes('--fly')||args.includes('--opening')){
   const report=run(true)
   item.flight=report.partial?report:assess(op,report)
  }
  item.ok=true
 }catch(error){item.error=error.message;process.exitCode=1}
 console.log(item.file,item.ok?'checked':item.error,item.flight?.flags??'')
 saveText(child(out,'validation.json'),JSON.stringify(log,null,2)+'\n')
}
