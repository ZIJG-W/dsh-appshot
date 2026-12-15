window.__ModuleLoader__.load({
  id:'@local/dsh-appshot',
  factory(require) {
    const R = require('react')
    function Button({sessionId:session, appshotContext:ctx}) {
      const [busy, setBusy] = R.useState(false)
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
      return R.createElement('button',{type:'button',title:'应用快照 · 窗口截图与界面文字',
        disabled:busy,onClick:pick, style:{display:'inline-flex',alignItems:'center',gap:5,
          padding:'4px 7px',border:'1px solid #8885',borderRadius:8,background:'transparent',
          color:'inherit',fontSize:12,cursor:busy?'wait':'pointer',whiteSpace:'nowrap'}},
        R.createElement('svg',{width:15,height:15,viewBox:'0 0 24 24',fill:'none',stroke:'currentColor',strokeWidth:1.7},
          R.createElement('path',{d:'M3 6h4l2-3h6l2 3h4v14H3Z'}),
          R.createElement('circle',{cx:12,cy:13,r:4})),busy?'选取中':'快照')
    }
    return {inject:['slots','sessions'],apply(ctx) {
      ctx.slots.inject('conversation.input.left',()=>ctx.slots.register({
        name:'conversation.input.left',id:'dsh-appshot',order:9,inject:()=>({appshotContext:ctx})
      },Button))
    }}
  }
})

