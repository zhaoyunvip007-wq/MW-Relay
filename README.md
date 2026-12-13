# MW Relay · 双端剪贴桥

Copy here. Paste there. Send only when you choose.

适合已有私人 SMB 共享的一台 Windows 和一台 Mac。复制后按发送键，对面收到后直接粘贴。当前仅传纯文本，最多 256 KiB。没有云服务、图片传输或剪贴板历史功能。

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
Each side polls .clipbridge in the shared folder. Sending writes UTF-8 plaintext only on request. Receiving replaces the local clipboard automatically. Anyone with write access could inject text. Review pasted commands before running them. Do not send credentials. There is no app-level encryption. Use an encrypted SMB connection. Each direction has one slot. A new send can replace an unread message. Delivery is best effort. The receiver deletes consumed files. While online, clients discard files older than 30 seconds. Offline files, backups and OS clipboard history may retain text. Keep clocks synchronized.

## 验证及卸载
Windows 可用 Start-Process -Wait -PassThru -FilePath "$env:LOCALAPPDATA\MW-Relay\MW-Relay.exe" -ArgumentList '--test' 检查文件传递，退出码 0 表示通过。再双向发送一行普通文字，检查暂停与重新登录。Mac 版本已在 Apple Silicon 上编译通过，双向收发仍待实测。
退出两端。Windows 删除桌面、开始菜单和 shell:startup 中的 MW Relay 快捷方式及安装目录。Mac 删除 ~/Library/LaunchAgents/local.mwrelay.login.plist 与 ~/Applications/MW Relay.app。保留原共享文件夹。

Preview release. Windows file transport tested. macOS build verified on Apple Silicon. End-to-end verification pending. MIT license.
