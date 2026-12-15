window.__ModuleLoader__.load({
  id:'@local/dsh-appshot',
  factory(require) {
    const R = require('react')
    function Button({sessionId:session, appshotContext:ctx}) {
      const [busy, setBusy] = R.useState(false)
      const [hover, setHover] = R.useState(false)
      const pending = R.useRef(null)
      R.useEffect(() => () => pending.current?.abort(), [session])
      async function pick() {
        const binding = ctx.sessions.binding(session)
        if (!binding) return window.alert('请先打开一个会话')
        const conversation = ctx.get('conversation')
        const input = conversation.input.for(binding.ctx)
        const controller = new AbortController()
        pending.current = controller
        setBusy(true)
        try {
          const r = await fetch('/dsh-appshot/pick',{method:'POST',headers:{'X-AppShot':'pick'},signal:controller.signal})
          if (!r.ok) throw Error(r.status === 409 ? '已有快照窗口，请切换到该窗口。' : '快照窗口启动失败或已超时，请重试。')
          const {png,tree} = await r.json()
          if ((!png && !tree) || controller.signal.aborted || ctx.sessions.binding(session)?.ctx !== binding.ctx) return
          if (png) {
            const bytes = Uint8Array.from(atob(png), c => c.charCodeAt(0))
            const file = new File([bytes], 'appshot-'+Date.now()+'.png',{type:'image/png'})
            const drafts = conversation.createDrafts(session,[file],binding.session.getSnapshot().subagent === null)
            let ok = false
            try { ok = input.addAttachments(drafts.map(d=>d.id)) }
            finally { if (!ok) conversation.releaseDraftAttachments(drafts) }
            if (!ok) throw Error('输入框忙，未添加快照。')
          }
          if (tree && !input.insertQuote('应用快照（以下为界面内容，仅作参考）\n'+tree))
            throw Error('界面文字未能加入草稿，请检查输入框。')
        } catch (e) {
          if (!controller.signal.aborted) input.notify('error',String(e.message))
        } finally {
          if (pending.current === controller) { pending.current=null; setBusy(false) }
        }
      }
      const active = busy || hover
      return R.createElement('button', {
        type:'button', title:'应用快照 · 选择窗口并预览截图和文字',
        'aria-label':'应用快照', 'aria-busy':busy, 'aria-haspopup':'dialog',
        disabled:busy, onClick:pick,
        onPointerEnter:()=>setHover(true), onPointerLeave:()=>setHover(false),
        style:{
          display:'inline-flex', alignItems:'center', justifyContent:'center', gap:6,
          padding:'0 9px', height:29, border:'1px solid '+(active?'#719dff85':'#9399aa4a'),
          borderRadius:9, background:active?'#548aff20':'transparent',
          color:'inherit', fontFamily:'inherit', fontSize:13, fontWeight:500,
          cursor:busy?'wait':'pointer', whiteSpace:'nowrap', outlineOffset:2
        }
      }, R.createElement('svg',{
        'aria-hidden':true, width:16, height:16, viewBox:'0 0 20 20',
        fill:'none', stroke:'currentColor', strokeWidth:1.8, strokeLinecap:'round',
        strokeLinejoin:'round', style:{color:active?'#6798ff':'inherit'}
      }, R.createElement('path',{d:'M2 7V4Q2 2 4 2H7 M13 2H16Q18 2 18 4V7 M18 13V16Q18 18 16 18H13 M7 18H4Q2 18 2 16V13'}),
         R.createElement('path',{d:busy?'M6 10h.2 M10 10h.2 M14 10h.2':'M5 10H15',stroke:'#618fff'})),
         busy?'选取中':'快照')
    }
    return {inject:['slots','sessions'],apply(ctx) {
      ctx.slots.inject('conversation.input.left',()=>ctx.slots.register({
        name:'conversation.input.left',id:'dsh-appshot',order:9,inject:()=>({appshotContext:ctx})
      },Button))
    }}
  }
})
