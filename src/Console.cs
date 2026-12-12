using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// 桌面控制台（隐藏桌面里运行，由 隐藏桌面控制器 用 --console 拉起）
//   - 最后一个格子是「+」（添加），入口可拖动改位置
//   - 右键：移到最前 / 跟随启动 / 删除
//   - 「跟随启动」= 控制器启动时自动拉起这个应用（微信就是这么开起来的）
class ConsoleForm : Form
{
    static readonly string AppTitle = "桌面控制台";
    static string DesktopDir { get { return Cfg.DesktopDir; } }
    static string SunSpaceDir { get { return Cfg.SunSpaceDir; } }

    FlowLayoutPanel grid;
    Timer followTimer;
    bool suppressClick;                 // 拖完不要当成点击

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
        Text = AppTitle;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(760, 400);
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(wa.Left + 20, wa.Top + Math.Max(0, (wa.Height - Height) / 2));
        BackColor = Color.FromArgb(22, 24, 28);
        ForeColor = Color.Gainsboro;
        KeyPreview = true;
        KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Desk.SwitchToMain();
        };

        // 任务栏 / 标题栏图标 = exe 里嵌的那个（build.bat 的 /win32icon）
        try
        {
            var ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (ico != null) Icon = ico;
        }
        catch { }

        var title = new Label();
        title.Text = AppTitle;
        title.ForeColor = Color.Gainsboro;
        title.Font = new Font("Microsoft YaHei", 13F, FontStyle.Bold);
        title.AutoSize = true;
        title.Location = new Point(24, 18);
        Controls.Add(title);

        // 返回主桌面：提示就在标题右边，直接让它自己可点
        var back = new LinkLabel();
        back.Text = "Esc 返回主桌面";
        back.AutoSize = true;
        back.Location = new Point(140, 25);
        back.Font = new Font("Microsoft YaHei", 9F);
        back.LinkColor = Color.FromArgb(120, 126, 136);
        back.ActiveLinkColor = Color.FromArgb(210, 220, 235);
        back.VisitedLinkColor = back.LinkColor;
        back.LinkBehavior = LinkBehavior.HoverUnderline;
        back.Cursor = Cursors.Hand;
        back.LinkClicked += delegate { Desk.SwitchToMain(); };
        Controls.Add(back);

        // 入口区：流式、自动换行、超出滚动；最后一个格子永远是「+」
        grid = new FlowLayoutPanel();
        grid.Location = new Point(22, 66);
        grid.Size = new Size(ClientSize.Width - 44, ClientSize.Height - 66 - 22);
        grid.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        grid.WrapContents = true;
        grid.AutoScroll = true;
        grid.FlowDirection = FlowDirection.LeftToRight;
        grid.AllowDrop = true;
        grid.DragEnter += GridDragEnter;
        grid.DragOver += GridDragOver;
        grid.DragDrop += GridDragDrop;
        Controls.Add(grid);

        RebuildGrid();

        // 界面先画出来，再拉「跟随启动」的应用（避免卡启动）
        Load += delegate
        {
            // 用字段持有：局部变量的 Timer 可能被 GC 掉，Tick 就不会来了
            followTimer = new Timer();
            followTimer.Interval = 800;
            followTimer.Tick += delegate
            {
                followTimer.Stop();
                followTimer.Dispose();
                followTimer = null;
                StartFollowed();
            };
            followTimer.Start();
        };
    }

    // ------------------------------------------------------------ grid

    void RebuildGrid()
    {
        grid.SuspendLayout();
        for (int i = grid.Controls.Count - 1; i >= 0; i--) grid.Controls[i].Dispose();
        grid.Controls.Clear();

        foreach (var item in Pins.Load())
        {
            Button b;
            if (item.IsBuiltin)
            {
                b = BuiltinButton(item.Builtin);
                if (b == null) continue;                    // 本机没有这个入口（比如没配共享盘）
                b.Tag = item;
                AttachMenu(b, item);
            }
            else
            {
                var pin = item;
                b = Entry(pin.Name, PathIcon(pin.Target), delegate { StartPin(pin, false); });
                b.Tag = item;
                AttachMenu(b, item);
            }
            grid.Controls.Add(b);
        }

        // 「+」：图标本身就是加号，不要文字
        var add = new Button();
        add.Text = "";
        add.Width = 160;
        add.Height = 118;
        add.Margin = new Padding(0, 0, 14, 14);
        add.FlatStyle = FlatStyle.Flat;
        add.FlatAppearance.BorderColor = Color.FromArgb(56, 62, 72);
        add.FlatAppearance.MouseOverBackColor = Color.FromArgb(48, 54, 64);
        add.BackColor = Color.FromArgb(34, 38, 44);
        add.Image = new Bitmap(PlusIcon(), new Size(44, 44));
        add.ImageAlign = ContentAlignment.MiddleCenter;
        add.Click += delegate { AddPin(); };
        grid.Controls.Add(add);

        grid.ResumeLayout();
    }

    Button BuiltinButton(string key)
    {
        switch (key)
        {
            case "explorer":
                return Entry("文件资源管理器", IconFromExe("explorer.exe"), delegate
                {
                    Start("explorer.exe", null);
                });
            case "desktop":
                return Entry("desktop", PathIcon(DesktopDir), delegate
                {
                    Start("explorer.exe", DesktopDir);
                });
            case "sunspace":
                // 没配共享盘就不显示（comet 上可能没有）
                if (SunSpaceDir.Length == 0 || !Directory.Exists(SunSpaceDir)) return null;
                return Entry("sunspace", PathIcon(SunSpaceDir), delegate
                {
                    Start("explorer.exe", SunSpaceDir);
                });
            case "weixin":
                // 微信用「跟随启动」开关，不再无条件自启
                if (!File.Exists(Desk.WeixinPath)) return null;
                return Entry("微信", IconFromExe(Desk.WeixinPath), delegate
                {
                    LaunchWechat(false);
                });
            case "wechatctrl":
                var dir = Cfg.WechatCtrlDir;
                if (!IsWechatCtrlReady(dir)) return null;
                return Entry("微信控制器", IconFromExe(Path.Combine(dir, "wechat_monitor.exe")), delegate
                {
                    LaunchWechatCtrl(false);
                });
        }
        return null;
    }

    static string BuiltinTitle(string key)
    {
        switch (key)
        {
            case "explorer": return "文件资源管理器";
            case "desktop": return "desktop";
            case "sunspace": return "sunspace";
            case "weixin": return "微信";
            case "wechatctrl": return "微信控制器";
        }
        return key;
    }

    // ------------------------------------------------------------ entries

    Button Entry(string text, Image image, EventHandler onClick)
    {
        var b = new Button();
        b.Text = text;
        b.Width = 160;
        b.Height = 118;
        b.Margin = new Padding(0, 0, 14, 14);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Color.FromArgb(56, 62, 72);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(48, 54, 64);
        b.BackColor = Color.FromArgb(34, 38, 44);
        b.ForeColor = Color.Gainsboro;
        b.Font = new Font("Microsoft YaHei", 10F);
        b.TextAlign = ContentAlignment.BottomCenter;
        b.TextImageRelation = TextImageRelation.ImageAboveText;
        b.Padding = new Padding(0, 14, 0, 12);
        b.AutoEllipsis = true;
        if (image != null) b.Image = new Bitmap(image, new Size(44, 44));
        b.Click += WrapClick(onClick);
        EnableDrag(b);
        return b;
    }

    EventHandler WrapClick(EventHandler h)
    {
        return delegate(object s, EventArgs e)
        {
            if (suppressClick) return;
            h(s, e);
        };
    }

    void AttachMenu(Button b, EntryItem item)
    {
        var menu = new ContextMenuStrip();

        var top = new ToolStripMenuItem("移到最前");
        top.Click += delegate
        {
            Pins.MoveToFront(item);
            RebuildGrid();
        };
        menu.Items.Add(top);

        var follow = new ToolStripMenuItem("跟随启动");
        follow.Checked = item.AutoStart;
        follow.CheckOnClick = true;
        follow.Click += delegate
        {
            Pins.SetAutoStart(item, follow.Checked);
        };
        menu.Items.Add(follow);

        var del = new ToolStripMenuItem("删除这个入口");
        del.Click += delegate
        {
            string name = item.IsBuiltin ? BuiltinTitle(item.Builtin) : item.Name;
            if (MessageBox.Show("从控制台删除「" + name + "」？\n\n只是去掉这个入口，不会卸载程序。",
                                AppTitle, MessageBoxButtons.OKCancel,
                                MessageBoxIcon.Question) != DialogResult.OK) return;
            Pins.Remove(item);
            RebuildGrid();
        };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(del);

        b.ContextMenuStrip = menu;
    }

    // ------------------------------------------------------------ drag & drop

    void EnableDrag(Button b)
    {
        Point down = Point.Empty;

        b.MouseDown += delegate(object s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) down = e.Location;
        };

        b.MouseMove += delegate(object s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (Math.Abs(e.X - down.X) < 6 && Math.Abs(e.Y - down.Y) < 6) return;
            suppressClick = true;
            try { b.DoDragDrop(b, DragDropEffects.Move); }
            catch { }
            // 松手后 Button 还可能补一个 Click，等消息循环转一圈再放开
            BeginInvoke((MethodInvoker)delegate { suppressClick = false; });
        };

        // 鼠标停在按钮上松手时，拖放事件落到按钮而不是 grid
        b.AllowDrop = true;
        b.DragEnter += GridDragEnter;
        b.DragOver += GridDragOver;
        b.DragDrop += GridDragDrop;
    }

    void GridDragEnter(object s, DragEventArgs e)
    {
        e.Effect = e.Data.GetDataPresent(typeof(Button)) ? DragDropEffects.Move : DragDropEffects.None;
    }

    void GridDragOver(object s, DragEventArgs e)
    {
        var b = e.Data.GetData(typeof(Button)) as Button;
        if (b == null) { e.Effect = DragDropEffects.None; return; }
        e.Effect = DragDropEffects.Move;

        int count = grid.Controls.Count;
        int j = grid.Controls.GetChildIndex(b);
        if (j < 0 || count < 2) return;

        Point p = grid.PointToClient(new Point(e.X, e.Y));

        // 指针落在哪个入口上（「+」的 Tag 为 null，当作「放到最后」）
        Control over = null;
        for (int i = 0; i < count; i++)
        {
            Control c = grid.Controls[i];
            if (c == b) continue;
            if (c.Bounds.Contains(p)) { over = c; break; }
        }

        int target;
        if (over == null || over.Tag == null)
        {
            target = count - 1;                     // 末尾 = 「+」前面
        }
        else
        {
            var rest = new List<Control>();
            foreach (Control c in grid.Controls) if (c != b) rest.Add(c);
            int k = rest.IndexOf(over);
            bool after = p.X > over.Left + over.Width / 2;
            target = after ? k + 1 : k;
            if (target > count - 1) target = count - 1;
        }

        if (target >= 0 && target != j) grid.Controls.SetChildIndex(b, target);
    }

    void GridDragDrop(object s, DragEventArgs e)
    {
        e.Effect = DragDropEffects.Move;
        SaveOrder();
    }

    void SaveOrder()
    {
        var list = new List<EntryItem>();
        foreach (Control c in grid.Controls)
        {
            var it = c.Tag as EntryItem;
            if (it != null) list.Add(it);
        }
        if (list.Count > 0) Pins.SaveOrder(list);
    }

    // ------------------------------------------------------------ add / remove

    void AddPin()
    {
        using (var dlg = new OpenFileDialog())
        {
            dlg.Title = "选择要放到控制台的程序 / 快捷方式";
            dlg.Filter = "程序或快捷方式|*.exe;*.lnk;*.bat;*.cmd;*.url;*.msc|所有文件|*.*";
            dlg.CheckFileExists = true;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            string target = dlg.FileName;
            string def = Path.GetFileNameWithoutExtension(target);
            string name = Prompt("给这个入口起个名字", "添加到控制台", def);
            if (name == null) return;                       // 取消
            name = name.Trim();
            if (name.Length == 0) name = def;

            Pins.Add(new EntryItem { Name = name, Target = target });
            RebuildGrid();
        }
    }

    /// <summary>简易输入框（csc 直接编译，不引 Microsoft.VisualBasic）。</summary>
    string Prompt(string text, string caption, string value)
    {
        using (var f = new Form())
        {
            f.Text = caption;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ShowInTaskbar = false;
            f.ClientSize = new Size(392, 138);
            f.BackColor = Color.FromArgb(32, 36, 42);
            f.ForeColor = Color.Gainsboro;

            var lab = new Label();
            lab.Text = text;
            lab.AutoSize = true;
            lab.Location = new Point(16, 16);
            lab.ForeColor = Color.Gainsboro;
            f.Controls.Add(lab);

            var box = new TextBox();
            box.Text = value;
            box.Location = new Point(16, 44);
            box.Width = 360;
            f.Controls.Add(box);
            box.SelectAll();

            var ok = new Button();
            ok.Text = "确定";
            ok.DialogResult = DialogResult.OK;
            ok.Location = new Point(216, 92);
            ok.Width = 76;
            f.Controls.Add(ok);

            var cancel = new Button();
            cancel.Text = "取消";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Location = new Point(300, 92);
            cancel.Width = 76;
            f.Controls.Add(cancel);

            f.AcceptButton = ok;
            f.CancelButton = cancel;
            return f.ShowDialog(this) == DialogResult.OK ? box.Text : null;
        }
    }

    // ------------------------------------------------------------ launch

    void Start(string exe, string args)
    {
        try
        {
            if (args == null) System.Diagnostics.Process.Start(exe);
            else System.Diagnostics.Process.Start(exe, "\"" + args + "\"");
        }
        catch (Exception ex)
        {
            MessageBox.Show("启动失败：" + ex.Message, AppTitle);
        }
    }

    static void StartPin(EntryItem pin, bool quiet)
    {
        try
        {
            if (!File.Exists(pin.Target))
            {
                if (!quiet) MessageBox.Show("找不到目标：\n" + pin.Target, AppTitle);
                return;
            }
            if (quiet && ProcRunning(pin.Target)) return;    // 跟随启动时已在跑就不重复拉
            var psi = new ProcessStartInfo(pin.Target);
            psi.UseShellExecute = true;                      // .lnk / .url 交给 shell
            var dir = Path.GetDirectoryName(pin.Target);
            if (!string.IsNullOrEmpty(dir)) psi.WorkingDirectory = dir;
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            if (!quiet) MessageBox.Show("启动失败：" + ex.Message, AppTitle);
        }
    }

    static bool ProcRunning(string target)
    {
        try
        {
            var name = Path.GetFileNameWithoutExtension(target);
            if (string.IsNullOrEmpty(name)) return false;
            return Process.GetProcessesByName(name).Length > 0;
        }
        catch { return false; }
    }

    /// <summary>「跟随启动」：控制器启动、控制台起来后自动拉起这些应用。</summary>
    void StartFollowed()
    {
        try
        {
            foreach (var it in Pins.Load())
            {
                if (!it.AutoStart) continue;
                if (it.IsBuiltin)
                {
                    switch (it.Builtin)
                    {
                        case "weixin":
                            LaunchWechat(true);
                            break;
                        case "wechatctrl":
                            LaunchWechatCtrl(true);
                            break;
                        case "explorer":
                            // 隐藏桌面的 explorer 能撑起任务栏和桌面（主桌面那个不受影响）
                            // 已经有一个（Shell_TrayWnd 在）就别再开第二个
                            if (Desk.FindWindowOn(Desk.HiddenName, "", "Shell_TrayWnd") == IntPtr.Zero)
                                LaunchOnHiddenDesktop("explorer.exe", "");
                            break;
                        case "desktop":
                            if (Directory.Exists(DesktopDir)) LaunchOnHiddenDesktop("explorer.exe", DesktopDir);
                            break;
                        case "sunspace":
                            if (SunSpaceDir.Length > 0 && Directory.Exists(SunSpaceDir))
                                LaunchOnHiddenDesktop("explorer.exe", SunSpaceDir);
                            break;
                    }
                }
                else
                {
                    StartPin(it, true);
                }
            }
        }
        catch { }
    }

    /// <summary>在隐藏桌面里显式起动（不依赖当前进程在哪个桌面）。</summary>
    static void LaunchOnHiddenDesktop(string exe, string args)
    {
        try
        {
            string path = exe;
            if (!Path.IsPathRooted(path))
                path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), exe);
            string dir = Path.GetDirectoryName(path);
            Desk.Launch(path, args ?? "", dir, Desk.HiddenName);
        }
        catch { }
    }

    // ------------------------------------------------------------ icons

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

    /// <summary>文件 / 目录通用：优先 shell 图标（.lnk 也能拿到像样的图标）。</summary>
    static Image PathIcon(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && (Directory.Exists(path) || File.Exists(path)))
            {
                var info = new SHFILEINFO();
                IntPtr r = SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info),
                                         SHGFI_ICON | SHGFI_LARGEICON);
                if (r != IntPtr.Zero && info.hIcon != IntPtr.Zero)
                {
                    Icon ico = Icon.FromHandle(info.hIcon);
                    Bitmap bmp = (Bitmap)ico.ToBitmap().Clone();
                    DestroyIcon(info.hIcon);
                    return bmp;
                }
            }
        }
        catch { }
        return IconFromExe(path);
    }

    static Image PlusIcon()
    {
        var bmp = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using (var pen = new Pen(Color.FromArgb(140, 150, 165), 7f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, 32, 9, 32, 55);
                g.DrawLine(pen, 9, 32, 55, 32);
            }
        }
        return bmp;
    }

    // ------------------------------------------------------------ wechat

    /// <summary>微信控制器的目录里两个 exe 都在，才算就绪。</summary>
    static bool IsWechatCtrlReady(string dir)
    {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
        return File.Exists(Path.Combine(dir, "wechat_monitor.exe"))
            && File.Exists(Path.Combine(dir, "wechat_reply.exe"));
    }

    static async void LaunchWechatCtrl(bool quiet)
    {
        var dir = Cfg.WechatCtrlDir;
        if (!IsWechatCtrlReady(dir))
        {
            if (!quiet) MessageBox.Show("找不到微信控制器：" + dir, AppTitle);
            return;
        }

        // 已经在跑就不重复起（按进程名查）
        if (Process.GetProcessesByName("wechat_monitor").Length > 0
            && Process.GetProcessesByName("wechat_reply").Length > 0)
        {
            if (!quiet) MessageBox.Show("微信控制器已经在跑了。", AppTitle);
            return;
        }

        var mon = Path.Combine(dir, "wechat_monitor.exe");
        var rep = Path.Combine(dir, "wechat_reply.exe");

        // 两个都在隐藏桌面里起 —— 主桌面看不到，也不抢焦点
        if (!Desk.Launch(mon, "", dir, Desk.HiddenName))
        {
            if (!quiet) MessageBox.Show("启动监听失败", AppTitle);
            return;
        }
        // reply 读 pending 文件，monitor 要先扫一轮；等 3 秒比较稳（不卡界面）
        await System.Threading.Tasks.Task.Delay(3000);
        if (!Desk.Launch(rep, "", dir, Desk.HiddenName))
        {
            if (!quiet) MessageBox.Show("启动回复失败", AppTitle);
        }
    }

    static void LaunchWechat(bool quiet)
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
            if (!quiet) MessageBox.Show("找不到微信：" + Desk.WeixinPath, AppTitle);
            return;
        }
        if (!Desk.Launch(Desk.WeixinPath, "", Path.GetDirectoryName(Desk.WeixinPath), Desk.HiddenName))
        {
            if (!quiet) MessageBox.Show("启动微信失败", AppTitle);
        }
    }

    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr hWnd);
}

