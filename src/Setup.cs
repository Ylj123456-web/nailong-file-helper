using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class Setup
{
    [STAThread]
    private static int Main(string[] args)
    {
        bool unattended = args.Length == 2 && args[0] == "--install-to";
        bool quiet = args.Length == 1 && args[0] == "--quiet";
        try
        {
            Application.EnableVisualStyles();
            string directory = unattended ? Path.GetFullPath(args[1]) :
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "DragonFileHelper");
            if (!unattended && !quiet && MessageBox.Show("安装小龙文件助手，并添加桌面和开始菜单快捷方式？\n\n" + directory,
                "小龙文件助手安装", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return 0;

            Directory.CreateDirectory(directory);
            string target = Path.Combine(directory, "DragonFileHelper.exe");
            string staged = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var source = typeof(Setup).Assembly.GetManifestResourceStream("app.exe"))
                using (var destination = new FileStream(staged, FileMode.CreateNew)) source.CopyTo(destination);
                if (File.Exists(target)) File.Replace(staged, target, null);
                else File.Move(staged, target);
            }
            finally { if (File.Exists(staged)) File.Delete(staged); }

            if (!unattended)
            {
                var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory })
                {
                    string shortcutPath = Path.Combine(Environment.GetFolderPath(folder), "小龙文件助手.lnk");
                    object shortcut = Invoke(shell, "CreateShortcut", BindingFlags.InvokeMethod, shortcutPath);
                    Invoke(shortcut, "TargetPath", BindingFlags.SetProperty, target);
                    Invoke(shortcut, "WorkingDirectory", BindingFlags.SetProperty, directory);
                    Invoke(shortcut, "IconLocation", BindingFlags.SetProperty, target + ",0");
                    Invoke(shortcut, "Description", BindingFlags.SetProperty, "小龙文件助手 · 拖入文件，确认后移到回收站");
                    Invoke(shortcut, "Save", BindingFlags.InvokeMethod);
                    System.Runtime.InteropServices.Marshal.ReleaseComObject(shortcut);
                }
                System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
                if (!quiet) Process.Start(target);
            }
            return 0;
        }
        catch (Exception error)
        {
            if (!unattended && !quiet) MessageBox.Show(error.Message, "安装失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static object Invoke(object item, string name, BindingFlags flags, params object[] args)
    {
        return item.GetType().InvokeMember(name, flags, null, item, args);
    }
}
