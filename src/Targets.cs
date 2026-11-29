using System;
using System.IO;
using System.Runtime.InteropServices;

internal static class Targets
{
    internal static FileInfo Check(string path)
    {
        if (String.IsNullOrWhiteSpace(path) || path.Length < 3 || path[1] != ':' ||
            (path[2] != '\\' && path[2] != '/') || path.IndexOf(':', 2) >= 0)
            throw new IOException("请选择本机磁盘上的文件。");
        var file = new FileInfo(Path.GetFullPath(path));
        if (new DriveInfo(file.Directory.Root.FullName).DriveType != DriveType.Fixed)
            throw new IOException("请选择本机固定磁盘上的文件。");
        var attrs = File.GetAttributes(file.FullName);
        if ((attrs & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.System)) != 0)
            throw new IOException("文件夹、系统文件和链接无法处理。");
        for (var dir = file.Directory; dir != null; dir = dir.Parent)
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("此文件位于链接文件夹中。");
        return file;
    }

    internal static void Recycle(string path, IntPtr window)
    {
        IShellItem item = null;
        var operation = (IFileOperation)new FileOperation();
        try
        {
            Guid shellItem = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");
            Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(path, IntPtr.Zero, ref shellItem, out item));
            // Recycle only: never fall back to permanently deleting an oversized file.
            const uint recycleAndPreserveUndo = 0x00080000 | 0x20000000;
            const uint skipRoutinePrompts = 0x4000 | 0x0004 | 0x0010 | 0x0400;
            operation.SetOperationFlags(recycleAndPreserveUndo | skipRoutinePrompts);
            operation.SetOwnerWindow(window);
            operation.DeleteItem(item, IntPtr.Zero);
            operation.PerformOperations();
            int cancelled;
            operation.GetAnyOperationsAborted(out cancelled);
            if (cancelled != 0) throw new OperationCanceledException("Windows 已取消操作或无法完成回收。");
            if (File.Exists(path)) throw new IOException("Windows 未移走文件，请检查文件是否被占用。");
        }
        finally
        {
            if (item != null) Marshal.ReleaseComObject(item);
            Marshal.ReleaseComObject(operation);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string path, IntPtr bind, ref Guid iid,
        out IShellItem item);

    [ComImport, Guid("3ad05575-8857-4850-9277-11b85bdb8e09")]
    private class FileOperation { }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem { }

    // Vtable order follows shobjidl_core.h. Only the methods used here need full signatures.
    [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperation
    {
        void Advise(); void Unadvise();
        void SetOperationFlags(uint flags);
        void SetProgressMessage(); void SetProgressDialog(); void SetProperties();
        void SetOwnerWindow(IntPtr window);
        void ApplyPropertiesToItem(); void ApplyPropertiesToItems(); void RenameItem(); void RenameItems();
        void MoveItem(); void MoveItems(); void CopyItem(); void CopyItems();
        void DeleteItem(IShellItem item, IntPtr sink);
        void DeleteItems(); void NewItem();
        void PerformOperations();
        void GetAnyOperationsAborted(out int aborted);
    }
}
