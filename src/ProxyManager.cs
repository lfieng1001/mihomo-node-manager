using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Runtime.InteropServices;

class ProxyManager
{
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr GetStdHandle(int nStdHandle);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

    const uint ENABLE_QUICK_EDIT_MODE = 0x0040;
    const uint ENABLE_EXTENDED_FLAGS = 0x0080;
    const uint ENABLE_INSERT_MODE = 0x0020;

    static void DisableQuickEdit()
    {
        // 关键：QuickEdit 开着时，用户只要在窗口里点一下/拖选文字，所有子进程的写屏都会被阻塞，
        // 表现就是"卡死"。这里把 QuickEdit 关掉，只保留扩展标志。
        try
        {
            IntPtr h = GetStdHandle(-10); // STD_INPUT_HANDLE
            uint mode;
            if (GetConsoleMode(h, out mode))
            {
                mode &= ~ENABLE_QUICK_EDIT_MODE;
                mode &= ~ENABLE_INSERT_MODE;
                mode |= ENABLE_EXTENDED_FLAGS;
                SetConsoleMode(h, mode);
            }
        }
        catch { }
    }

    static string root = null;
    const string PythonExe = @"E:\opl\.dsh\DSH NEXT\resources\runtime\x64\primary-runtime\dependencies\python\python.exe";

    static void Main(string[] args)
    {
        try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
        Console.Title = "代理节点管理器 mihomo";
        DisableQuickEdit();
        root = ResolveRoot();
        if (root == null)
        {
            Console.WriteLine("[错误] 未找到 rescan.ps1。请把 ProxyManager.exe 放在 E:\\GPT\\proxy 目录下运行。");
            Pause();
            return;
        }

        if (args.Length > 0)
        {
            Dispatch(args[0]);
            return;
        }

        while (true)
        {
            try { Console.Clear(); } catch { }
            Banner();
            Console.Write("请选择 [0-7]: ");
            string k = (Console.ReadLine() ?? string.Empty).Trim();
            if (k == "0") break;
            Console.WriteLine();
            Dispatch(k);
            Pause();
        }
        Console.WriteLine("已退出。");
    }

