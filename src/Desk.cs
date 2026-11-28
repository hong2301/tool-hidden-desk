using System;
using System.Runtime.InteropServices;
using System.Text;

// 独立桌面（Desktop）操作的公共层：创建 / 查找 / 切换 / 在指定桌面启动进程
public static class Desk
{
    // 隐藏桌面的内部名
    public const string HiddenName = "HiddenDesk";
    public const string MainName = "Default";
    public const uint DESKTOP_ALL = 0x000F01FF;
    public const uint GENERIC_ALL = 0x10000000;

    /// <summary>
    /// 微信主程序路径。找不到时为空串（调用方要判断）。
    ///
    /// 微信的安装位置因版本/装机方式而异：
    ///   D:\Weixin\Weixin.exe                                    ← 新版默认
    ///   %ProgramFiles%\Tencent\Weixin\Weixin.exe                ← 旧版
    ///   %LOCALAPPDATA%\Tencent\Weixin\Weixin.exe                ← 用户安装
    ///   C:\Program Files (x86)\Tencent\WeChat\WeChat.exe       ← 经典版
    /// 所以先查注册表，再逐个试候选路径。也可以用 ini 的 weixin_path 显式指定。
    /// </summary>
    public static readonly string WeixinPath = FindWeixin();

    static string FindWeixin()
    {
        // 0. ini 显式指定优先
        var fromCfg = Cfg.Get("weixin_path", "");
        if (fromCfg.Length > 0 && System.IO.File.Exists(fromCfg)) return fromCfg;

        // 1. 注册表（微信安装时写的，最可靠）
        //    注意：InstallPath 可能是 D:\\Weixin 这种双反斜杠，
        //    File.Exists / Process.Start 都能吃，不要自作聪明去 Replace——
        //    那样会把开头的 UNC 前缀（\\server\share）弄坏。
        foreach (var sub in new[] { @"Software\Tencent\Weixin", @"Software\Tencent\WeChat" })
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(sub))
                {
                    if (k == null) continue;
                    var dir = k.GetValue("InstallPath") as string;
                    if (string.IsNullOrEmpty(dir)) continue;
                    foreach (var exe in new[] { "Weixin.exe", "WeChat.exe" })
                    {
                        var full = System.IO.Path.Combine(dir, exe);
                        if (System.IO.File.Exists(full)) return full;
                    }
                }
            }
            catch { /* 注册表读不了就跳过 */ }
        }

        // 2. 常见路径
        var bases = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        };
        var candidates = new System.Collections.Generic.List<string>();
        foreach (var b in bases)
        {
            if (string.IsNullOrEmpty(b)) continue;
            candidates.Add(System.IO.Path.Combine(b, "Tencent", "Weixin", "Weixin.exe"));
            candidates.Add(System.IO.Path.Combine(b, "Tencent", "WeChat", "WeChat.exe"));
        }
        candidates.Add(@"D:\Weixin\Weixin.exe");
        candidates.Add(@"D:\WeChat\WeChat.exe");
        candidates.Add(@"E:\Weixin\Weixin.exe");

        foreach (var c in candidates)
        {
            if (System.IO.File.Exists(c)) return c;
        }
        return "";
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenDesktop(string name, uint flags, bool inherit, uint access);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateDesktop(string name, string device, IntPtr devmode,
                                               uint flags, uint access, IntPtr attrs);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SwitchDesktop(IntPtr hDesk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseDesktop(IntPtr hDesk);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool EnumDesktopWindows(IntPtr hDesk, EnumWindowsProc cb, IntPtr lParam);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder text, int max);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct STARTUPINFO
    {
        public int cb;
        public string lpReserved;
        public string lpDesktop;
        public string lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars;
        public int dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_INFORMATION
    {
        public IntPtr hProcess, hThread;
        public int dwProcessId, dwThreadId;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessW(string app, string cmd,
        IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string cwd,
        ref STARTUPINFO si, out PROCESS_INFORMATION pi);

    // ---------------- 桌面 ----------------

    public static bool Exists(string name)
    {
        IntPtr h = OpenDesktop(name, 0, false, DESKTOP_ALL);
        if (h == IntPtr.Zero) return false;
        CloseDesktop(h);
        return true;
    }

    public static IntPtr OpenOrCreateHidden()
    {
        IntPtr h = OpenDesktop(HiddenName, 0, false, DESKTOP_ALL);
        if (h != IntPtr.Zero) return h;
        h = CreateDesktop(HiddenName, null, IntPtr.Zero, 0, DESKTOP_ALL, IntPtr.Zero);
        return h;
    }

    public static bool Switch(string name)
    {
        IntPtr h = OpenDesktop(name, 0, false, DESKTOP_ALL);
        if (h == IntPtr.Zero) return false;
        bool ok = SwitchDesktop(h);
        CloseDesktop(h);
        return ok;
    }

    public static string CurrentDesktop()
    {
        // 用"当前前台窗口属于哪个桌面"判断：枚举两个桌面的窗口，命中即为当前
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return "?";
        foreach (string name in new string[] { MainName, HiddenName })
        {
            IntPtr h = OpenDesktop(name, 0, false, DESKTOP_ALL);
            if (h == IntPtr.Zero) continue;
            bool hit = false;
            EnumDesktopWindows(h, delegate(IntPtr w, IntPtr lp)
            {
                if (w == fg) { hit = true; return false; }
                return true;
            }, IntPtr.Zero);
            CloseDesktop(h);
            if (hit) return name;
        }
        return "?";
    }

    // ---------------- 在指定桌面启动进程 ----------------

    public static bool Launch(string exe, string args, string cwd, string desktopName)
    {
        var si = new STARTUPINFO();
        si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
        si.lpDesktop = "WinSta0\\" + desktopName;
        PROCESS_INFORMATION pi;
        string cmd = string.IsNullOrEmpty(args) ? "\"" + exe + "\"" : "\"" + exe + "\" " + args;
        bool ok = CreateProcessW(exe, cmd, IntPtr.Zero, IntPtr.Zero, false, 0,
                                 IntPtr.Zero, cwd, ref si, out pi);
        if (ok)
        {
            try { System.Diagnostics.Process.GetProcessById(pi.dwProcessId); } catch { }
        }
        return ok;
    }

    public static bool LaunchOnHidden(string exe, string args, string cwd)
    {
        if (OpenOrCreateHidden() == IntPtr.Zero) return false;
        return Launch(exe, args, cwd, HiddenName);
    }

    // ---------------- 窗口查找 ----------------

    public static IntPtr FindWindowOn(string desktopName, string titlePart, string classPrefix)
    {
        IntPtr h = OpenDesktop(desktopName, 0, false, DESKTOP_ALL);
        if (h == IntPtr.Zero) return IntPtr.Zero;
        IntPtr found = IntPtr.Zero;
        EnumDesktopWindows(h, delegate(IntPtr w, IntPtr lp)
        {
            if (!IsWindowVisible(w)) return true;
            var t = new StringBuilder(256);
            var c = new StringBuilder(256);
            GetWindowText(w, t, 256);
            GetClassName(w, c, 256);
            string title = t.ToString();
            string cls = c.ToString();
            bool titleOk = string.IsNullOrEmpty(titlePart) || title.IndexOf(titlePart, StringComparison.OrdinalIgnoreCase) >= 0;
            bool classOk = string.IsNullOrEmpty(classPrefix) || cls.StartsWith(classPrefix, StringComparison.OrdinalIgnoreCase);
            if (titleOk && classOk)
            {
                found = w;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        CloseDesktop(h);
        return found;
    }

    public static bool WeChatOnHidden()
    {
        return FindWindowOn(HiddenName, "微信", "Qt") != IntPtr.Zero;
    }

    public static bool WeChatRunningAnywhere()
    {
        return System.Diagnostics.Process.GetProcessesByName("Weixin").Length > 0;
    }

    public static void SwitchToHidden() { Switch(HiddenName); }
    public static void SwitchToMain() { Switch(MainName); }
}
