using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// 隐藏桌面的「控制台」：应用中心式的一页快捷入口
class ConsoleForm : Form
{
    static string DesktopDir { get { return Cfg.DesktopDir; } }
    static string SunSpaceDir { get { return Cfg.SunSpaceDir; } }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes,
                                       ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    const uint SHGFI_ICON = 0x100, SHGFI_LARGEICON = 0x0;

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr hIcon);

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new ConsoleForm());
    }

    public ConsoleForm()
    {
        Text = "控制台";
        StartPosition = FormStartPosition.Manual;
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        int w = 760, h = 380;
        Bounds = new Rectangle(wa.Left + 20, wa.Top + (wa.Height - h) / 2, w, h);
        BackColor = Color.FromArgb(22, 24, 28);
        ForeColor = Color.Gainsboro;
        KeyPreview = true;
        KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Desk.SwitchToMain();
        };

        var title = new Label();
        title.Text = "控制台";
        title.ForeColor = Color.Gainsboro;
        title.Font = new Font("Microsoft YaHei", 13F, FontStyle.Bold);
        title.AutoSize = true;
        title.Location = new Point(24, 18);
        Controls.Add(title);

        var hint = new Label();
        hint.Text = "Esc 返回主桌面";
        hint.ForeColor = Color.FromArgb(120, 126, 136);
        hint.Font = new Font("Microsoft YaHei", 9F);
        hint.AutoSize = true;
        hint.Location = new Point(120, 25);
        Controls.Add(hint);

        // 第一行：返回主桌面 / 文件资源管理器 / desktop / sunspace
        var row1 = new FlowLayoutPanel();
        row1.Location = new Point(22, 66);
        row1.Size = new Size(716, 130);
        row1.WrapContents = false;
        row1.FlowDirection = FlowDirection.LeftToRight;
        row1.Controls.Add(Entry("返回主桌面", SystemIcons.Application.ToBitmap(), delegate
        {
            Desk.SwitchToMain();
        }));
        row1.Controls.Add(Entry("文件资源管理器", IconFromExe("explorer.exe"), delegate
        {
            Start("explorer.exe", null);
        }));
        row1.Controls.Add(Entry("desktop", FolderIcon(DesktopDir), delegate
        {
            Start("explorer.exe", DesktopDir);
        }));
        // 没配共享盘就不显示这个入口（comet 上可能没有）
        if (SunSpaceDir.Length > 0 && Directory.Exists(SunSpaceDir))
        {
            row1.Controls.Add(Entry("sunspace", FolderIcon(SunSpaceDir), delegate
            {
                Start("explorer.exe", SunSpaceDir);
            }));
        }
        Controls.Add(row1);

        // 第二行：微信（找不到微信程序就不显示这个入口）
        var weixin = Desk.WeixinPath;
        if (weixin.Length > 0 && File.Exists(weixin))
        {
            var row2 = new FlowLayoutPanel();
            row2.Location = new Point(22, 204);
            row2.Size = new Size(716, 130);
            row2.WrapContents = false;
            row2.Controls.Add(Entry("微信", IconFromExe(weixin), delegate
            {
                LaunchWechat();
            }));
            Controls.Add(row2);
        }
    }

    // ------------------------------------------------------------ entries

    Button Entry(string text, Image image, EventHandler onClick)
    {
        var b = new Button();
        b.Text = text;
        b.Width = 160;
        b.Height = 118;
        b.Margin = new Padding(0, 0, 14, 0);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Color.FromArgb(56, 62, 72);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(48, 54, 64);
        b.BackColor = Color.FromArgb(34, 38, 44);
        b.ForeColor = Color.Gainsboro;
        b.Font = new Font("Microsoft YaHei", 10F);
        b.TextAlign = ContentAlignment.BottomCenter;
        b.TextImageRelation = TextImageRelation.ImageAboveText;
        b.Padding = new Padding(0, 14, 0, 12);
        if (image != null) b.Image = new Bitmap(image, new Size(44, 44));
        b.Click += onClick;
        return b;
    }

    void Start(string exe, string args)
    {
        try
        {
            if (args == null) System.Diagnostics.Process.Start(exe);
            else System.Diagnostics.Process.Start(exe, "\"" + args + "\"");
        }
        catch (Exception ex)
        {
            MessageBox.Show("启动失败：" + ex.Message, "控制台");
        }
    }

    static Image IconFromExe(string exe)
    {
        try
        {
            string path = exe;
            if (!Path.IsPathRooted(path))
            {
                path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), exe);
            }
            if (File.Exists(path))
            {
                Icon ico = Icon.ExtractAssociatedIcon(path);
                if (ico != null) return ico.ToBitmap();
            }
        }
        catch { }
        return SystemIcons.Application.ToBitmap();
    }

    static Image FolderIcon(string dir)
    {
        try
        {
            var info = new SHFILEINFO();
            IntPtr r = SHGetFileInfo(dir, 0, ref info, (uint)Marshal.SizeOf(info),
                                     SHGFI_ICON | SHGFI_LARGEICON);
            if (r != IntPtr.Zero && info.hIcon != IntPtr.Zero)
            {
                Icon ico = Icon.FromHandle(info.hIcon);
                Bitmap bmp = ico.ToBitmap();
                DestroyIcon(info.hIcon);
                return bmp;
            }
        }
        catch { }
        return SystemIcons.Application.ToBitmap();
    }

    static void LaunchWechat()
    {
        IntPtr h = Desk.FindWindowOn(Desk.HiddenName, "微信", "Qt");
        if (h != IntPtr.Zero)
        {
            ShowWindow(h, 9);
            SetForegroundWindow(h);
            return;
        }
        if (!File.Exists(Desk.WeixinPath))
        {
            MessageBox.Show("找不到微信：" + Desk.WeixinPath, "控制台");
            return;
        }
        if (!Desk.Launch(Desk.WeixinPath, "", Path.GetDirectoryName(Desk.WeixinPath), Desk.HiddenName))
        {
            MessageBox.Show("启动微信失败", "控制台");
        }
    }

    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr hWnd);
}
