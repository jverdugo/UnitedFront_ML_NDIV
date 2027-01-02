// Run with a published Director DLL and the Godot console executable as godot on PATH.
import assert from 'node:assert/strict'
import {spawn,execFileSync} from 'node:child_process'
import {randomBytes} from 'node:crypto'
import {mkdtempSync,readFileSync,writeFileSync,cpSync,rmSync} from 'node:fs'
import {tmpdir} from 'node:os'
import {join,resolve} from 'node:path'
import {once} from 'node:events'
import {createServer} from 'node:net'
import {setTimeout as wait} from 'node:timers/promises'
const dll=resolve(process.argv[2]),godot='godot'
// Only a loopback port is configurable. Never contact an existing Director.
const port=Number(process.env.UF_TEST_PORT??0)
assert(Number.isInteger(port)&&(port===0||(port>=1024&&port<=65535)),'Invalid UF_TEST_PORT')
const dir=mkdtempSync(join(tmpdir(),'uf-wing-'))
const file=n=>join(dir,n)
const random=n=>randomBytes(n).toString('hex')
const players=Array.from({length:16},()=>random(32))
const release='0.202.0'
assert.equal(readFileSync(new URL('../VERSION',import.meta.url),'utf8').trim(),release)
const listener=createServer().listen(port,'127.0.0.1')
await once(listener,'listening')
const base='http://127.0.0.1:'+listener.address().port
await new Promise(done=>listener.close(done))
// Do not forward developer credentials, real campaign settings or CI secrets.
const env={UF_STATE:dir,APPDATA:dir,LOCALAPPDATA:dir,HOME:dir,USERPROFILE:dir,
 XDG_CONFIG_HOME:dir,XDG_DATA_HOME:dir,XDG_CACHE_HOME:dir,TMPDIR:dir,TEMP:dir,TMP:dir}
for(const name of ['PATH','SystemRoot','WINDIR','DOTNET_ROOT','LANG','LC_ALL'])
 if(process.env[name])env[name]=process.env[name]
