import {localPath,child} from '../Tools/local-paths.mjs'
// Run on a clean source export or an unpacked release. Never echo matched values.
import { relative } from 'node:path'
import { readdirSync, readFileSync } from 'node:fs'


const privateFile=/^(?:\.env(?:\..*)?|players\.json|pair-local-[^/]*\.json|last-war\.json|known_hosts|.*\.(?:local|user)\.json|world\.json(?:\..*)?|settings\.json|uf_[^/]*\.json|credentials\.json|override\.cfg|director\.lock|host\.lock|(?:connection|settings)\.local\..*|\.netrc|\.npmrc|\.envrc|\.git-credentials|\.pypirc|_netrc|authorized_keys|id_dsa|id_ecdsa|id_rsa|id_ed25519|.*\.(?:log|jsonl|token|key|pem|pfx|p12|ppk|jks|keystore|kdbx|age|backup|jwk|p8|env|secrets\.json|bak|dmp|pdb))$/i
const rules=[
  // Include paths with spaces and private profiles on Windows network shares.
  /(?:^|[^a-z0-9_])[a-z]:[\\/]+[^\\/\r\n"<>|]+[\\/]|\\\\[\w.-]+\\(?:Users|home|profiles)\\/i,
  /["'](?:guest_token|pilot_token|setup_key|invite_code|apiKey|clientSecret|accessToken|refreshToken)["']\s*:\s*["'][^"']+["']/i,
  /\b(?:glpat-|npm_|pypi-)[A-Za-z0-9_-]{20,}/,
  /[?&](?:access_token|api_key|token|signature|sig)=[\w.%+-]{12,}/i,
  /\bpilot2?\.[a-f0-9]{32}\.[a-f0-9]{64}\b/i,
  /\b(?:lan|guest)\.[a-f0-9]{48,}\b/i,
  /\b(?:sk-(?:proj-|or-v1-)?|xox[baprs]-)[a-zA-Z0-9_-]{24,}/,
  /["'](?:access_token|refresh_token|client_secret|private_key|authorization)["']\s*:\s*["'][^"']+["']/i,
  /(?:^|[^a-z0-9_])[a-z]:[\\/]+[\w.-]+[\\/]|\/(?:home|Users|mnt)\/[\w.-]+\/|file:\/\/\//i,
  /\b(?:AKIA|ASIA)[A-Z0-9]{16}\b|\beyJ[\w-]{10,}\.[\w-]{8,}\.[\w-]{8,}/,
  /\b(?:api[_-]?key|access[_-]?token|refresh[_-]?token|client[_-]?secret|password|passphrase)\s*=\s*["'][^"']{8,}["']/i,
  /-----BEGIN (?:[A-Z0-9 ]+ )?PRIVATE KEY-----/,
  /(?:gh[pousr]_|github_pat_)[a-zA-Z0-9_]{20,}/,
  /Bearer\s+(?:guest\.)?[a-zA-Z0-9._-]{24,}/i,
  /["'](?:invite|token|password|token_file|api_key|secret)["']\s*:\s*["'][^"']+["']/i,
  /https?:\/\/[^/\s:@]+:[^/\s@]+@/i
]
const root=localPath(process.argv[2]||'.')
function scan(dir){
  for(const entry of readdirSync(dir,{withFileTypes:true})){
    const path=child(dir,entry.name)
    if(entry.isDirectory()){
      if(entry.name!=='.git')scan(path)
      continue
    }
    // Only the generated manager package may include the public autoload template.
    if(relative(root,path).split('\\').join('/')==='manager/override.cfg' &&
       readFileSync(path,'utf8')===readFileSync(new URL('../Tools/Manager/override.cfg.template',import.meta.url),'utf8'))continue
    if(privateFile.test(entry.name))throw Error('Private file type in export: '+relative(root,path))
    if(!['LICENSE','.gitignore','.gitattributes','VERSION'].includes(entry.name)&&!/\.(?:md|txt|gd|cs|csproj|json|js|mjs|html|yml|yaml|cmd|bat|ps1|sh|cfg|ini|xml|config|template|css|svg|toml|properties)$/i.test(path))continue
    const raw=readFileSync(path,'utf8')
    const text=/[\\/]lang[\\/].+\.json$/.test(path)?raw.replace(/"invite"\s*:/g,'"invite_label":'):raw
    if(entry.name==='connection.json'){
      const config=JSON.parse(text)
      if(config.url!=='http://127.0.0.1:5088'||config.token_file||config.invite||Object.keys(config).some(k=>!['url','token_file','poll_seconds'].includes(k)))throw Error('Non-default client profile')
    }
    text.split(/\r?\n/).forEach((line,i)=>{
      if(rules.some(pattern=>pattern.test(line)))throw Error('Review sensitive content at '+relative(root,path)+' line '+(i+1))
    })
  }
}
scan(root)
console.log('PASS public file checks')
