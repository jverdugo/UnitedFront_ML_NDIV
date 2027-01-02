// Opt-in test on a private interface. Only this machine's own address is allowed.
import {networkInterfaces,tmpdir} from 'node:os'
import {mkdtempSync,writeFileSync,readFileSync,rmSync} from 'node:fs'
import {join,resolve} from 'node:path'
import {spawn} from 'node:child_process'
import {randomBytes} from 'node:crypto'
import {once} from 'node:events'
import assert from 'node:assert/strict'
const ip=Object.values(networkInterfaces()).flat().find(a=>a.family==='IPv4'&&/^(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.)/.test(a.address))?.address
assert.ok(ip,'A private adapter is required')
const state=mkdtempSync(join(tmpdir(),'uf-lan-'))
const director={...JSON.parse(readFileSync('Engine/director.json')),mode:'multiplayer',listen:'http://127.0.0.1:25088'}
const solo=randomBytes(32).toString("hex")
writeFileSync(join(state,"players.json"),JSON.stringify({solo}))
const token=randomBytes(32).toString('hex')
const board=(port,key)=>fetch('http://'+(port===25089?ip:'127.0.0.1')+':'+port+'/v1/board',{headers:{Authorization:'Bearer '+key,'X-UF-Client':'0.201.0'},signal:AbortSignal.timeout(3000)})
async function run(lanPeers,allowed){
 writeFileSync(join(state,'settings.json'),JSON.stringify({director,lan:true,lanAddress:ip,lanPort:25089,lanPeers}))
 const p=spawn('dotnet',[resolve(process.argv[2])],{env:{...process.env,UF_STATE:state},stdio:['pipe','pipe','inherit']})
 const exit=once(p,'exit')
 try{
  let log=''
  p.stdout.on('data',b=>log+=b)
  for(let i=0;i<100&&!log.includes('Commands:')&&p.exitCode===null;i++)await new Promise(r=>setTimeout(r,100))
  assert.ok(log.includes('Commands:'))

  assert.equal((await board(25088,solo)).status,200)
  for(const key of [solo,'guest.'+token,token])assert.equal((await board(25089,key)).status,403)
  assert.equal((await board(25088,'lan.'+token)).status,401)
  const reply=await board(25089,'lan.'+token)
  assert.equal(reply.status,allowed?200:403)
  if(allowed)assert.equal((await reply.json()).mode,'multiplayer')
 }finally{
  if(p.exitCode===null)p.stdin.end('stop\n')
  await exit
 }
}
try{
 await run(ip,true)
 await run(ip==='10.0.0.1'?'10.0.0.2':'10.0.0.1',false)
 console.log('PASS LAN guest, source restrictions and credential isolation')
}finally{rmSync(state,{recursive:true,force:true})}
