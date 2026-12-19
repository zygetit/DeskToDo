using System;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Windows.Forms;

[assembly: TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: AssemblyInformationalVersion("0.1.0")]

namespace DeskToDo
{
    internal static class Program
    {
        internal const string DisplayName = "DeskToDo";
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskToDo");
            try
            {
                using (var store = new JsonStore(directory))
                using (var window = new MainForm(new EntryService(store, new FeaturePolicy(new LicenseService()))))
                    Application.Run(window);
            }
            catch (Exception error)
            {
                MessageBox.Show("无法启动" + DisplayName + "。\n\n" + error.Message, DisplayName,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
