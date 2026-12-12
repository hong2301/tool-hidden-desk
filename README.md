# 隐藏桌面（hidden_desk）

给 Windows 建一个**独立的桌面**，把微信等程序放进去后台运行；主桌面完全不受影响
（不抢焦点、不动鼠标键盘）。需要看的时候切过去，用完切回来。

**两个独立程序，别搞混**：

| exe | 名字 | 跑在哪 | 干什么 |
|---|---|---|---|
| `HiddenTray.exe` | 隐藏桌面启动器 | 主桌面（托盘） | 建/切隐藏桌面，把控制台拉进隐藏桌面 |
| `Console.exe` | 桌面控制台 | 隐藏桌面 | 应用中心：入口配置、跟随启动 |

启动器只管桌面和拉起控制台，控制台只管入口和自启应用，两者可以单独编译、单独运行。

## 结构

```
D:\sun_space\library\chocolate_factory\tool\hidden_desk\    ← 源码（本仓库）
├── src/
│   ├── hidden_desk.ico # 启动器图标（两个错位叠放的桌面）
│   ├── console.ico     # 桌面控制台图标（2x2 应用格子）
│   ├── Desk.cs         # 公共：创建/查找/切换桌面，在指定桌面启动进程
│   ├── Cfg.cs          # 读 exe 同目录的 hidden_desk.ini
│   ├── Tray.cs         # 隐藏桌面启动器（HiddenTray.exe）
│   ├── Console.cs      # 桌面控制台（Console.exe）
│   └── build.bat       # 双击重新编译（csc，无需额外依赖）→ dist\
└── dist/               # 编译产物
    ├── HiddenTray.exe
    ├── Console.exe
    ├── hidden_desk.ini.example
    ├── console_entries.txt.example
    ├── 启用开机自启.cmd
    └── 关闭开机自启.cmd
```

## 部署位置

| 机器 | 目录 |
|---|---|
| sun（本机） | `D:\Program Files\hidden_desk\` |
| comet | `C:\Program Files\hidden_desk\` |

部署目录内容：

```
HiddenTray.exe
Console.exe
hidden_desk.ini          # 本机路径配置（见下）
console_entries.txt      # 桌面控制台的入口清单
启用开机自启.cmd
关闭开机自启.cmd
```

## 用法

### 隐藏桌面启动器（托盘）

- 图标：两个错位叠放的窗口（后面暗色 = 隐藏桌面，前面亮色 = 主桌面）
- 启动即会：创建 `HiddenDesk` → 在隐藏桌面里拉起**桌面控制台**（`Console.exe`）
- 右键：`切到隐藏桌面` / `切回主桌面` / `退出`；双击图标 = 切到隐藏桌面
- 控制台没开时会先把它拉起来
- 微信**不再**由启动器自启，改由控制台的「跟随启动」配置

### 桌面控制台（隐藏桌面里）

一页应用中心：

- **左上角标题**「桌面控制台」，右边是 `Esc 返回主桌面`（提示文字本身可以点，`Esc` 也行）
- **入口格子**：默认是空的，只有最后一个「+」；要什么自己加
- **「+」**：选一个 exe / lnk / bat / cmd / url，输个名字就加进来
- **拖动格子**：可以随意拖拽改变位置
- **右键格子**：
  - `移到最前` —— 放到左上角第一格
  - `跟随启动` —— 勾上后，启动器启动（开机自启 / 双击启动）时自动拉起这个应用
  - `删除这个入口` —— 去掉它（不影响程序本身；删掉 `console_entries.txt` 会回到全空）

> 想让微信跟着起来：右键「微信」→ 勾「跟随启动」。
> 内置入口全都能删，也能手写回文件里。

### 入口清单 console_entries.txt

放在 exe 同目录，一行一个，`#` 开头是注释：

```
# @ 开头的是内置入口
@explorer        ← 文件资源管理器
@desktop         ← 桌面文件夹
@sunspace        ← 共享盘（D:\sun_space）
@weixin          ← 微信（专用启动逻辑：已在跑就激活窗口）
@wechatctrl      ← 微信控制器（monitor + reply 两个进程）

# 其它行是自定义：名称|目标路径
记事本|C:\Windows\notepad.exe

# 行尾加 auto = 跟随启动器一起启动
@weixin auto
微信|D:\Weixin\Weixin.exe|auto
```

- 文件**不存在 = 控制台全空**（只有「+」）
- 在控制台里的任何操作（拖动、添加、删除、切换跟随启动）都会把整个清单写回这个文件

### 配置 hidden_desk.ini

不配也能跑，用系统默认值：

```ini
# 用户桌面目录（不配 = 系统桌面）
desktop_dir=D:\Desktop

# 共享盘根（不配 = 不显示 sunspace 入口）
sun_space_dir=D:\sun_space

# 微信控制器目录（不配或里面没有 exe = 不显示那个入口）
wechat_ctrl_dir=D:\Program Files\微信控制器

# 微信路径（不配 = 自动从注册表 / 常见路径找）
# weixin_path=D:\Weixin\Weixin.exe
```