    static string ResolveRoot()
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        DirectoryInfo d = new DirectoryInfo(dir);
        for (int i = 0; i < 4 && d != null; i++)
        {
            if (File.Exists(Path.Combine(d.FullName, "rescan.ps1"))) return d.FullName;
            d = d.Parent;
        }
        return null;
    }

    static void Banner()
    {
        Console.WriteLine("==================================================");
        Console.WriteLine("            代理节点管理器   mihomo");
        Console.WriteLine("      （通用模式：国内直连 / 其余站点走代理）");
        Console.WriteLine("==================================================");
        Console.WriteLine("   1   抓取【美洲】节点  -> 测速/验证/启用");
        Console.WriteLine("   2   抓取【欧洲】节点  -> 测速/验证/启用");
        Console.WriteLine("   3   抓取【美洲+欧洲】  -> 测速/验证/启用");
        Console.WriteLine("   4   用当前配置启用代理（不重新抓取）");
        Console.WriteLine("   5   关闭系统代理");
        Console.WriteLine("   6   检测代理连通性（ChatGPT/Google/GitHub）");
        Console.WriteLine("   7   查看运行状态（进程/端口/当前节点）");
        Console.WriteLine("   0   退出");
        Console.WriteLine("--------------------------------------------------");
    }

    static void Dispatch(string key)
    {
        switch (key)
        {
            case "1":
                RunRescan("americas", "-Americas");
                break;
            case "2":
                RunRescan("europe", "-Europe");
                break;
            case "3":
                RunRescan("americas+europe", "-Americas -Europe");
                break;
            case "4":
                Console.WriteLine("=== 使用当前 config.yaml 启用代理 ===");
                RunPs("scripts\\start.ps1", "-NoSysProxy");
                RunPs("scripts\\sysproxy-on.ps1", "");
                ShowStatus();
                break;
            case "5":
                Console.WriteLine("=== 关闭系统代理 ===");
                RunPs("scripts\\sysproxy-off.ps1", "");
                break;
            case "6":
                TestConnectivity();
                break;
            case "7":
                ShowStatus();
                break;
            default:
                Console.WriteLine("无效选项：" + key);
                break;
        }
    }

    static void RunRescan(string label, string fetchArgs)
    {
        Console.WriteLine("=== 选中地区：" + label + " ===");
        Console.WriteLine("流程：抓订阅 -> 生成配置 -> 校验 -> 启动/热重载 -> 延迟测速 -> ChatGPT 验证 -> 锁定节点 -> 开系统代理");
        Console.WriteLine();
        int rc = RunPs("rescan.ps1", fetchArgs + " -VerifyTop 40");
        Console.WriteLine();
        if (rc == 0) Console.WriteLine("[完成] 代理已启用（系统代理已打开）。");
        else if (rc == 2) Console.WriteLine("[失败] 本轮没有找到可用节点。公共免费节点随时失效，请再选一次 1/2/3 重试，或换个地区。");
        else Console.WriteLine("[失败] 退出码 " + rc + "，请查看上面的错误输出。");
        TryRelayApi();
    }

    static void TryRelayApi()
    {
        string v = GetApi("http://127.0.0.1:9090/version");
        if (v != null) Console.WriteLine("[状态] mihomo 运行中：" + v.Trim());
    }

    static int RunPs(string scriptRel, string args)
    {
        string path = Path.Combine(root, scriptRel);
        if (!File.Exists(path))
        {
            Console.WriteLine("[错误] 缺少脚本：" + path);
            return 127;
        }
        ProcessStartInfo psi = new ProcessStartInfo();
        psi.FileName = "powershell.exe";
        psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + path + "\" " + args;
        psi.WorkingDirectory = root;
        psi.UseShellExecute = false;
        try
        {
            using (Process p = Process.Start(psi))
            {
                DateTime t0 = DateTime.Now;
                int beat = 0;
                while (!p.WaitForExit(5000))
                {
                    beat++;
                    if (beat % 3 == 0)
                    {
                        int sec = (int)(DateTime.Now - t0).TotalSeconds;
                        Console.WriteLine("[...] 仍在运行，已 " + sec + " 秒（下载/测速较慢属正常，请勿在窗口内拖选文字）");
                    }
                }
                return p.ExitCode;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[错误] 启动 PowerShell 失败：" + ex.Message);
            return 126;
        }
    }

    static string GetApi(string url)
    {
        try
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Proxy = null;
            req.Timeout = 4000;
            req.ReadWriteTimeout = 4000;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }
        catch { return null; }
    }

    static void ShowStatus()
    {
        Console.WriteLine("--- 运行状态 ---");
        Process[] all = Process.GetProcesses();
        StringBuilder sb = new StringBuilder();
        int found = 0;
        foreach (Process p in all)
        {
            string pn = "";
            try { pn = p.ProcessName; } catch { continue; }
            if (pn.StartsWith("mihomo", StringComparison.OrdinalIgnoreCase))
            {
                sb.Append(pn).Append("(PID ").Append(p.Id).Append(") ");
                found++;
            }
        }
        if (found == 0) Console.WriteLine("内核进程 : 未运行");
        else Console.WriteLine("内核进程 : 运行中 " + sb.ToString().Trim());

        string ver = GetApi("http://127.0.0.1:9090/version");
        Console.WriteLine("控制端口 : " + (ver != null ? "9090 可访问 " + ver.Trim() : "9090 不可访问"));

        string cfg = GetApi("http://127.0.0.1:9090/configs");
        if (cfg != null)
        {
            Match m = Regex.Match(cfg, "\"mode\"\\s*:\\s*\"([^\"]+)\"");
            if (m.Success) Console.WriteLine("工作模式 : " + m.Groups[1].Value);
        }

        string grp = GetApi("http://127.0.0.1:9090/proxies/PROXY");
        if (grp != null)
        {
            Match m = Regex.Match(grp, "\"now\"\\s*:\\s*\"([^\"]*)\"");
            Console.WriteLine("当前节点 : " + (m.Success ? m.Groups[1].Value : "未知"));
        }

        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
            {
                object en = k == null ? null : k.GetValue("ProxyEnable");
                object srv = k == null ? null : k.GetValue("ProxyServer");
                Console.WriteLine("系统代理 : " + (en != null && Convert.ToInt32(en) == 1 ? "已开启 " + (srv ?? "") : "已关闭"));
            }
        }
        catch { }
    }

    static void TestConnectivity()
    {
        Console.WriteLine("--- 连通性检测（经 127.0.0.1:7890）---");
        string[] names = { "ChatGPT", "Google", "GitHub", "YouTube" };
        string[] urls = {
            "https://chatgpt.com/cdn-cgi/trace",
            "https://www.google.com/generate_204",
            "https://github.com/",
            "https://www.youtube.com/"
        };
        for (int i = 0; i < urls.Length; i++)
        {
            string r = Probe(urls[i]);
            Console.WriteLine(string.Format("  {0,-9} -> {1}", names[i], r));
        }
        Console.WriteLine("--- 国内直连对照 ---");
        Console.WriteLine(string.Format("  {0,-9} -> {1}", "Baidu", ProbeDirect("https://www.baidu.com/")));
        Console.WriteLine();
        Console.WriteLine("说明：200/204 = 可用；403 多为该 IP 被 Cloudflare 拦截，换节点；FAIL = 不通。");
    }

    static string Probe(string url)
    {
        return DoProbe(url, new WebProxy("http://127.0.0.1:7890", false), 15000);
    }

    static string ProbeDirect(string url)
    {
        return DoProbe(url, null, 10000);
    }

    static string DoProbe(string url, IWebProxy proxy, int timeout)
    {
        try
        {
            try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; } catch { }
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Proxy = proxy;
            req.Timeout = timeout;
            req.ReadWriteTimeout = timeout;
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            req.AllowAutoRedirect = false;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                return "HTTP " + (int)resp.StatusCode;
            }
        }
        catch (WebException we)
        {
            HttpWebResponse hr = we.Response as HttpWebResponse;
            if (hr != null) return "HTTP " + (int)hr.StatusCode;
            return "FAIL (" + we.Status + ")";
        }
        catch (Exception ex)
        {
            return "FAIL (" + ex.GetType().Name + ")";
        }
    }

    static void Pause()
    {
        Console.WriteLine();
        Console.Write("按回车返回菜单...");
        try { Console.ReadLine(); } catch { }
    }
}