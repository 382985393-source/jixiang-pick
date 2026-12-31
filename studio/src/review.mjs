import {publicPage} from './public-page.mjs'
export {publicPage}
import {join,dirname,relative,resolve,extname,basename} from 'node:path'
import {existsSync,mkdirSync,writeFileSync,readFileSync,realpathSync,mkdtempSync,unlinkSync,rmdirSync} from 'node:fs'
import {createRequire} from 'node:module'
import {execFile} from 'node:child_process'
import {promisify} from 'node:util'
import {must,Issue,files,listFiles,root,hash,nonC} from './base.mjs'
import {proposals,patchedTree,cssFor} from '../public/results.mjs'
import {inspectPage} from '../extension/pick-scan.mjs'
export const base=dirname(root),runtime=join(base,'runtime')
export const home=nonC(resolve(base,'pick-data'))
export const engine=join(base,'vendor','impeccable','impeccable.exe')
export function browserPath(){
 const path=[process.env.ProgramFiles,process.env['ProgramFiles(x86)'],process.env.LOCALAPPDATA].filter(Boolean).flatMap(dir=>['Microsoft/Edge/Application/msedge.exe','Google/Chrome/Application/chrome.exe'].map(p=>join(dir,p))).find(p=>existsSync(p))
 return must(path,'browser')
}
export async function trialFix(review,selector,signal){
 must(review.remote&&review.canPreview&&review.replay,'source')
 const css=cssFor(proposals(review,selector))
 must(css,'noChange')
 const tree=patchedTree({...review,tree:review.replay.tree},selector)
 must(tree,'noChange')
 const after=await reviewTree({}, {...review.replay,tree},signal)
 after.hasPatch=true
 Object.defineProperty(after,'css',{value:css+'\n'})
 return after
}
export function prepare(){
 mkdirSync(home,{recursive:true});must(realpathSync(home).toLowerCase()===home.toLowerCase(),'drive')
 process.env.TEMP=process.env.TMP=process.env.TMPDIR=home
}
const mime={'.html':'text/html','.htm':'text/html','.css':'text/css','.js':'application/javascript','.mjs':'application/javascript','.json':'application/json','.svg':'image/svg+xml'}
const keyOf=path=>decodeURIComponent(path.pathname).replace(/^\/+/,'')||'index.html'
export function sources(raw){
 const out=files(listFiles(raw))
 must(Object.keys(out).every(s=>/\.(?:html?|css|jsx?|mjs|tsx?|vue|svelte|json|svg|md|txt)$/i.test(s)),'badfile')
 return out
}
const offlineEnv=()=>({...Object.fromEntries(['SystemRoot','WINDIR','PATH','ProgramFiles','TEMP','TMP'].map(k=>[k,process.env[k]])),DO_NOT_TRACK:'1',IMPECCABLE_TELEMETRY:'off',IMPECCABLE_NO_UPDATE_CHECK:'1',NO_COLOR:'1'})
let validated=false
export async function detection(tree){
 const names=Object.keys(tree).filter(k=>/\.(?:html?|css|jsx?|tsx?|vue|svelte|mjs)$/i.test(k))
 if(!names.length)return {issues:[],skipped:true,total:0}
 if(!validated)validated=must(hash(readFileSync(engine))==='0cbb395f0543e1d68fa7b5b56a8eb95e1bf6c15d6ad22b8ada87a8e377ca0304','engine')
 const cwd=mkdtempSync(join(home,'review-'))
 const created=[],dirs=new Set()
 try{
 for(const name of names){
   const path=join(cwd,name)
   mkdirSync(dirname(path),{recursive:true})
   for(let d=dirname(path);d!==cwd;d=dirname(d))dirs.add(d)
   // Limit linked files to CSS already supplied in this input.
   const text=tree[name].replace(/\b(href|src)\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s>]+))/gi,(all,key,d,s,u)=>{
     const link=d||s||u||''
     if(/^[\p{L}\d_. -]+(?:\/[\p{L}\d_. -]+)*\.css$/u.test(link)&&Object.hasOwn(tree,relative(cwd,resolve(dirname(path),link)).replaceAll('\\','/')))return all
     return key+'=""'
   }).replace(/@import\b[^;\n]*;?/gi,'').replace(/url\s*\([^)]*\)/gi,'url()')
   writeFileSync(path,text,{flag:'wx'});created.push(path)
 }
 try{
   const args=['detect','--no-config','--json','.']
   const {stdout}=await promisify(execFile)(engine,args,{env:offlineEnv(),cwd,timeout:18000,windowsHide:true,maxBuffer:4000000}).catch(e=>{if(e.code===2&&e.stdout)return e;throw e})
   const rows=JSON.parse(stdout)
   must(Array.isArray(rows),'engine')
   return {total:rows.length,issues:rows.slice(0,250).map(r=>{
     const filename=relative(cwd,resolve(cwd,String(r.file))).replaceAll('\\','/')
     return {rule:r.antipattern,title:r.name,description:r.description,file:names.includes(filename)?filename:basename(r.file),line:r.line,severity:r.severity}
   })}
 }catch{throw new Issue('engine')}
 }finally{
   // Dispose only this scan's staging files. Never walk or remove a project directory.
   for(const path of created)if(realpathSync(path)===path&&path.startsWith(cwd+'\\'))unlinkSync(path)
   for(const dir of [...dirs].sort((a,b)=>b.length-a.length))rmdirSync(dir)
   rmdirSync(cwd)
 }
}
export async function render(tree,entry,remote,signal=AbortSignal.timeout(55000)){
 signal.throwIfAborted()
 const {chromium}=createRequire(import.meta.url)(join(runtime,'playwright-core'))
 const executablePath=browserPath()
 const browser=await chromium.launch({executablePath,headless:true,chromiumSandbox:true,args:['--disable-background-networking','--disable-component-update','--no-first-run','--disable-sync','--no-proxy-server','--host-resolver-rules=MAP * ~NOTFOUND']})
 const views=[],blocked=new Set()
 const close=()=>browser.close().catch(()=>{})
 signal.addEventListener('abort',close,{once:true})
 const watchdog=setTimeout(close,48000)
 const scripts=!remote||remote.dynamic===true
 const url=remote?.url||new URL(entry,'https://candidate.invalid/')
 try{
  for(const [width,height] of [[360,800],[768,1024],[1280,900]]){
   const ctx=await browser.newContext({viewport:{width,height},deviceScaleFactor:1.5,offline:true,permissions:[],acceptDownloads:false,serviceWorkers:'block',javaScriptEnabled:scripts})
   const page=await ctx.newPage()
   let count=0,errors=0
   page.on('pageerror',()=>errors++)
   page.on('popup',p=>p.close().catch(()=>{}))
   await ctx.routeWebSocket('**/*',ws=>ws.close())
   page.on('requestfailed',req=>blocked.add(req.url()))
   await ctx.route('**/*',async r=>{
     try{
       const req=r.request(),u=new URL(req.url()),type=req.resourceType()
       const allowed=req.frame()===page.mainFrame()&&req.method()==='GET'&&u.origin===url.origin&&!u.username&&!u.password&&++count<180
       let response
       if(allowed&&type==='document'&&u.href===url.href&&req.frame()===page.mainFrame())response={type:'text/html',body:tree[entry]}
       else if(allowed&&type!=='document'){
         if(remote)response=await remote.asset(u,type)
         else{
           const key=keyOf(u),mimeType=mime[extname(key).toLowerCase()]
           if(mimeType&&Object.hasOwn(tree,key))response={type:mimeType,body:tree[key]}
         }
       }
       if(!response){blocked.add(req.url());return await r.abort()}
       const csp="default-src 'none'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; base-uri 'none'; form-action 'none'; frame-src 'none'; worker-src 'none'; "+(!scripts?"script-src 'none'":"script-src 'self' 'unsafe-inline'; connect-src 'self'")
       await r.fulfill({status:200,contentType:response.type,body:response.body,headers:{'Content-Security-Policy':csp,'X-Content-Type-Options':'nosniff','Referrer-Policy':'no-referrer'}})
     }catch{await r.abort().catch(()=>{})}
   })
   await page.goto(url.href,{waitUntil:'load',timeout:14500})
   if(remote?.dynamic)await page.waitForLoadState('networkidle',{timeout:2400}).catch(()=>{})
   if(remote?.dynamic)await page.waitForTimeout(350)
   await page.evaluate(()=>Promise.race([document.fonts.ready.then(()=>true),new Promise(ok=>setTimeout(()=>ok(false),1500))]))
   const missing=await page.evaluate(()=>[...document.querySelectorAll('img[src],link[rel="stylesheet"]')].filter(el=>el.localName==='img'?!el.naturalWidth:!el.sheet).slice(0,200).map(el=>(el.currentSrc||el.src||el.href||'').slice(0,2048)))
   for(const key of missing)blocked.add(key)
   const session=await ctx.newCDPSession(page)
   const {frameTree}=await session.send('Page.getFrameTree')
   const {executionContextId}=await session.send('Page.createIsolatedWorld',{frameId:frameTree.frame.id,worldName:'pick-review'})
   const measured=await session.send('Runtime.evaluate',{expression:'('+inspectPage.toString()+')()',contextId:executionContextId,returnByValue:true,timeout:6000})
   const scan=must(measured.result?.value,'render')
   await session.detach()
   scan.scriptErrors=errors
   scan.viewport=height
   const full=await page.evaluate(()=>document.documentElement.scrollHeight)
   scan.height=Math.max(height,Math.min(Number.isFinite(full)?full:height,3200))
   scan.cropped=full>scan.height
   scan.image=(await page.screenshot({type:'png',animations:'disabled',clip:{x:0,y:0,width,height:scan.height},fullPage:scan.height>height,timeout:6200})).toString('base64')
   views.push(scan)
   await ctx.close()
  }
 }catch(e){
   if(signal.aborted)throw new Issue('stopped')
   if(e instanceof Issue)throw e
   throw new Issue('render')
 }finally{clearTimeout(watchdog);signal.removeEventListener('abort',close);await close()}
 return {views,blocked:blocked.size}
}
export async function analyze(input,signal=new AbortController().signal){
 prepare()
 const dynamic=input.dynamic===true
 if(dynamic)must(input.url&&input.allowScripts===true,'confirm')
 const remote=input.url?await publicPage(input.url,{dynamic,signal}):null
 return reviewTree(input,remote,signal)
}
export async function reviewTree(input,remote,signal=new AbortController().signal){
 const dynamic=!!remote?.dynamic
 const tree=sources(remote?.tree||input.tree)
 const entry=remote?'index.html':input.entry||Object.keys(tree).find(n=>/^index\.html?$/i.test(n))||Object.keys(tree).find(n=>/\.html?$/i.test(n))
 must(Object.keys(tree).length,'badfile')
 if(entry)must(Object.hasOwn(tree,entry)&&/\.html?$/i.test(entry),'badfile')
 const detector=await detection(tree)
 must(!signal.aborted,'stopped')
 const result=entry?await render(tree,entry,remote,signal):{views:[],blocked:0}
 const review={...result,detector,entry,remote:!!remote,dynamic,redirects:remote?.redirects||0,tree:remote?{}:tree,critical:result.views.reduce((n,v)=>n+v.issues.filter(i=>i.severe).length,0)}
 // Retain only an in-memory replay, never the site's sources in client data or exports.
 if(remote?.cachedAsset){
   review.canPreview=true
   const replay={url:remote.url,tree,asset:remote.cachedAsset,dynamic,redirects:remote.redirects}
   Object.defineProperty(review,'replay',{value:replay})
 }
 return review
}
