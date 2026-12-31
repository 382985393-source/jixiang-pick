// Shared by the desktop workbench, the browser extension and Rebuild AI.
// This function is serialized into an isolated page. Keep it self-contained.
export function inspectPage(){
 const width=innerWidth,issues=[],elements=[],seen=new Set(),colors={},fonts={}
 const labels={
  contrast:['文字与背景对比度过低','Low text contrast'],small:['文字过小','Small text'],target:['操作区域过小','Small control'],
  clip:['文字内容被截断','Clipped text'],overflow:['超出屏幕宽度','Horizontal overflow'],alt:['图片缺少替代说明','Missing image alternative'],
  unnamed:['控件缺少名称','Unnamed control'],heading:['标题层级跳跃','Heading level skipped'],lang:['缺少页面语言','Page language missing'],
  focus:['负数 Tab 顺序，请核对键盘操作','Check keyboard access'],motion:['持续动效，请核对减弱动画设置','Check continuous motion'],
  repeated:['重复卡片过多，检查信息层级','Repeated cards need hierarchy'],empty:['未渲染有效页面','No rendered interface'],
  zoom:['禁止缩放','Zoom disabled'],tight:['正文行距过紧','Tight line spacing'],outline:['检查焦点是否清晰可见','Verify focus visibility']
 }
 const rgb=s=>{const m=/^rgba?\(\s*(\d+),\s*(\d+),\s*(\d+)(?:,\s*([\d.]+))?\s*\)$/.exec(s);return m?[+m[1],+m[2],+m[3],+(m[4]??1)]:null}
 const light=a=>a.slice(0,3).reduce((v,x,i)=>{x/=255;return v+[.2126,.7152,.0722][i]*(x<=.04045?x/12.92:((x+.055)/1.055)**2.4)},0)
 const selector=e=>{
   let a=[]
   while(e&&e.nodeType===1&&a.length<9){
     if(e.id&&/^[a-zA-Z][\w-]{0,49}$/.test(e.id)&&document.querySelectorAll('#'+e.id).length===1){a.unshift('#'+e.id);break}
     const tag=e.localName
     if(!/^[\w-]+$/.test(tag))break
     let pos=1,p=e.previousElementSibling
     while(p){if(p.localName===tag)pos++;p=p.previousElementSibling}
     a.unshift(tag+':nth-of-type('+pos+')');e=e.parentElement
   }
   return a.join(' > ').slice(0,360)
 }
 function add(rule,e,value='',severe=false,adjustment=''){
   const path=selector(e),key=rule+'|'+path
   if(seen.has(key))return
   seen.add(key)
   const r=e.getBoundingClientRect()
   if(adjustment){
     try{
       const matches=document.querySelectorAll(path)
       if(matches.length!==1||matches[0]!==e)adjustment=''
     }catch{adjustment=''}
   }
   issues.push({rule,zh:labels[rule][0],en:labels[rule][1],selector:path,width,value:String(value),severe,adjustment,
    box:[r.x,r.y,r.width,r.height].map(x=>Math.round(x))})
 }
 function legible(fg,background,minimum){
   const score=c=>{const a=light(c);return (Math.max(a,background)+.05)/(Math.min(a,background)+.05)}
   let best=null,dist=Infinity
   for(const end of [0,255]){
     const mix=n=>fg.slice(0,3).map(v=>Math.round(v+(end-v)*n))
     if(score(mix(1))<minimum)continue
     const goal=Math.min(minimum+.12,score(mix(1)))
     let lo=0,hi=1
     for(let i=0;i<12;i++){const n=(lo+hi)/2;if(score(mix(n))>=goal)hi=n;else lo=n}
     const rgb=mix(hi),d=rgb.reduce((sum,v,i)=>sum+(v-fg[i])**2,0)
     if(d<dist&&score(rgb)>=minimum){best=rgb;dist=d}
   }
   return best?'#'+best.map(n=>n.toString(16).padStart(2,'0')).join(''):''
 }
 const root=document.documentElement,body=document.body||root
 if(root.scrollWidth>width+2)add('overflow',root,root.scrollWidth+' / '+width+' px',true)
 if(!root.lang)add('lang',root)
 if(/user-scalable\s*=\s*no|maximum-scale\s*=\s*1\b/i.test(document.querySelector('meta[name="viewport"]')?.content||''))add('zoom',root)
 if(!body.innerText.trim()&&!body.querySelector('input,textarea,img,svg,canvas,video'))add('empty',body,'',true)
 let last=0,scanned=0
 const nodes=document.querySelectorAll('body *')
 for(let i=0;i<Math.min(nodes.length,2500);i++){
   const e=nodes[i],r=e.getBoundingClientRect(),s=getComputedStyle(e)
   if(!r.width||!r.height||s.visibility!=='visible'||s.opacity==='0'||e.closest('[hidden],[inert]'))continue
   scanned++
   const tag=e.localName,fs=parseFloat(s.fontSize),text=[...e.childNodes].some(n=>n.nodeType===3&&n.data.trim())
   const active=e.matches('button,a[href],input:not([type=hidden]),select,textarea,[role=button]')
   const checked=[]
   if((text||active||e.matches('header,section,article,main,img,nav'))&&elements.length<300){
     elements.push({selector:selector(e),tag,x:Math.round(r.x),y:Math.round(r.y),w:Math.round(r.width),h:Math.round(r.height),font:fs,color:s.color,checked})
   }
   if(r.right>width+2&&r.left<width&&r.width>width&&!e.closest('[aria-hidden=true]'))add('overflow',e,Math.round(r.right)+' px')
   if(active){
     if(s.display!=='inline')checked.push('target')
     if(Math.min(r.width,r.height)<24&&s.display!=='inline')add('target',e,Math.round(r.width)+' × '+Math.round(r.height),false,'32px')
     if(!(e.innerText?.trim()||e.getAttribute('aria-label')?.trim()||e.getAttribute('aria-labelledby')||e.title||e.labels?.length||e.querySelector('img[alt],svg title')||e.matches('input[type=button][value],input[type=submit]')))add('unnamed',e)
     if(e.tabIndex<0&&!e.disabled)add('focus',e)
   }
   if(tag==='img'&&!e.hasAttribute('alt')&&!e.closest('[aria-hidden=true]'))add('alt',e)
   if(/^h[1-6]$/.test(tag)){const n=+tag[1];if(last&&n>last+1)add('heading',e,'H'+last+' → H'+n);last=n}
   if(s.animationIterationCount==='infinite'&&s.animationName!=='none')add('motion',e)
   if(e.children.length>=6&&[...e.children].filter(c=>getComputedStyle(c).borderRadius!=='0px'&&c.localName===e.firstElementChild.localName).length>=6)add('repeated',e,e.children.length)
   if(!text)continue
   colors[s.color]=(colors[s.color]||0)+1
   const font=s.fontFamily.replace(/[^\p{L} \d_-]/gu,'').slice(0,45)+' '+fs+'px'
   fonts[font]=(fonts[font]||0)+1
   checked.push('small','tight')
   if(fs<12)add('small',e,fs+' px',fs<9,'14px')
   if(parseFloat(s.lineHeight)<fs*1.12&&e.innerText.length>40)add('tight',e,s.lineHeight,false,'1.5')
   if(s.textOverflow!=='ellipsis'&&((s.overflowY==='hidden'&&e.scrollHeight>e.clientHeight+2)||(s.overflowX==='hidden'&&e.scrollWidth>e.clientWidth+2)))add('clip',e)
   let bg=null
   for(let p=e;p;p=p.parentElement){
     const st=getComputedStyle(p)
     if(st.backgroundImage!=='none'||st.opacity!=='1'||st.mixBlendMode!=='normal')break
     const c=rgb(st.backgroundColor)
     if(!c)break
     if(c[3]===1){bg=c;break}
     if(c[3]>0)break
     if(p===root)bg=[255,255,255,1]
   }
   const fg=rgb(s.color)
   if(bg&&fg&&fg[3]===1){
     const a=light(fg),b=light(bg),ratio=(Math.max(a,b)+.05)/(Math.min(a,b)+.05)
     const min=fs>=24||fs>=18.66&&parseInt(s.fontWeight)>=700?3:4.5
     checked.push('contrast')
     if(ratio<min)add('contrast',e,ratio.toFixed(2)+' / '+min,ratio<3,legible(fg,b,min))
   }
 }
 const top=x=>Object.entries(x).sort((a,b)=>b[1]-a[1]).slice(0,8)
 return {width,height:innerHeight,scanned,limited:nodes.length>2500||issues.length>160,total:issues.length,
  issues:issues.sort((a,b)=>Number(b.severe)-Number(a.severe)).slice(0,160),elements,fonts:top(fonts),colors:top(colors)}
}
