import assert from 'node:assert/strict'
import {apply} from './index.js'
let route
apply({inject:(_,cb)=>cb({effect:fn=>fn(),webServer:{register:r=>{route=r}}})})
for(const req of [{method:'GET'}, {method:'POST',headers:{}}, {method:'POST',headers:{'x-appshot':'pick','sec-fetch-site':'cross-site'}}]){
  let code
  route.handler(req,{writeHead:c=>code=c,end(){}})
  assert.equal(code,403)
}
let plugin, button, props
globalThis.window={__ModuleLoader__:{load:m=>{plugin=m.factory(()=>({
  useState:()=>[false,()=>{}],useRef:()=>({}),useEffect:()=>{},createElement:(tag,p)=>p
}))}}}
await import('./client.js')
let accepted=true, data, current, errors=[], images=[], quotes=[], released=[]
const input={addAttachments:()=>accepted,insertQuote:q=>quotes.push(q),notify:(_,m)=>errors.push(m)}
const ctx={
  slots:{inject:(_,cb)=>cb(),register:(o,b)=>{props=o.inject('session');button=b}},
  sessions:{binding:()=>current},
  get:()=>({input:{for:()=>input},createDrafts:(_,files)=>{images.push(...files);return [{id:'1'}]},releaseDraftAttachments:d=>released.push(...d)})
}
plugin.apply(ctx)
current={ctx:{},session:{getSnapshot:()=>({subagent:null})}}
const pick=button({...props,sessionId:'session'}).onClick
globalThis.fetch=async()=>({ok:true,json:async()=>data})
data={png:'YWJj',tree:'中文按钮'}
await pick()
assert.equal(await images[0].text(),'abc')
assert.match(quotes[0],/中文按钮/)
data={}
await pick()
assert.equal(images.length,1)
data={tree:'另一个'}
await pick()
assert.equal(quotes.length,2)
accepted=false
data={png:'YWJj',tree:'拒绝'}
await pick()
assert.equal(released.length,1)
assert.equal(errors.length,1)
assert.equal(quotes.length,2)
globalThis.fetch=async()=>{current=undefined;return {ok:true,json:async()=>data}}
await pick()
assert.equal(images.length,2)
console.log('AppShot mock checks passed')
