using System;
using System.IO;

namespace DeskToDo
{
    internal static class LocalFiles
    {
        internal static bool TryDelete(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return true;
                FileAttributes attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
                File.Delete(path);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

    }
}
