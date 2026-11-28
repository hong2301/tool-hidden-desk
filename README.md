# 隐藏桌面（hidden_desk）

给 Windows 建一个**独立的桌面**，把微信等程序放进去后台运行；主桌面完全不受影响
（不抢焦点、不动鼠标键盘）。需要看的时候切过去，用完切回来。

## 结构

```
D:\sun_space\library\chocolate_factory\tool\hidden_desk\    ← 源码（本仓库）
├── src/
│   ├── Desk.cs        # 公共：创建/查找/切换桌面，在指定桌面启动进程
│   ├── Tray.cs        # 托盘图标：切到隐藏桌面 / 切回主桌面
│   ├── Console.cs     # 隐藏桌面里的「控制台」（应用中心式入口）
│   └── build.bat      # 双击重新编译（csc，无需额外依赖）
└── dist/              # 编译产物

D:\Program Files\hidden_desk\                               ← 部署
├── HiddenTray.exe     # 托盘（常驻，主桌面）
├── Console.exe        # 控制台（在隐藏桌面运行）
├── 启用开机自启.cmd
└── 关闭开机自启.cmd
```

## 用法

- **托盘图标**（两个方块）：右键 → 「切到隐藏桌面 / 切回主桌面 / 退出」；双击图标 = 切到隐藏桌面
- **控制台**（隐藏桌面里）：
  - 第一行：`返回主桌面` `文件资源管理器` `desktop` `sunspace`
  - 第二行：`微信`
  - `Esc` 也是返回主桌面
- 切到隐藏桌面时，如果控制台没开，托盘会自动拉起

## 平台/桌面名

- 桌面内部名：`HiddenDesk`（见 `Desk.cs` 的 `HiddenName`）
- 主桌面：`Default`

## 原理

Windows 每个登录会话有一个 Window Station，下面可以有多个 Desktop（锁屏界面也是这么做的）。
每个 Desktop 有独立的窗口集合、前台焦点和输入路由：

- 隐藏桌面里的程序照常运行、照常收窗口消息（`SendMessage` 直接投递给窗口过程）
- 真实鼠标键盘只发给**当前活动的** Desktop，所以操作隐藏桌面**不会**抢主桌面的焦点
- 只有活动的 Desktop 会被合成到屏幕，隐藏桌面没有 GPU 合成开销
- 代价：窗口不能跨桌面移动，程序必须在目标桌面**启动**

## 开机自启

隐藏桌面是运行时对象，**重启电脑后会消失**。要每次开机都有：

双击 `启用开机自启.cmd`（写 `HKCU\...\Run`，命令为 `HiddenTray.exe --autostart`）。
之后开机时托盘会自动：创建 `HiddenDesk` → 启动微信（如果没在跑）→ 启动控制台。

取消：双击 `关闭开机自启.cmd`。

## 部署到另一台机器

```bash
# 1. 建目录
mkdir "C:\Program Files\hidden_desk"

# 2. 拷 exe（从共享盘）
#    ⚠️ 提权进程看不到 Z: 这种用户映射盘，必须先拷到 %TEMP% 再提权拷过去
copy "\192.168.31.90\sun_space\library\chocolate_factory\tool\hidden_desk\dist\*" "%TEMP%"
#    然后提权：把 %TEMP% 里的 exe 拷到目标目录

# 3. 写配置（按这台机器的实际路径）
#    hidden_desk.ini
#      desktop_dir=C:\Users\<用户名>\Desktop
#      sun_space_dir=Z:\library

# 4. 拷两个 .cmd，按需启用开机自启
```

### 两个部署时的坑

**① 提权进程看不到映射盘**

`Z:` 是用户会话按需映射的网络驱动器，管理员令牌不继承。所以：

```
普通权限：copy Z:\... %TEMP%
提权：    copy %TEMP%\... "C:\Program Files\hidden_desk\"
```

用 UNC 路径（`\192.168.31.90\sun_space\...`）也行，但要提权进程有网络凭据。

**② `Copy-Item -Force` 会静默失败**

目标文件正在运行（比如 `Console.exe` 在隐藏桌面里跑着）时，`Copy-Item -Force` 拷不过去但不报错（默认 `ErrorAction=Continue`），后续 `Get-FileHash` 读到旧文件，脚本照样打印 "OK"。

```powershell
# 错的
Copy-Item $src $dst -Force
Write-Host "OK $((Get-FileHash $dst).Hash)"     # ← 可能是旧文件的 hash

# 对的
Copy-Item $src $dst -Force -ErrorAction Stop
if ((Get-FileHash $dst).Hash -ne (Get-FileHash $src).Hash) { throw "拷贝失败" }
```

**部署完一定核 MD5，不要只信 "OK"**。

## 注意

- 微信在隐藏桌面运行时，主桌面看不到它；要看就切过去
- 隐藏桌面没有任务栏 / Alt+Tab，切回主桌面用控制台的按钮或 `Esc`
- 微信退出后（比如手动关掉），下次切过去之前需要在控制台点「微信」重新启动
- 如果切换后卡住：`Ctrl+Alt+Del` 再取消，或者杀掉 `HiddenTray.exe` 重新启动
