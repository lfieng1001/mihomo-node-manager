using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace PMG
{
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(15, 17, 21);
        public static readonly Color BgTop = Color.FromArgb(26, 31, 40);
        public static readonly Color Card = Color.FromArgb(30, 34, 42);
        public static readonly Color CardHi = Color.FromArgb(38, 43, 54);
        public static readonly Color Text = Color.FromArgb(233, 237, 244);
        public static readonly Color Muted = Color.FromArgb(138, 147, 162);
        public static readonly Color Blue = Color.FromArgb(79, 140, 255);
        public static readonly Color Violet = Color.FromArgb(150, 120, 255);
        public static readonly Color Teal = Color.FromArgb(45, 199, 178);
        public static readonly Color Green = Color.FromArgb(74, 222, 128);
        public static readonly Color Amber = Color.FromArgb(251, 191, 36);
        public static readonly Color Red = Color.FromArgb(248, 113, 113);
        public static readonly Color Cyan = Color.FromArgb(103, 232, 249);
        public static readonly Color Pink = Color.FromArgb(244, 114, 182);

        public static Color Blend(Color a, Color b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }

    static class Ui
    {
        public static GraphicsPath Round(Rectangle r, int rad)
        {
            GraphicsPath p = new GraphicsPath();
            if (rad <= 0) { p.AddRectangle(r); return p; }
            int d = rad * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Rectangle r, int rad, Color c)
        {
            using (GraphicsPath p = Round(r, rad))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, p);
        }
    }

    /// <summary>带悬停辉光、按下缩放、点击水波纹的圆角按钮。</summary>
    class GlassButton : Control
    {
        public Color Accent = Theme.Blue;
        public string Sub = "";
        public bool Primary = false;
        public int Radius = 14;
        public bool Busy = false;

        float hoverT, hoverTarget, pressT, pressTarget;
        float ripple;
        bool rippleOn;
        Point rippleCenter;
        Timer anim;

        public GlassButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold);
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
            anim = new Timer();
            anim.Interval = 15;
            anim.Tick += AnimTick;
        }

        void AnimTick(object sender, EventArgs e)
        {
            bool moving = false;
            hoverT += (hoverTarget - hoverT) * 0.30f;
            if (Math.Abs(hoverTarget - hoverT) < 0.008f) hoverT = hoverTarget; else moving = true;
            pressT += (pressTarget - pressT) * 0.45f;
            if (Math.Abs(pressTarget - pressT) < 0.008f) pressT = pressTarget; else moving = true;
            if (rippleOn)
            {
                ripple += 0.042f;
                if (ripple >= 1f) { rippleOn = false; ripple = 0f; }
                else moving = true;
            }
            Invalidate();
            if (!moving) anim.Stop();
        }

        void Kick() { if (!anim.Enabled) anim.Start(); }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (Enabled && !Busy) { hoverTarget = 1f; Kick(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverTarget = 0f; pressTarget = 0f; Kick();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || Busy) return;
            pressTarget = 1f;
            ripple = 0f;
            rippleOn = true;
            rippleCenter = e.Location;
            Kick();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            pressTarget = 0f;
            Kick();
        }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            using (SolidBrush bg = new SolidBrush(parentBg)) g.FillRectangle(bg, ClientRectangle);

            float dim = (Enabled && !Busy) ? 1f : 0.42f;
            int lift = (int)Math.Round(pressT * 2f);
            Rectangle r = new Rectangle(3, 4 + lift, Width - 8, Height - 12);

            using (GraphicsPath sp = Ui.Round(new Rectangle(r.X, r.Y + 3, r.Width, r.Height), Radius))
            using (SolidBrush sb = new SolidBrush(Color.FromArgb((int)(72 * dim), 0, 0, 0)))
                g.FillPath(sb, sp);

            Color baseTop = Primary ? Theme.Blend(Accent, Color.White, 0.18f) : Theme.Card;
            Color baseBot = Primary ? Theme.Blend(Accent, Color.Black, 0.22f) : Color.FromArgb(23, 26, 33);
            Color hoverTop = Primary ? Theme.Blend(Accent, Color.White, 0.30f) : Theme.Blend(Theme.Card, Accent, 0.24f);
            Color hoverBot = Primary ? Theme.Blend(Accent, Color.Black, 0.10f) : Theme.Blend(Color.FromArgb(23, 26, 33), Accent, 0.32f);

            Color top = Theme.Blend(baseTop, hoverTop, hoverT);
            Color bot = Theme.Blend(baseBot, hoverBot, hoverT);
            top = Theme.Blend(top, Color.Black, pressT * 0.10f);
            bot = Theme.Blend(bot, Color.Black, pressT * 0.10f);

            using (GraphicsPath path = Ui.Round(r, Radius))
            {
                using (LinearGradientBrush lg = new LinearGradientBrush(
                    new Rectangle(r.X, r.Y, r.Width, r.Height + 1), top, bot, 90f))
                    g.FillPath(lg, path);

                using (Pen pen = new Pen(Color.FromArgb((int)((Primary ? 70 : 38) * dim), 255, 255, 255), 1f))
                {
                    Region old = g.Clip;
                    g.SetClip(path);
                    g.DrawLine(pen, r.X + 14, r.Y + 1, r.Right - 14, r.Y + 1);
                    g.Clip = old;
                }

                if (rippleOn && ripple > 0.001f)
                {
                    float maxR = (float)Math.Sqrt(r.Width * r.Width + r.Height * r.Height) * 1.1f;
                    float rr = maxR * ripple;
                    int a = (int)(96 * (1f - ripple) * dim);
                    if (a > 0)
                    {
                        Region old = g.Clip;
                        g.SetClip(path);
                        using (SolidBrush rb = new SolidBrush(Color.FromArgb(a, Primary ? Color.White : Accent)))
                            g.FillEllipse(rb, rippleCenter.X - rr, rippleCenter.Y - rr, rr * 2f, rr * 2f);
                        g.Clip = old;
                    }
                }

                Color bc = Primary
                    ? Color.FromArgb((int)((60 + 90 * hoverT) * dim), Theme.Blend(Accent, Color.White, 0.45f))
                    : Color.FromArgb((int)((36 + 100 * hoverT) * dim), Theme.Blend(Accent, Color.White, 0.25f));
                using (Pen bp = new Pen(bc, 1.2f)) g.DrawPath(bp, path);
            }

            float dotY = r.Y + r.Height / 2f;
            using (SolidBrush db = new SolidBrush(Color.FromArgb(
                (int)((Primary ? 235 : 170 + 70 * hoverT) * dim), Primary ? Color.White : Accent)))
                g.FillEllipse(db, r.X + 20, dotY - 5f, 10f, 10f);

            int tx = r.X + 44;
            int tw = r.Width - 44 - 18;
            Color tc = Color.FromArgb((int)(255 * dim), Primary ? Color.White : Theme.Text);
            Color sc = Primary ? Color.FromArgb((int)(215 * dim), 235, 242, 255) : Color.FromArgb((int)(255 * dim), Theme.Muted);

            bool hasSub = !string.IsNullOrEmpty(Sub);
            Rectangle trMain = hasSub
                ? new Rectangle(tx, r.Y + 13, tw, 26)
                : new Rectangle(tx, r.Y + (r.Height - 26) / 2, tw, 26);
            TextRenderer.DrawText(g, Text, Font, trMain, tc,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (hasSub)
            {
                using (Font sf = new Font("Microsoft YaHei UI", 8.8f))
                    TextRenderer.DrawText(g, Sub, sf, new Rectangle(tx, r.Y + 40, tw, 20), sc,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    class Chip : Control
    {
        public string Caption = "";
        public string Value = "—";
        public Color Dot = Theme.Muted;

        public Chip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 8.6f);
        }

        public void Set(Color dot, string value)
        {
            Dot = dot;
            Value = value ?? "—";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            using (SolidBrush bg = new SolidBrush(parentBg)) g.FillRectangle(bg, ClientRectangle);

            Ui.FillRound(g, new Rectangle(0, 0, Width - 1, Height - 1), Height / 2, Theme.Card);
            using (SolidBrush b = new SolidBrush(Dot)) g.FillEllipse(b, 11, Height / 2f - 4f, 8f, 8f);

            using (Font f1 = new Font("Microsoft YaHei UI", 8.4f))
            {
                int w1 = TextRenderer.MeasureText(g, Caption, f1).Width;
                TextRenderer.DrawText(g, Caption, f1, new Rectangle(25, 0, w1 + 4, Height), Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                using (Font f2 = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold))
                    TextRenderer.DrawText(g, Value, f2,
                        new Rectangle(25 + w1 + 4, 0, Width - 25 - w1 - 12, Height), Theme.Text,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    class MainForm : Form
    {
        const string PythonExe = @"E:\opl\.dsh\DSH NEXT\resources\runtime\x64\primary-runtime\dependencies\python\python.exe";

        string root;
        RichTextBox log;
        Panel logWrap;
        Label foot;
        Panel marquee;
        Timer marchTimer, statusTimer, fadeTimer;
        int marchPhase;
        Chip chipKernel, chipSys, chipLan, chipNode;
        GlassButton bFree, bAsia, bAmer, bEuro, bAll, bEnable, bOff, bTest, bStatus, bStop, bKill;
        GlassButton[] all;
        Process cur;
        volatile bool running;
        DateTime startedAt;
        int statusBusy;

        public MainForm()
        {
            NormalizeProcessEnvironment();
            root = ResolveRoot();
            Text = "代理节点管理器 · mihomo";
            ClientSize = new Size(920, 790);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Theme.Bg;
            Font = new Font("Microsoft YaHei UI", 9f);
            DoubleBuffered = true;
            Icon = null;

            BuildHeader();
            BuildButtons();
            BuildLog();
            BuildFooter();

            Load += OnFormLoad;
            FormClosing += OnFormClosing;

            statusTimer = new Timer();
            statusTimer.Interval = 3000;
            statusTimer.Tick += delegate
            {
                if (running)
                {
                    int sec = (int)(DateTime.Now - startedAt).TotalSeconds;
                    SetFoot("正在运行… 已 " + sec + " 秒" + (sec > 20 ? "（下载 / 测速较慢属正常，请稍候）" : ""), Theme.Amber);
                }
                RefreshStatus(false);
            };

            fadeTimer = new Timer();
            fadeTimer.Interval = 16;
            fadeTimer.Tick += delegate
            {
                if (Opacity >= 1.0) { fadeTimer.Stop(); return; }
                Opacity = Math.Min(1.0, Opacity + 0.10);
            };

            Opacity = 0.0;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr GetEnvironmentStringsW();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool FreeEnvironmentStringsW(IntPtr lpszEnvironmentBlock);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetEnvironmentVariableW(string lpName, string lpValue);

        /// <summary>
        /// Windows 的进程环境块可以同时存在 NO_PROXY 和 no_proxy 这种只差大小写的重名变量，
        /// 但 .NET Framework 的 ProcessStartInfo.EnvironmentVariables 枚举时会抛「已添加项」异常，
        /// 导致所有启动 PowerShell 任务的按钮失效。这里用原生 API 枚举环境块，把重名变量合并成一份。
        /// </summary>
        static void NormalizeProcessEnvironment()
        {
            IntPtr block = GetEnvironmentStringsW();
            if (block == IntPtr.Zero) return;
            System.Collections.Generic.List<string[]> first = new System.Collections.Generic.List<string[]>();
            System.Collections.Generic.HashSet<string> seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            System.Collections.Generic.HashSet<string> duplicates = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                IntPtr p = block;
                while (true)
                {
                    string entry = Marshal.PtrToStringUni(p);
                    if (string.IsNullOrEmpty(entry)) break;
                    p = IntPtr.Add(p, (entry.Length + 1) * 2);
                    int eq = entry.IndexOf('=');
                    if (eq <= 0) continue; // "=C:=..." 这类伪变量保持原样
                    string key = entry.Substring(0, eq);
                    string val = entry.Substring(eq + 1);
                    if (seen.Add(key)) first.Add(new string[] { key, val });
                    else duplicates.Add(key);
                }
            }
            finally { FreeEnvironmentStringsW(block); }

            foreach (string dupName in duplicates)
            {
                // Windows 环境变量名不分大小写：先整组删除，再写回枚举到的第一份。
                SetEnvironmentVariableW(dupName, null);
                for (int i = 0; i < first.Count; i++)
                {
                    if (string.Equals(first[i][0], dupName, StringComparison.OrdinalIgnoreCase))
                    {
                        SetEnvironmentVariableW(first[i][0], first[i][1]);
                        break;
                    }
                }
            }
        }

        string ResolveRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            DirectoryInfo d = new DirectoryInfo(dir);
            for (int i = 0; i < 4 && d != null; i++)
            {
                if (File.Exists(Path.Combine(d.FullName, "rescan.ps1"))) return d.FullName;
                d = d.Parent;
            }
            return @"E:\GPT\proxy";
        }

        void OnFormLoad(object sender, EventArgs e)
        {
            fadeTimer.Start();
            statusTimer.Start();
            AppendLog("欢迎使用代理节点管理器。右上角实时显示内核 / 系统代理 / 当前节点状态。", Theme.Muted);
            AppendLog("按钮说明：重扫免费节点池会强制重抓全部免费订阅（忽略 45 分钟缓存）并全量重新测速验证；抓取亚洲 / 美洲 / 欧洲节点按地区重扫；都会自动完成 抓订阅 → 生成配置 → 校验 → 启动 → 测速 → ChatGPT 验证 → 锁定 → 开系统代理。", Theme.Muted);
            AppendLog("", Theme.Muted);
            RefreshStatus(true);
        }

        void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (running && cur != null)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("taskkill", "/F /T /PID " + cur.Id);
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                }
                catch { }
            }
        }

        // ---------- UI 构建 ----------

        void BuildHeader()
        {
            Panel head = new Panel();
            head.SetBounds(0, 0, ClientSize.Width, 106);
            head.BackColor = Theme.Bg;
            head.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (LinearGradientBrush lg = new LinearGradientBrush(head.ClientRectangle, Theme.BgTop, Theme.Bg, 90f))
                    g.FillRectangle(lg, head.ClientRectangle);

                using (GraphicsPath gp = Ui.Round(new Rectangle(-200, -230, 480, 480), 240))
                using (PathGradientBrush pb = new PathGradientBrush(gp))
                {
                    pb.CenterColor = Color.FromArgb(60, Theme.Blue);
                    pb.SurroundColors = new Color[] { Color.FromArgb(0, Theme.Blue) };
                    g.FillPath(pb, gp);
                }
                using (GraphicsPath gp2 = Ui.Round(new Rectangle(560, -260, 520, 460), 230))
                using (PathGradientBrush pb2 = new PathGradientBrush(gp2))
                {
                    pb2.CenterColor = Color.FromArgb(46, Theme.Violet);
                    pb2.SurroundColors = new Color[] { Color.FromArgb(0, Theme.Violet) };
                    g.FillPath(pb2, gp2);
                }

                using (Font f1 = new Font("Microsoft YaHei UI", 17f, FontStyle.Bold))
                    TextRenderer.DrawText(g, "代理节点管理器", f1, new Point(26, 14), Theme.Text);
                using (Font f2 = new Font("Microsoft YaHei UI", 9.4f))
                    TextRenderer.DrawText(g, "通用模式 · 国内直连 / 其余站点走代理 · mihomo v1.19", f2, new Point(28, 58), Theme.Muted);

                using (Pen pen = new Pen(Color.FromArgb(38, 255, 255, 255), 1f))
                    g.DrawLine(pen, 0, head.Height - 1, head.Width, head.Height - 1);
            };

            chipKernel = new Chip();
            chipKernel.Caption = "内核";
            chipKernel.SetBounds(690, 6, 206, 28);

            chipSys = new Chip();
            chipSys.Caption = "系统代理";
            chipSys.SetBounds(690, 39, 206, 28);

            chipLan = new Chip();
            chipLan.Caption = "局域网";
            chipLan.Set(Theme.Muted, "检测中…");
            chipLan.SetBounds(690, 72, 206, 28);

            head.Controls.Add(chipKernel);
            head.Controls.Add(chipSys);
            head.Controls.Add(chipLan);
            Controls.Add(head);
        }

        GlassButton MakeButton(string text, string sub, Color accent, bool primary,
            int x, int y, int w, int h, EventHandler onClick)
        {
            GlassButton b = new GlassButton();
            b.Text = text;
            b.Sub = sub;
            b.Accent = accent;
            b.Primary = primary;
            b.SetBounds(x, y, w, h);
            b.Click += onClick;
            Controls.Add(b);
            return b;
        }

        void BuildButtons()
        {
            int w = 280, h = 78;
            int x1 = 24, x2 = 320, x3 = 616;
            int y1 = 118, y2 = 204, y3 = 290, y4 = 376;

            bFree = MakeButton("重扫免费节点池", "强制重抓全部免费订阅 · 忽略缓存 · 全量重新测速", Theme.Green, true, x1, y1, w, h, delegate { RescanFreePool(); });
            bAsia = MakeButton("抓取亚洲节点", "日 / 韩 / 新 / 台 · 低延迟优先", Theme.Teal, true, x2, y1, w, h, delegate { StartRescan("asia", "抓取亚洲节点"); });
            bAmer = MakeButton("抓取美洲节点", "美国 / 加拿大 / 南美 · 重新测速", Theme.Blue, true, x3, y1, w, h, delegate { StartRescan("americas", "抓取美洲节点"); });
            bEuro = MakeButton("抓取欧洲节点", "英 / 法 / 德 / 荷 / 北欧 · 重新测速", Theme.Violet, true, x1, y2, w, h, delegate { StartRescan("europe", "抓取欧洲节点"); });
            bAll = MakeButton("亚洲 + 美洲 + 欧洲", "三洲订阅源合并，节点池最大", Theme.Pink, false, x2, y2, w, h, delegate { StartRescan("all", "抓取亚洲 + 美洲 + 欧洲节点"); });
            bEnable = MakeButton("用当前配置启用", "跳过抓取，直接起内核 + 开代理", Theme.Blue, false, x3, y2, w, h, delegate { EnableExisting(); });
            bOff = MakeButton("关闭系统代理", "只关系统代理，内核继续后台运行", Theme.Amber, false, x1, y3, w, h, delegate { ProxyOff(); });
            bTest = MakeButton("连通性检测", "ChatGPT · Google · GitHub", Theme.Green, false, x2, y3, w, h, delegate { RunConnectivity(); });
            bStatus = MakeButton("查看运行状态", "进程 / 端口 / 当前节点 / 系统代理", Theme.Cyan, false, x3, y3, w, h, delegate { ShowStatusDetail(); });
            bStop = MakeButton("停止当前任务", "中断正在进行的抓取 / 测速流程", Theme.Red, false, x2, y4, w, h, delegate { StopTask(); });
            bStop.Enabled = false;
            bStop.Busy = true;
            bKill = MakeButton("关闭内核", "停止 mihomo 进程并关闭系统代理", Theme.Red, false, x1, y4, w, h, delegate { StopKernel(); });

            all = new GlassButton[] { bFree, bAsia, bAmer, bEuro, bAll, bEnable, bOff, bTest, bStatus, bStop, bKill };
        }

        void BuildLog()
        {
            logWrap = new Panel();
            logWrap.SetBounds(24, 464, ClientSize.Width - 48, 256);
            logWrap.BackColor = Color.FromArgb(12, 14, 18);
            logWrap.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath p = Ui.Round(new Rectangle(0, 0, logWrap.Width - 1, logWrap.Height - 1), 12))
                using (Pen pen = new Pen(Color.FromArgb(46, 255, 255, 255), 1.2f))
                    g.DrawPath(pen, p);
            };

            log = new RichTextBox();
            log.SetBounds(12, 10, logWrap.Width - 24, logWrap.Height - 20);
            log.BackColor = Color.FromArgb(12, 14, 18);
            log.ForeColor = Color.FromArgb(208, 214, 224);
            log.BorderStyle = BorderStyle.None;
            log.ReadOnly = true;
            log.WordWrap = true;
            log.DetectUrls = false;
            log.ScrollBars = RichTextBoxScrollBars.None;
            log.Font = new Font("Consolas", 9.5f);
            logWrap.Controls.Add(log);
            Controls.Add(logWrap);
        }

        void BuildFooter()
        {
            marquee = new Panel();
            marquee.SetBounds(24, 736, ClientSize.Width - 48, 3);
            marquee.BackColor = Color.FromArgb(26, 30, 38);
            marquee.Paint += delegate(object s, PaintEventArgs e)
            {
                if (!running) return;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int track = marquee.Width;
                int span = 180;
                int x = (marchPhase % (track + span)) - span;
                Rectangle rect = new Rectangle(x, 0, span, 3);
                using (LinearGradientBrush lg = new LinearGradientBrush(rect,
                    Color.FromArgb(0, Theme.Blue), Theme.Teal, 0f))
                {
                    ColorBlend cb = new ColorBlend(3);
                    cb.Colors = new Color[] { Color.FromArgb(0, Theme.Blue), Theme.Teal, Color.FromArgb(0, Theme.Blue) };
                    cb.Positions = new float[] { 0f, 0.5f, 1f };
                    lg.InterpolationColors = cb;
                    g.FillRectangle(lg, rect.X, 0, span, 3);
                }
            };
            marchTimer = new Timer();
            marchTimer.Interval = 18;
            marchTimer.Tick += delegate { marchPhase += 6; marquee.Invalidate(); };

            foot = new Label();
            foot.SetBounds(24, 748, 580, 24);
            foot.ForeColor = Theme.Muted;
            foot.Font = new Font("Microsoft YaHei UI", 8.8f);
            foot.Text = "就绪";

            chipNode = new Chip();
            chipNode.Caption = "当前节点";
            chipNode.SetBounds(612, 744, ClientSize.Width - 636, 28);

            Controls.Add(marquee);
            Controls.Add(foot);
            Controls.Add(chipNode);
        }

        // ---------- 日志 ----------

        Color Classify(string line)
        {
            string l = line ?? "";
            if (l.IndexOf("[result]") >= 0) return Theme.Cyan;
            if (l.IndexOf("[失败]") >= 0 || l.IndexOf("[err]") >= 0 || l.IndexOf("[错误]") >= 0
                || l.IndexOf("test failed", StringComparison.OrdinalIgnoreCase) >= 0) return Theme.Red;
            if (l.IndexOf("[ok]") >= 0 || l.IndexOf("[完成]") >= 0 || l.IndexOf("[proxy] on") >= 0) return Theme.Green;
            if (l.IndexOf("[3/6] reject") >= 0 || l.IndexOf("[提示]") >= 0) return Theme.Amber;
            if (l.IndexOf("===") >= 0 || l.IndexOf("[1/6]") >= 0 || l.IndexOf("[2/6]") >= 0 || l.IndexOf("[3/6]") >= 0
                || l.IndexOf("[4/6]") >= 0 || l.IndexOf("[5/6]") >= 0 || l.IndexOf("[6/6]") >= 0) return Color.FromArgb(180, 200, 255);
            return Color.FromArgb(206, 213, 224);
        }

        void AppendLog(string line) { AppendLog(line, Color.Empty); }

        void AppendLog(string line, Color color)
        {
            if (log == null) return;
            if (log.InvokeRequired) { try { log.BeginInvoke(new Action<string, Color>(AppendLog), line, color); } catch { } return; }
            Color c = color == Color.Empty ? Classify(line) : color;
            try
            {
                if (log.TextLength > 300000) log.Clear();
                log.SelectionStart = log.TextLength;
                log.SelectionLength = 0;
                log.SelectionColor = c;
                log.AppendText((line ?? "") + "\n");
                log.SelectionStart = log.TextLength;
                log.ScrollToCaret();
            }
            catch { }
        }

        // ---------- 状态 ----------

        void SetBusy(bool busy)
        {
            running = busy;
            if (busy) startedAt = DateTime.Now;
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] == bStop) continue;
                    all[i].Busy = busy;
                    all[i].Invalidate();
                }
            }
            if (bStop != null)
            {
                bStop.Busy = !busy;
                bStop.Enabled = busy;
                bStop.Invalidate();
            }
            if (busy)
            {
                marchPhase = 0;
                marchTimer.Start();
                SetFoot("正在运行…", Theme.Amber);
            }
            else
            {
                marchTimer.Stop();
                marquee.Invalidate();
            }
        }

        void SetFoot(string text, Color color)
        {
            if (foot.InvokeRequired) { try { foot.BeginInvoke(new Action<string, Color>(SetFoot), text, color); } catch { } return; }
            foot.Text = text;
            foot.ForeColor = color;
        }

        void ApplyStatus(bool kernelUp, string node, bool sysOn, string server, string lanIp)
        {
            chipKernel.Set(kernelUp ? Theme.Green : Theme.Red, kernelUp ? "运行中" : "未运行");
            chipSys.Set(sysOn ? Theme.Green : Theme.Muted, sysOn ? (string.IsNullOrEmpty(server) ? "已开启" : "已开启 " + server) : "已关闭");
            chipNode.Set(kernelUp ? Theme.Cyan : Theme.Muted, string.IsNullOrEmpty(node) ? "—" : node);
            ApplyLan(lanIp);
            if (!running) SetFoot(kernelUp ? "就绪 · 内核运行中" : "就绪 · 内核未运行", kernelUp ? Theme.Muted : Theme.Muted);
        }

        string lastLanIp;

        void ApplyLan(string ip)
        {
            bool has = !string.IsNullOrEmpty(ip);
            chipLan.Set(has ? Theme.Cyan : Theme.Red, has ? ip : "无网络");
            chipLan.Tag = has ? ip : "";
            if (has && lastLanIp != null && ip != lastLanIp)
                AppendLog("[提示] 局域网 IP 已变化：" + lastLanIp + " → " + ip
                    + "（手机端 WiFi 代理需改成 " + ip + ":7890）", Theme.Amber);
            lastLanIp = has ? ip : null;
        }

        /// <summary>取本机最可能的局域网 IPv4：优先物理网卡、有默认网关、无线、非虚拟网卡。</summary>
        static string GetLanIp()
        {
            string best = null;
            int bestScore = -1;
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                foreach (NetworkInterface ni in nics)
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    string nm = (ni.Name + " " + ni.Description).ToLowerInvariant();
                    bool virt = nm.Contains("virtualbox") || nm.Contains("vmware") || nm.Contains("vethernet")
                        || nm.Contains("hyper-v") || nm.Contains("loopback") || nm.Contains("tap-")
                        || nm.Contains("tailscale") || nm.Contains("zerotier") || nm.Contains("wsl");

                    bool hasGw = false;
                    try
                    {
                        foreach (GatewayIPAddressInformation gw in ni.GetIPProperties().GatewayAddresses)
                        {
                            if (gw.Address != null && !gw.Address.ToString().StartsWith("0.0.0.0")) { hasGw = true; break; }
                        }
                    }
                    catch { }

                    int baseScore = (virt ? 0 : 10) + (hasGw ? 20 : 0)
                        + (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 5 : 0);

                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("169.254.") || ip.StartsWith("127.")) continue;
                        if (baseScore > bestScore) { bestScore = baseScore; best = ip; }
                        break;
                    }
                }
            }
            catch { }
            return best;
        }

        string GetApi(string url)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Proxy = null;
                req.Timeout = 3000;
                req.ReadWriteTimeout = 3000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    return sr.ReadToEnd();
            }
            catch { return null; }
        }

        void RefreshStatus(bool withLog)
        {
            if (Interlocked.CompareExchange(ref statusBusy, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string ver = GetApi("http://127.0.0.1:9090/version");
                    string node = "";
                    string grp = GetApi("http://127.0.0.1:9090/proxies/PROXY");
                    if (grp != null)
                    {
                        Match m = Regex.Match(grp, "\"now\"\\s*:\\s*\"([^\"]*)\"");
                        if (m.Success) node = m.Groups[1].Value;
                    }
                    bool sysOn = false;
                    string srv = "";
                    try
                    {
                        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                        {
                            if (k != null)
                            {
                                object en = k.GetValue("ProxyEnable");
                                object sv = k.GetValue("ProxyServer");
                                sysOn = en != null && Convert.ToInt32(en) == 1;
                                srv = sv == null ? "" : sv.ToString();
                            }
                        }
                    }
                    catch { }

                    string lanIp = GetLanIp();

                    try
                    {
                        BeginInvoke(new Action(delegate
                        {
                            ApplyStatus(ver != null, node, sysOn, srv, lanIp);
                            if (withLog)
                            {
                                AppendLog("内核端口 9090：" + (ver != null ? "可访问 " + ver.Trim() : "不可访问"), ver != null ? Theme.Green : Theme.Muted);
                                AppendLog("系统代理：" + (sysOn ? "已开启 " + srv : "已关闭"), sysOn ? Theme.Green : Theme.Muted);
                                AppendLog("当前节点：" + (string.IsNullOrEmpty(node) ? "—" : node), Theme.Cyan);
                                AppendLog("局域网 IP：" + (string.IsNullOrEmpty(lanIp) ? "无网络" : lanIp)
                                    + (string.IsNullOrEmpty(lanIp) ? "" : "（手机 WiFi 代理填 " + lanIp + ":7890）"),
                                    string.IsNullOrEmpty(lanIp) ? Theme.Muted : Theme.Cyan);
                            }
                        }));
                    }
                    catch { }
                }
                finally { Interlocked.Exchange(ref statusBusy, 0); }
            });
        }

        // ---------- 动作 ----------

        void StartRescan(string region, string title)
        {
            if (running) { AppendLog("[提示] 已有任务在运行，请先等待完成或点『停止当前任务』。", Theme.Amber); return; }
            AppendLog("");
            AppendLog("=== " + title + " ===", Theme.Cyan);
            AppendLog("流程：抓订阅 → 生成配置 → 校验 → 启动/热重载 → 延迟测速 → ChatGPT 验证 → 锁定节点 → 开系统代理", Theme.Muted);
            string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(root, "rescan.ps1")
                + "\" -Region " + region + " -VerifyTop 40";
            StartTask("powershell.exe", args);
        }

        void RescanFreePool()
        {
            if (running) { AppendLog("[提示] 已有任务在运行，请先等待完成或点『停止当前任务』。", Theme.Amber); return; }
            AppendLog("");
            AppendLog("=== 重扫免费节点池 ===", Theme.Cyan);
            AppendLog("流程：强制重抓全部免费订阅（忽略 45 分钟缓存）→ 生成配置 → 校验 → 启动/热重载 → 延迟测速 → ChatGPT 验证 → 锁定节点 → 开系统代理", Theme.Muted);
            string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(root, "rescan.ps1")
                + "\" -Region all -ForceFetch -VerifyTop 40";
            StartTask("powershell.exe", args);
        }

        void EnableExisting()
        {
            if (running) { AppendLog("[提示] 已有任务在运行。", Theme.Amber); return; }
            AppendLog("");
            AppendLog("=== 使用当前 config.yaml 启用代理 ===", Theme.Cyan);
            string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(root, "scripts\\enable.ps1") + "\"";
            StartTask("powershell.exe", args);
        }

        void ProxyOff()
        {
            if (running) { AppendLog("[提示] 已有任务在运行。", Theme.Amber); return; }
            AppendLog("");
            AppendLog("=== 关闭系统代理 ===", Theme.Cyan);
            string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(root, "scripts\\sysproxy-off.ps1") + "\"";
            StartTask("powershell.exe", args);
        }

        void StopKernel()
        {
            if (running) { AppendLog("[提示] 已有任务在运行，请先等待完成或点『停止当前任务』。", Theme.Amber); return; }
            AppendLog("");
            AppendLog("=== 关闭内核 ===", Theme.Cyan);
            AppendLog("将停止 mihomo 进程并关闭系统代理，网络恢复直连。", Theme.Muted);
            string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(root, "scripts\\stop.ps1") + "\"";
            StartTask("powershell.exe", args);
        }

        void ShowStatusDetail()
        {
            AppendLog("");
            AppendLog("=== 运行状态 ===", Theme.Cyan);
            Process[] procs = Process.GetProcesses();
            StringBuilder sb = new StringBuilder();
            int found = 0;
            for (int i = 0; i < procs.Length; i++)
            {
                string pn;
                try { pn = procs[i].ProcessName; } catch { continue; }
                if (pn.StartsWith("mihomo", StringComparison.OrdinalIgnoreCase))
                {
                    sb.Append(pn).Append("(PID ").Append(procs[i].Id).Append(") ");
                    found++;
                }
            }
            AppendLog("内核进程 : " + (found == 0 ? "未运行" : "运行中 " + sb.ToString().Trim()), found == 0 ? Theme.Muted : Theme.Green);

            string ver = GetApi("http://127.0.0.1:9090/version");
            string cfg = GetApi("http://127.0.0.1:9090/configs");
            AppendLog("控制端口 : " + (ver != null ? "9090 可访问 " + ver.Trim() : "9090 不可访问"), ver != null ? Theme.Green : Theme.Muted);
            if (cfg != null)
            {
                Match m = Regex.Match(cfg, "\"mode\"\\s*:\\s*\"([^\"]+)\"");
                if (m.Success) AppendLog("工作模式 : " + m.Groups[1].Value);
            }
            string grp = GetApi("http://127.0.0.1:9090/proxies/PROXY");
            if (grp != null)
            {
                Match m = Regex.Match(grp, "\"now\"\\s*:\\s*\"([^\"]*)\"");
                AppendLog("当前节点 : " + (m.Success ? m.Groups[1].Value : "未知"), Theme.Cyan);
            }
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                {
                    object en = k == null ? null : k.GetValue("ProxyEnable");
                    object sv = k == null ? null : k.GetValue("ProxyServer");
                    bool on = en != null && Convert.ToInt32(en) == 1;
                    AppendLog("系统代理 : " + (on ? "已开启 " + (sv ?? "") : "已关闭"), on ? Theme.Green : Theme.Muted);
                }
            }
            catch { }
            string lanIp = GetLanIp();
            AppendLog("局域网 IP : " + (string.IsNullOrEmpty(lanIp) ? "无网络" : lanIp), string.IsNullOrEmpty(lanIp) ? Theme.Muted : Theme.Cyan);
            if (!string.IsNullOrEmpty(lanIp))
                AppendLog("手机代理 : WiFi → 配置代理 → 手动 → 服务器 " + lanIp + "，端口 7890", Theme.Muted);
            RefreshStatus(false);
        }

        void RunConnectivity()
        {
            if (running) { AppendLog("[提示] 已有任务在运行。", Theme.Amber); return; }
            SetBusy(true);
            AppendLog("");
            AppendLog("=== 连通性检测（经 127.0.0.1:7890）===", Theme.Cyan);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string[] names = new string[] { "ChatGPT", "Google", "GitHub", "YouTube" };
                string[] urls = new string[]
                {
                    "https://chatgpt.com/cdn-cgi/trace",
                    "https://www.google.com/generate_204",
                    "https://github.com/",
                    "https://www.youtube.com/"
                };
                for (int i = 0; i < urls.Length; i++)
                {
                    string r = ProbeViaProxy(urls[i]);
                    Color c = r.StartsWith("HTTP 2") || r.IndexOf("HTTP 30") >= 0 ? Theme.Green : Theme.Red;
                    AppendLog(string.Format("  {0,-9} -> {1}", names[i], r), c);
                }
                AppendLog("--- 国内直连对照 ---", Theme.Muted);
                string bd = ProbeDirect("https://www.baidu.com/");
                AppendLog(string.Format("  {0,-9} -> {1}", "Baidu", bd), bd.IndexOf("HTTP 200") >= 0 ? Theme.Green : Theme.Muted);
                AppendLog("说明：200/204 = 可用；403 多为该 IP 被 Cloudflare 拦截，换节点；FAIL = 不通。", Theme.Muted);
                DoneOnUi(0, true);
            });
        }

        string ProbeViaProxy(string url)
        {
            return DoProbe(url, new WebProxy("http://127.0.0.1:7890", false), 15000);
        }

        string ProbeDirect(string url)
        {
            return DoProbe(url, null, 10000);
        }

        string DoProbe(string url, IWebProxy proxy, int timeout)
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
                    return "HTTP " + (int)resp.StatusCode;
            }
            catch (WebException we)
            {
                HttpWebResponse hr = we.Response as HttpWebResponse;
                if (hr != null) return "HTTP " + (int)hr.StatusCode;
                return "FAIL (" + we.Status + ")";
            }
            catch (Exception ex) { return "FAIL (" + ex.GetType().Name + ")"; }
        }

        // ---------- 子进程执行 ----------

        void StartTask(string file, string args)
        {
            SetBusy(true);
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = file;
            psi.Arguments = args;
            psi.WorkingDirectory = root;
            psi.UseShellExecute = false;
            // CREATE_NO_WINDOW：子进程有一个「没有窗口的控制台」，孙进程（python/curl）继承它，
            // 不会各自新开窗口；同时 Write-Host 的输出仍走 stdout 管道，日志能实时进界面。
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = new UTF8Encoding(false);
            psi.StandardErrorEncoding = new UTF8Encoding(false);
            // 系统环境里可能同时存在 NO_PROXY / no_proxy（大小写不同的同名字段），
            // StringDictionary 是大小写不敏感的，直接 Start() 会抛
            // “已添加项。字典中的关键字: 'NO_PROXY' 所添加的关键字: 'no_proxy'”。
            // 这里先清空，再按大小写不敏感去重地灌回去。
            psi.EnvironmentVariables.Clear();
            foreach (System.Collections.DictionaryEntry de in Environment.GetEnvironmentVariables())
            {
                string ek = Convert.ToString(de.Key);
                string ev = Convert.ToString(de.Value);
                if (ek.Length == 0 || psi.EnvironmentVariables.ContainsKey(ek)) continue;
                psi.EnvironmentVariables[ek] = ev;
            }
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

            Process p = new Process();
            p.StartInfo = psi;
            p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data != null) AppendLog(e.Data);
            };
            p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data != null && e.Data.Trim().Length > 0) AppendLog(e.Data);
            };
            p.EnableRaisingEvents = true;
            p.Exited += delegate
            {
                int code = 0;
                try { code = p.ExitCode; } catch { }
                // 带超时：万一某个孙进程还牵着我方的输出管道，别把界面卡死在这里。
                try { p.WaitForExit(3000); } catch { }
                DoneOnUi(code, false);
            };
            cur = p;
            try
            {
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
            }
            catch (Exception ex)
            {
                AppendLog("[错误] 启动失败：" + ex.Message, Theme.Red);
                DoneOnUi(126, false);
            }
        }

        void DoneOnUi(int code, bool inThread)
        {
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action<int>(OnTaskDone), code); return; }
                OnTaskDone(code);
            }
            catch { }
        }

        void OnTaskDone(int code)
        {
            if (code != 0) AppendLog("", Theme.Muted);
            if (code == 0) AppendLog("[完成] 操作成功。", Theme.Green);
            else if (code == 2) AppendLog("[失败] 本轮没有找到可用节点，请再点一次抓取，或换另外的地区。", Theme.Red);
            else AppendLog("[失败] 退出码 " + code + "，详见上方输出。", Theme.Red);

            cur = null;
            SetBusy(false);
            SetFoot(code == 0 ? "完成" : "失败", code == 0 ? Theme.Green : Theme.Red);
            RefreshStatus(false);
        }

        void StopTask()
        {
            if (!running) { AppendLog("[提示] 当前没有运行中的任务。", Theme.Amber); return; }
            Process p = cur;
            if (p != null)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("taskkill", "/F /T /PID " + p.Id);
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                }
                catch { }
            }
            running = false;
            SetBusy(false);
            SetFoot("已停止", Theme.Amber);
            AppendLog("[stop] 已请求终止当前任务（内核不会被杀掉，避免权限问题）。", Theme.Amber);
        }
    }
}
