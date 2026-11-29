using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string title);
    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [STAThread]
    private static int Main(string[] args)
    {
        ScreenCoordinates.Initialize();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length == 0)
        {
            IntPtr existing = FindWindow(null, "小龙文件助手");
            if (existing != IntPtr.Zero && PostMessage(existing, 0x8001, IntPtr.Zero, IntPtr.Zero)) return 0;
        }
        Application.Run(new MainWindow(args));
        return 0;
    }
}

internal sealed class MainWindow : Form
{
    private static readonly Color Paper = Color.FromArgb(255, 249, 235);
    private static readonly Color Ink = Color.FromArgb(66, 48, 34);
    private readonly TextBox entry = new TextBox();
    private readonly Label info = new Label();
    private readonly CheckBox permanent = new CheckBox();
    private readonly Voice voice = new Voice();
    private readonly string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    private bool working;
    private bool quitting;
    private NotifyIcon tray;
    private DesktopPet pet;
    private ContextMenuStrip trayMenu;
    private bool firstDisplay = true;
    private readonly string[] startupPaths;

    internal MainWindow(string[] args)
    {
        UserData.Load();
        startupPaths = args;
        Text = "小龙文件助手";
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(548, 507);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Microsoft YaHei UI", 10);
        BackColor = Paper;
        ForeColor = Ink;
        AllowDrop = true;

        Label title = LabelAt(Text, 30, 23, 488, 42);
        title.Font = new Font(Font.FontFamily, 19, FontStyle.Bold);
        Controls.Add(title);
        Controls.Add(new Dragon("idle") { Bounds = new Rectangle(153, 69, 242, 199), BackColor = Paper });
        Controls.Add(LabelAt("拖文件到这里，或输入「删除 文件名」", 30, 267, 488, 28));
        entry.SetBounds(30, 300, 389, 30);
        Controls.Add(entry);
        Button find = ButtonAt("查找", 427, 297, 91, true);
        find.Click += delegate { FindTarget(); };
        AcceptButton = find;
        Controls.Add(find);
        Button browse = ButtonAt("选择文件…", 30, 344, 114, false);
        browse.Click += delegate
        {
            using (var dialog = new OpenFileDialog { Multiselect = true, CheckFileExists = true, InitialDirectory = desktop })
                if (dialog.ShowDialog(this) == DialogResult.OK) Review(dialog.FileNames);
        };
        Controls.Add(browse);
        permanent.Text = "永久删除";
        permanent.SetBounds(166, 346, 110, 34);
        Controls.Add(permanent);
        var audio = new CheckBox { Text = "音效", Checked = UserData.Sound, Bounds = new Rectangle(286, 346, 78, 34) };
        voice.Enabled = audio.Checked;
        audio.CheckedChanged += delegate { voice.Enabled = audio.Checked; UserData.Sound = audio.Checked; UserData.Save(); if (!audio.Checked) voice.Stop(); };
        Controls.Add(audio);
        var pin = new CheckBox { Text = "置顶", Checked = UserData.Pinned, Bounds = new Rectangle(383, 346, 80, 34) };
        TopMost = pin.Checked;
        pin.CheckedChanged += delegate { TopMost = pin.Checked; UserData.Pinned = pin.Checked; UserData.Save(); };
        Controls.Add(pin);
        info.Text = "默认移到回收站 · 输入文件名时搜索桌面";
        info.SetBounds(30, 397, 488, 45);
        Controls.Add(info);
        var history = ButtonAt("收集记录", 30, 452, 110, false);
        history.Click += delegate { UserData.ShowHistory(this); }; Controls.Add(history);
        var recycle = ButtonAt("回收站", 151, 452, 100, false);
        recycle.Click += delegate { OpenRecycleBin(); }; Controls.Add(recycle);
        var assets = ButtonAt("更换素材", 262, 452, 110, false);
        assets.Click += delegate {
            try { string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DragonFileHelperAssets"); Directory.CreateDirectory(root); Process.Start("explorer.exe", "\"" + root + "\""); }
            catch (Exception error) { MessageBox.Show(this, error.Message); }
        }; Controls.Add(assets);
        var minimize = ButtonAt("收起到桌面", 383, 452, 135, false);
        minimize.Click += delegate { Hide(); }; Controls.Add(minimize);
        pet = new DesktopPet(OpenWindow, Quit, voice);
        trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("打开文件助手", null, delegate { OpenWindow(); });
        trayMenu.Items.Add("显示 / 隐藏桌面小龙", null, delegate { if (pet.Busy) pet.StopBatch(); pet.Visible = !pet.Visible; });
        trayMenu.Items.Add("回收站", null, delegate { OpenRecycleBin(); });
        trayMenu.Items.Add("退出", null, delegate { Quit(); });
        tray = new NotifyIcon { Text = Text, Icon = Icon, ContextMenuStrip = trayMenu, Visible = true };
        tray.DoubleClick += delegate { OpenWindow(); };
        FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if (!quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        };