// ---------------------------------------------------------------- entries file

class EntryItem
{
    public string Builtin = "";         // 内置入口键；空 = 自定义快捷方式
    public string Name = "";
    public string Target = "";
    public bool AutoStart;              // 跟随控制器一起启动

    public bool IsBuiltin { get { return Builtin.Length > 0; } }

    public string Key
    {
        get { return IsBuiltin ? "builtin:" + Builtin : "pin:" + Name + "|" + Target; }
    }
}

/// <summary>
/// 控制台入口 + 顺序，存在 exe 同目录的 console_entries.txt：
///   @explorer                  ← 内置入口（文件资源管理器）
///   @desktop                   ← 内置入口（桌面文件夹）
///   @sunspace                  ← 内置入口（共享盘）
///   @weixin auto               ← 内置入口 + 跟随启动（行尾 auto）
///   @wechatctrl
///   记事本|C:\Windows\notepad.exe            ← 自定义快捷方式
///   微信|D:\Weixin\Weixin.exe|auto          ← 自定义 + 跟随启动
/// 文件不存在时控制台是空的（只有「+」）。
/// </summary>
static class Pins
{
    static readonly string[] Builtins = { "explorer", "desktop", "sunspace", "weixin", "wechatctrl" };

    static string FilePath { get { return Path.Combine(Cfg.AppDir, "console_entries.txt"); } }

