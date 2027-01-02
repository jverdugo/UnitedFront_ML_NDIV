import { spawn } from 'node:child_process'
import { mkdtempSync, readFileSync, writeFileSync, rmSync } from 'node:fs'
import { once } from 'node:events'
import { join, resolve } from 'node:path'
import { tmpdir } from 'node:os'
import { setTimeout as sleep } from 'node:timers/promises'
import { randomUUID } from 'node:crypto'
import assert from 'node:assert/strict'

const root=mkdtempSync(join(tmpdir(),'uf-recovery-'))
const token=randomUUID().replaceAll('-','')
writeFileSync(join(root,'players.json'),JSON.stringify({solo:token}))
const listen='http://127.0.0.1:19591'
writeFileSync(join(root,'settings.json'),JSON.stringify({director:{scenario:'Japan1998',campaign:'test',minutes_per_day:10,player_supply:false,listen}}))
let child,log
async function api(path='board',payload,status=200){

  const response=await fetch(listen+'/v1/'+path,{
    method:payload?'POST':'GET',
    headers:{'X-UF-Client':'0.201.0',Authorization:'Bearer '+token,'Content-Type':'application/json'},
    body:JSON.stringify(payload)
  })
  assert.equal(response.status,status)
  return response.json()
}
async function start(){
  log=''
  child=spawn('dotnet',[resolve(process.argv[2])],{env:{...process.env,UF_STATE:root},stdio:['pipe','pipe','inherit']})
  child.stdout.on('data',data=>log+=data)
  for(let i=0;i<100;i++){
    await sleep(100)
    assert.equal(child.exitCode,null)
    try{return await api()}catch{}
  }
  throw Error('Startup failed')
}
async function end(crash){
  const closed=once(child,'exit',{signal:AbortSignal.timeout(12000)})
  if(crash)child.kill('SIGKILL')
  else child.stdin.write('stop\n')
  const [code]=await closed
  if(!crash)assert.equal(code,0)
}
try{
  const a=await start()
  assert.deepEqual(a.plans,{})
  const offer=Object.values(a.briefings)[0]
  for(const intel of Object.values(a.briefings)){
    assert.equal(intel.body,undefined)
    assert.equal(intel.file_hash,undefined)
    if(intel.confidence===0)assert.equal(intel.enemy,null)
    if(intel.confidence<2){
      assert.equal(intel.waves,null)
      assert.equal(intel.reserves,null)
      assert.deepEqual(intel.regular,{})
      assert.deepEqual(intel.types,{})
    }else{
      assert.deepEqual(Object.keys(intel.regular).sort(),['destroyer','grappler','tank','warrior'])
      assert.equal(Object.values(intel.regular).reduce((total,n)=>total+n,0),intel.waves+intel.reserves)
    }
  }
  const accept=async intel=>api('accept',{mission_id:intel.mission_id})
  const alternate=Object.values(a.briefings)[1]
  if(alternate)assert.deepEqual(Object.keys((await accept(alternate)).plans),[alternate.node])
  const firstRequest={mission_id:offer.mission_id,request_id:randomUUID().replaceAll('-','')}
  const first=(await api('accept',firstRequest)).plans[offer.node]
  assert.deepEqual((await api('accept',firstRequest)).plans[offer.node],first)
  const nextRequest={mission_id:first.mission_id,request_id:randomUUID().replaceAll('-','')}
  const selected=await api('accept',nextRequest)
  assert.deepEqual((await api('accept',nextRequest)).plans,selected.plans)
  assert.notEqual(first.seed,selected.plans[offer.node].seed)
  assert.notEqual(first.mission_id,selected.plans[offer.node].mission_id)
  assert.equal(JSON.parse(first.body).seed,first.seed)
  assert.deepEqual(Object.keys(selected.plans),[offer.node])
  assert.notEqual(a.rev,selected.rev)
  const p=selected.plans[offer.node]
  assert.equal(offer.rank,JSON.parse(p.body).grade)
  assert.deepEqual((await api()).plans,selected.plans)
  const sortie=randomUUID().replaceAll('-','')
  const claim={mission_id:p.mission_id,file_hash:p.file_hash,sortie_id:sortie}
  const wrong=p.file_hash.replace(/^./,x=>x==='0'?'1':'0')
  await api('claim',{...claim,file_hash:wrong},409)
  await api('claim',claim)
  await api('claim',{...claim,file_hash:wrong},409)
  child.stdin.write('save\n')
  for(let i=0;i<60&&!log.includes('Saved war ');i++)await sleep(50)
  assert.ok(log.includes('Saved war '+a.war_id))
  await end(true)
  const b=await start()
  assert.equal(b.server_id,a.server_id)
  assert.equal(b.war_id,a.war_id)
  assert.deepEqual(b.mine,[sortie])
  assert.equal(b.plans[p.node],undefined)
  const result={...claim,win:true,beta:5,flight_kills:5,mbt:0}
  await api('result',{...result,file_hash:wrong},409)
  await api('result',result)
  await api('result',{...result,file_hash:wrong},409)
  await end(false)
  const c=await start()
  assert.equal(c.war_id,a.war_id)
  assert.equal(c.world.reports.length,1)
  await api('result',{...result,file_hash:wrong},409)
  await api('result',result)
  assert.equal((await api()).world.reports.length,1)
  assert.equal(c.plans[p.node],undefined)
  await end(false)
  console.log('PASS save, forced exit, reservation restore, settlement and stop')
}finally{
  if(child&&child.exitCode===null&&!child.signalCode)await end(true)
  rmSync(root,{recursive:true,force:true})
}
