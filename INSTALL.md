# 安装说明（写给人，也写给 AI）

这个仓库提供一个单文件 Windows 桌面宠物：**`SuitPet.exe`**（免安装、无依赖、约 65 MB）。

---

## 给 AI 助手的安装规范

如果你是一个被要求「帮我装这个项目」的 AI，请按这个顺序执行，不要做额外的事：

1. **找到资产**
   使用 GitHub API 取最新 Release 的资产：

   ```
   GET https://api.github.com/repos/<owner>/suitpet/releases/latest
   → assets[] 里 name == "SuitPet.exe" 的 browser_download_url
   ```

   如果 `github.com` 直连不可用，可以走 API 的资产 URL（带 `Accept: application/octet-stream`），
   它是可以正常跳转下载的。

2. **保存到固定位置**
   ```
   %LOCALAPPDATA%\Programs\SuitPet\SuitPet.exe
   ```
   用当前用户目录，**不要**放到 Program Files（免管理员、免 UAC）。

3. **建桌面快捷方式**（PowerShell，无需管理员）：
   ```powershell
   $exe = "$env:LOCALAPPDATA\Programs\SuitPet\SuitPet.exe"
   $lnk = Join-Path ([Environment]::GetFolderPath('Desktop')) '孙笑川桌宠.lnk'
   $ws = New-Object -ComObject WScript.Shell
   $s = $ws.CreateShortcut($lnk)
   $s.TargetPath = $exe
   $s.WorkingDirectory = (Split-Path $exe)
   $s.IconLocation = "$exe,0"
   $s.Save()
   ```

4. **启动并确认**
   启动 exe，等 5～10 秒；应出现一个「公文风」控制台窗口，桌面上出现一个走动的小人。
   再启动一次 exe 不应产生第二个进程（单实例）。

5. **不要做的事**
   - 不要安装 .NET 运行时（exe 自带）
   - 不要写注册表、不要加开机自启
   - 不要额外下载语音文件：**16 条语音已经内置在 exe 里**，开箱即用
     （用户想换成自己的，才需要在 exe 旁建 `voices\` 文件夹）

---

## 给人看的

1. 打开 Releases，下 `SuitPet.exe`
2. 双击。（Windows 可能提示「已保护你的电脑」→ 更多信息 → 仍要运行；这是因为没有买代码签名证书）
3. 左下角出现控制台，桌面上出现小人。点他说话，拖「小米粥」吓他。

想换成自己的语音：在 exe 同目录建 `voices\`，把 mp3 丢进去，文件名就是台词。

卸载：删快捷方式 + 删 `%LOCALAPPDATA%\Programs\SuitPet` 整个目录。