    static List<EntryItem> Defaults()
    {
        // 一开始是全空的：要什么入口由用户自己配（部署时预置的那几个写在文件里）
        return new List<EntryItem>();
    }

    public static List<EntryItem> Load()
    {
        if (!File.Exists(FilePath)) return Defaults();

        var list = new List<EntryItem>();
        var seen = new HashSet<string>();
        try
        {
            foreach (var raw in File.ReadAllLines(FilePath, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;

                bool auto = false;
                if (line.EndsWith(" auto", StringComparison.OrdinalIgnoreCase))
                {
                    auto = true;
                    line = line.Substring(0, line.Length - 5).Trim();
                }
                else if (line.EndsWith("|auto", StringComparison.OrdinalIgnoreCase))
                {
                    // 宽容一点：手写时容易写成 路径|auto
                    auto = true;
                    line = line.Substring(0, line.Length - 5).Trim();
                }

                EntryItem it;
                if (line.Length > 0 && line[0] == '@')
                {
                    var key = line.Substring(1).Trim().ToLowerInvariant();
                    if (Array.IndexOf(Builtins, key) < 0) continue;
                    it = new EntryItem { Builtin = key };
                }
                else
                {
                    string name, target;
                    int i = line.IndexOf('|');
                    if (i < 0)
                    {
                        target = line;
                        name = Path.GetFileNameWithoutExtension(line);
                    }
                    else
                    {
                        name = line.Substring(0, i).Trim();
                        target = line.Substring(i + 1).Trim();
                    }
                    if (target.Length == 0) continue;
                    if (name.Length == 0) name = Path.GetFileNameWithoutExtension(target);
                    it = new EntryItem { Name = name, Target = target };
                }

                it.AutoStart = auto;
                if (!seen.Add(it.Key)) continue;             // 重复行只留一个
                list.Add(it);
            }
        }
        catch
        {
            return Defaults();
        }
        return list;
    }

    static void Save(List<EntryItem> list)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# 控制台入口：@开头的行是内置入口，其它是 名称|路径");
        sb.AppendLine("# 行尾加 auto = 跟随控制器启动；在控制台里也能右键切换");
        foreach (var it in list)
        {
            if (it.IsBuiltin) sb.Append('@').Append(it.Builtin);
            else sb.Append(it.Name.Replace("|", "/")).Append('|').Append(it.Target);
            if (it.AutoStart) sb.Append(" auto");
            sb.AppendLine();
        }
        try
        {
            File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            MessageBox.Show("保存控制台入口失败：" + ex.Message, "桌面控制台");
        }
    }