writeFileSync(file('settings.json'),JSON.stringify({director:{scenario:'Japan1998Front',mode:'multiplayer',campaign:'wing',minutes_per_day:60,listen:base}}))
writeFileSync(file('players.json'),JSON.stringify(Object.fromEntries(players.map((key,i)=>['pilot'+i,key]))),{mode:0o600})
writeFileSync(file('project.godot'),'config_version=5\n[application]\nconfig/name="UFDispatchValidation"\n')
cpSync(new URL('../Client/UnitedFront',import.meta.url),file('UnitedFront'),{recursive:true})
cpSync(new URL('wing_result.gd',import.meta.url),file('wing_result.gd'))
let proc
async function request(i,action='board',body,expected=200){
 const response=await fetch(base+'/v1/'+action,{redirect:'error',method:body?'POST':'GET',headers:{Authorization:'Bearer '+players[i],'X-UF-Client':release,'X-UF-Stock':'0','Content-Type':'application/json'},body:body&&JSON.stringify(body)})
 const text=await response.text()
 assert.equal(response.status,expected,'Unexpected status for '+action)
 return JSON.parse(text)
}
async function start(){
 proc=spawn('dotnet',[dll],{env,windowsHide:true,stdio:['ignore','ignore','inherit']})
 for(let n=0;n<100&&proc.exitCode===null;n++){
  try{return await request(0)}catch(e){if(e.cause?.code!=='ECONNREFUSED')throw e}
  await wait(100)
 }
 throw Error('Director startup failed')
}
async function stop(){
 if(proc?.exitCode===null){const done=once(proc,'exit');proc.kill();await done}
}
const ids=new Set(),seeds=new Set()
async function launch(lead,node,board){
  const accepted=await request(lead,'accept',{mission_id:board.briefings[node].mission_id,request_id:random(16)})
  const p=accepted.plans[node]
  assert(!ids.has(p.mission_id))
  ids.add(p.mission_id)
  assert(!seeds.has(p.seed))
  seeds.add(p.seed)
  const proof=random(32)
  const {team}=await request(lead,'team',{action:'share',mission_id:p.mission_id,proof})
  if(ids.size===1){
   cpSync(new URL('primed_host.gd',import.meta.url),file('primed_host.gd'))

   const before=await request(lead)
   assert.equal(before.world.player_supply,true)
   await request(lead,'claim',{mission_id:p.mission_id,file_hash:p.file_hash,sortie_id:random(16)},409)
   const run=execFileSync(godot,['--headless','--path',dir,'--quit-after','750','--script','primed_host.gd'],
    {input:JSON.stringify(before)+'\n',env:{...env,UF_TEST_URL:base,UF_TEST_PILOT:players[lead]},windowsHide:true,timeout:20000,encoding:'utf8'})
   assert(run.includes('PASS primed host'),'Host loadout check failed')
   const after=await request(lead)
   assert.deepEqual(after.world.supply.global_stock,before.world.supply.global_stock)
   assert.equal(after.team.code,team.code)
   console.log('PASS primed host automatic loadout sync without reservations')
  }
  const boards=[accepted]
  for(let n=0;n<8;n++){
   if(n){
    await request(lead+n,'team',{action:'join',code:team.code,proof,peer:10001+n})
    const member=await request(lead+n,'accept',{mission_id:p.mission_id})
    assert(member.plans[node].body===p.body,'Guest mission differs from leader')
    boards.push(member)
   }
   await request(lead+n,'team',{action:'supply',supply:{model:'j8'}})
  }
  const log=execFileSync(godot,['--headless','--path',dir,'--quit-after','90','--script','wing_result.gd'],{input:JSON.stringify(boards.map(b=>JSON.stringify(b)))+'\n',env,windowsHide:true,timeout:30000,encoding:'utf8'})
  assert(log.includes('PASS queued'),'Wing result check failed')
  const r=JSON.parse(log.split(/\r?\n/).find(line=>line.startsWith('UF_RESULT ')).slice(10))
  const claim={mission_id:r.mission_id,file_hash:r.file_hash,sortie_id:r.sortie_id,wing_peers:r.pilot_rows.slice(1).map(row=>row.peer)}
  await request(lead,'claim',{...claim,file_hash:random(32)},409)
  await request(lead,'claim',claim)
  await request(lead,'result',{...r,file_hash:random(32)},409)
  await request(lead+1,'result',r,409)
  for(const bad of [{events:['unknown']},{events:['uf_clear','uf_extracted']},
    {events:['bonus','bonus']},{special:{tunneler:-1}},{special:{unknown:1}}])
   await request(lead,'result',{...r,...bad},409)
  return {lead,node,p,r}
}
async function settle({lead,node,r}){
  const reports=await Promise.all([request(lead,'result',r),request(lead,'result',r)])
  assert.deepEqual(reports[0],reports[1])
  await request(lead,'result',{...r,file_hash:random(32)},409)
  const report=reports[0]
  assert(report.win&&report.node===node&&report.delta.flight_pilots===8&&report.delta.loadout.war===100)
}
try{
 let board=await start()
 for(const [i,node] of ['hakata','hakata','hakata','oita'].entries()){
  const wing=await launch(0,node,board)
  const {r,p}=wing
  if(i===3){await stop();await start()}
  await settle(wing)
  const boards=await Promise.all(players.slice(0,8).map((_,n)=>request(n)))
  for(const b of boards){
   assert.equal(b.world.wins,i+1)
   assert.equal(b.world.report_count,i+1)
   assert.equal(b.world.pending_flights,0)
   assert.equal(b.world.player_node,node)
   assert.equal(b.world.reports.at(-1).sortie_id,r.sortie_id)
  }
  board=boards[0]
  console.log('PASS',node,p.map_id,'wins',board.world.wins,'8 pilots, concurrent retries, one result')
 }
 // Both lobbies use the same peer numbers. Credit must follow each reserved roster.
 const first=await launch(0,'oita',board)
 const second=await launch(8,'oita',await request(8))
 await Promise.all([settle(first),settle(second)])
 for(const b of await Promise.all(players.map((_,n)=>request(n)))){
  assert.equal(b.world.wins,6)
  assert.equal(b.world.report_count,6)
  assert.equal(b.world.pending_flights,0)
  assert.equal(b.world.player_node,'oita')
  for(const wing of [first,second])
   assert.equal(b.world.reports.filter(r=>r.sortie_id===wing.r.sortie_id).length,1)
 }
 console.log('PASS simultaneous Oita, 16 pilots, 2 wings, 2 wins')
}finally{
 await stop()
 rmSync(dir,{recursive:true,force:true})
}
