using System;
using System.IO;

internal static class OpenProbe
{
    static void Main()
    {
        File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "opened.txt"), "1");
    }
}