        DragEnter += delegate(object sender, DragEventArgs e)
        {
            e.Effect = !working && !pet.Busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        };
        DragDrop += delegate(object sender, DragEventArgs e)
        {
            pet.ReceiveDrop(e);
        };
        FormClosed += delegate { UserData.Save(); tray.Visible = false; tray.Dispose(); trayMenu.Dispose(); pet.Dispose(); voice.Dispose(); };
        ScreenCoordinates.ScaleForm(this);
    }

    protected override void SetVisibleCore(bool value)
    {
        if (value && firstDisplay)
        {
            firstDisplay = false;
            if (!IsHandleCreated) CreateHandle();
            BeginInvoke(new Action(delegate { pet.Show(); if (startupPaths.Length > 0) Review(startupPaths); }));
            return;
        }
        base.SetVisibleCore(value);
    }
    internal void OpenWindow() { firstDisplay = false; Show(); WindowState = FormWindowState.Normal; Activate(); }
    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x8001) OpenWindow();
        base.WndProc(ref message);
    }
    private void Quit() { pet.StopBatch(); quitting = true; Close(); }
    private void OpenRecycleBin()
    {
        try { Process.Start("explorer.exe", "shell:RecycleBinFolder"); }
        catch (Exception error) { MessageBox.Show(this, error.Message, "无法打开回收站"); }
    }

    private static Label LabelAt(string text, int x, int y, int w, int h)
    {
        return new Label { Text = text, Bounds = new Rectangle(x, y, w, h), UseMnemonic = false };
    }

    private static Button ButtonAt(string text, int x, int y, int width, bool highlight)
    {
        var button = new Button { Text = text, Bounds = new Rectangle(x, y, width, 36),
            FlatStyle = FlatStyle.Flat, BackColor = highlight ? Color.FromArgb(255, 211, 112) : Color.FromArgb(247, 232, 200) };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private void FindTarget()
    {
        string query = entry.Text.Trim();
        if (query.StartsWith("删除", StringComparison.Ordinal)) query = query.Substring(2).TrimStart(' ', '：', ':');
        query = query.Trim('"', '“', '”');
        if (String.IsNullOrWhiteSpace(query)) { info.Text = "输入文件名或完整路径。"; return; }
        try
        {
            if (Path.IsPathRooted(query)) { Review(new[] { query }); return; }
            if (query.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new IOException("请输入文件名或本机完整路径。");
            var desktopFiles = Directory.EnumerateFiles(desktop).ToList();
            string sharedDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
            if (Directory.Exists(sharedDesktop)) desktopFiles.AddRange(Directory.EnumerateFiles(sharedDesktop));
            var matches = desktopFiles
                .Where(path => String.Equals(Path.GetFileName(path), query, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length == 0)
                matches = desktopFiles
                    .Where(path => String.Equals(Path.GetFileNameWithoutExtension(path), query, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
            if (matches.Length == 0) { info.Text = "桌面上没有找到这个文件，可以拖入或选择文件。"; return; }
            Review(matches);
        }
        catch (Exception error) { info.Text = error.Message; }
    }

    private void Review(string[] files)
    {
        if (working || pet.Busy) return;
        working = true;
        bool accepted = pet.BeginReview(files, permanent.Checked, delegate(BatchSummary result) {
            working = false;
            permanent.Checked = false;
            info.Text = String.Format("完成 {0} 个，跳过 {1} 个，失败 {2} 个。", result.Removed, result.Skipped, result.Failed) + result.Warning;
        });
        if (!accepted) working = false;
    }
}
