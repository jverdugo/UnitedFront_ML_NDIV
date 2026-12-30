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
writeFileSync(join(root,'settings.json'),JSON.stringify({director:{scenario:'Japan1998',campaign:'test',minutes_per_day:10,listen}}))
let child,log
async function api(path='board',payload){

  const response=await fetch(listen+'/v1/'+path,{
    method:payload?'POST':'GET',
    headers:{'X-UF-Client':'0.91.2',Authorization:'Bearer '+token,'Content-Type':'application/json'},
    body:JSON.stringify(payload)
  })
  assert.equal(response.status,200)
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
  const p=Object.values(a.plans)[0]
  const sortie=randomUUID().replaceAll('-','')
  await api('claim',{mission_id:p.mission_id,file_hash:p.file_hash,sortie_id:sortie})
  child.stdin.write('save\n')
  for(let i=0;i<60&&!log.includes('Saved war ');i++)await sleep(50)
  assert.ok(log.includes('Saved war '+a.war_id))
  await end(true)
  const b=await start()
  assert.equal(b.server_id,a.server_id)
  assert.equal(b.war_id,a.war_id)
  assert.deepEqual(b.mine,[sortie])
  assert.equal(b.plans[p.node],undefined)
  await api('result',{mission_id:p.mission_id,file_hash:p.file_hash,sortie_id:sortie,win:true,beta:5,flight_kills:5,mbt:0})
  await end(false)
  const c=await start()
  assert.equal(c.war_id,a.war_id)
  assert.equal(c.world.reports.length,1)
  assert.equal(c.plans[p.node],undefined)
  await end(false)
  console.log('PASS save, forced exit, reservation restore, settlement and stop')
}finally{
  if(child&&child.exitCode===null&&!child.signalCode)await end(true)
  rmSync(root,{recursive:true,force:true})
}
