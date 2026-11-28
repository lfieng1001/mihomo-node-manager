using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace PMSetup
{
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(15, 17, 21);
        public static readonly Color BgTop = Color.FromArgb(26, 31, 40);
        public static readonly Color Card = Color.FromArgb(30, 34, 42);
        public static readonly Color Field = Color.FromArgb(20, 23, 29);
        public static readonly Color Text = Color.FromArgb(233, 237, 244);
        public static readonly Color Muted = Color.FromArgb(138, 147, 162);
        public static readonly Color Blue = Color.FromArgb(79, 140, 255);
        public static readonly Color Green = Color.FromArgb(74, 222, 128);
        public static readonly Color Red = Color.FromArgb(248, 113, 113);
        public static readonly Color Amber = Color.FromArgb(251, 191, 36);
        public static readonly Color Cyan = Color.FromArgb(103, 232, 249);

        public static Color Blend(Color a, Color b, float t)
        {
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }

    static class Ui
    {
        public static GraphicsPath Round(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            int d = rad * 2;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    class AccentButton : Control
    {
        System.Windows.Forms.Timer anim;
        float hoverT, hoverTarget, pressT, pressTarget, ripple;
        bool rippleOn;
        Point center = Point.Empty;

        public Color Accent = Theme.Blue;
        public int Radius = 12;

        public AccentButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            Size = new Size(150, 46);
            anim = new System.Windows.Forms.Timer { Interval = 15 };
            anim.Tick += delegate
            {
                hoverT += (hoverTarget - hoverT) * 0.30f;
                pressT += (pressTarget - pressT) * 0.45f;
                if (rippleOn)
                {
                    ripple += 0.045f;
                    if (ripple >= 1f) { ripple = 1f; rippleOn = false; }
                }
                Invalidate();
            };
            anim.Start();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (Enabled) hoverTarget = 1f; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverTarget = 0f; pressTarget = 0f; }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled) return;
            pressTarget = 1f;
            center = e.Location;
            ripple = 0f;
            rippleOn = true;
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressTarget = 0f; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            float dim = Enabled ? 1f : 0.35f;

            using (var path = Ui.Round(r, Radius))
            {
                Color top = Theme.Blend(Accent, Color.White, 0.16f + 0.14f * hoverT);
                Color bot = Theme.Blend(Accent, Color.Black, 0.26f - 0.06f * hoverT + 0.12f * pressT);
                using (var br = new LinearGradientBrush(r, top, bot, 90f)) g.FillPath(br, path);

                if (rippleOn)
                {
                    var old = g.Clip;
                    g.SetClip(path);
                    float rr = (float)Math.Max(Width, Height) * (0.15f + 0.9f * ripple);
                    int a = (int)(90 * (1f - ripple) * dim);
                    if (a > 0)
                        using (var br2 = new SolidBrush(Color.FromArgb(a, Color.White)))
                            g.FillEllipse(br2, center.X - rr, center.Y - rr, rr * 2, rr * 2);
                    g.Clip = old;
                }

                using (var pen = new Pen(Color.FromArgb((int)(70 * dim), Color.White), 1.1f)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height),
                Color.FromArgb((int)(255 * dim), ForeColor),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    class Bar : Control
    {
        double v;
        public Color Accent = Theme.Blue;
        public Bar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 10;
        }
        public double Value { get { return v; } set { v = value; if (v < 0) v = 0; if (v > 1) v = 1; Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Ui.Round(r, Height / 2))
            using (var br = new SolidBrush(Theme.Field)) g.FillPath(br, p);
            int w = (int)((Width - 1) * v);
            if (w > 2)
            {
                var r2 = new Rectangle(0, 0, w, Height - 1);
                using (var p2 = Ui.Round(r2, Height / 2))
                using (var br2 = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(2, w), Height),
                    Theme.Blend(Accent, Color.White, 0.25f), Accent, 0f))
                    g.FillPath(br2, p2);
            }
        }
    }

    class SetupForm : Form
    {
        TextBox dirBox;
        CheckBox chkShortcut, chkRun;
        RichTextBox log;
        Bar bar;
        Label lblStatus;
        AccentButton btnInstall;
        System.Windows.Forms.Timer t;
        bool busy;

        public SetupForm()
        {
            Text = "代理节点管理器 · 安装程序";
            ClientSize = new Size(880, 596);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            DoubleBuffered = true;

            dirBox = new TextBox
            {
                Left = 24,
                Top = 138,
                Width = 700,
                Height = 30,
                Font = new Font("Consolas", 10.5f),
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Text = Installer.DefaultDir
            };
            Controls.Add(dirBox);

            var btnBrowse = new AccentButton
            {
                Text = "浏览…",
                Left = 734,
                Top = 132,
                Width = 118,
                Height = 40,
                Accent = Color.FromArgb(60, 68, 84),
                Radius = 10
            };
            btnBrowse.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            btnBrowse.Click += delegate
            {
                using (var d = new FolderBrowserDialog())
                {
                    d.Description = "选择安装目录";
                    if (Directory.Exists(dirBox.Text)) d.SelectedPath = dirBox.Text;
                    if (d.ShowDialog(this) == DialogResult.OK) dirBox.Text = d.SelectedPath;
                }
            };
            Controls.Add(btnBrowse);

            chkShortcut = new CheckBox { Text = "创建桌面快捷方式", Left = 26, Top = 180, Width = 200, ForeColor = Theme.Text, Checked = true, BackColor = Theme.Bg };
            chkRun = new CheckBox { Text = "安装完成后立即启动", Left = 236, Top = 180, Width = 220, ForeColor = Theme.Text, Checked = true, BackColor = Theme.Bg };
            Controls.Add(chkShortcut);
            Controls.Add(chkRun);

            lblStatus = new Label
            {
                Text = "准备就绪 —— 将下载 mihomo 内核、规则数据与 Python 运行时",
                Left = 24,
                Top = 216,
                Width = 830,
                Height = 22,
                ForeColor = Theme.Muted,
                BackColor = Theme.Bg
            };
            Controls.Add(lblStatus);

            bar = new Bar { Left = 24, Top = 244, Width = 828, Accent = Theme.Blue };
            Controls.Add(bar);

            var logPanel = new Panel { Left = 24, Top = 268, Width = 828, Height = 246, BackColor = Theme.Bg };
            logPanel.Paint += delegate (object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, logPanel.Width - 1, logPanel.Height - 1);
                using (var p = Ui.Round(r, 14))
                using (var br = new SolidBrush(Theme.Card)) e.Graphics.FillPath(br, p);
                using (var p2 = Ui.Round(r, 14))
                using (var pen = new Pen(Color.FromArgb(48, Color.White), 1f)) e.Graphics.DrawPath(pen, p2);
            };
            Controls.Add(logPanel);

            log = new RichTextBox
            {
                Left = 12,
                Top = 12,
                Width = 804,
                Height = 222,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Card,
                ForeColor = Theme.Text,
                WordWrap = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                Font = new Font("Consolas", 9.5f),
                ReadOnly = true,
                DetectUrls = false
            };
            logPanel.Controls.Add(log);

            btnInstall = new AccentButton { Text = "开始安装", Left = 24, Top = 528, Width = 190, Height = 48, Accent = Theme.Blue, Radius = 13 };
            btnInstall.Click += delegate { BeginInstall(); };
            Controls.Add(btnInstall);

            var btnClose = new AccentButton { Text = "退出", Left = 736, Top = 528, Width = 116, Height = 48, Accent = Color.FromArgb(58, 64, 80), Radius = 13 };
            btnClose.Click += delegate { Close(); };
            Controls.Add(btnClose);

            var lbNote = new Label
            {
                Text = "装完约占用 120 MB（内核 61 MB + 规则数据 36 MB + Python 11 MB）",
                Left = 232,
                Top = 544,
                Width = 490,
                Height = 20,
                ForeColor = Color.FromArgb(110, 118, 132),
                BackColor = Theme.Bg
            };
            Controls.Add(lbNote);

            Paint += PaintHeader;

            t = new System.Windows.Forms.Timer { Interval = 400 };
            t.Tick += delegate { if (!busy) Invalidate(); };
            t.Start();
        }

        void PaintHeader(object s, PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width, 108);
            using (var br = new LinearGradientBrush(r, Theme.BgTop, Theme.Bg, 90f)) g.FillRectangle(br, r);

            using (var p1 = new GraphicsPath())
            {
                p1.AddEllipse(-60, -80, 320, 320);
                using (var pg = new PathGradientBrush(p1))
                {
                    pg.CenterColor = Color.FromArgb(60, Theme.Blue);
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, Theme.Blue) };
                    g.FillPath(pg, p1);
                }
            }
            using (var p2 = new GraphicsPath())
            {
                p2.AddEllipse(620, -120, 360, 360);
                using (var pg = new PathGradientBrush(p2))
                {
                    pg.CenterColor = Color.FromArgb(52, Color.FromArgb(150, 120, 255));
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, Color.FromArgb(150, 120, 255)) };
                    g.FillPath(pg, p2);
                }
            }

            using (var f = new Font("Microsoft YaHei UI", 17f, FontStyle.Bold))
                TextRenderer.DrawText(g, "代理节点管理器 · 一键安装", f, new Point(24, 26), Theme.Text);
            using (var f2 = new Font("Microsoft YaHei UI", 9.5f))
                TextRenderer.DrawText(g, "自动下载 mihomo 内核 / 规则数据 / Python 运行时，装完即可抓取节点", f2, new Point(26, 68), Theme.Muted);
        }

        void AppendLine(string line, Color c)
        {
            if (log.IsDisposed) return;
            log.SelectionStart = log.TextLength;
            log.SelectionLength = 0;
            log.SelectionColor = c;
            log.AppendText(line + "\n");
            log.SelectionStart = log.TextLength;
            log.ScrollToCaret();
        }

        void Post(Action a)
        {
            if (IsHandleCreated && !IsDisposed) BeginInvoke(a);
        }

        void BeginInstall()
        {
            if (busy) return;
            string dir = dirBox.Text.Trim();
            if (dir.Length == 0)
            {
                MessageBox.Show(this, "请选择安装目录", "提示");
                return;
            }
            busy = true;
            btnInstall.Enabled = false;
            btnInstall.Text = "安装中…";
            log.Clear();
            bar.Value = 0;
            lblStatus.Text = "开始安装…";

            bool mkShortcut = chkShortcut.Checked;
            bool doRun = chkRun.Checked;

            var th = new Thread(delegate ()
            {
                bool ok = false;
                string err = null;
                try
                {
                    Installer.Run(dir,
                        delegate (double p, string txt) { Post(delegate { bar.Value = p; lblStatus.Text = txt; }); },
                        delegate (string line)
                        {
                            Post(delegate
                            {
                                Color c = Theme.Text;
                                if (line.StartsWith("[err]")) c = Theme.Red;
                                else if (line.StartsWith("[ok]")) c = Theme.Green;
                                else if (line.StartsWith("[warn]")) c = Theme.Amber;
                                else if (line.StartsWith("[step]")) c = Theme.Cyan;
                                else if (line.StartsWith("[key]")) c = Theme.Blend(Theme.Text, Theme.Blue, 0.5f);
                                AppendLine(line, c);
                            });
                        }, mkShortcut);
                    ok = true;
                }
                catch (Exception ex) { err = ex.Message; }

                Post(delegate
                {
                    busy = false;
                    btnInstall.Enabled = true;
                    if (ok)
                    {
                        bar.Value = 1;
                        lblStatus.Text = "安装完成 —— 可以启动代理节点管理器了";
                        btnInstall.Text = "重新安装";
                        AppendLine("[ok] 安装成功，目录：" + dir, Theme.Green);
                        if (doRun)
                        {
                            try
                            {
                                Process.Start(new ProcessStartInfo(Path.Combine(dir, "ProxyManager.exe")) { WorkingDirectory = dir });
                            }
                            catch (Exception ex) { AppendLine("[warn] 启动失败：" + ex.Message, Theme.Amber); }
                        }
                    }
                    else
                    {
                        lblStatus.Text = "安装失败";
                        btnInstall.Text = "重试安装";
                        AppendLine("[err] 安装失败：" + err, Theme.Red);
                    }
                });
            });
            th.IsBackground = true;
            th.Start();
        }
    }

    static class Installer
    {
        public const string MihomoVersion = "v1.19.34";

        static readonly string[] GhMirrors = new string[]
        {
            "https://gh-proxy.com/",
            "https://ghfast.top/",
            "https://ghproxy.net/",
            ""
        };

        static readonly string[] PyUrls = new string[]
        {
            "https://registry.npmmirror.com/-/binary/python/3.11.9/python-3.11.9-embed-amd64.zip",
            "https://mirrors.huaweicloud.com/python/3.11.9/python-3.11.9-embed-amd64.zip",
            "https://www.python.org/ftp/python/3.11.9/python-3.11.9-embed-amd64.zip"
        };

        public static string DefaultDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProxyManager"); }
        }

        static string GhUrl(string relPath, string mirror)
        {
            return mirror + "https://github.com/" + relPath;
        }

        public static void Run(string dir, Action<double, string> report, Action<string> log, bool mkShortcut)
        {
            dir = Path.GetFullPath(dir);
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            log("[key] 安装目录：" + dir);

            Directory.CreateDirectory(dir);
            Directory.CreateDirectory(Path.Combine(dir, "core\\bin"));
            Directory.CreateDirectory(Path.Combine(dir, "logs"));
            Directory.CreateDirectory(Path.Combine(dir, "subs"));
            Directory.CreateDirectory(Path.Combine(dir, "tools\\python"));

            report(0.01, "解包程序文件…");
            log("[step] [1/6] 解包程序文件");
            ExtractPayload(dir);
            log("[ok] 程序文件已就位");

            string coreExe = Path.Combine(dir, "core\\bin\\mihomo-windows-amd64-compatible.exe");
            report(0.05, "下载 mihomo 内核…");
            log("[step] [2/6] 下载 mihomo 内核 (" + MihomoVersion + ")");
            DownloadMihomo(coreExe, report, log);

            log("[step] [3/6] 下载规则数据（geoip.metadb / Country.mmdb / geosite.dat / geoip.dat）");
            string[] geos = new string[] { "geoip.metadb", "Country.mmdb", "geosite.dat", "geoip.dat" };
            for (int i = 0; i < geos.Length; i++)
            {
                string name = geos[i];
                report(0.34 + 0.09 * i, "下载规则数据 " + name + " …");
                DownloadGh("MetaCubeX/meta-rules-dat/releases/download/latest/" + name,
                           Path.Combine(dir, name), 1.5 * 1024 * 1024, log);
            }
            log("[ok] 规则数据下载完成");

            report(0.72, "下载 Python 运行时…");
            log("[step] [4/6] 下载 Python 运行时（嵌入式，仅标准库）");
            InstallPython(dir, report, log);

            report(0.90, "创建快捷方式…");
            log("[step] [5/6] 创建快捷方式与卸载信息");
            WriteUninstaller(dir);
            if (mkShortcut) CreateShortcut(dir, log);
            RegisterUninstall(dir);
            log("[ok] 快捷方式已创建");

            report(0.95, "自检…");
            log("[step] [6/6] 自检");
            SelfCheck(dir, log);

            report(1.0, "安装完成");
        }

        static void ExtractPayload(string dir)
        {
            var asm = Assembly.GetExecutingAssembly();
            string name = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("payload.zip", StringComparison.OrdinalIgnoreCase));
            if (name == null) throw new Exception("安装包内缺少 payload.zip");
            using (var s = asm.GetManifestResourceStream(name))
            {
                string tmp = Path.Combine(Path.GetTempPath(), "pmsetup-payload-" + Guid.NewGuid().ToString("N") + ".zip");
                using (var f = File.Create(tmp)) s.CopyTo(f);
                string un = tmp + ".d";
                if (Directory.Exists(un)) Directory.Delete(un, true);
                ZipFile.ExtractToDirectory(tmp, un);
                CopyTree(un, dir);
                try { Directory.Delete(un, true); } catch { }
                try { File.Delete(tmp); } catch { }
            }
        }

        static void CopyTree(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from))
                File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(from))
                CopyTree(d, Path.Combine(to, Path.GetFileName(d)));
        }

        static void DownloadMihomo(string dst, Action<double, string> report, Action<string> log)
        {
            string rel = "MetaCubeX/mihomo/releases/download/" + MihomoVersion +
                         "/mihomo-windows-amd64-compatible-" + MihomoVersion + ".zip";
            string zip = Path.Combine(Path.GetTempPath(), "mihomo-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                DownloadGh(rel, zip, 20 * 1024 * 1024, log, delegate (double p)
                {
                    report(0.05 + 0.25 * p, "下载 mihomo 内核 … " + (int)(p * 100) + "%");
                });
                string un = zip + ".d";
                if (Directory.Exists(un)) Directory.Delete(un, true);
                ZipFile.ExtractToDirectory(zip, un);
                string exe = Directory.GetFiles(un, "*.exe", SearchOption.AllDirectories).FirstOrDefault();
                if (exe == null) throw new Exception("内核压缩包中没有找到 exe");
                File.Copy(exe, dst, true);
                var fi = new FileInfo(dst);
                log("[ok] 内核已就位 " + (fi.Length / 1024 / 1024) + " MB");
                try { Directory.Delete(un, true); } catch { }
            }
            finally { try { File.Delete(zip); } catch { } }
        }

        static void DownloadGh(string relPath, string dst, double minBytes, Action<string> log)
        {
            DownloadGh(relPath, dst, minBytes, log, null);
        }

        static void DownloadGh(string relPath, string dst, double minBytes, Action<string> log, Action<double> progress)
        {
            var errs = new List<string>();
            foreach (string m in GhMirrors)
            {
                string url = GhUrl(relPath, m);
                try
                {
                    Download(url, dst, minBytes, progress);
                    return;
                }
                catch (Exception ex)
                {
                    errs.Add((m.Length == 0 ? "github" : m) + " -> " + ex.Message);
                    log("[warn] 镜像失败：" + (m.Length == 0 ? "github 直连" : m));
                }
            }
            throw new Exception("全部镜像下载失败：" + string.Join(" | ", errs.ToArray()));
        }

        static void InstallPython(string dir, Action<double, string> report, Action<string> log)
        {
            string pyDir = Path.Combine(dir, "tools\\python");
            string pyExe = Path.Combine(pyDir, "python.exe");
            if (File.Exists(pyExe))
            {
                log("[ok] 已存在 Python 运行时，跳过下载");
                return;
            }
            string zip = Path.Combine(Path.GetTempPath(), "py-embed-" + Guid.NewGuid().ToString("N") + ".zip");
            var errs = new List<string>();
            try
            {
                bool got = false;
                foreach (string url in PyUrls)
                {
                    try
                    {
                        Download(url, zip, 5 * 1024 * 1024, delegate (double p)
                        {
                            report(0.72 + 0.16 * p, "下载 Python 运行时 … " + (int)(p * 100) + "%");
                        });
                        got = true;
                        break;
                    }
                    catch (Exception ex)
                    {
                        errs.Add(url + " -> " + ex.Message);
                        log("[warn] Python 源失败：" + url);
                    }
                }
                if (!got) throw new Exception("Python 运行时下载失败：" + string.Join(" | ", errs.ToArray()));
                ZipFile.ExtractToDirectory(zip, pyDir);
                log("[ok] Python 运行时已就位");
            }
            finally { try { File.Delete(zip); } catch { } }
        }

        static void Download(string url, string dst, double minBytes, Action<double> progress)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Proxy = null;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 120000;
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            req.AllowAutoRedirect = true;
            using (var resp = req.GetResponse())
            {
                long total = resp.ContentLength;
                using (var s = resp.GetResponseStream())
                using (var f = File.Create(dst))
                {
                    var buf = new byte[81920];
                    long got = 0;
                    int n;
                    int lastPct = -1;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        f.Write(buf, 0, n);
                        got += n;
                        if (progress != null && total > 0)
                        {
                            int pct = (int)(got * 100 / total);
                            if (pct != lastPct) { lastPct = pct; progress((double)got / total); }
                        }
                    }
                }
            }
            var fi = new FileInfo(dst);
            if (fi.Length < minBytes) throw new Exception("文件不完整（" + fi.Length + " 字节）");
        }

        static void CreateShortcut(string dir, Action<string> log)
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string startMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "代理节点管理器");
                Directory.CreateDirectory(startMenu);
                MakeLnk(Path.Combine(desktop, "代理节点管理器.lnk"), Path.Combine(dir, "ProxyManager.exe"), dir);
                MakeLnk(Path.Combine(startMenu, "代理节点管理器.lnk"), Path.Combine(dir, "ProxyManager.exe"), dir);
            }
            catch (Exception ex) { log("[warn] 快捷方式创建失败：" + ex.Message); }
        }

        static void MakeLnk(string lnkPath, string target, string workDir)
        {
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            object lnk = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            lnk.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
            lnk.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { workDir });
            lnk.GetType().InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { target + ",0" });
            lnk.GetType().InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "代理节点管理器" });
            lnk.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
        }

        static void WriteUninstaller(string dir)
        {
            string ps = string.Join("\r\n", new string[]
            {
                "param([switch]$Quiet)",
                "$root = $PSScriptRoot",
                "$off = Join-Path $root 'scripts\\sysproxy-off.ps1'",
                "if(Test-Path $off){ & powershell -NoProfile -ExecutionPolicy Bypass -File $off 2>$null | Out-Null }",
                "Get-Process mihomo* -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue",
                "Get-Process ProxyManager* -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue",
                "$desk = [Environment]::GetFolderPath('Desktop')",
                "Remove-Item (Join-Path $desk '代理节点管理器.lnk') -ErrorAction SilentlyContinue",
                "$sm = Join-Path ([Environment]::GetFolderPath('Programs')) '代理节点管理器'",
                "Remove-Item $sm -Recurse -Force -ErrorAction SilentlyContinue",
                "Remove-Item 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\ProxyManager' -Recurse -ErrorAction SilentlyContinue",
                "if(-not $Quiet){ Write-Host '正在删除安装目录…' }",
                "Start-Process powershell -WindowStyle Hidden -ArgumentList '-NoProfile','-Command',\"Start-Sleep 1; Remove-Item -LiteralPath '$root' -Recurse -Force\"",
                ""
            });
            File.WriteAllText(Path.Combine(dir, "uninstall.ps1"), ps, new UTF8Encoding(true));
        }

        static void RegisterUninstall(string dir)
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\ProxyManager"))
                {
                    k.SetValue("DisplayName", "代理节点管理器 (ProxyManager)");
                    k.SetValue("DisplayVersion", MihomoVersion);
                    k.SetValue("Publisher", "ProxyManager");
                    k.SetValue("InstallLocation", dir);
                    k.SetValue("DisplayIcon", Path.Combine(dir, "ProxyManager.exe"));
                    k.SetValue("UninstallString", "powershell -NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(dir, "uninstall.ps1") + "\"");
                    k.SetValue("NoModify", 1, Microsoft.Win32.RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, Microsoft.Win32.RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        static void SelfCheck(string dir, Action<string> log)
        {
            string core = Path.Combine(dir, "core\\bin\\mihomo-windows-amd64-compatible.exe");
            if (!File.Exists(core)) throw new Exception("自检失败：内核缺失");
            string py = Path.Combine(dir, "tools\\python\\python.exe");
            if (File.Exists(py))
            {
                try
                {
                    var psi = new ProcessStartInfo(py, "-c \"import sys;print(sys.version.split()[0])\"")
                    {
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    };
                    using (var p = Process.Start(psi))
                    {
                        string outp = p.StandardOutput.ReadToEnd().Trim();
                        p.WaitForExit(15000);
                        log("[ok] Python 自检：" + outp);
                    }
                }
                catch (Exception ex) { log("[warn] Python 自检失败：" + ex.Message); }
            }
            foreach (string g in new string[] { "geoip.metadb", "Country.mmdb", "geosite.dat", "geoip.dat" })
            {
                var fi = new FileInfo(Path.Combine(dir, g));
                if (!fi.Exists || fi.Length < 1024 * 1024) throw new Exception("自检失败：规则数据 " + g + " 缺失");
            }
            log("[ok] 内核 / 规则数据 / Python 全部就位");
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool silent = args.Any(a => a.Equals("/S", StringComparison.OrdinalIgnoreCase));
            bool noShortcut = args.Any(a => a.Equals("/NOSHORTCUT", StringComparison.OrdinalIgnoreCase));
            string dir = null;
            foreach (var a in args)
                if (a.StartsWith("/D=", StringComparison.OrdinalIgnoreCase)) dir = a.Substring(3).Trim('"');
            if (dir == null) dir = Installer.DefaultDir;

            if (silent)
            {
                try
                {
string lg = Path.Combine(Path.GetTempPath(), "pmsetup-silent.log");
                    try { File.Delete(lg); } catch { }
                    Installer.Run(dir, delegate { }, delegate (string l)
                    {
                        Console.WriteLine(l);
                        try { File.AppendAllText(lg, l + "\r\n", new UTF8Encoding(false)); } catch { }
                    }, !noShortcut);
                    Console.WriteLine("[ok] silent install done -> " + dir);
                    Environment.Exit(0);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[err] " + ex.Message);
                    Environment.Exit(1);
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
        }
    }
}
