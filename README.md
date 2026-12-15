# 应用快照 · DeepSeek Harness for Windows

在已有会话的输入栏点击「快照」，选择未最小化的窗口，点击「生成预览」。核对图片和右侧文字，按需删除敏感文字或取消勾选图片，再点击「加入草稿」。图片作为 PNG 附件、文字作为引用加入，保留原草稿。需要你自行点击发送。按 Esc 或关闭选择器可取消。

![应用快照窗口，示例使用测试程序](preview.png)

- 拖动中间分隔线调整截图与文字的宽度。点击截图或「放大」进入大图，再次点击切换显示尺寸。按 Esc 返回。
- 只想添加文字时，取消勾选「窗口截图」。只想添加图片时，取消勾选「界面文字」。重新预览或切换窗口会清除本次文字编辑。选择器最多等待 3 分钟。
- 采用 PrintWindow 截取指定窗口，不会在失败时改截整个桌面。部分硬件加速、受保护或高权限窗口可能显示黑屏或空白。长边最多 2200 像素。
- 文字来自 Windows UI Automation 控件名称，最多遍历 350 个控件，可能包含滚动区域外的文字。未做 OCR。界面没有暴露控件时可能仅有标题。会跳过标记为密码的控件，截图及其他文字仍可能包含隐私。
- 插件不自动发送消息，不写入剪贴板，不使用外部截图服务。加入草稿后，Harness 自己的附件存储和上传机制会处理图片。请在加入前检查内容。
- 本插件适配本机 Harness 0.3.0-rc.2 的会话接口。未建立会话的欢迎页不一定显示按钮。升级后如接口发生变化需重新验证。

## 安装与验证

需要 Windows、.NET Framework 4.8 和 Node.js 22 或更高版本。先启动一次 DeepSeek Harness，再完全退出。安装脚本适用于用户目录下已有 `.dsh/profiles/desktop/package.json` 和 `pnpm-lock.yaml` 的桌面版，会先备份这两个文件。

1. 从 [Releases](https://github.com/ZIJG-W/dsh-appshot/releases/latest) 下载 `dsh-appshot-版本号.zip`，解压到固定目录。也可以直接克隆源码，安装脚本会在缺少 `AppShot.exe` 时编译。
2. 在包含 `install.ps1` 的目录打开 PowerShell，运行 `.\install.ps1`。已注册的电脑无需重复安装。
3. 重新打开 Harness，进入已有会话，查找输入栏的「快照」按钮。安装后请保留插件目录，Harness 通过目录联接引用它。

### 从源码构建和测试（可选）

```powershell
.\build.ps1
node test.mjs
.\test-native.ps1
.\test-native.ps1 -TextOnly
```

原生测试会短暂打开专用测试窗和选择器，只操作测试控件。JavaScript 测试使用模拟会话。实际验收可在已有对话先输入几字，添加记事本快照，检查原文、图片和引用是否同时保留，然后删除测试内容即可。

## 移除

退出 Harness。在用户目录 .dsh/profiles/desktop 下，从 package.json 的 dependencies、dsh.profile.bundles 和 pnpm-lock.yaml 的根依赖中移除 @local/dsh-appshot 项。只解除 node_modules/@local/dsh-appshot 目录联接，保留源码目录。若安装后未改过其他插件，也可以用 .plugin-manager/backup-appshot-对应时间 下的两个文件恢复安装前的配置。
