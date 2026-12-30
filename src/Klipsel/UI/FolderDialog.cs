using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Klipsel.Core;

namespace Klipsel.UI
{
    /// <summary>The modern Explorer folder picker, which WPF on .NET Framework does not wrap.</summary>
    internal static class FolderDialog
    {
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class FileOpenDialog { }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(int count, IntPtr types);
            void SetFileTypeIndex(int index);
            void GetFileTypeIndex(out int index);
            void Advise(IntPtr events, out int cookie);
            void Unadvise(int cookie);
            void SetOptions(int options);
            void GetOptions(out int options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetResult(out IShellItem item);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr ctx, ref Guid bhid, ref Guid iid, out IntPtr result);
            void GetParent(out IShellItem item);
            void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr ctx, ref Guid iid, out IShellItem item);

        public static string? Show(Window owner, string current)
        {
            var dialog = (IFileDialog)new FileOpenDialog();
            try
            {
                dialog.GetOptions(out int o);
                dialog.SetOptions(o | 0x20 | 0x40); // pick folders, file system only
                dialog.SetTitle("Speicherort für Aufnahmen");
                if (Directory.Exists(current))
                {
                    var iid = typeof(IShellItem).GUID;
                    SHCreateItemFromParsingName(current, IntPtr.Zero, ref iid, out var item);
                    dialog.SetFolder(item);
                }
                if (dialog.Show(new WindowInteropHelper(owner).Handle) != 0) return null;
                dialog.GetResult(out var result);
                result.GetDisplayName(0x80058000, out var path);
                return path;
            }
            catch (Exception ex) { Log.Error("Folder dialog failed", ex); return null; }
            finally { Marshal.ReleaseComObject(dialog); }
        }
    }
}
