using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>
/// 读同目录下的 hidden_desk.ini。
///
/// 为什么用 ini 而不是 json：编译只用 csc，没有第三方库；
/// ini 一行一个键值，手改也方便，不需要引 System.Web.Extensions。
///
/// 格式：
///   # 注释
///   desktop_dir=D:\Desktop
///   sun_space_dir=D:\sun_space
/// </summary>
static class Cfg
{
    /// <summary>exe 所在目录（部署目录），天生的绝对正确，不用配。</summary>
    /// <remarks>
    /// 必须声明在 Map 之前：静态字段按声明顺序初始化，Map = Load() 里要用 AppDir，
    /// 放到后面会拿到 null → Path.Combine 抛异常 → 被 catch 吃掉 → ini 永远读不到。
    /// </remarks>
    public static readonly string AppDir =
        AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');

    static readonly Dictionary<string, string> Map = Load();

    static string IniPath
    {
        get { return Path.Combine(AppDir, "hidden_desk.ini"); }
    }

    static Dictionary<string, string> Load()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(IniPath)) return map;
            foreach (var raw in File.ReadAllLines(IniPath, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                var i = line.IndexOf('=');
                if (i <= 0) continue;
                var key = line.Substring(0, i).Trim();
                var val = line.Substring(i + 1).Trim();
                map[key] = val;
            }
        }
        catch
        {
            // 配置读不了就用默认值，不要让托盘起不来
        }
        return map;
    }

    public static string Get(string key, string fallback)
    {
        string v;
        if (Map.TryGetValue(key, out v) && !string.IsNullOrEmpty(v)) return v;
        return fallback;
    }

    /// <summary>用户桌面（支持 ~ 和环境变量）。</summary>
    public static string DesktopDir
    {
        get
        {
            var d = Get("desktop_dir", "");
            if (d.Length > 0) return Expand(d);
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }
    }

    /// <summary>微信控制器所在目录（没有配置或目录里没 exe，控制台就不显示那个入口）。</summary>
    public static string WechatCtrlDir
    {
        get
        {
            var d = Get("wechat_ctrl_dir", "");
            return d.Length > 0 ? Expand(d) : "";
        }
    }

    /// <summary>共享盘根（没有配置就留空，控制台不显示那个入口）。</summary>
    public static string SunSpaceDir
    {
        get
        {
            var d = Get("sun_space_dir", "");
            return d.Length > 0 ? Expand(d) : "";
        }
    }

    static string Expand(string s)
    {
        try
        {
            return Environment.ExpandEnvironmentVariables(s).TrimEnd('\\');
        }
        catch
        {
            return s;
        }
    }
}
