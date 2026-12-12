using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

// 隐藏桌面启动器（HiddenTray.exe）—— 常驻主桌面
//   - 建/切隐藏桌面
//   - 在隐藏桌面里拉起 桌面控制台（Console.exe）
//   - 微信等应用由控制台的「跟随启动」配置决定，启动器本身不再自启微信
static class Program
{
    const string ConsoleTitle = "桌面控制台";

    static NotifyIcon tray;
    static Timer stateTimer;
    static ToolStripMenuItem miSwitch, miBack;

    static string AppDir { get { return Cfg.AppDir; } }
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunValue = "HiddenDesk";

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        FixAutostart();
        BuildTray();
        PrepareHiddenDesk();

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
        tray.Icon = LoadAppIcon();
        tray.Text = "隐藏桌面启动器";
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

    /// <summary>托盘用 exe 里嵌的图标（build.bat 的 /win32icon）。</summary>
    static Icon LoadAppIcon()
    {
        try
        {
            var ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (ico != null)
            {
                int s = SystemInformation.SmallIconSize.Width;
                return new Icon(ico, new Size(s, s));
            }
        }
        catch { }
        return SystemIcons.Application;
    }

    // 确保隐藏桌面里的桌面控制台在运行（不存在才启动，避免重复开）
    static void EnsureConsole()
    {
        PrepareHiddenDesk();
    }

    static void RefreshState()
    {
        bool hiddenExists = Desk.Exists(Desk.HiddenName);
        bool wechatOnHidden = hiddenExists && Desk.WeChatOnHidden();
        string cur = Desk.CurrentDesktop();
        string state = cur == Desk.HiddenName ? "当前在隐藏桌面" : "当前在主桌面";

        tray.Text = "隐藏桌面启动器 · " + state
                    + (wechatOnHidden ? " · 微信在隐藏桌面" : "");

        miSwitch.Enabled = cur != Desk.HiddenName;
        miBack.Enabled = cur == Desk.HiddenName;
    }

    // ---------------------------------------------------------------- autostart
    static void SetAutostart(bool on)
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on)
            {
                string exe = Application.ExecutablePath;
                k.SetValue(RunValue, "\"" + exe + "\" --autostart");
            }
            else
            {
                k.DeleteValue(RunValue, false);
            }
        }
    }

    /// <summary>开机自启项指向的 exe 换名字 / 换目录之后（升级、搬家），自动修成当前 exe。</summary>
    static void FixAutostart()
    {
        try
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                // 老版本（单 exe 时代）残留的项
                k.DeleteValue("HiddenTray", false);
                object v = k.GetValue(RunValue);
                if (v == null) return;
                string want = "\"" + Application.ExecutablePath + "\" --autostart";
                if (!string.Equals(v.ToString(), want, StringComparison.OrdinalIgnoreCase)) SetAutostart(true);
            }
        }
        catch { }
    }

    /// <summary>启动时：建隐藏桌面 → 在里面拉起桌面控制台。微信等由控制台的「跟随启动」决定。</summary>
    static void PrepareHiddenDesk()
    {
        try
        {
            if (Desk.OpenOrCreateHidden() == IntPtr.Zero) return;
            if (Desk.FindWindowOn(Desk.HiddenName, ConsoleTitle, "") != IntPtr.Zero) return;

            string exe = Path.Combine(AppDir, "Console.exe");
            if (!File.Exists(exe)) return;
            Desk.LaunchOnHidden(exe, "", AppDir);
            System.Threading.Thread.Sleep(300);
        }
        catch { }
    }
}