## 开机自启

隐藏桌面是运行时对象，**重启电脑后会消失**。要每次开机都有：

双击 `启用开机自启.cmd`（写 `HKCU\...\Run` 的 `HiddenDesk`，命令为
`HiddenTray.exe --autostart`），之后开机时：

创建 `HiddenDesk` → 拉起桌面控制台 → 控制台按「跟随启动」拉起配置的应用。

取消：双击 `关闭开机自启.cmd`。

> exe 换名字 / 换目录后（升级、搬家），启动器启动时会自动把注册表里的路径修成当前路径。

## 平台/桌面名

- 桌面内部名：`HiddenDesk`（见 `Desk.cs` 的 `HiddenName`）
- 主桌面：`Default`

## 原理

Windows 每个登录会话有一个 Window Station，下面可以有多个 Desktop（锁屏界面也是这么做的）。
每个 Desktop 有独立的窗口集合、前台焦点和输入路由：

- 隐藏桌面里的程序照常运行、照常收窗口消息（`SendMessage` 直接投递给窗口过程）
- 真实鼠标键盘只发给**当前活动的** Desktop，所以操作隐藏桌面**不会**抢主桌面的焦点
- 只有活动的 Desktop 会被合成到屏幕，隐藏桌面没有 GPU 合成开销
- 代价：窗口不能跨桌面移动，程序必须在目标桌面**启动**；隐藏桌面**没有 explorer shell**
  （没有壁纸、任务栏、开始菜单、桌面图标）

## 部署到另一台机器

```bash
# 1. 建目录
mkdir "C:\Program Files\hidden_desk"      # comet 是 C 盘，sun 是 D 盘

# 2. 拷 exe（从共享盘）
#    ⚠️ 提权进程看不到 Z: 这种用户映射盘，必须先拷到 %TEMP% 再提权拷过去
copy "\192.168.31.90\sun_space\library\chocolate_factory\tool\hidden_desk\dist\*" "%TEMP%"
#    然后提权：把 %TEMP% 里的文件拷到目标目录

# 3. 写配置（按这台机器的实际路径）
#    hidden_desk.ini
#      desktop_dir=C:\Users\<用户名>\Desktop
#      sun_space_dir=Z:\library
#    console_entries.txt（按需预置，例如：）
#      @explorer
#      @sunspace
#      @desktop

# 4. 拷两个 .cmd，按需启用开机自启
```

### 两个部署时的坑

**① 提权进程看不到映射盘**

`Z:` 是用户会话按需映射的网络驱动器，管理员令牌不继承。所以：

```
普通权限：copy Z:\... %TEMP%
提权：    copy %TEMP%\... "C:\Program Files\hidden_desk\"
```

**别依赖 UNC 路径。** 提权进程里它是**概率性可用**的，不是可靠路径。实测同一台机器：

```
21:55  提权进程 Test-Path \\192.168.31.90\sun_space\...  → true，拷贝成功
22:00  同一路径                                              → false
       然后回退到 Z: 分支 → Cannot find drive 'Z'
```

所以固定走 `%TEMP%` 中转，两步都别省。

⚠️ 如果脚本报「Cannot find drive Z」，先怀疑是 UNC 那段静默失败了 ——
`Test-Path` 返回 false 不报错，继续走 `Z:` 分支才报的错，看起来像「盘没映射」，
实际是「UNC 不可达」。

**② `Copy-Item -Force` 会静默失败**

目标文件正在运行（比如 `HiddenTray.exe` 在托盘里跑着）时，`Copy-Item -Force` 拷不过去但不报错（默认 `ErrorAction=Continue`），后续 `Get-FileHash` 读到旧文件，脚本照样打印 "OK"。

```powershell
# 错的
Copy-Item $src $dst -Force
Write-Host "OK $((Get-FileHash $dst).Hash)"     # ← 可能是旧文件的 hash

# 对的
Copy-Item $src $dst -Force -ErrorAction Stop
if ((Get-FileHash $dst).Hash -ne (Get-FileHash $src).Hash) { throw "拷贝失败" }
```

**部署完一定核 MD5，不要只信 "OK"**。升级前建议先 `taskkill /IM HiddenTray.exe /F`
和 `taskkill /IM Console.exe /F`。

## 注意

- 微信在隐藏桌面运行时，主桌面看不到它；要看就切过去
- 隐藏桌面没有任务栏 / Alt+Tab，切回主桌面用标题右边的提示或 `Esc`
- 程序退出后（比如手动关掉微信），下次在控制台点对应入口重新启动
- 如果切换后卡住：`Ctrl+Alt+Del` 再取消，或者杀掉 `HiddenTray.exe` 重新启动
