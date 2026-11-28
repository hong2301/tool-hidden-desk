using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

// 隐藏桌面托盘工具：切换桌面 / 在隐藏桌面启动程序 / 开机自启
static class Program
{
    static NotifyIcon tray;
    static Timer stateTimer;
    static ToolStripMenuItem miSwitch, miBack;

    const string AppDir = @"D:\Program Files\hidden_desk";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunValue = "HiddenTray";

    [STAThread]
    static void Main(string[] args)
    {
        bool autostart = Array.IndexOf(args, "--autostart") >= 0;

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        BuildTray();
        if (autostart) AutoStartSecondDesktop();

        stateTimer = new Timer();
        stateTimer.Interval = 2000;
        stateTimer.Tick += delegate { RefreshState(); };
        stateTimer.Start();
        RefreshState();

        Application.Run(new ApplicationContext());
    }

    // ---------------------------------------------------------------- tray
    static void BuildTray()
    {
        tray = new NotifyIcon();
        tray.Icon = LoadTrayIcon();
        tray.Text = "隐藏桌面";
        tray.Visible = true;
        tray.DoubleClick += delegate { EnsureConsole(); Desk.SwitchToHidden(); };

        var menu = new ContextMenuStrip();

        miSwitch = new ToolStripMenuItem("切到隐藏桌面");
        miSwitch.Click += delegate { EnsureConsole(); Desk.SwitchToHidden(); };

        miBack = new ToolStripMenuItem("切回主桌面");
        miBack.Click += delegate { Desk.SwitchToMain(); };

        var miExit = new ToolStripMenuItem("退出");
        miExit.Click += delegate
        {
            tray.Visible = false;
            Application.Exit();
        };

        menu.Items.Add(miSwitch);
        menu.Items.Add(miBack);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(miExit);

        tray.ContextMenuStrip = menu;
    }

    // 确保隐藏桌面里的控制台在运行（不存在才启动，避免重复开）
    static void EnsureConsole()
    {
        string exe = Path.Combine(AppDir, "Console.exe");
        if (!File.Exists(exe)) return;
        if (Desk.FindWindowOn(Desk.HiddenName, "控制台", "") != IntPtr.Zero) return;
        Desk.LaunchOnHidden(exe, "", Path.GetDirectoryName(exe));
        System.Threading.Thread.Sleep(300);
    }

    static Icon LoadTrayIcon()
    {
        // 自绘：两个方块 = 两个桌面
        var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using (var b1 = new SolidBrush(Color.FromArgb(235, 240, 246)))
                g.FillRectangle(b1, 5, 6, 10, 20);
            using (var b2 = new SolidBrush(Color.FromArgb(90, 150, 220)))
                g.FillRectangle(b2, 18, 12, 9, 14);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    static void RefreshState()
    {
        bool hiddenExists = Desk.Exists(Desk.HiddenName);
        bool wechatOnHidden = hiddenExists && Desk.WeChatOnHidden();
        string cur = Desk.CurrentDesktop();
        string state = cur == Desk.HiddenName ? "当前在隐藏桌面" : "当前在主桌面";

        tray.Text = "隐藏桌面 · " + state
                    + (wechatOnHidden ? " · 微信在隐藏桌面" : "");

        miSwitch.Enabled = cur != Desk.HiddenName;
        miBack.Enabled = cur == Desk.HiddenName;
    }

    // ---------------------------------------------------------------- autostart
    static bool IsAutostartEnabled()
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
        {
            if (k == null) return false;
            object v = k.GetValue(RunValue);
            return v != null && v.ToString().Length > 0;
        }
    }

    static void SetAutostart(bool on)
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on)
            {
                string exe = Path.Combine(AppDir, "HiddenTray.exe");
                if (!File.Exists(exe)) exe = Application.ExecutablePath;
                k.SetValue(RunValue, "\"" + exe + "\" --autostart");
            }
            else
            {
                k.DeleteValue(RunValue, false);
            }
        }
    }

    // 开机自启：建桌面 -> 起微信 -> 起桌面启动器
    static void AutoStartSecondDesktop()
    {
        try
        {
            if (Desk.OpenOrCreateHidden() == IntPtr.Zero) return;
            if (!Desk.WeChatOnHidden() && !Desk.WeChatRunningAnywhere() && File.Exists(Desk.WeixinPath))
            {
                Desk.LaunchOnHidden(Desk.WeixinPath, "", Path.GetDirectoryName(Desk.WeixinPath));
            }
            string exe = Path.Combine(AppDir, "Console.exe");
            if (File.Exists(exe) && Desk.FindWindowOn(Desk.HiddenName, "控制台", "") == IntPtr.Zero)
            {
                Desk.LaunchOnHidden(exe, "", Path.GetDirectoryName(exe));
            }
        }
        catch { }
    }
}
