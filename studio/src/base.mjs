import {randomBytes,createHash} from 'node:crypto'
import {resolve,join,dirname,isAbsolute,extname} from 'node:path'
import {fileURLToPath} from 'node:url'
import {readFileSync,existsSync,mkdirSync,lstatSync,realpathSync} from 'node:fs'
import {crc32} from 'node:zlib'
export const root = dirname(dirname(fileURLToPath(import.meta.url)))
export const version='2.1.1'
export const id = () => randomBytes(10).toString('hex')
export const hash = data => createHash('sha256').update(data).digest('hex')
export const day = (ms=Date.now())=>{const d=new Date(ms);return [d.getFullYear(),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0')].join('-')}
export const local = (name, fallback='')=>existsSync(join(root,name+'.local'))?readFileSync(join(root,name+'.local'),'utf8').trim():fallback
export class Issue extends Error {}
export function must(v,why='invalid'){if(!v)throw new Issue(why);return v}
export function err(e){return e instanceof Issue?e.message:'internal'}
export function str(x,n=1000,opt=false){if(opt && (x==null || x==='')) return '';must(typeof x==='string' && x.length<=n && (opt||x.trim())&&!x.includes('\0'));return x.trim()}
export function num(x,min,max){must(Number.isInteger(x)&&x>=min&&x<=max);return x}
export function one(x,list){must(list.includes(x));return x}
export function arr(x,n){must(Array.isArray(x)&&x.length<=n);return x}
export const engines=['codex','agy','claude']
export function publicRepo(value){
  const s=String(value).trim().replace(/^https:\/\/github\.com\//i,'').replace(/\/$/,'').replace(/\.git$/i,'')
  return /^[a-z0-9][\w-]{0,38}\/[a-z0-9_.-]{1,100}$/i.test(s)&&!s.includes('..')&&!s.endsWith('.')?s:''
}
export const sensitive = t=>/(?:-----BEGIN [^-\n]*PRIVATE KEY|(?:gh[pousr]_|github_pat_|sk-(?:proj-)?|AKIA)[a-zA-Z0-9_-]{16,}|(?:api[_-]?key|access[_-]?token|password|secret|authorization)["']?\s*[:=]\s*["']?(?:bearer\s+)?[\w+./-]{12,}|https?:\/\/[^/\s:]+:[^\s/]+@|[a-z]:[\\/]users[\\/][^\\/\s]+[\\/])/i.test(t)
export function cleanText(s){must(!sensitive(s),'sensitive');return s}
export function fileName(s){
 must(typeof s==='string'&&s.length<=175&&/^[\p{L}\p{N} _./@+-]+$/u.test(s)&&s.split('/').every(p=>p&&!p.startsWith('.')&&!p.endsWith('.')&&p===p.trim()&&!/^(?:nul|prn|aux|con|com\d|lpt\d)(?:\.|$)/i.test(p)&&!/^(?:node_modules|dist|__pycache__|vendor|runtime|credentials.*|secrets?.*|id_rsa.*|desktop\.ini|autorun\.inf|AGENTS\.md|CLAUDE\.md|GEMINI\.md)$/i.test(p)),'badfile')
 must(/\.(?:html?|css|js|mjs|cjs|tsx?|jsx|vue|svelte|py|rs|go|java|cs|c|cpp|h|sql|json|txt|md|xml|yml|yaml|toml|csv|svg)$/i.test(s),'badfile')
 return s
}
export function files(input,max=120){
 const out=Object.create(null),seen=new Set()
 for(const item of arr(input,max)){
   const name=fileName(item.name)
   must(!seen.has(name.toLowerCase())&&typeof item.text==='string'&&!item.text.includes('\0'),'badfile')
   seen.add(name.toLowerCase());out[name]=cleanText(item.text)
 }
 must(Buffer.byteLength(JSON.stringify(out))<=540000,'tooBig')
 return out
}
export const listFiles=obj=>Object.entries(obj).map(([name,text])=>({name,text}))
export const digest=obj=>hash(JSON.stringify(Object.keys(obj).sort().map(k=>[k,obj[k]])))
export function nonC(p){
 must(isAbsolute(p)&&!/^c:|^\\\\/i.test(p),'drive')
 return p
}
export function zip(entries){
 const dirs=[],bodies=[];let offset=0
 for(const [name,content] of Object.entries(entries)){
   const key=Buffer.from(name),body=Buffer.from(content),crc=crc32(body),h=Buffer.alloc(30),d=Buffer.alloc(46)
   h.writeUInt32LE(0x04034b50);h.writeUInt16LE(20,4);h.writeUInt16LE(2048,6);h.writeUInt16LE(33,12)
   h.writeUInt32LE(crc,14);h.writeUInt32LE(body.length,18);h.writeUInt32LE(body.length,22);h.writeUInt16LE(key.length,26)
   d.writeUInt32LE(0x02014b50);d.writeUInt16LE(20,4);h.copy(d,6,4);d.writeUInt32LE(offset,42)
   bodies.push(h,key,body);dirs.push(d,key);offset+=h.length+key.length+body.length
 }
 const end=Buffer.alloc(22);end.writeUInt32LE(0x06054b50);end.writeUInt16LE(dirs.length/2,8);end.writeUInt16LE(dirs.length/2,10)
 end.writeUInt32LE(dirs.reduce((s,b)=>s+b.length,0),12);end.writeUInt32LE(offset,16)
 return Buffer.concat([...bodies,...dirs,end])
}

