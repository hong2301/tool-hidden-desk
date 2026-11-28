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

    public static readonly string WeixinPath =
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                               "Tencent", "Weixin", "Weixin.exe");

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
