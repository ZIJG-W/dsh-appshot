# 应用快照 · DeepSeek Harness for Windows

在已有会话的输入栏点击「快照」，选择下列任一种方式。核对预览后点击「加入草稿」，再自行发送。图片作为 PNG 附件，文字作为引用，保留原草稿。

- **会议共享代码、视频和局部画面**。让目标内容在桌面上可见，点击「框选区域」。快照窗口会暂时隐藏，屏幕画面随即定格。拖动鼠标圈住代码后松开。Esc 或右键可取消本次框选，保留之前的预览。框选默认只附图，不读取窗口控件，不做 OCR。可勾选「补充说明」输入文字。
- **整个应用窗口**。即使有其他应用遮挡，也可选中目标窗口，点击「生成预览」。列表优先显示未最小化的窗口，同一应用的大窗口排在前面。宽不足 120 或高不足 80 像素的窗口会被过滤，可通过框选截取。切回窗口模式时会恢复原来的截图和文字选项。

选择标有「已最小化」的窗口时，插件会在生成预览时短暂还原它，之后再最小化。如果你在此期间切换到目标窗口并操作它，插件会保留窗口。正在共享整个桌面时，请注意临时还原的窗口可能对其他人可见。隐藏到托盘的窗口需要先打开。若应用重建了窗口，仅当原进程、线程、窗口类和标题能唯一匹配时才继续预览。

框选时会在本机内存中短暂保留屏幕画面，仅将选区交给预览。选区会包含遮挡目标的其他窗口，请核对敏感信息。超过 500 万像素的选区会等比缩小。受保护的画面可能无法截取。

![应用快照窗口，示例使用测试程序](preview.png)

- 拖动中间分隔线调整截图与文字的宽度。点击截图或「放大」进入大图，再次点击切换显示尺寸。按 Esc 返回。
- 只想添加文字时，取消勾选「窗口截图」。只想添加图片时，取消勾选「界面文字」。重新预览或切换窗口会清除本次文字编辑。选择器最多等待 3 分钟。
- 窗口模式采用 PrintWindow 截取指定窗口，不会在失败时改截整个桌面。部分硬件加速、受保护或高权限窗口可能显示黑屏或空白。长边最多 2200 像素。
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
.\test-native.ps1 -Scenario Covered
.\test-native.ps1 -Scenario Minimized
.\test-native.ps1 -Scenario MinimizeAfterSelection
.\test-native.ps1 -Scenario Recreated
.\test-region.ps1
.\test-region.ps1 -SwitchBack
```

原生测试会短暂打开专用测试窗和选择器，只操作测试控件。JavaScript 测试使用模拟会话。实际验收可在已有对话先输入几字，添加记事本快照，检查原文、图片和引用是否同时保留，然后删除测试内容即可。

## 移除

退出 Harness。在用户目录 .dsh/profiles/desktop 下，从 package.json 的 dependencies、dsh.profile.bundles 和 pnpm-lock.yaml 的根依赖中移除 @local/dsh-appshot 项。只解除 node_modules/@local/dsh-appshot 目录联接，保留源码目录。若安装后未改过其他插件，也可以用 .plugin-manager/backup-appshot-对应时间 下的两个文件恢复安装前的配置。