    public static void Add(EntryItem it)
    {
        var l = Load();
        l.Add(it);
        Save(l);
    }

    public static void Remove(EntryItem it)
    {
        var l = Load();
        l.RemoveAll(delegate(EntryItem x) { return x.Key == it.Key; });
        Save(l);
    }

    public static void MoveToFront(EntryItem it)
    {
        var l = Load();
        var found = it;
        for (int i = 0; i < l.Count; i++)
        {
            if (l[i].Key == it.Key) { found = l[i]; l.RemoveAt(i); break; }
        }
        l.Insert(0, found);
        Save(l);
    }

    public static void SetAutoStart(EntryItem it, bool on)
    {
        var l = Load();
        foreach (var x in l)
        {
            if (x.Key != it.Key) continue;
            x.AutoStart = on;
            it.AutoStart = on;
            break;
        }
        Save(l);
    }

    /// <summary>按控制台里现在的排列保存；文件里有、但当前没显示的（比如共享盘没挂）保留在末尾。</summary>
    public static void SaveOrder(List<EntryItem> visible)
    {
        var result = new List<EntryItem>(visible);
        foreach (var it in Load())
        {
            bool hit = false;
            foreach (var v in visible) if (v.Key == it.Key) { hit = true; break; }
            if (!hit) result.Add(it);
        }
        Save(result);
    }
}
