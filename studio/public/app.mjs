import {commands,isReport,isMemory,variant,labels as designs} from './commands.mjs'
import {proposals,patchedTree,comparison,uniqueCount,groupIssues} from './results.mjs'
import {labelsZH} from './rules.mjs'
const $=id=>document.getElementById(id),text=(id,s)=>$(id).textContent=s
const token=location.hash.slice(1)||sessionStorage.getItem('pick')
if(token)sessionStorage.setItem('pick',token)
history.replaceState(null,'',location.pathname+location.search)
const en=new URLSearchParams(location.search).get('lang')==='en'
const T=(zh,eng)=>en?eng:zh
const countLabel=(n,singular,plural=singular+'s')=>n+' '+(n===1?singular:plural)
const h=x=>String(x??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))
const select=(id,items)=>$(id).replaceChildren(...items.map(([value,title])=>new Option(title,value)))
const msg=(s,bad=false)=>{text('status',s);$('status').className=bad?'bad':''}
const labels={
 downloadReport:['导出报告','Save report'],dynamicLabel:['动态渲染','Run scripts'],openExports:['打开目录','Open folder'],cancelScan:['停止检查','Stop scan'],
 exportHeading:['导出检查报告','Export review'],reportDescription:['在本机生成独立 HTML，包含问题位置、测量数据和可用的前后对比。','Save a standalone HTML file locally with locations, measurements and available comparisons.'],imagesLabel:['附带页面截图，分享前注意隐私','Include screenshots. Check privacy before sharing.'],createReport:['保存报告','Save report'],
 title:['小挑设计台','Pick Studio'],sample:['载入示例','Example'],language:['English','中文'],save:['导出副本','Export copy'],urlLabel:['网址','URL'],scan:['检查网页','Inspect URL'],pickFiles:['打开文件','Files'],pickDir:['打开项目','Project'],paste:['编辑源码','Edit source'],deselect:['取消选区','Deselect'],undo:['撤销','Undo'],apply:['采用方案','Apply design'],stylesLabel:['本地方案','Local designs'],variantHelp:['点击截图可选择单个元素。采用后仍可撤销。','Select an element on the screenshot to style it. Applied changes can be undone.'],aiLabel:['AI 设计助手','Design assistant'],engineLabel:['助手','Assistant'],commandLabel:['任务','Action'],goalLabel:['补充要求','Instructions'],repairLabel:['严重问题减少但未清零时再修一次','Retry once if critical issues decrease but remain'],runAI:['确认调用范围','Review request'],stop:['停止','Stop'],memoryLabel:['项目设计规范','Project context'],extract:['提取样式','Extract'],remember:['保存记忆','Save'],recall:['读取记忆','Load'],writeContext:['写入项目副本','Add to copy'],editLabel:['编辑项目副本','Edit project copy'],retest:['预览并重测','Preview and retest'],mode:['© 2026 Jixiang UI Review Contributors · 社区许可 1.0','© 2026 Jixiang UI Review Contributors · Community License 1.0']
}
document.documentElement.lang=en?'en':'zh-CN'
for(const [key,pair] of Object.entries(labels))text(key,T(...pair))
$('closeEditor').ariaLabel=$('closeExport').ariaLabel=T('关闭','Close')
document.title=$('title').textContent+' 2.1.1'
$('goal').placeholder=T('例如，突出主操作，保持原有文案','Emphasize the primary action and keep the original copy')
const errors={
 dns:['找不到该域名。请检查拼写，或用扩展检查已打开的网页。','Host not found. Check the spelling or inspect an open tab with the extension.'],
 siteTimeout:['网站响应超时。请稍后重试或导入本地 HTML。','Website timed out. Retry later or import local HTML.'],
 redirect:['跳转地址不受支持或重定向过多。请粘贴最终的公开 HTTPS 地址。','Redirect unsupported or too many hops. Paste the final public HTTPS link.'],
 notHTML:['网址未返回 HTML 页面。请打开网页直链。','This URL did not return HTML. Use a direct page URL.'],
 notFound:['找不到网页。请检查网址路径。','Page not found. Check the URL path.'],
 denied:['站点限制访问。可用扩展检查已打开的页面。','Access restricted. Inspect an open tab with the extension.'],
 encoding:['无法读取网页编码，请导入 UTF-8 文件。','Unsupported page encoding. Import a UTF-8 file.'],
 render:['页面渲染失败。请关闭动态渲染或检查页面脚本。','Rendering failed. Disable scripts or check the page code.'],
 
 source:['请先打开本地项目。网址仅供检查。','Open a local project. URLs are read-only.'],
 badfile:['请检查文件名、格式、编码和文件数量。','Check file names, formats, encoding and count.'],
 tooBig:['超过项目大小或检查上限。请精简输入。','Input or check limit reached. Reduce the input.'],
 selection:['请先在截图上选择一个元素。','Select an element on the screenshot.'],
 badURL:['请输入无参数、无账号信息的公开 HTTPS 网址。','Enter a public HTTPS URL without query or credentials.'],
 network:['无法直接读取公开网页。请核对网址，请使用无需登录的直链。','Check connectivity or use a direct public URL without sign-in.'],
 confirm:['未获授权或会话失效，请重新打开工作台。','Request not authorized. Reopen the studio.'],
 browser:['需要已安装的 Edge 或 Chrome。','Install Edge or Chrome.'],engine:['检测引擎未完成，请核对完整软件包。','The detector did not finish. Check the package.'],
 sensitive:['检测到敏感内容，请脱敏后再试。','Remove sensitive content and try again.'],stale:['检查已过期。请重新载入。','Review expired. Load the project again.'],
 missing:['未检测到助手，请检查本机安装。','Assistant unavailable. Check the installation.'],unknown:['没有找到项目记忆。','No saved context found.'],noChange:['未取得有效修改，保留原版。','No usable changes. Original retained.'],
 stopped:['已停止，调用可能已计费。','Stopped. Usage may still be billed.'],quota:['助手额度不足。','Assistant quota unavailable.'],busy:['正在处理上一项操作。','A request is still running.'],timeout:['调用超时，请核对原记录。','Request timed out. Check the original record.'],
 invalid:['请核对项目名和输入内容。','Check project name and inputs.'],failed:['操作未完成，已保留原版。请检查输入或助手状态。','Operation incomplete. Original retained. Check input or assistant status.']
}
async function api(path,x={}){
 if(['scan','fix','assist'].includes(path)){
   x.keep=[source,current,...saved,...alternates].filter(Boolean).map(r=>r.key)
   $('cancelScan').hidden=path==='assist'
   $('cancelScan').disabled=false
 }
 const response=await fetch('/'+path,{method:'POST',headers:{'Content-Type':'application/json','X-Pick':token},body:JSON.stringify(x)})
 const data=await response.json()
 if(!response.ok)throw Error(data.error)
 return data
}
let actual=false,source=null,current=null,alternates=[],saved=[],width=1280,tab='issues',mode='after',selected='',pending=false,edit={},name='',tools=[],started=0
function setBusy(value){
 pending=value
 for(const el of document.querySelectorAll('button,select,input,textarea'))if(!['stop','cancelScan','closeEditor'].includes(el.id)){
  if(value){el.dataset.was=el.disabled?'1':'';el.disabled=true}
  else if('was' in el.dataset){el.disabled=el.dataset.was==='1';delete el.dataset.was}
 }
}
async function work(fn,message){
 if(pending)return
 setBusy(true)
 started=Date.now()
 const update=()=>msg((message||T('正在检查','Checking'))+' · '+Math.floor((Date.now()-started)/1000)+' s')
 update();const timer=setInterval(update,1000)
 try{await fn()}catch(e){msg(T(...(errors[e.message]||errors.failed)),true)}
 finally{clearInterval(timer);setBusy(false);$('cancelScan').hidden=$('stop').hidden=true;draw()}
}
const scan=(tree,entry)=>api('scan',{tree,entry})
const baseline=()=>source===current?saved[0]:source
const view=r=>r?.views.find(v=>v.width===width)
const count=r=>{
 const items=r.views.flatMap(v=>v.issues),total=uniqueCount(items),severe=uniqueCount(items.filter(i=>i.severe))
 if(!r.views.length)return T('源码 '+r.detector.total+' 项',countLabel(r.detector.total,'source finding'))
 return T('页面 '+total+' 项 · 严重 '+severe,countLabel(total,'page finding')+' · '+severe+' critical')
}
const title=r=>r?.name||(r?.remote?T('网页','Website'):r?.entry||T('源码','Source'))
function syncMemory(r){
 $('product').value=r?.tree['PRODUCT.md']||''
 $('design').value=r?.tree['DESIGN.md']||''
}
function reset(r,project){
 name=project||r.entry||''
 current=source=r;alternates=[];saved=[];selected='';mode='after';tab='issues';text('report','');syncMemory(r)
 select('entry',Object.keys(r.tree).filter(n=>/\.html?$/i.test(n)).map(n=>[n,n]))
 if(r.entry)$('entry').value=r.entry
 $('issues').scrollTop=0
 msg(count(r)+(r.remote?r.dynamic?T(' · 动态只读',' · Dynamic, read-only'):T(' · 静态只读',' · Static, read-only'):''))
}
function preview(r,label){
 r.name=label
 alternates=[r,...alternates.filter(x=>x.name!==label)].slice(0,4)
 current=r;mode=r.views.length?'compare':'diff';selected=''
 $('issues').scrollTop=0
 msg(count(r))
}
function action(id,items,active,fn){
 $(id).replaceChildren(...items.map(([k,t])=>{
  const b=document.createElement('button');b.textContent=t;b.dataset.key=k;b.setAttribute('aria-pressed',String(k===active));b.onclick=()=>{fn(k);draw()};return b
 }))
}
function shot(r,interactive){
 const v=view(r)
 if(!v)return ''
 const fig=document.createElement('figure');fig.style.setProperty('--size',width+'px')
 fig.innerHTML='<figcaption><span>'+h(title(r))+'</span><span>'+h(count(r))+'</span></figcaption><div class="shot"></div>'
 const box=fig.lastChild,img=new Image()
 img.width=width;img.height=v.height;img.alt=title(r)+' '+width+'px';img.src='data:image/png;base64,'+v.image;box.append(img)
 const place=(el,x,y)=>{el.style.left=Math.max(0,Math.min(96,x/width*100))+'%';el.style.top=Math.max(0,Math.min(99,y/v.height*100))+'%'}
 if(interactive){
  img.onclick=e=>{
    const b=img.getBoundingClientRect(),x=(e.clientX-b.x)*width/b.width,y=(e.clientY-b.y)*v.height/b.height
    selected=v.elements.filter(a=>x>=a.x&&y>=a.y&&x<=a.x+a.w&&y<=a.y+a.h).sort((a,b)=>a.w*a.h-b.w*b.h)[0]?.selector||''
    if(selected&&mode!=='before')tab='variants'
    draw()
  }
  const element=v.elements.find(a=>a.selector===selected)
  const rect=element?[element.x,element.y,element.w,element.h]:v.issues.find(i=>i.selector===selected)?.box
  if(rect&&rect[1]<v.height){
    const [x,y,w,height]=rect,mark=document.createElement('span')
    mark.className='mark';place(mark,x,y);mark.style.width=Math.max(0,Math.min(100-x/width*100,w/width*100))+'%';mark.style.height=Math.max(0,Math.min(v.height-y,height)/v.height*100)+'%';box.append(mark)
  }
  if(!selected&&tab==='issues'){
   const used=[]
   v.issues.forEach((i,index)=>{
    const [x,y]=i.box
    if(used.length===15||x<0||x>=width||y<0||y>=v.height||used.some(p=>Math.abs(p[0]-x)<36&&Math.abs(p[1]-y)<36))return
    used.push([x,y]);const pin=document.createElement('button');pin.className='pin';pin.textContent=index+1;pin.title=i[en?'en':'zh'];place(pin,x,y)
    pin.onclick=()=>{selected=i.selector;draw();$('issue'+index)?.scrollIntoView({block:'nearest'})};box.append(pin)
   })
  }
 }
 $('canvas').append(fig)
}
function differences(){
 const a=source.tree,b=current.tree
 const keys=[...new Set([...Object.keys(a),...Object.keys(b)])].filter(k=>a[k]!==b[k])
 const changes=document.createElement('div');changes.className='diff'
 if(!keys.length)changes.textContent=T('当前副本没有改动。','No changes to this copy.')
 for(const k of keys){
   const left=(a[k]||'').split('\n'),right=(b[k]||'').split('\n')
   let i=0,j=0
   while(i<left.length&&left[i]===right[i])i++
   while(j<Math.min(left.length,right.length)-i&&left.at(-1-j)===right.at(-1-j))j++
   const heading=document.createElement('strong');heading.textContent=k+' · L'+(i+1);changes.append(heading)
   for(const [lines,style,prefix] of [[left,'del','− '],[right,'add','+ ']]){
     const block=document.createElement('span');block.className=style
     block.textContent=lines.slice(i,lines.length-j).map(x=>prefix+x).join('\n')
     if(block.textContent)changes.append(block)
   }
 }
 $('canvas').append(changes)
}
function changeSummary(delta){
 if(!delta)return ''
 const groups=[
  [T('重测通过','Verified'),delta.fixed,'good'],[T('仍存在','Remaining'),delta.remaining,''],
  [T('新增','New'),delta.added,'bad'],[T('无法确认','Unverified'),delta.unverified,'']
 ]
 return '<section id="outcome"><h3>'+T('页面重测','Page recheck')+'</h3><div class="changeCounts">'+groups.map(([label,rows,cls])=>'<span class="'+(rows.length?cls:'')+'">'+label+' <strong>'+uniqueCount(rows)+'</strong></span>').join('')+'</div>'+
 (delta.worse.length?'<p class="bad">'+T('存在新增或加重的严重问题，采用前请检查。','New or more severe issues. Check before applying.')+'</p>':'')+
 (delta.unverified.length?'<p>'+T('原元素消失或无法复测的项目不算通过。','Missing elements and incomplete checks stay unverified.')+'</p>':'')+
 groups.filter(([,rows])=>rows.length).map(([label,rows])=>'<details class="outcomeList"><summary>'+label+' · '+uniqueCount(rows)+'</summary>'+groupIssues(rows).map(r=>'<p>'+h(r[en?'en':'zh'])+' · '+r.widths.join(' / ')+' px<br><code>'+h(r.selector)+'</code></p>').join('')+'</details>').join('')+'</section>'
}
function quickRepair(target){
 if(!target||!target.entry||mode==='before'||(target.remote&&!target.canPreview))return ''
 const list=proposals(target,selected)
 if(!list.length)return selected&&proposals(target).length?'<p>'+T('所选元素没有可自动修复项，取消选区可查看全页。','No automatic fix for this selection. Deselect to see the page.')+'</p>':''
 const label=target.remote?T('本地试修','Try CSS'):selected?T('修复选区','Fix selection'):T('一键修复','Quick fix')
 return '<section class="fixPanel"><button type="button" id="quickFix" class="primary">'+label+' · '+list.length+'</button>'+
 '<details><summary>'+T('查看修复项','See changes')+'</summary>'+list.map(i=>'<p>'+h(i[en?'en':'zh'])+' · '+h(i.value)+' → '+h(i.adjustment)+'<br><code>'+h(i.selector)+'</code></p>').join('')+'</details>'+
 '<small>'+(target.remote?T('在缓存副本上预览，不改网站。','Preview cached content without editing the site.'):T('本地修改副本，自动重测三个宽度。','Edit a copy locally and recheck all three widths.'))+'</small></section>'
}
function focusFinding(){
 const mark=$('canvas').querySelector('.mark')
 if(!mark){if(selected)msg(T('该元素在截图范围外，请在完整页面核对。','Outside the capture. Check the full page.'));return}
 mark.scrollIntoView({block:'nearest',inline:'nearest'})
}
function issues(){
 const box=$('issues')
 if(!current){box.innerHTML='<h2>'+T('检查结果','Findings')+'</h2><p>'+T('载入页面后，在截图上定位问题。','Load a page to locate issues on the screenshot.')+'</p>';return}
 const target=mode==='before'?source:current,v=view(target),d=target.detector
 const all=target.views.flatMap(v=>v.issues)
 const critical=uniqueCount(all.filter(i=>i.severe))
 const delta=mode==='before'?null:comparison(baseline(),target)
 box.innerHTML='<h2>'+(v?T('页面问题','Page findings')+' · '+uniqueCount(all)+(critical?' <span class="bad">'+T('严重 '+critical,critical+' critical')+'</span>':''):T('源码检查','Source review'))+'</h2>'+
 (v?'<p class="rollup">'+T('合并同一元素的同类问题。源码另计 '+d.total+' 项。','Grouped by element and rule. '+countLabel(d.total,'source finding')+' listed separately.')+'</p>':'')+
 quickRepair(target)+changeSummary(delta)+
 (target.hasPatch?'<p class="good">'+T('仅预览，原网站未修改。导出 CSS 后请核对选择器。','Preview only. Verify selectors before using the exported CSS.')+'</p>':'')+
 (target.remote?'<p>'+(target.dynamic?T('已运行页面脚本，仅加载支持的同源资源。','Scripts enabled. Supported same-origin resources only.'):T('脚本已禁用。内容缺失时可尝试动态渲染。','Scripts disabled. Try Run scripts if content is missing.'))+(target.redirects?T(' 已跳转 '+target.redirects+' 次。',' Redirects · '+target.redirects):'')+'</p>':'')+
 (target.blocked?'<p class="bad">'+T('有资源未加载，画面可能不完整。','Some assets did not load. Preview may be incomplete.')+' ('+target.blocked+')</p>':'')+
 (v?'<h3>'+width+' px · '+T(v.total+' 项',countLabel(v.total,'issue'))+'</h3>':'<p>'+T('未找到 HTML 入口，仅检查源码。','No HTML entry. Source inspection only.')+'</p>')
 if($('quickFix'))$('quickFix').onclick=()=>work(async()=>{
   let r
   if(target.remote){
     if(target.dynamic&&!confirm(T('在隔离浏览器里重放已缓存的脚本并重测？不会再次访问网站。','Replay cached scripts in isolation and recheck without revisiting the website?'))){msg(count(target));return}
     r=await api('fix',{key:target.key,selector:selected,allowScripts:target.dynamic})
   }else{
     const tree=patchedTree(target,selected)
     if(!tree)throw Error('noChange')
     r=await scan(tree,target.entry)
   }
   const delta=comparison(target,r)
   preview(r,selected?T('选区修复','Selection fix'):T('本地修复','Local fixes'))
   msg(T('重测通过 '+uniqueCount(delta.fixed)+' 项，新增 '+uniqueCount(delta.added)+' 项。',countLabel(uniqueCount(delta.fixed),'verified fix','verified fixes')+', '+countLabel(uniqueCount(delta.added),'new finding')+'.'))
 },T('正在修复并重测','Applying fixes and rechecking'))
 if(v){
  if(v.cropped)box.insertAdjacentHTML('beforeend','<p>'+T('截图仅显示前 3,200 像素。','Capture limited to the first 3,200 pixels.')+'</p>')
  if(v.scriptErrors)box.insertAdjacentHTML('beforeend','<p class="bad">'+T('页面有脚本错误，部分内容可能未显示。','Page script errors may hide content.')+'</p>')
  if(v.limited)box.insertAdjacentHTML('beforeend','<p class="bad">'+T('达到页面检查上限。','Page inspection limit reached.')+'</p>')
  if(!v.total)box.insertAdjacentHTML('beforeend','<p class="good">'+T('当前宽度未发现规则问题。','No rule matches at this width.')+'</p>')
  v.issues.forEach((i,n)=>{
    const el=document.createElement('button');el.id='issue'+n;el.className='finding'
    el.setAttribute('aria-pressed',String(selected===i.selector))
    el.innerHTML=(i.severe?'<b>'+T('严重','Critical')+' </b>':'')+(n+1)+'. '+h(i[en?'en':'zh'])+' '+h(i.value)+'<small>'+h(i.selector)+'</small>'
    el.onclick=()=>{selected=selected===i.selector?'':i.selector;if(mode==='diff')mode='after';draw();focusFinding()}
    box.append(el)
  })
 }
 const head=document.createElement('h3')
 head.textContent=T('源码规则','Source rules')+' · '+(d.skipped?T('未检查','Skipped'):d.total)
 box.append(head)
 if(d.total>d.issues.length){const el=document.createElement('p');el.textContent=T('仅显示前 250 项。','First 250 items shown.');box.append(el)}
 d.issues.forEach(i=>{
  const el=document.createElement('button');el.className='finding'
  el.innerHTML=h(en?i.title:labelsZH[i.rule]||i.title)+'<small>'+h(i.file)+(i.line?' · '+h(i.line):'')+' · '+h(i.rule)+'</small>'+(en?'<small>'+h(i.description)+'</small>':'')
  el.disabled=target.remote||!target.tree[i.file]
  el.onclick=()=>editor(target.tree,i.file,i.line);box.append(el)
 })
}
function draw(){
 if(pending)return
 action('tabs',[['issues',T('问题','Issues')],['variants',T('方案','Designs')],['ai',T('AI 助手','Assistant')],['memory',T('规范','Context')]],tab,k=>tab=k)
 for(const id of ['issues','variants','ai','memory'])$(id).hidden=tab!==id
 const local=!!current&&!current.remote
 const modes=[['before',T('原版','Before')],['after',T('当前','Current')],['compare',T('对比','Compare')],['diff',T('改动','Changes')]]
 action('modes',current?.remote?modes.slice(0,3):modes,mode,k=>{mode=k;selected=''})
 for(const el of $('modes').children)el.disabled=!current||(el.dataset.key!=='after'&&current===source)
 action('widths',[360,768,1280].map(n=>[n,n+'']),width,k=>{width=k;selected=''})
 $('scale').hidden=$('widths').hidden=!current?.views.length||mode==='diff';$('canvas').classList.toggle('actual',actual);text('scale',actual?T('适应','Fit'):'1:1');$('modes').hidden=!current||current.remote&&!current.hasPatch
 $('canvas').setAttribute('aria-label',T('页面预览','Page preview'))
 $('entry').hidden=!local||$('entry').length<2
 $('downloadReport').disabled=!current;$('save').disabled=!local&&!current?.hasPatch;text('save',current?.hasPatch?T('导出 CSS','Export CSS'):T(...labels.save));$('undo').disabled=!saved.length&&current===source;$('apply').disabled=!local||current===source
 $('writeContext').disabled=!local;$('deselect').hidden=!selected
 $('extract').disabled=!view(current)
 text('selection',selected||(!current?T('等待载入','Ready'):current.remote?T('只读网页','Read-only website'):T('选区 · 整页','Selection · Entire page')))
 $('canvas').replaceChildren()
 if(!current){
  $('canvas').innerHTML='<div class="empty"><svg width="48" height="42" viewBox="0 0 48 42" fill="none" stroke="currentColor" stroke-width="2.3"><rect x="2" y="3" width="39" height="31" rx="4"/><path d="M2 12h39M8 8h3m3 0h3M9 19h12M9 25h7"/><circle cx="33" cy="27" r="8" fill="#f3f6f5"/><path d="M39 33l7 7"/></svg><h2>'+T('从一个页面开始','Start with a page')+'</h2><p>'+T('输入公开网址，或打开本地网页项目。载入示例可试用选区修改和方案对比。','Enter a public URL or open a local web project. Try selection and comparison with the example.')+'</p><button id="try" class="primary">'+T('检查示例页面','Inspect example')+'</button></div>'
  $('try').onclick=example
 }else if(mode==='diff')differences()
 else if(!current.views.length)$('canvas').innerHTML='<div class="empty"><h2>'+T('源码检查','Source review')+'</h2><p>'+T('打开 HTML 页面可查看截图。','Open an HTML page for screenshots.')+'</p></div>'
 else{if(mode==='before'||mode==='compare')shot(source,mode==='before');if(mode!=='before')shot(current,true)}
 issues()
 $('styles').replaceChildren()
 const palettes={clean:['#143632','#fff','#006553'],warm:['#432718','#fff9f2','#9b3818'],compact:['#202d41','#f8fafc','#1e4a80']}
 for(const [key,pair] of Object.entries(designs)){
   const b=document.createElement('button');b.dataset.key=key;b.disabled=!local||!current.entry
   b.innerHTML=palettes[key].map(c=>'<span class="swatch" style="background:'+c+'"></span>').join('')+' '+T(...pair)
   b.onclick=()=>work(async()=>{
     const r=await scan(variant(source.tree,source.entry,key,selected),source.entry)
     preview(r,T(...pair)+(selected?T(' · 选区',' · Selection'):''))
   })
   $('styles').append(b)
 }
 $('history').replaceChildren()
 for(const r of alternates){
   const b=document.createElement('button');b.setAttribute('aria-pressed',String(r===current));b.innerHTML=h(title(r))+'<small>'+h(count(r))+'</small>'
   b.onclick=()=>{current=r;mode=r.views.length?'compare':'diff';selected='';draw()};$('history').append(b)
 }
 if(!current||current.remote)text('variantHelp',T('请先打开本地 HTML 项目。','Open a local HTML project first.'))
 else text('variantHelp',T(...labels.variantHelp))
 capability()
}
function capability(){
 const k=$('command').value,visual=$('engine').value==='codex'&&!!current?.views.length
 $('repair').disabled=isReport(k)||isMemory(k)
 $('runAI').disabled=!current||current.remote&&!isReport(k)||!tools.includes($('engine').value)
 text('capability',(!tools.includes($('engine').value)?T('未检测到此助手。','Assistant not detected. '):'')+(visual?T('将发送三个宽度的截图。','Includes three screenshots. '):T('只分析代码和检查数据。','Source and measured data only. '))+(isReport(k)?T('只读评审。','Review only.'):T('修改独立副本。','Edits a copy.')))
}
function example(){
 const sample='<!doctype html><html lang="'+(en?'en':'zh-CN')+'"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>'+T('寄件记录','Dispatches')+'</title><link rel="stylesheet" href="page.css"></head><body><main><h1>'+T('寄件记录','Dispatches')+'</h1><p id="hint">'+T('按日期核对发货记录，选中后导出清单。','Review daily dispatches and export a list.')+'</p><button id="export">'+T('导出清单','Export list')+'</button><h3>'+T('等待寄出','Ready for dispatch')+'</h3><article>'+T('陶瓷杯 · 2 件','Ceramic mugs · 2 items')+'</article><article>'+T('棉布袋 · 6 件','Cotton bags · 6 items')+'</article></main></body></html>'
 work(async()=>reset(await scan({'index.html':sample,'page.css':'body{font:16px system-ui;background:white;color:#243732;margin:32px}main{max-width:720px;margin:auto}h1{font-size:42px;margin-bottom:4px}p{color:#aaaaaa;font-size:11px;margin:4px 0 24px}button{font-size:12px}article{padding:18px 0;border-top:1px solid #ccc}h3{margin-top:36px}'}),T('寄件示例','Dispatch demo')))
}
function editor(tree=current?.tree||{},key='',line=0){
 edit=Object.keys(tree).length?{...tree}:{'index.html':''}
 select('file',Object.keys(edit).map(k=>[k,k]))
 if(key)$('file').value=key
 const display=()=>{$('code').value=edit[$('file').value]}
 display();$('file').onchange=display
 $('code').oninput=()=>edit[$('file').value]=$('code').value
 $('editor').showModal();$('code').focus()
 if(line){const lines=$('code').value.split('\n'),offset=lines.slice(0,line-1).reduce((sum,s)=>sum+s.length+1,0)
 $('code').setSelectionRange(offset,offset+(lines[line-1]?.length||0));$('code').scrollTop=Math.max(0,(line-4)*22)}
}
async function loadFiles(field){
 const list=[...field.files];field.value=''
 if(!list.length)return
 await work(async()=>{
  const tree=Object.create(null);let bytes=0,omitted=0
  for(const f of list){
   const key=f.webkitRelativePath?f.webkitRelativePath.split('/').slice(1).join('/'):f.name
   if(!/\.(html?|css|jsx?|mjs|tsx?|vue|svelte|json|svg|md|txt)$/i.test(key)||/(^|\/)(?:\.|node_modules\/|vendor\/|dist\/|runtime\/|package-lock\.json$|AGENTS\.md|GEMINI\.md|CLAUDE\.md)/i.test(key)){omitted++;continue}
   if((bytes+=f.size)>540000||Object.keys(tree).length>=120)throw Error('tooBig')
   if(Object.hasOwn(tree,key))throw Error('badfile')
   tree[key]=new TextDecoder('utf-8',{fatal:true}).decode(await f.arrayBuffer())
  }
  reset(await scan(tree),list[0].webkitRelativePath?.split('/')[0]||list[0].name)
  if(omitted)msg(T('已跳过 '+omitted+' 个不支持的文件，导出仅含已载入文件。',countLabel(omitted,'file')+' omitted. Exports include loaded files only.'),true)
 })
}
$('retest').onclick=()=>{
 $('editor').close()
 work(async()=>{
   const r=await scan(edit,current?.remote?undefined:current?.entry)
   if(current&&!current.remote)preview(r,T('手动修改','Manual edits'));else reset(r)
 })
}
$('pickFiles').onclick=()=>$('files').click();$('pickDir').onclick=()=>$('dir').click()
for(const id of ['files','dir'])$(id).onchange=()=>loadFiles($(id))
$('paste').onclick=()=>editor()
$('entry').onchange=()=>work(async()=>reset(await scan(current.tree,$('entry').value),name))
$('sample').onclick=example
$('scan').onclick=()=>{
 const dynamic=$('dynamic').checked
 if(dynamic&&!confirm(T('仅检查可信网页。将在独立浏览器运行该网页的脚本，读取同源样式、图片、字体、脚本和静态 JSON，不使用你的登录状态。','Inspect trusted pages only. Run page scripts in an isolated browser and request same-origin styles, images, fonts, scripts and static JSON without your login.')))return
 work(async()=>{
   const url=$('url').value.trim();if(!url)throw Error('badURL')
   reset(await api('scan',{url,dynamic,allowScripts:dynamic}),new URL(url).hostname)
 },dynamic?T('动态渲染与检查','Rendering with scripts'):T('读取公开页面','Reading public page'))
}
$('url').onkeydown=e=>{if(e.key==='Enter')$('scan').click()}
$('language').onclick=()=>{if(!current||confirm(T('切换语言会重新载入。确定已导出需要保留的副本？','Switching language reloads this page. Have you exported your changes?')))location.href='/?lang='+(en?'zh':'en')+'#'+token}
$('scale').onclick=()=>{actual=!actual;draw()}
$('deselect').onclick=()=>{selected='';draw()}
$('apply').onclick=()=>{
 const delta=comparison(source,current)
 if((delta?.worse.length||current.blocked>source.blocked||current.views.some(v=>v.scriptErrors||v.limited))&&!confirm(T('新方案出现严重问题或检查不完整。仍要采用到副本？','The design has new critical issues or incomplete checks. Apply to the copy anyway?')))return
 saved.unshift(source);saved=saved.slice(0,4);source=current;alternates=[];mode='after';selected='';syncMemory(current);draw();msg(T('已采用，未改原文件。','Applied to the copy. Original files unchanged.'))
}
$('undo').onclick=()=>{
 if(current===source)source=saved.shift()
 current=source;alternates=[];mode='after';selected='';syncMemory(current);draw();msg(count(current))
}
$('cancelScan').onclick=async()=>{
 $('cancelScan').disabled=true
 await api('stop').catch(()=>{})
}
$('openExports').onclick=()=>api('exports').catch(()=>msg(T('请查看程序目录下的 pick-data/exports。','See pick-data/exports in the application directory.'),true))
$('downloadReport').onclick=()=>{
 $('withImages').checked=false;$('withImages').disabled=!current.views.length
 $('exportDialog').showModal()
}
$('createReport').onclick=()=>{
 $('exportDialog').close()
 work(async()=>{
   const out=await api('report',{key:current.key,before:baseline()?.key,lang:en?'en':'zh',images:$('withImages').checked})
   msg(T('报告已保存 · ','Report saved · ')+'pick-data/exports/'+out.name)
   $('openExports').hidden=false
 })
}
$('save').onclick=()=>work(async()=>{
 $('openExports').hidden=false
 const out=await api('save',{key:current.key})
 msg((current.hasPatch?T('CSS 已保存 · ','CSS saved · '):T('已保存已载入文件 · ','Loaded files saved · '))+'pick-data/exports/'+out.name)
})
$('extract').onclick=()=>{
 const v=view(current)
 $('design').value='# '+T('视觉规范','Visual design')+'\n\n'+T('文字颜色','Text colors')+'\n'+v.colors.map(([s])=>'- '+s).join('\n')+'\n\n'+T('字体与大小','Type')+'\n'+v.fonts.map(([s])=>'- '+s).join('\n')
}
for(const id of ['remember','recall'])$(id).onclick=()=>{
 const project=prompt(T('项目名称','Project name'),name)
 if(!project||id==='remember'&&!confirm(T('保存到本机，替换同名项目规范？','Save locally and replace context for this project?')))return
 work(async()=>{
   const data=await api(id,{name:project,product:$('product').value,design:$('design').value,confirm:true})
   if(id==='recall'){$('product').value=data.product;$('design').value=data.design}
   name=project;msg(T('已更新项目规范','Project context updated'))
 })
}
const withMemory=tree=>({...tree,...($('product').value?{'PRODUCT.md':$('product').value}:{}),...($('design').value?{'DESIGN.md':$('design').value}:{})})
$('writeContext').onclick=()=>work(async()=>{
 preview(await scan(withMemory(current.tree),current.entry),T('项目规范','Project context'));mode='diff'
})
select('engine',[['codex','Codex'],['claude','Claude Code'],['agy','Antigravity']])
select('command',Object.entries(commands).map(([k,pair])=>[k,T(pair[0],pair[1])]))
$('command').onchange=$('engine').onchange=capability
$('stop').onclick=()=>api('stop').catch(()=>{})
$('runAI').onclick=()=>{
 const engine=$('engine').value,command=$('command').value,rounds=!$('repair').disabled&&$('repair').checked?2:1
 const shareImages=engine==='codex'&&!!current.views.length
 const tree=withMemory(current.tree)
 const countFiles=current.remote?0:Object.keys(tree).length
 const direct=engine==='codex'&&!isReport(command)&&!isMemory(command)
 const disclosure=T('将向所选助手发送检查结果、要求和 '+countFiles+' 个文件（含项目规范），含长页面的截图 '+(shareImages?3:0)+' 张。最多 '+rounds+' 次，可能计费。','Send findings, instructions, '+countLabel(countFiles,'file')+' including context and '+(shareImages?3:0)+' screenshots including content below the fold to the selected assistant. Up to '+countLabel(rounds,'call')+'. Charges may apply.')
 if(!confirm($('engine').selectedOptions[0].text+' · '+command+'\n'+disclosure+(direct?T('\n允许在独立副本内修改文件和执行沙箱操作。','\nAllow sandbox operations and file edits in an isolated copy.'):'')+'\n'+Object.keys(current.remote?{}:tree).join('\n')))return
 work(async()=>{
  const target=!current.remote&&JSON.stringify(tree)!==JSON.stringify(current.tree)?await scan(tree,current.entry):current
  $('stop').hidden=false;$('stop').disabled=false
  const data=await api('assist',{engine,command,goal:$('goal').value,selector:selected,lang:en?'en':'zh',rounds,shareImages,confirm:true,key:target.key})
  text('report',data.history.map((r,i)=>(i+1)+'. '+r.summary+(r.changed?'\n'+r.changed.join(', ')+'\n'+T('严重问题 ','Critical findings ')+r.before+' → '+r.after:'')).join('\n\n'))
  if(data.result)preview(data.result,command)
  else msg(T('评审已完成。','Review complete.'))
  if(data.interrupted)msg(T('后续检查中断，保留上次结果。','Follow-up interrupted. Last result retained.'),true)
 },T('等待助手返回并重测','Waiting for assistant and retest'))
}
function ping(){api('alive').then(data=>{tools=data.tools;if(!pending)capability()}).catch(()=>msg(T(...errors.confirm),true))}
draw();ping();setInterval(ping,45000)
msg(T('本地项目离线渲染，网址仅限公开 HTTPS。','Local rendering is offline. Public HTTPS URLs only.'))

