# 孙笑川桌宠 · Sun Xiaochuan Desktop Pet

一个会满屏乱走、会说话、还会被小米粥吓跑的 Windows 桌面宠物。

![控制台](docs/console.png)

---

## 这是什么

把一个真人形象做成桌面精灵：他会在你的桌面上随机游走，点一下就说一句台词（可以放真人语音），
角落还常驻一个「公文风」控制台，用来调数量、台词、节奏和音量级参数。

单文件 exe，免安装，不联网，不写注册表，不要管理员权限。

## 功能

- **满屏乱走**：在整块屏幕上随机选点走动，撞边换方向，朝左/朝右自动镜像
- **点他就说话**：点一下随机播一条语音，气泡里显示那句话（语音文件名就是台词）
- **控制台**：做旧公文纸 + 红章的界面，改数量（1~12 只）、台词、节奏、速度、大小
- **100℃ 小米粥**：召唤一只静止的粥桶，可以拖动；靠近他他会以 12 倍速狂奔跑开，
  被追急了还会喊「我要去死了」「赶尽杀绝是吧」「你的态度能不能好一点哦」
- **始终置顶**、不进任务栏、不抢焦点
- **单实例**：桌面图标点几次都只会打开控制台，不会再开一只
- **首次运行自动建桌面图标**：名字「孙笑川桌宠」，图标用 exe 自带的（只建一次，删了不会再塞回来；
  控制台里也有「建桌面图标」按钮可以随时补建）

## 下载 / 安装

### 方式一：直接下载

到 [Releases](../../releases) 下 `SuitPet.exe`，双击就能跑（免安装）。

### 方式二：让你的 AI 帮你装（推荐）

把下面这段直接发给你常用的 AI 助手：

```
帮我装一个 Windows 桌面宠物：github 上的 qingyuansun91-star/suitpet
1. 去它的 Releases 页下载最新的 SuitPet.exe
2. 放到 %LOCALAPPDATA%\Programs\SuitPet\ 目录下
3. 运行它 —— 它会在桌面自己建一个叫「孙笑川桌宠」的图标
4. 告诉我控制台怎么用
```

程序首次运行会自己创建桌面快捷方式，所以不用叮嘱 AI 去建。

### 方式三：自己编译

见下面「从源码构建」。

## 怎么用

| 操作 | 效果 |
| --- | --- |
| 双击桌面图标 | 打开控制台（不会新开一只） |
| 左键点他 | 随机播一条语音，气泡显示那句话 |
| 右键点他 | 说一句 / 打开控制台 / 暂停走动 / 全部退出 |
| 控制台「数量」 | 同时有几只在屏幕上（1~12） |
| 控制台「台词」 | 一行一句，改完点「保存并应用」立刻生效 |
| 控制台「语音」 | 下拉选一句 → 「播放这句」；「刷新」重新扫描语音目录 |
| 「召唤 100℃ 小米粥」 | 放一只粥桶，可以拖动；再点一次收回 |
| 控制台「关闭并退出程序」 | 全部退出 |

## 自定义

配置在 exe 同目录的 `pet.json`（第一次运行自动生成），改完保存 1 秒内生效：

```json
{
  "Count": 1,
  "Lines": ["我叫孙笑川。", "别点了，我不会消失的。"],
  "DefaultDelaySeconds": 15,
  "DefaultHoldSeconds": 4,
  "Speed": 70,
  "Scale": 0.5,
  "Shuffle": false
}
```

想逐句控制节奏，用 `Script`（优先级高于 `Lines`）：

```json
{
  "Script": [
    { "Text": "开会了。", "Delay": 30, "Hold": 6 },
    { "Text": "散会。",   "Delay": 2,  "Hold": 1 }
  ]
}
```

**语音**：exe **内置了 16 条语音**，下载即用，点他就出声。
想换成自己的：在 exe 同目录建 `voices` 文件夹，放 `mp3/wav/m4a` 进去——外部文件夹会**覆盖**内置那套。
**文件名就是气泡里显示的台词**。

优先级：`pet.json` 的 `VoicesDir` → exe 同目录 `voices\` → exe 内置。

## 隐私

- **不联网**：程序不发起任何网络请求
- **不采集**：不读剪贴板、不读文档、不截图、不录音
- **不写注册表**、不开机自启、不留后台服务
- 只读两样东西：桌面「有多少个图标」用于补位、以及你自己的 `voices` 文件夹
- 卸载 = 删掉 exe 和 `%LOCALAPPDATA%\Programs\SuitPet` 目录

## 从源码构建

需要 .NET 8 SDK（Windows）：

```powershell
# 一键构建，产物在 publish\SuitPet.exe
.\build.ps1
```

或者手动：

```powershell
dotnet publish src\SuitPet.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o publish
```

## 目录结构

```
src/
  App.xaml.cs          单实例、桌宠管理、配置热重载
  PetWindow.xaml.cs    一只桌宠：走动 / 逃粥桶 / 说话 / 气泡
  PorridgeWindow.xaml.cs 小米粥桶：拖动、上报位置
  ConsoleWindow.xaml   公文风控制台
  ConfigStore.cs       pet.json 读写与校验
  VoiceLibrary.cs      语音库扫描 + NAudio 并发播放
  assets/              桌宠帧、粥桶、纸纹、印章、头像
```

## 许可

- **代码**：MIT，见 [LICENSE](LICENSE)
- **角色形象 / 语音**：形象与 16 条语音随项目一起分发（内置于 exe）。
  若你 fork 并公开发布，请自行确认这些素材的授权情况。
