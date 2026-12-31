export const commands={
 audit:['设计审计','Audit','Report prioritized accessibility, responsive, performance, interaction and theme defects with locations and measurable fixes.'],
 critique:['视觉评审','Critique','Critique visual hierarchy, first impression, spacing, voice, visual clichés and palette from the supplied render and source. Cite the observed evidence.'],
 polish:['精修','Polish','Finish typography, spacing, alignment, form controls, hover and focus states. Remove template artifacts.'],
 bolder:['强化表现','Bolder','Strengthen one focal point through scale and contrast. Preserve accessibility and usability.'],
 quieter:['降低干扰','Quieter','Reduce noise and decoration and let primary actions and content lead.'],
 distill:['精简','Distill','Strip redundant containers, competing actions and repetition. Preserve content and functionality.'],
 colorize:['配色','Colorize','Create a restrained brand palette with semantic state colors. Verify contrast.'],
 typeset:['排版','Typeset','Correct the type hierarchy, line-height, line length, wrapping, localization and fallbacks.'],
 layout:['布局与留白','Layout','Fix grid hierarchy, gutters, vertical rhythm, whitespace, sticky elements and mobile overflow.'],
 animate:['交互动效','Animate','Add purposeful state transitions using transform and opacity, respecting prefers-reduced-motion.'],
 delight:['交互细节','Delight','Improve feedback for successful actions, undo and empty states with subtle interactions.'],
 overdrive:['创意表现','Overdrive','Design one distinctive custom interaction or composition. Provide a reduced motion fallback.'],
 harden:['边界处理','Harden','Fix keyboard access, error, busy, empty, offline, overflow, long text, disabled states and double submissions.'],
 clarify:['界面文案','Clarify','Simplify labels and actionable errors without inventing factual claims or changing the product language.'],
 adapt:['多端适配','Adapt','Apply fluid responsive sizing and navigation for 360, 768 and 1280 widths, zoom, touch and keyboard.'],
 optimize:['性能优化','Optimize','Reduce reflows, layout shift, blocking assets and costly rendering. Keep all functions.'],
 onboard:['首次使用','Onboard','Improve the first run and empty states around the shortest real user task.'],
 live:['选区修改','Live selection','Only adjust the selected component. Use the given selector, geometry and style evidence.'],
 generate:['生成方案','Generate','Create a coherent alternate visual direction grounded in the product brief, retaining facts and flows.'],
 shape:['梳理目标','Shape','Propose a product brief identifying audience, constraints, primary task, success and design direction. Flag unknowns.'],
 init:['项目初始化','Initialize','Prepare PRODUCT.md and DESIGN.md from source, goals and observations. Clarify unknowns.'],
 document:['记录规范','Document','Document verified component states, responsive patterns and accessibility requirements in DESIGN.md.'],
 extract:['提取设计系统','Extract','Extract color, typography, radii and spacing into reusable CSS custom properties and document usage.'],
 craft:['制作界面','Craft','Build the requested original frontend from the given brief and design memory. Preserve existing behavior.']
}
export const isReport=k=>['audit','critique','shape'].includes(k)
export const isMemory=k=>['init','document'].includes(k)
export const labels={clean:['清晰','Clarity'],warm:['暖色','Warm'],compact:['紧凑','Compact']}
export function variant(tree,entry,key,selector){
 const params={clean:['#143632','#ffffff','#006553',1.65,16],warm:['#432718','#fff9f2','#9b3818',1.72,17],compact:['#202d41','#f8fafc','#1e4a80',1.42,15]}[key]
 if(!params||!entry||!tree[entry])throw Error('source')
 if(selector&&!/^[#\w> ():.-]+$/.test(selector))throw Error('selection')
 const [ink,paper,accent,lh,px]=params
 const scope=selector||'body'
 const rule=scope+'{color:'+ink+'!important;background-color:'+paper+'!important;font-size:'+px+'px!important;line-height:'+lh+'!important;max-width:100%!important;box-sizing:border-box!important;overflow-wrap:anywhere!important}'
 const css=rule+(selector?'':[
  'body{margin:0 auto!important;padding:clamp(16px,4vw,52px)!important;font-family:system-ui,sans-serif!important}',
  'h1,h2,h3,p,span,label{color:'+ink+'!important;line-height:'+lh+'!important;overflow-wrap:anywhere}',
  'p,label,span{font-size:'+px+'px!important}h1{font-size:clamp(26px,4vw,44px)!important}',
  'button,input,select,textarea{min-height:40px!important;font:inherit!important;max-width:100%;box-sizing:border-box}',
  'button{color:white!important;background:'+accent+'!important;border:0!important;padding:8px 18px!important;border-radius:6px!important}',
  'a{color:'+accent+'!important}img,video{max-width:100%!important;height:auto}*:focus-visible{outline:3px solid '+accent+';outline-offset:3px}'
 ].join('\n'))
 const style='<style data-pick="'+key+'">\n'+css+'\n</style>\n'
 const text=tree[entry].replace(/<style data-pick="(?:clean|warm|compact)">[\s\S]*?<\/style>\n?/gi,'')
 return {...tree,[entry]:/<\/head>/i.test(text)?text.replace(/<\/head>/i,()=>style+'</head>'):text+style}
}
