import { spawn, execFileSync } from 'node:child_process'
import { mkdtempSync, readFileSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { resolve, join } from 'node:path'
import { once } from 'node:events'
import https from 'node:https'
import assert from 'node:assert/strict'

const state=mkdtempSync(join(tmpdir(),'uf-test-'))
const file=name=>join(state,name)
const openssl=(...args)=>execFileSync('openssl',args,{cwd:state,stdio:'pipe'})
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
    {env:{...process.env,UF_STATE:state,UF_PFX_PASSWORD:'temporary-test'},stdio:['ignore','pipe','inherit']})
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
function board(token){
  return new Promise((resolve,reject)=>{
    https.get('https://127.0.0.1:15443/v1/board',{
      ca:readFileSync(file('cert.pem')),headers:{Authorization:'Bearer '+token}
    },res=>{res.resume();resolve(res.statusCode)}).on('error',reject)
  })
}
try {
  openssl('req','-x509','-newkey','rsa:2048','-nodes','-days','1','-subj','/CN=localhost','-addext','subjectAltName=IP:127.0.0.1','-keyout','test.key','-out','cert.pem')
  openssl('pkcs12','-export','-inkey','test.key','-in','cert.pem','-out','hosted.pfx','-passout','pass:temporary-test')
  await start(true)
  assert.equal((await fetch(origin+'/manage')).status,403)
  assert.equal((await admin('/save',{},'https://example.org')).status,403)
  const {current,templates}=await (await admin()).json()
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
  assert.deepEqual(await Promise.all([one,two,old,revoked,solo].map(board)),[200,200,401,401,401])
  for(let i=1;i<30;i++) assert.equal(await board(one),200)
  assert.equal(await board(one),429)
  assert.equal(await board(two),200)
  await stop()
  await start(true)
  assert.equal((await admin('/save',current)).status,200)
  current.rules.days++
  assert.equal((await admin('/save',current)).status,400)
  console.log('PASS hosting, TLS, two players, access controls, save compatibility')
} finally {
  await stop()
  rmSync(state,{recursive:true,force:true})
}
