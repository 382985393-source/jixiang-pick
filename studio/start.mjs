import {createServer} from 'node:http'
import {readFileSync,writeFileSync,existsSync,mkdirSync,realpathSync} from 'node:fs'
import {spawn} from 'node:child_process'
import {join,resolve} from 'node:path'
import {pathToFileURL} from 'node:url'
import {analyze,trialFix,browserPath,prepare,home} from './src/review.mjs'
import {reportHTML} from './src/report.mjs'
import {improve} from './src/assist.mjs'
import {locate} from './src/agents.mjs'
import {id,root,version,Issue,zip,must,engines,cleanText,str,hash} from './src/base.mjs'
export async function start(inspect=analyze){
 prepare()
 const token=id()+id(),cache=new Map()
 let busy=false,stop,activity=Date.now(),origin,host
 const remember=(review,keep=[])=>{
   const key=id()
   if(cache.size>=12){
     const pinned=Array.isArray(keep)?keep.slice(0,10):[]
     cache.delete([...cache.keys()].find(k=>!pinned.includes(k)))
   }
   cache.set(key,review)
   return {...review,key}
 }
 const server=createServer(async(req,res)=>{
   res.setHeader('Cache-Control','no-store')
   res.setHeader('X-Content-Type-Options','nosniff')
   res.setHeader('Referrer-Policy','no-referrer')
   res.setHeader('Content-Security-Policy',"default-src 'self'; object-src 'none'; frame-ancestors 'none'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; base-uri 'none'; form-action 'none'")
   const reply=(data,status=200)=>{res.writeHead(status,{'Content-Type':'application/json; charset=utf-8'});res.end(JSON.stringify(data))}
   let locked=false
   try{
    must(req.headers.host===host,'confirm')
    const path=req.url.split('?')[0]
    if(req.method==='GET'&&['/','/app.mjs','/commands.mjs','/studio.css','/rules.mjs','/results.mjs'].includes(path)){
      res.setHeader('Content-Type',(path==='/'?'text/html':path.endsWith('css')?'text/css':'text/javascript')+'; charset=utf-8')
      return res.end(readFileSync(join(root,'public',path==='/'?'index.html':path.slice(1))))
    }
    must(req.method==='POST'&&req.headers.origin===origin&&req.headers['x-pick']===token&&req.headers['content-type']==='application/json','confirm')
    activity=Date.now()
    if(path==='/alive')return reply({version,tools:engines.filter(locate)})
    if(path==='/stop'){stop?.abort();return reply({})}
    must(!busy,'busy');locked=busy=true
    const chunks=[];let size=0
    for await(const chunk of req){must((size+=chunk.length)<720000,'tooBig');chunks.push(chunk)}
    const x=JSON.parse(Buffer.concat(chunks))
    if(path==='/scan'||path==='/fix'){
      const controller=stop=new AbortController()
      res.on('close',()=>{if(!res.writableFinished)controller.abort()})
      const original=path==='/fix'?must(cache.get(x.key),'stale'):null
      if(original?.dynamic)must(x.allowScripts===true,'confirm')
      const result=original?await trialFix(original,str(x.selector,360,true),controller.signal):await inspect(x,controller.signal)
      must(!controller.signal.aborted,'stopped')
      return reply(remember(result,x.keep))
    }
    if(path==='/exports'){
      const folder=join(home,'exports')
      must(process.platform==='win32'&&existsSync(folder)&&realpathSync(folder).toLowerCase()===folder.toLowerCase(),'drive')
      const explorer=join(process.env.SystemRoot,'explorer.exe')
      const p=spawn(explorer,[folder],{stdio:'ignore',windowsHide:false})
      await new Promise((ok,no)=>p.once('spawn',ok).once('error',no));p.unref()
      return reply({})
    }
    if(path==='/remember'||path==='/recall'){
      const name=cleanText(str(x.name,90))
      const record=join(home,'project-'+hash(name)+'.json')
      if(path==='/recall'){
        must(existsSync(record),'unknown')
        return reply(JSON.parse(readFileSync(record,'utf8')))
      }
      const product=cleanText(str(x.product,6000,true)),design=cleanText(str(x.design,8000,true))
      must((product||design)&&(!existsSync(record)||x.confirm===true),'confirm')
      must(!existsSync(record)||realpathSync(record).toLowerCase()===record.toLowerCase(),'drive')
      writeFileSync(record,JSON.stringify({product,design}));return reply({})
    }
    const current=must(cache.get(x.key),'stale')
    if(path==='/save'||path==='/report'){
      const report=path==='/report'
      const patch=!report&&current.remote&&current.hasPatch&&!!current.css
      if(!report&&!patch)must(!current.remote&&Object.keys(current.tree).length,'source')
      const before=report&&x.before?must(cache.get(x.before),'stale'):null
      const dir=join(home,'exports')
      mkdirSync(dir,{recursive:true});must(realpathSync(dir).toLowerCase()===dir.toLowerCase(),'drive')
      const name='Pick-'+new Date().toISOString().replace(/\D/g,'').slice(0,14)+'-'+id().slice(0,5)+(report?'.html':patch?'.css':'.zip')
      const output=report?reportHTML(current,before,x.lang,x.images===true):patch?current.css:zip(current.tree)
      writeFileSync(join(dir,name),output,{flag:'wx'})
      return reply({name})
    }
    if(path==='/assist'){
      stop=new AbortController()
      res.on('close',()=>{if(!res.writableFinished)stop?.abort()})
      const out=await improve(current,x,stop.signal)
      return reply({...out,result:out.result===current?null:remember(out.result,x.keep)})
    }
    throw new Issue('invalid')
   }catch(e){
     if(!res.headersSent)reply({error:e instanceof Issue?e.message:'failed'},400)
   }finally{
     if(locked){activity=Date.now();stop=null;busy=false}
   }
 })
 await new Promise((ok,no)=>server.once('error',no).listen(0,'127.0.0.1',ok))
 host='127.0.0.1:'+server.address().port;origin='http://'+host
 const timer=setInterval(()=>{if(!busy&&Date.now()-activity>180000)server.close()},30000)
 timer.unref();server.once('close',()=>clearInterval(timer))
 return {server,token,origin}
}
if(process.argv[1]&&pathToFileURL(resolve(process.argv[1])).href===import.meta.url){
 const {server,token,origin}=await start()
 const lang=process.argv[2]==='en'?'en':'zh'
 try{
   const profile=join(home,'profile-'+lang)
   mkdirSync(profile,{recursive:true})
   must(realpathSync(profile).toLowerCase()===profile.toLowerCase(),'drive')
   const child=spawn(browserPath(),['--app='+origin+'/?lang='+lang+'#'+token,'--user-data-dir='+profile,'--no-first-run','--disable-sync','--disable-background-networking','--disable-extensions','--no-default-browser-check','--window-size=1360,900'],{stdio:'ignore',windowsHide:false,detached:true})
   child.on('error',()=>server.close());child.unref()
 }catch{server.close();process.exitCode=1}
}
