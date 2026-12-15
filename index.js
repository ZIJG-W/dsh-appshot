import {execFile} from 'node:child_process'
import {fileURLToPath} from 'node:url'
export const name = 'dsh-appshot'
const path = '/dsh-appshot/pick'
const picker = fileURLToPath(new URL('./AppShot.exe', import.meta.url))
export function apply(ctx) {
  ctx.inject(['webServer'], scope => {
    let active
    scope.effect(() => {
      const off = scope.webServer.register({kind:'prefix', path, handler(req,res) {
        const finish = (status, body) => {
          if (res.destroyed) return
          res.writeHead(status, {'Content-Type':'application/json; charset=utf-8','Cache-Control':'no-store'})
          res.end(body)
        }
        if (req.method !== 'POST' || req.headers['x-appshot'] !== 'pick' ||
            req.headers['sec-fetch-site'] === 'cross-site') return finish(403,'{}')
        if (active) return finish(409,'{}')
        const child = execFile(picker, [], {windowsHide:false, timeout:180000, maxBuffer:24*1024*1024},
          (err, stdout) => {
            active = undefined
            if (err) return finish(500,'{}')
            finish(200,stdout.trim() || '{}')
          })
        active = child
        res.once('close', () => { if (!res.writableEnded && active === child) child.kill() })
      }})
      return () => { active?.kill(); off?.() }
    },'appshot: picker')
  })
}
