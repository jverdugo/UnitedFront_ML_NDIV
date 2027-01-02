import { randomBytes } from 'node:crypto'
import { spawn, execFileSync } from 'node:child_process'
import { existsSync, readdirSync, mkdtempSync, readFileSync, writeFileSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { resolve, join } from 'node:path'
import { once } from 'node:events'
import { gunzipSync } from 'node:zlib'
import net from 'node:net'
import https from 'node:https'
import assert from 'node:assert/strict'
const release=readFileSync(new URL('../VERSION',import.meta.url),'utf8').trim()
const future='999.0.0' // Synthetic unsupported client version for the local setup API

const randomSecret=()=>randomBytes(32).toString('hex')
const pfxPassword=randomSecret()
const state=mkdtempSync(join(tmpdir(),'uf-test-'))
const file=name=>join(state,name)
const openssl=(...args)=>execFileSync('openssl',args,{cwd:state,stdio:'pipe',env:{...process.env,UF_PFX_PASSWORD:pfxPassword}})
const origin='http://127.0.0.1:5090'
let server, key
async function stop(){
  if(server && server.exitCode===null && !server.signalCode){
    const exit=once(server,'exit')
    server.kill()
    await exit
  }
}
async function start(setup){
  server=spawn('dotnet',[resolve(process.argv[2]),...(setup?['--setup']:[])],
    {env:{...process.env,UF_STATE:state,UF_PFX_PASSWORD:pfxPassword},stdio:['pipe','pipe','inherit']})
  let log=''
  server.stdout.on('data',chunk=>log+=chunk)
  for(let i=0;i<100;i++){
    await new Promise(r=>setTimeout(r,100))
    if(server.exitCode!==null) throw Error('Director exited')
    key=log.match(/setup key: ([a-f0-9]+)/)?.[1]
    if(setup&&!key) continue
    try {
      const res=await fetch(setup?origin:'http://127.0.0.1:15088/v1/board')
      if(res.status===(setup?200:401)) return
    } catch {}
  }
  throw Error('Startup timeout')
}
const admin=(path='',body,source=origin)=>fetch(origin+'/manage'+path,{
  headers:{Authorization:'Bearer '+key,Origin:source,'Content-Type':'application/json'},
  method:body?'POST':'GET',body:JSON.stringify(body)
})
function board(token,version){
  if(typeof version!=='string')version=release
  return new Promise((resolve,reject)=>{
    https.get('https://127.0.0.1:15443/v1/board',{
      ca:readFileSync(file('cert.pem')),headers:{Authorization:'Bearer '+token,...(version?{'X-UF-Client':version}:{})}
    },res=>{
      if(version && [200,409].includes(res.statusCode)){
        assert.equal(res.headers['x-uf-director'],release)
        assert.equal(res.headers['x-uf-min-client'],release)
      }
      res.resume();resolve(res.statusCode)}).on('error',reject)
  })
}
function request(token,path,body,compress=false){
  return new Promise((resolve,reject)=>{
    const req=https.request('https://127.0.0.1:15443/v1/'+path,{
      ca:readFileSync(file('cert.pem')),method:body?'POST':'GET',
      headers:{...(token==='guest.register'?{'X-UF-Register':'2'}:{}),'X-UF-Client':release,...(compress?{'Accept-Encoding':'gzip'}:{}),Authorization:'Bearer '+token,'Content-Type':'application/json'}
    },res=>{
      const parts=[]
      res.on('data',chunk=>parts.push(chunk))
      res.on('end',()=>{
        const bytes=Buffer.concat(parts)
        const gzip=res.headers['content-encoding']==='gzip'
        const data=(gzip?gunzipSync(bytes):bytes).toString()
        resolve({issued:res.headers["x-uf-pilot"],status:res.statusCode,data:data&&JSON.parse(data),gzip,size:bytes.length,raw:Buffer.byteLength(data)})
      })
    })
    req.on('error',reject)
    req.end(body?JSON.stringify(body):undefined)
  })
}
try {
  openssl('req','-x509','-newkey','rsa:2048','-nodes','-days','1','-subj','/CN=localhost','-addext','subjectAltName=IP:127.0.0.1','-keyout','test.key','-out','cert.pem')
  openssl('pkcs12','-export','-inkey','test.key','-in','cert.pem','-out','hosted.pfx','-passout','env:UF_PFX_PASSWORD')
  await start(true)
  assert.equal((await fetch(origin+'/manage')).status,403)
  assert.equal((await admin('/save',{},'https://example.org')).status,403)
  const {current,templates,online}=await (await admin()).json()
  assert.equal(current.director.player_supply,true)
  current.director.player_supply=false // This test launches without loadout holds.
  assert.equal(online.director.minutes_per_day,120)
  assert.equal(online.director.final_minutes,90)
  assert.equal(online.rules.days,90)
  assert.equal(online.director.mode,'multiplayer')
  assert.equal((await admin('/save',{...current,director:{...current.director,final_minutes:-1}})).status,400)
  assert.equal(current.minimumClientVersion,release)
  for(const minimumClientVersion of ['0.102.0',future]) assert.equal((await admin('/save',{...current,minimumClientVersion})).status,400)
  assert.equal(current.telemetryEnabled,false)
  assert.equal(current.telemetryMinutes,30)
  for(const telemetryMinutes of [0,1441])
    assert.equal((await admin('/save',{...current,telemetryMinutes})).status,400)
  assert.equal(current.director.grace_minutes,90)
  assert.equal(current.director.timeout_outcome,'discard')
  for(const option of [{grace_minutes:0},{grace_minutes:1441},{timeout_outcome:'unknown'}]){
    assert.equal((await admin('/save',{...current,director:{...current.director,...option}})).status,400)
  }
  current.director.listen='http://127.0.0.1:15088'
  Object.assign(current,{requestsPerMinute:30,hosted:true,address:'127.0.0.1',port:15443,rules:templates[current.director.scenario]})
  assert.equal((await admin('/save',{...current,address:'wrong.example'})).status,400)
  const save=await admin('/save',current)
  assert.equal(save.status,200,await save.text())
  const player=async path=>(await (await admin('/player/'+path,{})).json()).invite
  const old=await player('one/create')
  const one=await player('one/rotate')
  const two=await player('two/create')
  const revoked=await player('three/create')
  await player('three/revoke')
  await stop()
  await start(false)
  const solo=readFileSync(file('solo.token'),'utf8')
  assert.equal(readFileSync(file('solo-15088.token'),'utf8'),solo)
  assert.deepEqual(await Promise.all([one,two,old,revoked,solo].map(board)),[200,200,401,401,401])
  for(let i=1;i<30;i++) assert.equal(await board(one),200)
  assert.equal(await board(one),429)
  assert.equal(await board(two),200)
  await stop()
  const savedSettings=JSON.parse(readFileSync(file('settings.json'),'utf8'))
  savedSettings.minimumClientVersion='0.102.0'
  writeFileSync(file('settings.json'),JSON.stringify(savedSettings))
  await start(true)
  const upgraded=(await (await admin()).json()).current
  assert.equal(upgraded.minimumClientVersion,release)
  assert.equal(upgraded.director.campaign,current.director.campaign)
  assert.equal((await admin('/save',current)).status,200)
  const legacy='guest.'+randomSecret()
  assert.equal(current.allowGuests,false)
  current.allowGuests=true
  assert.equal((await admin('/save',current)).status,200)
  await stop()
  await start(false)
  assert.equal(await board(two,''),409)
  assert.equal(await board(two,'0.91.1'),409)
  assert.equal(await board(two,'0.102.0'),409)
  assert.equal(await board(two,future),409)
  assert.equal(await board(two,release),200)
  assert.equal(await board(two,'broken'),409)
  assert.equal(await board('guest.short'),401)
  assert.equal(await board(legacy),401)
  const guest=(await request('guest.register','board')).issued
  assert.match(guest,/^pilot2[.][a-f0-9]{32}[.][a-f0-9]{64}[.][a-f0-9]{64}$/)
  assert.equal(await board(guest),200)
  assert.equal((await fetch('http://127.0.0.1:15088/v1/board',{headers:{Authorization:'Bearer '+guest}})).status,401)
  const intel=(await request(one,'board')).data
  assert.deepEqual(intel.plans,{})
  const offer=Object.values(intel.briefings)[0]
  assert.equal(offer.body,undefined)
  const mission=(await request(one,'accept',{action:'accept',mission_id:offer.mission_id})).data.plans[offer.node]
  assert.equal(offer.rank,JSON.parse(mission.body).grade)
  const proof=randomSecret()
  const host=await request(one,'team',{action:'share',proof,mission_id:mission.mission_id})
  assert.equal(host.status,200)
  const code=host.data.team.code
  assert.equal((await request(one,'team',{action:'share',proof,mission_id:mission.mission_id})).data.team.code,code)
  assert.equal((await request(one,'team',{action:'share',proof:randomSecret(),mission_id:mission.mission_id})).status,409)
  assert.equal((await request(guest,'team',{action:'join',code})).status,409)
  assert.equal((await request(guest,'team',{action:'join',code,proof:randomSecret()})).status,409)
  const wing=await request(guest,'team',{action:'join',code,proof})
  assert.equal(wing.status,200)
  assert.equal(wing.data.team.members,2)
  assert.deepEqual(wing.data.plans,{})
  assert.deepEqual(Object.values((await request(guest,'accept',{action:'accept',mission_id:mission.mission_id})).data.plans),[mission])
  const claim={mission_id:mission.mission_id,sortie_id:'a'.repeat(32),file_hash:mission.file_hash}
  assert.equal((await request(guest,'claim',claim)).status,409)
  assert.equal((await request(one,'claim',claim)).status,200)
  assert.deepEqual(Object.values((await request(guest,'board')).data.plans),[mission])
  assert.equal((await request(two,'board')).data.plans[mission.node],undefined)
  const result={...claim,win:true,beta:mission.beta,mbt:0,mlrs:0,flight_kills:0}
  assert.equal((await request(guest,'result',result)).status,409)
  assert.equal((await request(one,'result',result)).status,200)
  const after=(await request(guest,'board')).data
  assert.equal(after.team,null)
  assert.equal(after.world.reports.length,1)
  await stop()
  await start(true)
  current.allowGuests=false
  assert.equal((await admin('/save',current)).status,200)
  await stop()
  await start(false)
  assert.equal(await board(guest),401)
  assert.equal(await board(one),200)
  console.log('PASS guest toggle, team board, host-only claim and single settlement')
  await stop()
  await start(true)
  current.rules.days++
  assert.equal((await admin('/save',current)).status,400)
  console.log('PASS hosting, TLS, two players, access controls, save compatibility')
  current.rules.days--
  current.director.mode='invalid'
  assert.equal((await admin('/save',current)).status,400)
  assert.equal(existsSync(file('telemetry')),false)
  current.telemetryEnabled=true
  current.telemetryMinutes=1
  current.director.mode='multiplayer'
  assert.equal((await admin('/save',current)).status,200)
  await stop()
  await start(false)
  const first=(await request(one,'board')).data
  const second=(await request(two,'board')).data
  assert.equal(first.mode,'multiplayer')
  assert.notEqual(first.war_id,after.war_id)
  assert.equal(first.war_id,second.war_id)
  const pick=async (token,board)=>(await request(token,'accept',{action:'accept',mission_id:board.briefings[mission.node].mission_id})).data
  const [selected,chosen]=await Promise.all([pick(one,first),pick(two,second)])
  const a=selected.plans[mission.node]
  const b=chosen.plans[mission.node]
  assert.notEqual(a.mission_id,b.mission_id)
  assert.notEqual(a.seed,b.seed)
  for(const [before,issued] of [[first,selected],[second,chosen]]){
    const preview=before.briefings[mission.node], brief=issued.briefings[mission.node]
    for(const field of ['regular','types','waves','reserves','pattern','weather','light'])
      assert.deepEqual(brief[field],preview[field])
    const operation=JSON.parse(issued.plans[mission.node].body)
    assert.equal(operation.changes.time_of_day,brief.light)
    assert.equal(operation.changes.weather,brief.weather)
    assert.equal(brief.pattern,brief.confidence===2?operation._uf.pattern:null)
  }
  for(const plan of [a,b]){
    const op=JSON.parse(plan.body)
    assert.equal(op.seed,plan.seed)
    assert.equal(op._uf.mission,plan.mission_id)
  }
  const ticket=(p,id)=>({mission_id:p.mission_id,file_hash:p.file_hash,sortie_id:id.repeat(32)})
  const ta=ticket(a,'c'),tb=ticket(b,'d')
  assert.equal((await request(two,'claim',ta)).status,409)
  assert.equal((await request(one,'claim',ta)).status,200)
  const compact=await request(two,'board?known='+chosen.rev,undefined,true)
  assert.equal(compact.data.rev,chosen.rev)
  assert.equal(compact.data.world,undefined)
  const full=await request(two,'board',undefined,true)
  assert.ok(full.gzip && full.size<full.raw)
  assert.equal(full.data.plans[mission.node].mission_id,b.mission_id)
  console.log('Board bytes raw / gzip / unchanged',full.raw,full.size,compact.size)
  assert.equal((await request(two,'claim',tb)).status,200)
  assert.equal((await request(one,'presence',{})).status,204)
  assert.equal((await request(two,'result',{...tb,win:true,beta:3,flight_kills:0,mbt:0})).status,409)
  const settled=await request(two,'result',{...tb,win:true,beta:3,flight_kills:3,mbt:0})
  assert.equal(settled.status,200)
  assert.equal(settled.data.delta.kills,1)
  assert.equal(settled.data.delta.weight,0.5)
  const next=(await request(two,'board')).data
  assert.notEqual(next.briefings[mission.node].mission_id,b.mission_id)
  assert.equal(next.world.report_count,1)
  // A deliberately invalid TLS record must count without recording peer data.
  await new Promise(resolve=>{
    const s=net.connect(15443,'127.0.0.1',()=>s.end('invalid TLS record'))
    s.on('error',()=>{}).on('close',resolve).resume()
  })
  if(process.env.UF_WAIT_SAMPLE)await new Promise(resolve=>setTimeout(resolve,62000))
  const exited=once(server,'exit')
  server.stdin.end('stop\n')
  await exited
  const lines=readdirSync(file('telemetry')).filter(name=>name.endsWith('.jsonl')).sort().flatMap(name=>readFileSync(file('telemetry/'+name),'utf8').trim().split('\n'))
  assert.ok(!lines.join('').includes(one)&&!lines.join('').includes(two))
  const events=readdirSync(file('telemetry/events')).flatMap(name=>readFileSync(file('telemetry/events/'+name),'utf8').trim().split('\n').map(line=>JSON.parse(line)))
  assert.ok(!JSON.stringify(events).includes(one)&&!JSON.stringify(events).includes(two))
  assert.ok(events.some(e=>e.kind==='claim_rejected')&&events.some(e=>e.kind==='first_heartbeat'))
  assert.ok(events.some(e=>e.kind==='result_rejected'&&e.detail==='invalid_result'))
  assert.equal(events.filter(e=>e.kind==='completed').length,1)
  const sample=JSON.parse(lines[0])
  assert.ok(sample.counts.tls_handshakes>sample.counts.tls_failed && sample.counts.tls_failed>=1,JSON.stringify(sample.counts))
  assert.equal(sample.counts.rejected_results,1)
  assert.equal(sample.shutdown,!process.env.UF_WAIT_SAMPLE)
  assert.equal(sample.clients,2)
  assert.equal(sample.slots,1)
  assert.equal(sample.counts.peak_slots,2)
  assert.equal(sample.counts.claims,2)
  assert.equal(sample.counts.normalized,1)
  assert.equal(sample.mean_weight,0.5)
  assert.ok(sample.generated_per_min>0&&sample.counts.response_body_bytes>0&&sample.counts.request_body_bytes>0)
  assert.ok(JSON.parse(lines.at(-1)).shutdown)
  console.log('PASS opt-in aggregate telemetry',lines.length,'samples')
  console.log('PASS mode selection, isolated save, independent claims and replacement mission')
} finally {
  await stop()
  rmSync(state,{recursive:true,force:true})
}
