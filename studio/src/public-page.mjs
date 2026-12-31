import {lookup} from 'node:dns/promises'
import {request} from 'node:https'
import {Issue,must,cleanText} from './base.mjs'
import {pageURL,publicIP} from './brief.mjs'

const redirectCodes=new Set([301,302,303,307,308])
function read(url,ip,ms,limit,signal){
 return new Promise((ok,no)=>{
   const req=request(url,{agent:false,family:4,lookup:(_h,_o,cb)=>cb(null,ip,4),
    headers:{'User-Agent':'PickStudio/2.1','Accept-Encoding':'identity'},
    signal:AbortSignal.any([signal,AbortSignal.timeout(ms)])},res=>{
     const status=res.statusCode
     if(redirectCodes.has(status)){
       ok({location:res.headers.location||''});res.destroy();return
     }
     if(status!==200){
       no(new Issue([401,403,429].includes(status)?'denied':status===404?'notFound':'network'))
       res.destroy();return
     }
     const mime=String(res.headers['content-type']||'').toLowerCase()
     const chunks=[];let size=0
     res.on('error',no)
     res.on('data',b=>{if((size+=b.length)>limit){no(new Issue('tooBig'));res.destroy()}else chunks.push(b)})
     res.on('end',()=>ok({type:mime.split(';')[0].trim(),charset:mime.match(/charset\s*=\s*["']?([\w-]+)/)?.[1],body:Buffer.concat(chunks)}))
   })
   req.on('error',no);req.end()
 })
}
async function addresses(host,resolve,signal){
 const timeout=AbortSignal.any([signal,AbortSignal.timeout(6500)])
 timeout.throwIfAborted()
 let cancel
 try{
   const result=await Promise.race([resolve(host,{all:true,family:4}),new Promise((_,reject)=>{
    cancel=()=>reject(new Issue(signal.aborted?'stopped':'dns'))
    timeout.addEventListener('abort',cancel,{once:true})
   })])
   must(result.length,'dns')
   must(result.every(a=>publicIP(a.address)),'badURL')
   return [...new Set(result.map(a=>a.address))].slice(0,2)
 }catch(e){throw e instanceof Issue?e:new Issue('dns')}
 finally{timeout.removeEventListener('abort',cancel)}
}
export async function publicPage(value,{dynamic=false,signal=AbortSignal.timeout(65000),resolve=lookup,fetchPinned=read}={}){
 let url=pageURL(value),ip,main
 const visited=new Set(),pinned=new Map()
 const budget=AbortSignal.timeout(25000)
 const signalMain=AbortSignal.any([signal,budget])
 for(let hop=0;hop<=3;hop++){
   must(!visited.has(url.href),'redirect')
   visited.add(url.href)
   const host=url.hostname
   if(!pinned.has(host))pinned.set(host,await addresses(host,resolve,signalMain))
   const choices=pinned.get(host)
   for(const candidate of choices){
     try{
       ip=candidate;main=await fetchPinned(url,ip,9000,475000,signalMain);break
     }catch(e){
       if(signal.aborted)throw new Issue('stopped')
       if(e instanceof Issue)throw e
       if(!signalMain.aborted&&candidate!==choices.at(-1)&&['ETIMEDOUT','ENETUNREACH','EHOSTUNREACH','ECONNREFUSED','ABORT_ERR'].includes(e.code))continue
       throw new Issue(['ETIMEDOUT','ABORT_ERR'].includes(e.code)?'siteTimeout':'network')
     }
   }
   if(!Object.hasOwn(main,'location'))break
   must(hop<3&&main.location,'redirect')
   try{url=pageURL(new URL(main.location,url).href)}catch{throw new Issue('redirect')}
 }
 must(main.type==='text/html','notHTML')
 let html
 try{html=new TextDecoder(main.charset||'utf-8').decode(main.body)}catch{throw new Issue('encoding')}
 const text=cleanText(html)
 let remaining=48,bytes=7500000
 const cache=new Map()
 return {url,tree:{'index.html':text},dynamic,redirects:visited.size-1,
   cachedAsset(u,type){return cache.get(type+' '+u.href)},
   async asset(u,type){
   if(u.origin!==url.origin||u.username||u.password||u.href.length>1600||signal.aborted)return
   const js=type==='script',json=type==='fetch'||type==='xhr'
   if(js||json){
     if(!dynamic||!(js?/\.m?js$/i:/\.json$/i).test(u.pathname))return
   }else if(!['stylesheet','image','font'].includes(type))return
   const key=type+' '+u.href
   if(cache.has(key))return cache.get(key)
   if(remaining--<=0||bytes<=0)return
   const job=fetchPinned(u,ip,5000,js?1400000:650000,signal).then(a=>{
     if(!a.body||!a.type)return
     const valid=js?/^(?:application|text)\/(?:java|ecma)script$/:json?/^application\/json$/:
      type==='stylesheet'?/^text\/css$/:type==='font'?/^font\/woff2?$/:/^image\/(?:png|jpeg|webp|gif|svg\+xml|avif)$/
     if(!valid.test(a.type)||(bytes-=a.body.length)<0)return
     return a
   }).catch(()=>null)
   cache.set(key,job);return job
 }}
}
