import {localPath,child} from '../Tools/local-paths.mjs'
// Run on a clean source export or an unpacked release. Never echo matched values.
import { readdirSync, readFileSync } from 'node:fs'


const privateFile=/^(?:\.env(?:\..*)?|players\.json|world\.json(?:\..*)?|settings\.json|uf_connection\.json|uf_board\.json|id_rsa|id_ed25519|.*\.(?:log|jsonl|token|key|pem|pfx|p12|ppk|jks|keystore|bak|dmp|pdb))$/i
const rules=[
  /[A-Z]:[\\/]+(?:users|games|downloads|documents and settings)[\\/]+|\/(?:home|Users)\/[\w.-]+\//i,
  /-----BEGIN (?:[A-Z0-9 ]+ )?PRIVATE KEY-----/,
  /(?:gh[pousr]_|github_pat_)[a-zA-Z0-9_]{20,}/,
  /Bearer\s+(?:guest\.)?[a-zA-Z0-9._-]{24,}/i,
  /["'](?:invite|token|password|token_file|api_key|secret)["']\s*:\s*["'][^"']+["']/i,
  /https?:\/\/[^/\s:@]+:[^/\s@]+@/i
]
function scan(dir){
  for(const entry of readdirSync(dir,{withFileTypes:true})){
    const path=child(dir,entry.name)
    if(entry.isDirectory()){
      if(entry.name!=='.git')scan(path)
      continue
    }
    if(privateFile.test(entry.name))throw Error('Private file type in export: '+path)
    if(!/\.(?:md|txt|gd|cs|csproj|json|js|mjs|html|yml|yaml|cmd|bat|ps1|sh|cfg|ini|xml|config)$/i.test(path))continue
    const raw=readFileSync(path,'utf8')
    const text=/[\\/]lang[\\/].+\.json$/.test(path)?raw.replace(/"invite"\s*:/g,'"invite_label":'):raw
    if(entry.name==='connection.json'){
      const config=JSON.parse(text)
      if(config.url!=='http://127.0.0.1:5088'||config.token_file||config.invite)throw Error('Non-default client profile')
    }
    text.split(/\r?\n/).forEach((line,i)=>{
      if(rules.some(pattern=>pattern.test(line)))throw Error('Review sensitive content at '+path+' line '+(i+1))
    })
  }
}
scan(localPath(process.argv[2]||'.'))
console.log('PASS public file checks')
