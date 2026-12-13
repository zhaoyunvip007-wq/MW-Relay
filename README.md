## 收件箱
截图到达后直接粘贴。接收提示保留约 10 秒，点「保存截图」可保留 PNG，再点「查看文件」可定位。接收端菜单可勾选「自动保存收到的截图」，默认关闭，与「自动发送 HoldShot 截图」相互独立。已保存的截图和视频在 Exchange/06 MW Relay 下按接收方分开，两个设备均可读写。截图和视频不会自动删除。请在两端升级后再发送，新旧版录屏存放位置不同。
Screenshots go to your clipboard. Save from the banner or opt into saving received images. Shared inboxes are visible to both computers. Saved files persist until removed.

## [HoldShot](https://github.com/zhaoyunvip007-wq/HoldShot/tree/feature/mw-relay-integration) × MW Relay 0.5 · 联动预览
使用鼠标或触控板框选。保存后点「发送到 Mac」或「发送到 Windows」。原提示的文件名区仍可定位文件。使用旧版 Windows HoldShot 时，MW Relay 通过系统图片/视频目录识别新建的 HoldShot 文件，右下角另有 8 秒的发送浮条。请在旧版托盘退出后启动新版，避免重复监听。
截图以 PNG 传至另一台的剪贴板，单张上限 16 MiB、单边 8192 像素、总计 3200 万像素。两端同时在线才适合发送。录屏完成后手动点发送。接收方在 MW Relay 菜单点「打开录屏收件夹」。MP4 以副本存放在共享目录 Exchange/06 MW Relay/Mac 收件箱/视频 或 Windows 收件箱/视频，原件仍在本机。录屏不会在 30 秒后清理，请自行管理空间。传输期间保持连接。已提交表示交给本机代理，并不保证对端已接收。
「自动发送 HoldShot 截图」默认关闭，仅适用于截图。打开后可能发送敏感画面。旧版 Windows 兼容模式也会识别在 HoldShot 运行时新建的同名格式 PNG，勿把其他文件放入监听目录。只有可信设备可访问共享。MW Relay 不提供额外端到端加密。除非明确同意，不要打开自动发送。
本地接口以用户目录 MWRelayLink 中的 live、auto 和一次性 .send 文件工作。发送请求仅包含最近保存的 HoldShot 文件名，不包含命令。Windows 位置为 LocalAppData，Mac 为 ~/Library/Application Support。MW Relay 退出后 HoldShot 仍可单独使用。

After capture, select Send in the save banner. Images go to the remote clipboard. Movies stay in the shared video inbox until deleted. Auto-send is optional and screenshots only. Both clients must run 0.5. Use a private trusted share. This preview needs cross-device verification.

# MW Relay · 双端剪贴桥

Copy here. Paste there. Send only when you choose.

适合已有私人 SMB 共享的一台 Windows 和一台 Mac。复制后按发送键，对面收到后直接粘贴。0.5 预览版支持纯文本（最多 256 KiB）与截图（PNG 最多 16 MiB、单边 8192 像素、总计 3200 万像素）。两端均需更新。没有云服务或应用内历史。

## Screenshots / 截图
Windows 按 Win+Shift+S 选区，再按 Ctrl+Alt+S。Mac 按 Control+Shift+Command+4 选区，再按 Control+Option+S。看到对方收到后在支持图片的编辑器粘贴。截图和文字同时存在时优先图片。只发送剪贴板里的像素，不会自动截屏。请避开隐私内容。
Capture to clipboard, use Send below, then paste into an image-capable app. The same Send shortcut handles both formats. Both clients must run 0.5. Windows bitmap fallback uses a white background.

|From|Copy|Send|Paste on the other computer|
|---|---|---|---|
|Windows|Ctrl+C|Ctrl+Alt+S|Command+V|
|macOS|Command+C|Control+Option+S|Ctrl+V|

## 安装 / Setup
Download the repository to each computer. Use a dedicated, private SMB share writable by both machines. Only use trusted machines and trusted users. Do not expose SMB to the Internet.

1. Windows 10/11 x64 with .NET Framework 4.8. In PowerShell run the following from the source directory, replacing the example with the local folder behind your existing share. The installer adds shortcuts to Desktop, Start and Startup. Double-click the tray icon for the panel, right-click for pause or exit.

        .\Install.ps1 -ShareRoot "D:\Exchange"

2. macOS 13+ with Apple command line tools. Mount that same share in Finder first. Run the following with your own URL. Use the share root, not a subfolder. Do not put passwords in URLs.

        zsh install-mac.command smb://windows-host/Exchange

The Mac app lives in ~/Applications/MW Relay.app. A LaunchAgent opens it on login. If the share is disconnected, use the menu to reconnect. The mount must be /Volumes/<share>, without a duplicate suffix. Login starts the app, not the SMB server. Neither platform guarantees launch order. Quit older clipboard utilities using the same hotkey first.

## 信任边界 / Privacy
Each side polls .clipbridge in the shared folder. Sending writes unencrypted PNG or UTF-8 text on request or when screenshot auto-send is enabled. Receiving replaces the local clipboard automatically. Anyone with write access could inject text. Review pasted commands before running them. Do not send credentials. There is no app-level encryption. Use an encrypted SMB connection. Each direction has one slot. A new send can replace an unread message. Delivery is best effort. The receiver deletes consumed files. While online, clients discard files older than 30 seconds. Offline files, backups and OS clipboard history may retain text. Keep clocks synchronized.

## 验证及卸载
Windows 可用 Start-Process -Wait -PassThru -FilePath "$env:LOCALAPPDATA\MW-Relay\MW-Relay.exe" -ArgumentList '--test' 检查文件传递，退出码 0 表示通过。再双向发送一行普通文字，检查暂停与重新登录。Mac 0.5 已编译，双端完整回归待完成。
退出两端。Windows 删除桌面、开始菜单和 shell:startup 中的 MW Relay 快捷方式及安装目录。Mac 删除 ~/Library/LaunchAgents/local.mwrelay.login.plist 与 ~/Applications/MW Relay.app。保留原共享文件夹。

Preview release. Windows file transport tested. macOS 0.5 built. End-to-end verification pending. MIT license.