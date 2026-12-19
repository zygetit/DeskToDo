using System;
using System.Diagnostics;
using System.IO;

namespace DeskToDo
{
    internal sealed class ShortcutService
    {
        private readonly string shortcutDirectory;

        public ShortcutService(string directory)
        {
            shortcutDirectory = Path.Combine(directory, "Shortcuts");
        }

        public bool Remove(Entry entry)
        {
            return LocalFiles.TryDelete(ShortcutPath(entry));
        }

        public Entry ImportOne(Guid sheetId, string path, string importDate)
        {
            string fullPath = Path.GetFullPath(path);
            bool isDirectory = (File.GetAttributes(fullPath) & FileAttributes.Directory) != 0;
            string name = Entry.SourceName(fullPath);

            string extension = Path.GetExtension(fullPath);
            bool internetShortcut = !isDirectory && extension.Equals(".url", StringComparison.OrdinalIgnoreCase);
            bool copyShortcut = internetShortcut || (!isDirectory && extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase));
            var entry = new Entry(Guid.NewGuid(), name, fullPath, internetShortcut, importDate, sheetId);
            string destination = ShortcutPath(entry);
            try
            {
                if (copyShortcut)
                    File.Copy(fullPath, destination);
                else
                    WindowsShortcut.Create(fullPath, destination, isDirectory);
                return entry;
            }
            catch
            {
                LocalFiles.TryDelete(destination);
                throw;
            }
        }

        public void OpenShortcut(Entry entry)
        {
            string path = ShortcutPath(entry);
            using (Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })) { }
        }

        public string ReadTargetName(Entry entry)
        {
            if (entry.InternetShortcut)
                return null;
            string target = WindowsShortcut.TryGetTargetPath(ShortcutPath(entry));
            return string.IsNullOrEmpty(target) ? null : Entry.SourceName(target);
        }

        public string ShortcutPath(Entry entry)
        {
            string storedExtension = entry.InternetShortcut ? ".url" : ".lnk";
            return Path.Combine(shortcutDirectory, entry.Id.ToString("N") + storedExtension);
        }
    }
}
