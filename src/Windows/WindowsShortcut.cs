using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace DeskToDo
{
    internal static class WindowsShortcut
    {
        private const uint ResolveWithoutUi = 0x0001;
        private const uint ResolveTimeout = 1000;
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {

            [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int capacity, IntPtr findData, uint flags);
            void GetIDList(out IntPtr itemIdList);
            void SetIDList(IntPtr itemIdList);
            void GetDescription(IntPtr text, int capacity);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory(IntPtr directory, int capacity);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
            void GetArguments(IntPtr arguments, int capacity);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
            void GetHotkey(out short hotkey);
            void SetHotkey(short hotkey);
            void GetShowCmd(out int showCommand);
            void SetShowCmd(int showCommand);
            void GetIconLocation(IntPtr iconPath, int capacity, out int iconIndex);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int iconIndex);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            [PreserveSig] int Resolve(IntPtr owner, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        public static void Create(string target, string destination, bool isDirectory)
        {
            var link = (IShellLinkW)new ShellLink();
            try
            {
                link.SetPath(target);
                string workingDirectory = isDirectory ? target : Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(workingDirectory))
                    link.SetWorkingDirectory(workingDirectory);
                ((IPersistFile)link).Save(destination, true);
            }
            finally
            {
                Marshal.ReleaseComObject(link);
            }
        }

        public static string TryGetTargetPath(string shortcut)
        {
            var link = (IShellLinkW)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(shortcut, 0);
                if (link.Resolve(IntPtr.Zero, ResolveWithoutUi | (ResolveTimeout << 16)) != 0)
                    return null;
                var path = new StringBuilder(260);
                return link.GetPath(path, path.Capacity, IntPtr.Zero, 0) == 0 ? path.ToString() : null;
            }
            catch (COMException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            finally { Marshal.ReleaseComObject(link); }
        }
    }
}
