import {comparison,groupIssues} from '../public/results.mjs'
import {labelsZH} from '../public/rules.mjs'
import {version} from './base.mjs'

const escape=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))
export function reportHTML(current,before,lang,includeImages){
 const en=lang==='en',t=(a,b)=>en?b:a
 const delta=comparison(before,current)
 const rows=list=>groupIssues(list).map(i=>'<tr><td>'+(i.severe?'<b>! </b>':'')+escape(en?i.en:i.zh)+'</td><td><code>'+escape(i.selector)+'</code></td><td>'+escape(i.widths.join(' / '))+'</td><td>'+escape(i.values.join(' · '))+'</td></tr>').join('')
 const table=(title,list)=>'<section><h2>'+title+' · '+groupIssues(list).length+'</h2>'+(list.length?
   '<table><thead><tr><th>'+t('问题','Finding')+'</th><th>'+t('位置','Location')+'</th><th>'+t('宽度','Width')+' (px)</th><th>'+t('测量','Measurement')+'</th></tr></thead><tbody>'+rows(list)+'</tbody></table>':'')+'</section>'
 const info=r=>{
   const rows=groupIssues(r.views.flatMap(v=>v.issues))
   return rows.length+t(' 项，严重 ',rows.length===1?' finding, ':' findings, ')+rows.filter(x=>x.severe).length+t(' 项',' critical')
 }
 const summary=delta?t('原版','Before')+' '+info(before)+' → '+t('当前','Current')+' '+info(current):info(current)
 const screens=current.views.map(v=>{
   const previous=before?.views.find(p=>p.width===v.width)
   const figure=(p,title)=>'<figure><figcaption>'+title+' · '+p.total+'</figcaption><img alt="'+title+'" src="data:image/png;base64,'+p.image+'"></figure>'
   return '<section><h2>'+v.width+' px</h2><p>'+t('已测元素 ','Measured elements ')+v.scanned+
     (v.cropped?t(' · 截图仅含上部',' · Cropped capture'):'')+
     (v.limited?t(' · 仅部分检查',' · Partial scan'):'')+(v.scriptErrors?t(' · 页面脚本异常',' · Page script error'):'')+'</p>'+
     (includeImages?'<div class="pair">'+(previous?figure(previous,t('原版','Before')):'')+figure(v,t('当前','Current'))+'</div>':'')+'</section>'
 }).join('')
 const d=current.detector
 const staticRows=d.issues.map(i=>'<tr><td>'+escape(en?i.title:labelsZH[i.rule]||i.title)+'</td><td>'+escape(i.file)+(i.line?' · '+escape(i.line):'')+'</td><td>'+escape(i.rule)+'</td></tr>').join('')
 const title=t('小挑 · 界面检查报告','Pick · Design review')
 return '<!doctype html><html lang="'+(en?'en':'zh-CN')+'"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta http-equiv="Content-Security-Policy" content="default-src &apos;none&apos;; style-src &apos;unsafe-inline&apos;; img-src data:; base-uri &apos;none&apos;; form-action &apos;none&apos;"><title>'+title+'</title><style>'+
 'body{color:#19342e;background:#fff;font:16px/1.55 system-ui,sans-serif;max-width:1100px;margin:auto;padding:4vw;overflow-wrap:anywhere}h1{font-size:28px;margin:.4em 0}h2{font-size:18px;margin:28px 0 10px}p,footer{color:#45625a;font-size:14px}strong{color:#006553}table{font-size:14px;width:100%;border-collapse:collapse;table-layout:fixed}th,td{text-align:left;vertical-align:top;padding:10px;border-bottom:1px solid #cddbd5}th{background:#ebf5f1}b{color:#a23a11}.pair{display:flex;align-items:flex-start;gap:16px}figure{flex:1;margin:0}img{max-width:100%;outline:1px solid #d1dcd7}footer{margin-top:36px}@media(max-width:650px){.pair{display:block}td,th{padding:5px}}@media print{tr,img{break-inside:avoid}h2{break-after:avoid}img{max-height:84vh}}'+
 '</style></head><body><h1>'+title+'</h1><p>'+new Date().toLocaleString(en?'en-GB':'zh-CN')+' · '+(current.remote?current.dynamic?t('公开网页 · 动态','Public page · Dynamic'):t('公开网页 · 静态','Public page · Static'):escape(current.entry||t('本地源码','Local source')))+'</p>'+
 (current.views.length?'<strong>'+summary+'</strong><p>'+t('合并同一元素的同类问题。各宽度另列测量结果。','Page totals group each selector and rule. Measurements for each width follow.')+'</p>':'')+
 (current.blocked||before?.blocked?'<p><b>'+t('有未加载资源，需核对页面完整性。','Some resources were unavailable. Check completeness.')+'</b></p>':'')+
 (delta?table(t('重测通过','Verified fixes'),delta.fixed)+table(t('新增','New findings'),delta.added)+table(t('无法确认','Unverified'),delta.unverified):'')+
 (current.views.length?table(t('当前页面问题','Current page findings'),current.views.flatMap(v=>v.issues)):'')+
 '<h2>'+t('源码检查','Source checks')+' · '+(d.skipped?t('未检查','Skipped'):d.total)+'</h2>'+
 (d.total>d.issues.length?'<p>'+t('仅列出前 250 项。','First 250 items shown.')+'</p>':'')+
 (staticRows?'<table><tbody>'+staticRows+'</tbody></table>':'')+screens+
 '<footer>© 2026 Jixiang UI Review Contributors · '+version+' · '+t('社区许可 1.0','Community License 1.0')+'</footer></body></html>'
}
