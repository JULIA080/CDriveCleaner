using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("C盘清理")]
[assembly: AssemblyDescription("轻量免安装的 Windows C 盘缓存与临时文件清理工具")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("")]
[assembly: AssemblyProduct("DiskCacheCheck (C盘清理)")]
[assembly: AssemblyCopyright("Copyright © 2026 DiskCacheCheck Contributors")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace DiskCacheCheck
{
    public enum ItemKind
    {
        DirContents,
        ThumbFiles,
        MemDump,
        ChromeCache,
        EdgeCache,
        BraveCache,
        FirefoxCache,
        ElectronCache,
        EpicCache,
        RecycleBin
    }

    public class CleanItem
    {
        public string Name;
        public string Target;
        public string Note;
        public bool NeedAdmin;
        public ItemKind Kind;
        public long Size = -1;
        public bool IsWarn;
        public bool OptionalApp;
        public bool ExistsOnDisk = true;
        public bool IsChecked;
        public ListViewItem Row;
    }

    internal class DonutGauge : Control
    {
        private double percent = 0;
        private string mainText = "0%";
        private string subText = "C盘已用";
        private Color arcColor = Color.FromArgb(0, 120, 212);

        public DonutGauge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(243, 246, 250);
            Size = new Size(94, 94);
        }

        public void SetState(double pct, string main, string sub, Color color)
        {
            if (pct < 0) pct = 0;
            if (pct > 100) pct = 100;
            percent = pct;
            mainText = main ?? "";
            subText = sub ?? "";
            arcColor = color;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int side = Math.Min(Width, Height) - 12;
            if (side < 24) return;
            float x = (Width - side) / 2f;
            float y = (Height - side) / 2f;
            float thickness = Math.Max(7f, side * 0.11f);
            RectangleF rect = new RectangleF(x, y, side, side);

            using (Pen trackPen = new Pen(Color.FromArgb(224, 231, 240), thickness))
            {
                g.DrawArc(trackPen, rect, 0, 360);
            }

            if (percent > 0.2)
            {
                using (Pen arcPen = new Pen(arcColor, thickness))
                {
                    arcPen.StartCap = LineCap.Round;
                    arcPen.EndCap = LineCap.Round;
                    float sweep = (float)(360.0 * percent / 100.0);
                    g.DrawArc(arcPen, rect, -90f, sweep);
                }
            }

            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;

                float mainFontSize = Math.Max(9.5f, side * 0.16f);
                float subFontSize = Math.Max(7.5f, side * 0.095f);

                using (Font fMain = new Font("Microsoft YaHei UI", mainFontSize, FontStyle.Bold))
                using (SolidBrush bMain = new SolidBrush(Color.FromArgb(30, 41, 59)))
                {
                    RectangleF rMain = new RectangleF(0, y + side * 0.23f, Width, side * 0.34f);
                    g.DrawString(mainText, fMain, bMain, rMain, sf);
                }

                using (Font fSub = new Font("Microsoft YaHei UI", subFontSize))
                using (SolidBrush bSub = new SolidBrush(Color.FromArgb(100, 116, 139)))
                {
                    RectangleF rSub = new RectangleF(0, y + side * 0.54f, Width, side * 0.24f);
                    g.DrawString(subText, fSub, bSub, rSub, sf);
                }
            }
        }
    }

    internal class StatCard : Control
    {
        private string titleText = "";
        private string valueText = "--";
        private string subText = "";
        private Color accentColor = Color.FromArgb(0, 120, 212);

        public StatCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(243, 246, 250);
            Margin = new Padding(6, 4, 6, 4);
        }

        public void SetData(string title, string value, string sub, Color accent)
        {
            titleText = title ?? "";
            valueText = value ?? "";
            subText = sub ?? "";
            accentColor = accent;
            Invalidate();
        }

        private static GraphicsPath CreateRoundedRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2f;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            RectangleF cardRect = new RectangleF(1, 1, Width - 3, Height - 3);
            if (cardRect.Width < 20 || cardRect.Height < 20) return;

            using (GraphicsPath path = CreateRoundedRect(cardRect, 10f))
            using (SolidBrush bg = new SolidBrush(Color.White))
            using (Pen border = new Pen(Color.FromArgb(226, 232, 240), 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            // Left colored accent pill
            using (GraphicsPath bar = CreateRoundedRect(new RectangleF(10, 14, 4, Math.Max(16, Height - 28)), 2f))
            using (SolidBrush ab = new SolidBrush(accentColor))
            {
                g.FillPath(ab, bar);
            }

            float left = 22f;
            float availW = Math.Max(20f, Width - left - 10f);

            using (StringFormat sf = new StringFormat())
            {
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;

                using (Font fTitle = new Font("Microsoft YaHei UI", 8.5f))
                using (SolidBrush bTitle = new SolidBrush(Color.FromArgb(100, 116, 139)))
                {
                    g.DrawString(titleText, fTitle, bTitle, new RectangleF(left, 11f, availW, 18f), sf);
                }

                using (Font fVal = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold))
                using (SolidBrush bVal = new SolidBrush(Color.FromArgb(15, 23, 42)))
                {
                    g.DrawString(valueText, fVal, bVal, new RectangleF(left, 31f, availW, 28f), sf);
                }

                using (Font fSub = new Font("Microsoft YaHei UI", 8f))
                using (SolidBrush bSub = new SolidBrush(Color.FromArgb(120, 134, 152)))
                {
                    g.DrawString(subText, fSub, bSub, new RectangleF(left, 61f, availW, 18f), sf);
                }
            }
        }
    }

    internal class SlimProgressBar : Control
    {
        private double percent = 0;
        private Color fillColor = Color.FromArgb(0, 120, 212);

        public SlimProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(243, 246, 250);
            Height = 8;
        }

        public void SetProgress(double pct, Color color)
        {
            if (pct < 0) pct = 0;
            if (pct > 100) pct = 100;
            percent = pct;
            fillColor = color;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int padX = 14;
            int barW = Width - padX * 2;
            int barH = 5;
            if (barW <= 0) return;
            int y = (Height - barH) / 2;

            using (SolidBrush track = new SolidBrush(Color.FromArgb(226, 232, 240)))
            {
                g.FillRectangle(track, padX, y, barW, barH);
            }

            if (percent > 0.1)
            {
                int fillW = Math.Max(4, (int)Math.Round(barW * percent / 100.0));
                if (fillW > barW) fillW = barW;
                using (SolidBrush fill = new SolidBrush(fillColor))
                {
                    g.FillRectangle(fill, padX, y, fillW, barH);
                }
            }
        }
    }

    public class MainForm : Form
    {
        private ListView lv;
        private DonutGauge gauge;
        private StatCard cardDisk;
        private StatCard cardFree;
        private StatCard cardClean;
        private SlimProgressBar progressBar;
        private Label lbStatus;
        private TextBox txtLog;
        private Button btnScan;
        private Button btnClean;
        private Button btnCancel;
        private Button btnAll;
        private Button btnNone;
        private Button btnTrash;
        private Button btnAdmin;
        private RadioButton rbHard;
        private RadioButton rbRecycle;
        private CheckBox chkShowEmpty;
        private ContextMenuStrip lvMenu;
        private ToolStripMenuItem miOpenDir;
        private ToolStripMenuItem miCopyPath;

        private List<CleanItem> items = new List<CleanItem>();
        private volatile bool busy = false;
        private volatile bool cancelRequested = false;
        private bool suppressCheckEvents = false;
        private string systemDriveRoot;
        private string systemDriveLetter;
        private double lastDiskUsedPct = 0;

        #region Win32 P/Invoke

        [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCT32
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCT64
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct SHQUERYRBINFO32
        {
            public uint cbSize;
            public long i64Size;
            public long i64NumItems;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SHQUERYRBINFO64
        {
            public uint cbSize;
            public long i64Size;
            public long i64NumItems;
        }

        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation32(ref SHFILEOPSTRUCT32 op);

        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation64(ref SHFILEOPSTRUCT64 op);

        [DllImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", CharSet = CharSet.Unicode)]
        private static extern int SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);

        [DllImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin32(string pszRootPath, ref SHQUERYRBINFO32 pSHQueryRBInfo);

        [DllImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin64(string pszRootPath, ref SHQUERYRBINFO64 pSHQueryRBInfo);

        [DllImport("kernel32.dll", EntryPoint = "GetShortPathNameW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetShortPathName(string lpszLongPath, StringBuilder lpszShortPath, uint cchBuffer);

        #endregion

        public MainForm()
        {
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            systemDriveRoot = Path.GetPathRoot(winDir);
            if (string.IsNullOrEmpty(systemDriveRoot)) systemDriveRoot = @"C:\";
            systemDriveLetter = systemDriveRoot.Substring(0, 1).ToUpperInvariant();

            Text = systemDriveLetter + "盘清理 v1.3";
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Microsoft YaHei UI", 9F);
            ClientSize = new Size(1020, 710);
            MinimumSize = new Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(243, 246, 250);

            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null) Icon = exeIcon;
            }
            catch { }

            BuildItems();
            BuildUi();
        }

        private static bool IsAdmin()
        {
            try
            {
                WindowsIdentity id = WindowsIdentity.GetCurrent();
                WindowsPrincipal p = new WindowsPrincipal(id);
                return p.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        private void BuildItems()
        {
            string L = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string R = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string P = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string W = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string temp = Path.GetTempPath();
            if (temp.EndsWith("\\")) temp = temp.Substring(0, temp.Length - 1);

            // 系统基础缓存
            AddItem("用户临时文件 (%TEMP%)", temp,
                "软件安装、解压、聊天缩略图等产生的临时文件，删除后自动重建", false, ItemKind.DirContents, false, false);
            AddItem("系统临时文件 (Windows\\Temp)", Path.Combine(W, "Temp"),
                "系统级临时文件，正在被占用的会自动跳过", true, ItemKind.DirContents, false, false);
            AddItem("Windows 更新缓存", Path.Combine(W, "SoftwareDistribution\\Download"),
                "已下载的系统更新安装包，更新已完成即可清", true, ItemKind.DirContents, false, false);
            AddItem("Windows 传递优化缓存", Path.Combine(W, "ServiceProfiles\\NetworkService\\AppData\\Local\\Microsoft\\Windows\\DeliveryOptimization\\Cache"),
                "Windows 更新 P2P 分发残留缓存，需管理员权限", true, ItemKind.DirContents, false, true);
            AddItem("缩略图缓存", Path.Combine(L, "Microsoft\\Windows\\Explorer"),
                "资源管理器缩略图库，浏览文件夹时会自动重建", false, ItemKind.ThumbFiles, false, false);

            // 显卡着色器缓存（未安装对应显卡驱动自动隐藏）
            AddItem("DirectX 着色器缓存", Path.Combine(L, "D3DSCache"),
                "游戏 / 图形程序编译的着色器，会重建", false, ItemKind.DirContents, false, false);
            AddItem("NVIDIA 着色器缓存", Path.Combine(L, "NVIDIA\\DXCache"),
                "同上，无 NVIDIA 显卡则为空", false, ItemKind.DirContents, false, true);
            AddItem("NVIDIA OpenGL 缓存", Path.Combine(L, "NVIDIA\\GLCache"),
                "同上，无 NVIDIA 显卡则为空", false, ItemKind.DirContents, false, true);
            AddItem("AMD 着色器缓存 (DX)", Path.Combine(L, "AMD\\DxCache"),
                "同上，无 AMD 显卡则为空", false, ItemKind.DirContents, false, true);
            AddItem("AMD OpenGL 缓存", Path.Combine(L, "AMD\\GLCache"),
                "同上，无 AMD 显卡则为空", false, ItemKind.DirContents, false, true);
            AddItem("Intel 着色器缓存", Path.Combine(L, "Intel\\ShaderCache"),
                "同上，无 Intel 核显/独显缓存则为空", false, ItemKind.DirContents, false, true);

            // 常见浏览器缓存（未安装自动隐藏）
            AddItem("Chrome 网页缓存", Path.Combine(L, "Google\\Chrome\\User Data"),
                "只清 Cache / Code Cache / GPUCache，不动书签、密码、历史记录；Chrome 关闭时效果最好",
                false, ItemKind.ChromeCache, false, true);
            AddItem("Edge 网页缓存", Path.Combine(L, "Microsoft\\Edge\\User Data"),
                "规则同 Chrome，不影响收藏夹和登录状态", false, ItemKind.EdgeCache, false, true);
            AddItem("Brave 网页缓存", Path.Combine(L, "BraveSoftware\\Brave-Browser\\User Data"),
                "规则同 Chrome，不影响书签、密码和扩展", false, ItemKind.BraveCache, false, true);
            AddItem("Firefox 缓存", Path.Combine(L, "Mozilla\\Firefox\\Profiles"),
                "只清各配置下的 cache2 目录", false, ItemKind.FirefoxCache, false, true);

            // 常见创作 / 影音 / 游戏 / 办公软件缓存（未安装自动隐藏）
            AddItem("Adobe 媒体缓存", Path.Combine(R, "Adobe\\Common\\Media Cache Files"),
                "Pr / Ae 等生成的媒体转码与峰值缓存，打开工程时按需重建，不动工程文件",
                false, ItemKind.DirContents, false, true);
            AddItem("剪映缓存", Path.Combine(L, "JianyingPro\\User Data\\Cache"),
                "特效、文字模板、音频波形等素材缓存，会按需重新下载；剪映运行时部分文件会跳过",
                false, ItemKind.DirContents, false, true);
            AddItem("剪映日志", Path.Combine(L, "JianyingPro\\User Data\\Log"),
                "运行日志，排查问题之外没有用途", false, ItemKind.DirContents, false, true);
            AddItem("豆包缓存", Path.Combine(L, "Doubao\\User Data\\gecko_cache"),
                "豆包内嵌浏览器内核缓存，不含聊天记录", false, ItemKind.DirContents, false, true);
            AddItem("网易云音乐缓存", Path.Combine(L, "Netease\\CloudMusic\\Cache"),
                "试听歌曲与界面图片缓存，不动歌单和已下载的本地音乐", false, ItemKind.DirContents, false, true);
            AddItem("Steam 网页缓存", Path.Combine(L, "Steam\\htmlcache"),
                "Steam 商店与社区内嵌网页缓存，不动游戏和存档", false, ItemKind.DirContents, false, true);
            AddItem("Epic Games 网页缓存", Path.Combine(L, "EpicGamesLauncher\\Saved"),
                "Epic 客户端内嵌网页缓存（webcache*），不动游戏和存档", false, ItemKind.EpicCache, false, true);
            AddItem("Discord 缓存", Path.Combine(R, "discord"),
                "只清 Cache / Code Cache / GPUCache，不动账号和设置", false, ItemKind.ElectronCache, false, true);
            AddItem("VS Code 缓存", Path.Combine(R, "Code"),
                "只清 Cache / Code Cache / CachedData / GPUCache，不动插件和配置", false, ItemKind.ElectronCache, false, true);

            // 系统日志与转储
            AddItem("系统日志 (Windows\\Logs)", Path.Combine(W, "Logs"),
                "系统与组件日志，需管理员权限", true, ItemKind.DirContents, false, false);
            AddItem("错误报告 (WER)", Path.Combine(P, "Microsoft\\Windows\\WER"),
                "程序崩溃时生成的上报文件，需管理员权限", true, ItemKind.DirContents, false, false);
            AddItem("蓝屏转储 (Minidump / MEMORY.DMP)", W,
                "蓝屏内存转储，单个 DMP 可能有几个 GB；如需排查蓝屏请先保留", true, ItemKind.MemDump, false, false);
            AddItem("回收站", "",
                "清空 " + systemDriveLetter + " 盘回收站不可恢复！默认不勾选，请自行确认后手动勾选", false, ItemKind.RecycleBin, true, false);
        }

        private void AddItem(string name, string target, string note, bool needAdmin, ItemKind kind, bool warn, bool optionalApp)
        {
            CleanItem it = new CleanItem();
            it.Name = name;
            it.Target = target;
            it.Note = note;
            it.NeedAdmin = needAdmin;
            it.Kind = kind;
            it.IsWarn = warn;
            it.OptionalApp = optionalApp;
            items.Add(it);
        }

        private static void StyleSecondaryButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = Color.White;
            btn.ForeColor = Color.FromArgb(30, 41, 59);
            btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
            btn.Cursor = Cursors.Hand;
        }

        private static void StylePrimaryButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = Color.FromArgb(0, 120, 212);
            btn.ForeColor = Color.White;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(16, 110, 190);
            btn.Cursor = Cursors.Hand;
        }

        private void BuildUi()
        {
            // Top Dashboard (Donut Gauge + 3 Stat Cards + Action Buttons)
            TableLayoutPanel topDash = new TableLayoutPanel();
            topDash.Dock = DockStyle.Top;
            topDash.Height = 108;
            topDash.BackColor = Color.FromArgb(243, 246, 250);
            topDash.Padding = new Padding(12, 8, 12, 6);
            topDash.ColumnCount = 5;
            topDash.RowCount = 1;
            topDash.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 102));
            topDash.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            topDash.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            topDash.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
            topDash.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 152));
            topDash.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            gauge = new DonutGauge();
            gauge.Dock = DockStyle.Fill;
            gauge.Margin = new Padding(0, 0, 6, 0);
            topDash.Controls.Add(gauge, 0, 0);

            cardDisk = new StatCard();
            cardDisk.Dock = DockStyle.Fill;
            cardDisk.SetData(systemDriveLetter + " 盘总容量", "读取中…", "", Color.FromArgb(0, 120, 212));
            topDash.Controls.Add(cardDisk, 1, 0);

            cardFree = new StatCard();
            cardFree.Dock = DockStyle.Fill;
            cardFree.SetData("剩余可用空间", "读取中…", "", Color.FromArgb(16, 185, 129));
            topDash.Controls.Add(cardFree, 2, 0);

            cardClean = new StatCard();
            cardClean.Dock = DockStyle.Fill;
            cardClean.SetData("发现可清理缓存", "扫描中…", "已勾选 0 项", Color.FromArgb(99, 102, 241));
            topDash.Controls.Add(cardClean, 3, 0);

            TableLayoutPanel topBtnStack = new TableLayoutPanel();
            topBtnStack.Dock = DockStyle.Fill;
            topBtnStack.ColumnCount = 1;
            topBtnStack.RowCount = 2;
            topBtnStack.Padding = new Padding(6, 4, 0, 4);
            topBtnStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            topBtnStack.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            topBtnStack.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

            btnScan = new Button();
            btnScan.Text = "重新扫描";
            btnScan.Dock = DockStyle.Fill;
            btnScan.Margin = new Padding(0, 0, 0, 4);
            StylePrimaryButton(btnScan);
            btnScan.Click += delegate { StartScan(); };
            topBtnStack.Controls.Add(btnScan, 0, 0);

            btnAdmin = new Button();
            btnAdmin.Text = "以管理员身份重启";
            btnAdmin.Dock = DockStyle.Fill;
            btnAdmin.Margin = new Padding(0, 4, 0, 0);
            StyleSecondaryButton(btnAdmin);
            btnAdmin.Click += delegate { RelaunchAsAdmin(); };
            topBtnStack.Controls.Add(btnAdmin, 0, 1);

            topDash.Controls.Add(topBtnStack, 4, 0);

            // Slim horizontal progress bar right under dashboard
            progressBar = new SlimProgressBar();
            progressBar.Dock = DockStyle.Top;
            progressBar.Height = 10;

            // Bottom panel
            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 230;
            bottom.BackColor = Color.White;
            bottom.Padding = new Padding(14, 10, 14, 10);

            // Row 1: mode radios
            FlowLayoutPanel rowMode = new FlowLayoutPanel();
            rowMode.Dock = DockStyle.Top;
            rowMode.AutoSize = true;
            rowMode.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            rowMode.WrapContents = true;
            rowMode.Padding = new Padding(0, 2, 0, 4);

            Label lbMode = new Label();
            lbMode.Text = "清理方式：";
            lbMode.AutoSize = true;
            lbMode.Margin = new Padding(0, 5, 6, 3);
            rowMode.Controls.Add(lbMode);

            rbHard = new RadioButton();
            rbHard.Text = "直接删除（真正释放空间，不可还原）";
            rbHard.AutoSize = true;
            rbHard.Checked = true;
            rbHard.Margin = new Padding(0, 3, 18, 3);
            rbHard.CheckedChanged += delegate { OnCleanModeChanged(); };
            rowMode.Controls.Add(rbHard);

            rbRecycle = new RadioButton();
            rbRecycle.Text = "移入回收站（可还原，需清空回收站后才释放空间）";
            rbRecycle.AutoSize = true;
            rbRecycle.Margin = new Padding(0, 3, 0, 3);
            rbRecycle.CheckedChanged += delegate { OnCleanModeChanged(); };
            rowMode.Controls.Add(rbRecycle);

            // Row 2: action buttons
            FlowLayoutPanel rowActions = new FlowLayoutPanel();
            rowActions.Dock = DockStyle.Top;
            rowActions.AutoSize = true;
            rowActions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            rowActions.WrapContents = true;
            rowActions.Padding = new Padding(0, 4, 0, 6);

            btnAll = new Button();
            btnAll.Text = "全选安全项";
            btnAll.AutoSize = true;
            btnAll.MinimumSize = new Size(104, 32);
            btnAll.Margin = new Padding(0, 0, 8, 0);
            StyleSecondaryButton(btnAll);
            btnAll.Click += delegate { CheckAll(true); };
            rowActions.Controls.Add(btnAll);

            btnNone = new Button();
            btnNone.Text = "全部取消";
            btnNone.AutoSize = true;
            btnNone.MinimumSize = new Size(88, 32);
            btnNone.Margin = new Padding(0, 0, 8, 0);
            StyleSecondaryButton(btnNone);
            btnNone.Click += delegate { CheckAll(false); };
            rowActions.Controls.Add(btnNone);

            btnClean = new Button();
            btnClean.Text = "开始清理选中项";
            btnClean.AutoSize = true;
            btnClean.MinimumSize = new Size(146, 32);
            btnClean.Margin = new Padding(0, 0, 8, 0);
            StylePrimaryButton(btnClean);
            btnClean.Click += delegate { StartClean(); };
            rowActions.Controls.Add(btnClean);

            btnCancel = new Button();
            btnCancel.Text = "取消操作";
            btnCancel.AutoSize = true;
            btnCancel.MinimumSize = new Size(92, 32);
            btnCancel.Margin = new Padding(0, 0, 8, 0);
            StyleSecondaryButton(btnCancel);
            btnCancel.Enabled = false;
            btnCancel.Click += delegate { RequestCancel(); };
            rowActions.Controls.Add(btnCancel);

            btnTrash = new Button();
            btnTrash.Text = "打开回收站";
            btnTrash.AutoSize = true;
            btnTrash.MinimumSize = new Size(102, 32);
            btnTrash.Margin = new Padding(0, 0, 14, 0);
            StyleSecondaryButton(btnTrash);
            btnTrash.Click += delegate { try { Process.Start("explorer.exe", "shell:RecycleBinFolder"); } catch { } };
            rowActions.Controls.Add(btnTrash);

            chkShowEmpty = new CheckBox();
            chkShowEmpty.Text = "显示未安装软件的空项";
            chkShowEmpty.AutoSize = true;
            chkShowEmpty.Checked = false;
            chkShowEmpty.Margin = new Padding(4, 7, 0, 0);
            chkShowEmpty.CheckedChanged += delegate { RebuildListView(); };
            rowActions.Controls.Add(chkShowEmpty);

            // Row 3: status label
            lbStatus = new Label();
            lbStatus.AutoSize = false;
            lbStatus.Dock = DockStyle.Top;
            lbStatus.Height = 24;
            lbStatus.TextAlign = ContentAlignment.MiddleLeft;
            lbStatus.ForeColor = Color.FromArgb(71, 85, 105);
            lbStatus.Text = "准备就绪（右键列表项可打开所在目录）";

            // Row 4: log textbox
            txtLog = new TextBox();
            txtLog.Dock = DockStyle.Fill;
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BackColor = Color.FromArgb(248, 250, 252);
            txtLog.ForeColor = Color.FromArgb(51, 65, 85);
            txtLog.BorderStyle = BorderStyle.FixedSingle;
            txtLog.Font = new Font("Consolas", 9F);

            // Add bottom children in reverse Dock priority order
            bottom.Controls.Add(txtLog);
            bottom.Controls.Add(lbStatus);
            bottom.Controls.Add(rowActions);
            bottom.Controls.Add(rowMode);

            // Context menu for ListView
            lvMenu = new ContextMenuStrip();
            miOpenDir = new ToolStripMenuItem("打开所在目录");
            miOpenDir.Click += delegate { OpenSelectedItemDir(); };
            miCopyPath = new ToolStripMenuItem("复制目录路径");
            miCopyPath.Click += delegate { CopySelectedItemPath(); };
            lvMenu.Items.Add(miOpenDir);
            lvMenu.Items.Add(miCopyPath);
            lvMenu.Opening += new CancelEventHandler(OnLvMenuOpening);

            // Padded container for ListView
            Panel lvWrap = new Panel();
            lvWrap.Dock = DockStyle.Fill;
            lvWrap.BackColor = Color.FromArgb(243, 246, 250);
            lvWrap.Padding = new Padding(14, 4, 14, 10);

            // ListView
            lv = new ListView();
            lv.Dock = DockStyle.Fill;
            lv.View = View.Details;
            lv.CheckBoxes = true;
            lv.FullRowSelect = true;
            lv.GridLines = false;
            lv.HideSelection = false;
            lv.BorderStyle = BorderStyle.FixedSingle;
            lv.BackColor = Color.White;
            lv.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            lv.ContextMenuStrip = lvMenu;
            lv.Columns.Add("项目", 250, HorizontalAlignment.Left);
            lv.Columns.Add("占用", 95, HorizontalAlignment.Right);
            lv.Columns.Add("权限", 82, HorizontalAlignment.Center);
            lv.Columns.Add("说明", 540, HorizontalAlignment.Left);
            lv.ItemCheck += new ItemCheckEventHandler(OnLvItemCheck);
            lv.ItemChecked += new ItemCheckedEventHandler(OnLvItemChecked);
            lvWrap.Controls.Add(lv);

            // Add form controls in reverse Dock priority order
            Controls.Add(lvWrap);
            Controls.Add(bottom);
            Controls.Add(progressBar);
            Controls.Add(topDash);

            RebuildListView();

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (busy)
                {
                    cancelRequested = true;
                }
            };

            Load += delegate
            {
                UpdateDisk();
                if (!IsAdmin())
                {
                    btnAdmin.Visible = true;
                    AppendLog("提示：当前不是管理员身份，标「需管理员」的项目会清理失败，可点右上角「以管理员身份重启」。");
                }
                else
                {
                    btnAdmin.Visible = false;
                    AppendLog("已获得管理员权限，可清理全部项目。");
                }
                StartScan();
            };
        }

        private bool ShouldShowItem(CleanItem it)
        {
            if (chkShowEmpty != null && chkShowEmpty.Checked) return true;
            if (!it.OptionalApp) return true;
            // Before first scan finishes (Size < 0), keep visible; after scan, hide optional items that don't exist and are empty
            if (it.Size < 0) return true;
            return it.ExistsOnDisk || it.Size > 0;
        }

        private void RebuildListView()
        {
            suppressCheckEvents = true;
            lv.BeginUpdate();
            try
            {
                lv.Items.Clear();
                foreach (CleanItem it in items)
                {
                    it.Row = null;
                    if (!ShouldShowItem(it))
                    {
                        it.IsChecked = false;
                        continue;
                    }
                    ListViewItem row = new ListViewItem(it.Name);
                    row.Tag = it;
                    row.SubItems.Add(it.Size < 0 ? "待扫描" : (it.Size > 0 ? Fmt(it.Size) : "空"));
                    row.SubItems.Add(it.NeedAdmin ? "需管理员" : "普通");
                    row.SubItems.Add(it.Note);
                    it.Row = row;
                    ApplyRowStyle(it);
                    row.Checked = it.IsChecked && !(it.Kind == ItemKind.RecycleBin && rbRecycle.Checked);
                    lv.Items.Add(row);
                }
            }
            finally
            {
                lv.EndUpdate();
                suppressCheckEvents = false;
            }
            UpdateTotals();
        }

        private void ApplyRowStyle(CleanItem it)
        {
            if (it.Row == null) return;
            if (it.Kind == ItemKind.RecycleBin && rbRecycle.Checked)
            {
                it.Row.ForeColor = Color.Gray;
                it.Row.SubItems[3].Text = "移入回收站模式下已禁用，防止刚移入的可还原文件被立即清空";
            }
            else
            {
                it.Row.ForeColor = it.IsWarn ? Color.FromArgb(190, 40, 40) : SystemColors.WindowText;
                it.Row.SubItems[3].Text = it.Note;
            }
        }

        private void OnCleanModeChanged()
        {
            suppressCheckEvents = true;
            try
            {
                foreach (CleanItem it in items)
                {
                    if (it.Kind == ItemKind.RecycleBin)
                    {
                        if (rbRecycle.Checked)
                        {
                            it.IsChecked = false;
                            if (it.Row != null) it.Row.Checked = false;
                        }
                        ApplyRowStyle(it);
                    }
                }
            }
            finally
            {
                suppressCheckEvents = false;
            }
            UpdateTotals();
        }

        private void OnLvItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (suppressCheckEvents) return;
            if (e.Index < 0 || e.Index >= lv.Items.Count) return;
            CleanItem it = lv.Items[e.Index].Tag as CleanItem;
            if (it == null) return;

            if (it.Kind == ItemKind.RecycleBin && rbRecycle.Checked && e.NewValue == CheckState.Checked)
            {
                e.NewValue = CheckState.Unchecked;
                lbStatus.Text = "提示：「移入回收站」模式下不能同时清空回收站，如需清空请先切换为「直接删除」。";
            }
        }

        private void OnLvItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (suppressCheckEvents) return;
            CleanItem it = e.Item.Tag as CleanItem;
            if (it != null)
            {
                it.IsChecked = e.Item.Checked;
            }
            UpdateTotals();
        }

        private CleanItem GetSelectedItem()
        {
            if (lv.SelectedItems.Count == 0) return null;
            return lv.SelectedItems[0].Tag as CleanItem;
        }

        private string GetOpenablePath(CleanItem it)
        {
            if (it == null) return null;
            if (it.Kind == ItemKind.RecycleBin) return "shell:RecycleBinFolder";
            if (it.Kind == ItemKind.MemDump)
            {
                string mini = Path.Combine(it.Target, "Minidump");
                if (Directory.Exists(mini)) return mini;
                return it.Target;
            }
            return it.Target;
        }

        private void OnLvMenuOpening(object sender, CancelEventArgs e)
        {
            CleanItem it = GetSelectedItem();
            if (it == null)
            {
                e.Cancel = true;
                return;
            }
            string path = GetOpenablePath(it);
            if (it.Kind == ItemKind.RecycleBin)
            {
                miOpenDir.Enabled = true;
                miOpenDir.Text = "打开回收站";
                miCopyPath.Enabled = false;
            }
            else
            {
                bool exists = !string.IsNullOrEmpty(path) && Directory.Exists(path);
                miOpenDir.Enabled = exists;
                miOpenDir.Text = exists ? "打开所在目录" : "打开所在目录（目录不存在）";
                miCopyPath.Enabled = !string.IsNullOrEmpty(path);
            }
        }

        private void OpenSelectedItemDir()
        {
            CleanItem it = GetSelectedItem();
            if (it == null) return;
            string path = GetOpenablePath(it);
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                if (it.Kind == ItemKind.RecycleBin)
                {
                    Process.Start("explorer.exe", path);
                }
                else if (Directory.Exists(path))
                {
                    Process.Start("explorer.exe", "\"" + path + "\"");
                }
                else
                {
                    MessageBox.Show("该目录当前不存在：\r\n" + path, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("打开目录失败：" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CopySelectedItemPath()
        {
            CleanItem it = GetSelectedItem();
            if (it == null) return;
            string path = GetOpenablePath(it);
            if (string.IsNullOrEmpty(path) || it.Kind == ItemKind.RecycleBin) return;
            try
            {
                Clipboard.SetText(path);
                lbStatus.Text = "已复制路径：" + path;
            }
            catch { }
        }

        private void RelaunchAsAdmin()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Application.ExecutablePath;
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                Process.Start(psi);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("提权失败或被取消：" + ex.Message, "提示");
            }
        }

        private void RequestCancel()
        {
            if (!busy) return;
            cancelRequested = true;
            btnCancel.Enabled = false;
            lbStatus.Text = "正在取消，请稍候…";
        }

        private void CheckAll(bool on)
        {
            suppressCheckEvents = true;
            try
            {
                foreach (CleanItem it in items)
                {
                    if (it.Row == null)
                    {
                        it.IsChecked = false;
                        continue;
                    }
                    if (it.IsWarn || it.Size <= 0)
                    {
                        it.IsChecked = false;
                        it.Row.Checked = false;
                        continue;
                    }
                    it.IsChecked = on;
                    it.Row.Checked = on;
                }
            }
            finally
            {
                suppressCheckEvents = false;
            }
            UpdateTotals();
        }

        private Color GetDiskUsageColor(double usedPct)
        {
            if (usedPct >= 85.0) return Color.FromArgb(239, 68, 68);
            if (usedPct >= 70.0) return Color.FromArgb(245, 158, 11);
            return Color.FromArgb(0, 120, 212);
        }

        private void RestoreDiskGauge()
        {
            if (gauge == null) return;
            gauge.SetState(lastDiskUsedPct, lastDiskUsedPct.ToString("0") + "%",
                systemDriveLetter + "盘已用", GetDiskUsageColor(lastDiskUsedPct));
        }

        private void UpdateTotals()
        {
            long checkedSum = 0;
            long totalFound = 0;
            int n = 0;
            int nonEmptyCount = 0;
            foreach (CleanItem it in items)
            {
                if (it.Size > 0)
                {
                    if (!it.IsWarn) { totalFound += it.Size; nonEmptyCount++; }
                    if (it.Row != null && it.IsChecked)
                    {
                        checkedSum += it.Size;
                        n++;
                    }
                }
            }
            if (cardClean != null)
            {
                string valText = n > 0 ? Fmt(checkedSum) : Fmt(totalFound);
                string titleText = n > 0 ? "已勾选预计释放" : "发现安全可清理";
                string subText = n > 0
                    ? ("已勾选 " + n + " 项 / 共发现 " + Fmt(totalFound))
                    : ("共 " + nonEmptyCount + " 项含缓存（未计回收站）");
                Color accent = n > 0 ? Color.FromArgb(0, 120, 212) : Color.FromArgb(99, 102, 241);
                cardClean.SetData(titleText, valText, subText, accent);
            }
            lbStatus.Text = "已勾选 " + n + " 项，预计可释放 " + Fmt(checkedSum) + "（被占用文件会自动跳过；右键可打开目录）";
        }

        private void UpdateDisk()
        {
            try
            {
                DriveInfo d = new DriveInfo(systemDriveLetter);
                long total = d.TotalSize;
                long free = d.TotalFreeSpace;
                long used = Math.Max(0, total - free);
                double freePct = total > 0 ? (100.0 * free / total) : 0;
                double usedPct = total > 0 ? (100.0 * used / total) : 0;
                lastDiskUsedPct = usedPct;

                Color usageColor = GetDiskUsageColor(usedPct);
                if (cardDisk != null)
                {
                    cardDisk.SetData(systemDriveLetter + " 盘总容量", Fmt(total),
                        "已用 " + Fmt(used) + "（" + usedPct.ToString("0") + "%）", usageColor);
                }
                if (cardFree != null)
                {
                    cardFree.SetData("剩余可用空间", Fmt(free),
                        "可用占比 " + freePct.ToString("0") + "%", Color.FromArgb(16, 185, 129));
                }
                if (!busy)
                {
                    RestoreDiskGauge();
                }
            }
            catch (Exception ex)
            {
                if (cardDisk != null)
                    cardDisk.SetData(systemDriveLetter + " 盘信息", "读取失败", ex.Message, Color.FromArgb(239, 68, 68));
            }
        }

        private void AppendLog(string s)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + s;
            txtLog.AppendText(line + "\r\n");
        }

        private void SafeBeginInvoke(MethodInvoker action)
        {
            try
            {
                if (!IsDisposed && IsHandleCreated) BeginInvoke(action);
            }
            catch { }
        }

        private void SetBusy(bool b)
        {
            btnScan.Enabled = !b;
            btnClean.Enabled = !b;
            btnAll.Enabled = !b;
            btnNone.Enabled = !b;
            rbHard.Enabled = !b;
            rbRecycle.Enabled = !b;
            chkShowEmpty.Enabled = !b;
            lv.Enabled = !b;
            btnCancel.Enabled = b;
        }

        private void StartScan()
        {
            if (busy) return;
            busy = true;
            cancelRequested = false;
            SetBusy(true);
            lbStatus.Text = "正在扫描，请稍候（大目录可能需要 1-2 分钟，可随时点「取消操作」）…";
            if (progressBar != null) progressBar.SetProgress(2, Color.FromArgb(14, 165, 233));
            if (gauge != null) gauge.SetState(0, "0%", "扫描中", Color.FromArgb(14, 165, 233));
            if (cardClean != null) cardClean.SetData("发现安全可清理", "扫描中…", "正在统计各项占用", Color.FromArgb(14, 165, 233));

            Thread t = new Thread(delegate()
            {
                SafeBeginInvoke(delegate { UpdateDisk(); });
                int i = 0;
                int hiddenCount = 0;
                bool wasCancelled = false;

                foreach (CleanItem it in items)
                {
                    if (cancelRequested)
                    {
                        wasCancelled = true;
                        break;
                    }
                    CleanItem cap = it;
                    cap.ExistsOnDisk = CheckItemExists(cap);
                    cap.Size = SizeOf(cap);
                    if (cancelRequested)
                    {
                        wasCancelled = true;
                        break;
                    }
                    if (cap.OptionalApp && !cap.ExistsOnDisk && cap.Size <= 0) hiddenCount++;
                    i++;
                    int curIdx = i;
                    SafeBeginInvoke(delegate
                    {
                        if (cap.Row != null)
                        {
                            cap.Row.SubItems[1].Text = cap.Size > 0 ? Fmt(cap.Size) : "空";
                        }
                        double pct = items.Count > 0 ? (100.0 * curIdx / items.Count) : 100.0;
                        if (progressBar != null) progressBar.SetProgress(pct, Color.FromArgb(14, 165, 233));
                        if (gauge != null) gauge.SetState(pct, pct.ToString("0") + "%", "扫描中", Color.FromArgb(14, 165, 233));
                        lbStatus.Text = "正在扫描（" + curIdx + "/" + items.Count + "）：" + cap.Name;
                    });
                }

                bool finalCancelled = wasCancelled;
                int finalHidden = hiddenCount;
                SafeBeginInvoke(delegate
                {
                    busy = false;
                    SetBusy(false);
                    RebuildListView();
                    RestoreDiskGauge();
                    if (progressBar != null)
                    {
                        progressBar.SetProgress(finalCancelled ? 0 : 100,
                            finalCancelled ? Color.FromArgb(203, 213, 225) : Color.FromArgb(16, 185, 129));
                    }
                    if (finalCancelled)
                    {
                        AppendLog("扫描已取消。");
                        lbStatus.Text = "扫描已取消。";
                    }
                    else
                    {
                        string hideTip = (!chkShowEmpty.Checked && finalHidden > 0)
                            ? "（已自动隐藏 " + finalHidden + " 个未安装软件的空项，可勾选下方复选框查看）"
                            : "";
                        AppendLog("扫描完成" + hideTip + "。勾选要清理的项目后点「开始清理选中项」。");
                        UpdateTotals();
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        private static bool IsProcessRunning(string processName)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName(processName);
                bool running = procs != null && procs.Length > 0;
                if (procs != null)
                {
                    foreach (Process p in procs)
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
                return running;
            }
            catch { return false; }
        }

        private static List<string> DetectRunningBrowsers(List<CleanItem> selected)
        {
            List<string> running = new List<string>();
            foreach (CleanItem it in selected)
            {
                if (it.Kind == ItemKind.ChromeCache && IsProcessRunning("chrome"))
                {
                    if (!running.Contains("Chrome")) running.Add("Chrome");
                }
                else if (it.Kind == ItemKind.EdgeCache && IsProcessRunning("msedge"))
                {
                    if (!running.Contains("Edge")) running.Add("Edge");
                }
                else if (it.Kind == ItemKind.BraveCache && IsProcessRunning("brave"))
                {
                    if (!running.Contains("Brave")) running.Add("Brave");
                }
                else if (it.Kind == ItemKind.FirefoxCache && IsProcessRunning("firefox"))
                {
                    if (!running.Contains("Firefox")) running.Add("Firefox");
                }
            }
            return running;
        }

        private void StartClean()
        {
            if (busy) return;
            bool hard = rbHard.Checked;

            List<CleanItem> sel = new List<CleanItem>();
            long total = 0;
            foreach (CleanItem it in items)
            {
                if (it.Row == null || !it.IsChecked || it.Size <= 0) continue;
                // Defense-in-depth: never empty recycle bin while in recycle mode
                if (!hard && it.Kind == ItemKind.RecycleBin) continue;
                sel.Add(it);
                total += it.Size;
            }
            if (sel.Count == 0)
            {
                MessageBox.Show("还没有勾选任何可清理的项目。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            StringBuilder sb = new StringBuilder();
            foreach (CleanItem it in sel) sb.AppendLine("  · " + it.Name + " —— " + Fmt(it.Size));

            string mode = hard
                ? "清理方式：直接删除（真正释放空间，无法从回收站还原）"
                : "清理方式：移入回收站（可还原；回收站未清空前不释放空间）";

            List<string> runningBrowsers = DetectRunningBrowsers(sel);
            string browserWarn = "";
            if (runningBrowsers.Count > 0)
            {
                browserWarn = "\r\n\r\n⚠ 检测到以下浏览器正在运行：" + string.Join("、", runningBrowsers.ToArray())
                    + "\r\n建议先关闭它们再清理，否则大部分缓存文件会因被占用而跳过。";
            }

            string msg = "即将清理以下 " + sel.Count + " 项，合计约 " + Fmt(total) + "：\r\n\r\n" + sb.ToString()
                + "\r\n" + mode
                + browserWarn
                + "\r\n\r\n说明：正在被其他程序占用的文件会自动跳过，不会强制结束任何程序；符号链接/联接点也会安全跳过；个人文件（桌面/文档/下载/图片/视频）和已安装软件不会被触碰。\r\n\r\n确定继续吗？";

            if (MessageBox.Show(msg, "确认清理", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            if (runningBrowsers.Count > 0)
            {
                AppendLog("提示：清理时检测到运行中的浏览器（" + string.Join("、", runningBrowsers.ToArray()) + "），被占用文件将自动跳过。");
            }

            busy = true;
            cancelRequested = false;
            SetBusy(true);
            lbStatus.Text = "正在清理…";
            if (progressBar != null) progressBar.SetProgress(2, Color.FromArgb(16, 185, 129));
            if (gauge != null) gauge.SetState(0, "0%", "清理中", Color.FromArgb(16, 185, 129));

            Thread t = new Thread(delegate()
            {
                long freed = 0;
                bool wasCancelled = false;
                int doneCount = 0;

                foreach (CleanItem it in sel)
                {
                    if (cancelRequested)
                    {
                        wasCancelled = true;
                        break;
                    }
                    CleanItem cap = it;
                    SafeBeginInvoke(delegate { lbStatus.Text = "正在清理：" + cap.Name; });
                    long before = cap.Size;
                    CleanOne(cap, hard);
                    long after = SizeOf(cap);
                    cap.Size = after;
                    long delta = Math.Max(0, before - after);
                    freed += delta;
                    long d = delta;
                    string nm = cap.Name;
                    bool cancelledMidItem = cancelRequested;
                    doneCount++;
                    int curDone = doneCount;

                    SafeBeginInvoke(delegate
                    {
                        if (cap.Row != null)
                        {
                            cap.Row.SubItems[1].Text = cap.Size > 0 ? Fmt(cap.Size) : "空";
                        }
                        double pct = sel.Count > 0 ? (100.0 * curDone / sel.Count) : 100.0;
                        if (progressBar != null) progressBar.SetProgress(pct, Color.FromArgb(16, 185, 129));
                        if (gauge != null) gauge.SetState(pct, pct.ToString("0") + "%", "清理中", Color.FromArgb(16, 185, 129));
                        string suffix = cancelledMidItem
                            ? "（已中断）"
                            : (cap.Size > 0 ? "（剩余 " + Fmt(cap.Size) + " 被占用或跳过）" : "");
                        AppendLog("清理 " + nm + "：释放 " + Fmt(d) + suffix);
                    });

                    if (cancelRequested)
                    {
                        wasCancelled = true;
                        break;
                    }
                }

                // Refresh recycle bin size if we moved items to recycle bin
                if (!hard)
                {
                    foreach (CleanItem it in items)
                    {
                        if (it.Kind == ItemKind.RecycleBin)
                        {
                            it.Size = RecycleBinSize(systemDriveRoot);
                            CleanItem rbCap = it;
                            SafeBeginInvoke(delegate
                            {
                                if (rbCap.Row != null)
                                    rbCap.Row.SubItems[1].Text = rbCap.Size > 0 ? Fmt(rbCap.Size) : "空";
                            });
                            break;
                        }
                    }
                }

                long freedFinal = freed;
                bool finalCancelled = wasCancelled;
                SafeBeginInvoke(delegate
                {
                    busy = false;
                    SetBusy(false);
                    UpdateDisk();
                    UpdateTotals();
                    if (progressBar != null)
                    {
                        progressBar.SetProgress(finalCancelled ? 0 : 100,
                            finalCancelled ? Color.FromArgb(203, 213, 225) : Color.FromArgb(16, 185, 129));
                    }
                    if (finalCancelled)
                    {
                        AppendLog("清理已取消，本次已释放约 " + Fmt(freedFinal) + "。");
                        MessageBox.Show("清理已取消，取消前已释放约 " + Fmt(freedFinal) + "。", "已取消",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        AppendLog("清理结束，本次共释放约 " + Fmt(freedFinal) + "。");
                        string tip = hard
                            ? "直接删除的内容不可恢复。"
                            : "内容已移入回收站，需要时可从回收站还原；清空回收站后空间才真正释放。";
                        MessageBox.Show("清理完成，本次释放约 " + Fmt(freedFinal) + "。\r\n\r\n" + tip
                            + "\r\n\r\n未触碰：个人文件、已安装软件、系统文件。", "完成",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        private void CleanOne(CleanItem it, bool hard)
        {
            bool recycle = !hard;
            switch (it.Kind)
            {
                case ItemKind.DirContents:
                    CleanDirChildren(it.Target, recycle);
                    break;
                case ItemKind.ThumbFiles:
                    CleanThumb(it.Target, recycle);
                    break;
                case ItemKind.MemDump:
                    CleanMemDump(it.Target, recycle);
                    break;
                case ItemKind.ChromeCache:
                case ItemKind.EdgeCache:
                case ItemKind.BraveCache:
                    CleanBrowser(it.Target, recycle);
                    break;
                case ItemKind.FirefoxCache:
                    CleanFirefox(it.Target, recycle);
                    break;
                case ItemKind.ElectronCache:
                    CleanElectron(it.Target, recycle);
                    break;
                case ItemKind.EpicCache:
                    CleanEpic(it.Target, recycle);
                    break;
                case ItemKind.RecycleBin:
                    if (hard)
                    {
                        SHEmptyRecycleBin(IntPtr.Zero, systemDriveRoot, 7);
                    }
                    break;
            }
        }

        private static readonly string[] BrowserSubs = new string[] { "Cache", "Code Cache", "GPUCache" };
        private static readonly string[] ElectronSubs = new string[] { "Cache", "Code Cache", "CachedData", "GPUCache" };

        private static bool IsReparsePoint(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch
            {
                // Fail-safe: if attributes cannot be read, treat as unsafe to recurse
                return true;
            }
        }

        private static string[] BrowserProfiles(string userData)
        {
            List<string> r = new List<string>();
            try
            {
                if (Directory.Exists(userData) && !IsReparsePoint(userData))
                {
                    foreach (string d in Directory.GetDirectories(userData))
                    {
                        if (IsReparsePoint(d)) continue;
                        string n = Path.GetFileName(d);
                        if (string.Equals(n, "Default", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Profile "))
                            r.Add(d);
                    }
                }
            }
            catch { }
            return r.ToArray();
        }

        private void CleanBrowser(string userData, bool recycle)
        {
            foreach (string prof in BrowserProfiles(userData))
            {
                if (cancelRequested) return;
                foreach (string sub in BrowserSubs)
                {
                    if (cancelRequested) return;
                    string d = Path.Combine(prof, sub);
                    CleanDirChildren(d, recycle);
                }
            }
        }

        private void CleanFirefox(string profilesRoot, bool recycle)
        {
            try
            {
                if (!Directory.Exists(profilesRoot) || IsReparsePoint(profilesRoot)) return;
                foreach (string prof in Directory.GetDirectories(profilesRoot))
                {
                    if (cancelRequested) return;
                    if (IsReparsePoint(prof)) continue;
                    CleanDirChildren(Path.Combine(prof, "cache2"), recycle);
                }
            }
            catch { }
        }

        private void CleanElectron(string appRoot, bool recycle)
        {
            if (string.IsNullOrEmpty(appRoot) || !Directory.Exists(appRoot) || IsReparsePoint(appRoot)) return;
            foreach (string sub in ElectronSubs)
            {
                if (cancelRequested) return;
                CleanDirChildren(Path.Combine(appRoot, sub), recycle);
            }
        }

        private void CleanEpic(string savedRoot, bool recycle)
        {
            try
            {
                if (string.IsNullOrEmpty(savedRoot) || !Directory.Exists(savedRoot) || IsReparsePoint(savedRoot)) return;
                foreach (string d in Directory.GetDirectories(savedRoot, "webcache*"))
                {
                    if (cancelRequested) return;
                    if (IsReparsePoint(d)) continue;
                    CleanDirChildren(d, recycle);
                }
            }
            catch { }
        }

        private void CleanThumb(string dir, bool recycle)
        {
            try
            {
                if (!Directory.Exists(dir) || IsReparsePoint(dir)) return;
                string[] files = Directory.GetFiles(dir, "thumbcache_*");
                List<string> paths = new List<string>(files);
                if (recycle) { RecyclePaths(paths); return; }
                foreach (string f in files)
                {
                    if (cancelRequested) return;
                    try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { }
                }
            }
            catch { }
        }

        private void CleanMemDump(string windowsDir, bool recycle)
        {
            List<string> paths = new List<string>();
            try
            {
                string dmp = Path.Combine(windowsDir, "MEMORY.DMP");
                if (File.Exists(dmp) && !IsReparsePoint(dmp)) paths.Add(dmp);
                string mini = Path.Combine(windowsDir, "Minidump");
                if (Directory.Exists(mini) && !IsReparsePoint(mini))
                {
                    foreach (string f in Directory.GetFiles(mini))
                    {
                        if (!IsReparsePoint(f)) paths.Add(f);
                    }
                }
            }
            catch { }

            if (recycle) { RecyclePaths(paths); return; }
            foreach (string p in paths)
            {
                if (cancelRequested) return;
                try { File.SetAttributes(p, FileAttributes.Normal); File.Delete(p); } catch { }
            }
        }

        private void CleanDirChildren(string dir, bool recycle)
        {
            if (cancelRequested || string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            if (IsReparsePoint(dir)) return;

            string[] files;
            string[] dirs;
            try { files = Directory.GetFiles(dir); } catch { files = new string[0]; }
            try { dirs = Directory.GetDirectories(dir); } catch { dirs = new string[0]; }

            if (recycle)
            {
                List<string> all = new List<string>();
                foreach (string f in files)
                {
                    if (!IsReparsePoint(f)) all.Add(f);
                }
                foreach (string d in dirs)
                {
                    // Skip symlinks / junctions and any directory containing nested reparse points
                    if (IsReparsePoint(d)) continue;
                    if (ContainsReparsePoint(d))
                    {
                        CleanDirChildren(d, true);
                        try { Directory.Delete(d, false); } catch { }
                    }
                    else
                    {
                        all.Add(d);
                    }
                }
                RecyclePaths(all);
                return;
            }

            foreach (string f in files)
            {
                if (cancelRequested) return;
                if (IsReparsePoint(f)) continue;
                try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { }
            }
            foreach (string d in dirs)
            {
                if (cancelRequested) return;
                if (IsReparsePoint(d)) continue;
                TryDeleteDir(d);
            }
        }

        private bool ContainsReparsePoint(string rootDir)
        {
            Stack<string> stack = new Stack<string>();
            stack.Push(rootDir);
            while (stack.Count > 0)
            {
                if (cancelRequested) return true;
                string cur = stack.Pop();
                try
                {
                    foreach (string sd in Directory.EnumerateDirectories(cur))
                    {
                        if (IsReparsePoint(sd)) return true;
                        stack.Push(sd);
                    }
                }
                catch { }
            }
            return false;
        }

        private void TryDeleteDir(string d)
        {
            if (cancelRequested) return;
            if (IsReparsePoint(d)) return;

            try
            {
                foreach (string f in Directory.GetFiles(d))
                {
                    if (cancelRequested) return;
                    if (IsReparsePoint(f)) continue;
                    try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { }
                }
            }
            catch { }

            try
            {
                foreach (string sd in Directory.GetDirectories(d))
                {
                    if (cancelRequested) return;
                    if (IsReparsePoint(sd)) continue;
                    TryDeleteDir(sd);
                }
            }
            catch { }

            if (!cancelRequested)
            {
                try { Directory.Delete(d, false); } catch { }
            }
        }

        private static string PrepareShellPath(string rawPath)
        {
            if (string.IsNullOrEmpty(rawPath)) return null;
            string full;
            try { full = Path.GetFullPath(rawPath); }
            catch { return null; }

            if (full.Length < 248) return full;

            // Attempt 8.3 short path conversion so SHFileOperationW can handle long paths
            try
            {
                string ext = full.StartsWith(@"\\?\") ? full : (@"\\?\" + full);
                StringBuilder sb = new StringBuilder(1024);
                uint len = GetShortPathName(ext, sb, (uint)sb.Capacity);
                if (len > 0 && len < sb.Capacity)
                {
                    string shortPath = sb.ToString();
                    if (shortPath.StartsWith(@"\\?\")) shortPath = shortPath.Substring(4);
                    if (shortPath.Length < 260) return shortPath;
                }
            }
            catch { }

            return full;
        }

        private void RecyclePaths(List<string> paths)
        {
            if (paths == null || paths.Count == 0) return;

            const int BatchMaxCount = 200;
            const int BatchMaxChars = 28000;

            StringBuilder batch = new StringBuilder();
            int batchCount = 0;

            foreach (string raw in paths)
            {
                if (cancelRequested) break;
                if (string.IsNullOrEmpty(raw)) continue;
                bool exists = false;
                try { exists = File.Exists(raw) || Directory.Exists(raw); } catch { }
                if (!exists) continue;
                if (IsReparsePoint(raw)) continue;

                string p = PrepareShellPath(raw);
                if (string.IsNullOrEmpty(p)) continue;

                // Isolate very long paths that couldn't be shortened so they don't abort a normal batch
                if (p.Length >= 260)
                {
                    ExecuteShellRecycle(p + "\0\0");
                    continue;
                }

                if (batchCount >= BatchMaxCount || (batch.Length + p.Length + 2) >= BatchMaxChars)
                {
                    if (batchCount > 0)
                    {
                        batch.Append('\0');
                        ExecuteShellRecycle(batch.ToString());
                        batch.Length = 0;
                        batchCount = 0;
                    }
                }

                batch.Append(p);
                batch.Append('\0');
                batchCount++;
            }

            if (!cancelRequested && batchCount > 0)
            {
                batch.Append('\0');
                ExecuteShellRecycle(batch.ToString());
            }
        }

        private static void ExecuteShellRecycle(string doubleNullPaths)
        {
            const uint FO_DELETE = 3;
            const ushort FOF_FLAGS = 0x0040 | 0x0010 | 0x0004 | 0x0400; // ALLOWUNDO | NOCONFIRMATION | SILENT | NOERRORUI

            try
            {
                if (IntPtr.Size == 8)
                {
                    SHFILEOPSTRUCT64 op = new SHFILEOPSTRUCT64();
                    op.wFunc = FO_DELETE;
                    op.pFrom = doubleNullPaths;
                    op.fFlags = FOF_FLAGS;
                    SHFileOperation64(ref op);
                }
                else
                {
                    SHFILEOPSTRUCT32 op = new SHFILEOPSTRUCT32();
                    op.wFunc = FO_DELETE;
                    op.pFrom = doubleNullPaths;
                    op.fFlags = FOF_FLAGS;
                    SHFileOperation32(ref op);
                }
            }
            catch { }
        }

        private static bool CheckItemExists(CleanItem it)
        {
            try
            {
                switch (it.Kind)
                {
                    case ItemKind.RecycleBin:
                    case ItemKind.MemDump:
                    case ItemKind.ThumbFiles:
                        return true;
                    case ItemKind.ChromeCache:
                    case ItemKind.EdgeCache:
                    case ItemKind.BraveCache:
                    case ItemKind.FirefoxCache:
                    case ItemKind.ElectronCache:
                    case ItemKind.EpicCache:
                    case ItemKind.DirContents:
                        return !string.IsNullOrEmpty(it.Target) && Directory.Exists(it.Target);
                }
            }
            catch { }
            return false;
        }

        private long SizeOf(CleanItem it)
        {
            try
            {
                switch (it.Kind)
                {
                    case ItemKind.DirContents:
                        return DirSize(it.Target);
                    case ItemKind.ThumbFiles:
                        return ThumbSize(it.Target);
                    case ItemKind.MemDump:
                        return MemDumpSize(it.Target);
                    case ItemKind.ChromeCache:
                    case ItemKind.EdgeCache:
                    case ItemKind.BraveCache:
                        {
                            long s = 0;
                            foreach (string prof in BrowserProfiles(it.Target))
                            {
                                if (cancelRequested) return s;
                                foreach (string sub in BrowserSubs)
                                {
                                    if (cancelRequested) return s;
                                    s += DirSize(Path.Combine(prof, sub));
                                }
                            }
                            return s;
                        }
                    case ItemKind.FirefoxCache:
                        {
                            long s = 0;
                            if (Directory.Exists(it.Target) && !IsReparsePoint(it.Target))
                            {
                                foreach (string prof in Directory.GetDirectories(it.Target))
                                {
                                    if (cancelRequested) return s;
                                    if (IsReparsePoint(prof)) continue;
                                    s += DirSize(Path.Combine(prof, "cache2"));
                                }
                            }
                            return s;
                        }
                    case ItemKind.ElectronCache:
                        {
                            long s = 0;
                            if (Directory.Exists(it.Target) && !IsReparsePoint(it.Target))
                            {
                                foreach (string sub in ElectronSubs)
                                {
                                    if (cancelRequested) return s;
                                    s += DirSize(Path.Combine(it.Target, sub));
                                }
                            }
                            return s;
                        }
                    case ItemKind.EpicCache:
                        {
                            long s = 0;
                            if (Directory.Exists(it.Target) && !IsReparsePoint(it.Target))
                            {
                                foreach (string d in Directory.GetDirectories(it.Target, "webcache*"))
                                {
                                    if (cancelRequested) return s;
                                    if (IsReparsePoint(d)) continue;
                                    s += DirSize(d);
                                }
                            }
                            return s;
                        }
                    case ItemKind.RecycleBin:
                        return RecycleBinSize(systemDriveRoot);
                }
            }
            catch { }
            return 0;
        }

        private long ThumbSize(string dir)
        {
            long s = 0;
            try
            {
                if (!Directory.Exists(dir) || IsReparsePoint(dir)) return 0;
                foreach (string f in Directory.GetFiles(dir, "thumbcache_*"))
                {
                    if (cancelRequested) return s;
                    try { s += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
            return s;
        }

        private long MemDumpSize(string windowsDir)
        {
            long s = 0;
            try
            {
                string dmp = Path.Combine(windowsDir, "MEMORY.DMP");
                if (File.Exists(dmp) && !IsReparsePoint(dmp)) { try { s += new FileInfo(dmp).Length; } catch { } }
                s += DirSize(Path.Combine(windowsDir, "Minidump"));
            }
            catch { }
            return s;
        }

        private static long RecycleBinSize(string rootPath)
        {
            try
            {
                if (IntPtr.Size == 8)
                {
                    SHQUERYRBINFO64 info = new SHQUERYRBINFO64();
                    info.cbSize = (uint)Marshal.SizeOf(typeof(SHQUERYRBINFO64));
                    if (SHQueryRecycleBin64(rootPath, ref info) == 0 && info.i64Size > 0)
                        return info.i64Size;
                }
                else
                {
                    SHQUERYRBINFO32 info = new SHQUERYRBINFO32();
                    info.cbSize = (uint)Marshal.SizeOf(typeof(SHQUERYRBINFO32));
                    if (SHQueryRecycleBin32(rootPath, ref info) == 0 && info.i64Size > 0)
                        return info.i64Size;
                }
            }
            catch { }
            return 0;
        }

        public long DirSize(string path)
        {
            if (cancelRequested || string.IsNullOrEmpty(path)) return 0;
            try
            {
                if (IsReparsePoint(path)) return 0;
                if (File.Exists(path))
                {
                    try { return new FileInfo(path).Length; } catch { return 0; }
                }
                if (!Directory.Exists(path)) return 0;
            }
            catch { return 0; }

            long total = 0;
            Stack<string> stack = new Stack<string>();
            stack.Push(path);
            while (stack.Count > 0)
            {
                if (cancelRequested) return total;
                string cur = stack.Pop();
                try
                {
                    foreach (string f in Directory.EnumerateFiles(cur))
                    {
                        if (cancelRequested) return total;
                        try { total += new FileInfo(f).Length; } catch { }
                    }
                }
                catch { }
                try
                {
                    foreach (string d in Directory.EnumerateDirectories(cur))
                    {
                        if (cancelRequested) return total;
                        if (!IsReparsePoint(d)) stack.Push(d);
                    }
                }
                catch { }
            }
            return total;
        }

        public static string Fmt(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024) return (bytes / 1024.0 / 1024.0 / 1024.0).ToString("0.00") + " GB";
            if (bytes >= 1024L * 1024) return (bytes / 1024.0 / 1024.0).ToString("0") + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0") + " KB";
            return bytes + " B";
        }

        private static void WriteErrorLog(string context, Exception ex)
        {
            if (ex == null) return;
            try
            {
                string logDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DiskCacheCheck");
                try
                {
                    if (!Directory.Exists(logDir)) Directory.CreateDirectory(logDir);
                }
                catch
                {
                    logDir = Path.GetTempPath();
                }
                string logPath = Path.Combine(logDir, "error.log");
                string entry = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + context + "\r\n"
                    + ex.ToString() + "\r\n----------------------------------------\r\n";
                File.AppendAllText(logPath, entry, Encoding.UTF8);
            }
            catch { }
        }

        [STAThread]
        public static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                WriteErrorLog("UI ThreadException", e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                WriteErrorLog("AppDomain UnhandledException", e.ExceptionObject as Exception);
            };

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                WriteErrorLog("Main Exception", ex);
            }
        }
    }
}
