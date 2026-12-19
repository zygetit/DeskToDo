using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace DeskToDo
{
    internal static class Regression
    {
        static void Check(bool ok, string test)
        {
            if (!ok) throw new Exception(test);
            Console.WriteLine("PASS " + test);
        }

        static void Reject<T>(Action action, string test) where T : Exception
        {
            try { action(); }
            catch (T) { Check(true, test); return; }
            throw new Exception(test);
        }

        [STAThread]
        static int Main(string[] args)
        {
            try { Run(args[0]); return 0; }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }

        static void Run(string root)
        {
            var timer = Stopwatch.StartNew();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (root.EndsWith("benchmark"))
            {
#if OLD
                using (var db = new EntryStore(root))
                using (var window = new MainForm(db))
#else
                using (var db = new JsonStore(root))
                using (var window = new MainForm(new EntryService(db, new FeaturePolicy(new LicenseService()))))
#endif
                {
                    window.Opacity = 0;
                    window.ShowInTaskbar = false;
                    window.Show();
                    Application.DoEvents();
                    long elapsed = timer.ElapsedMilliseconds;
                    System.Threading.Thread.Sleep(500);
                    using (var process = Process.GetCurrentProcess())
                        Console.WriteLine("Empty list to shown {0}ms, working set {1:F1} MiB, private {2:F1} MiB",
                            elapsed, process.WorkingSet64 / 1048576.0, process.PrivateMemorySize64 / 1048576.0);
                }
                return;
            }
            string folder = Path.Combine(root, "roundtrip");
            string file = Path.Combine(root, "源文件.txt");
            string url = Path.Combine(root, "link.url");
            var failures = new List<string>();
            bool full;
#if OLD
            using (var store = new EntryStore(folder))
            {
                if (store.Entries.Count == 0)
                {
                    File.WriteAllText(file, "keep");
                    File.WriteAllText(url, "[InternetShortcut]\r\nURL=about:blank");
                    Check(store.Import(EntryStore.DefaultSheetId, new[] {file, url, root}, failures, out full) == 3, "0.0.2 fixture");
                    store.Rename(1, "Needle");
                    store.Remove(2);
                }
                else
                    Check(store.Entries.Count == 2 && store.Entries[0].Name == "Needle" && store.Deleted.Count == 1, "0.0.2 reads new save");
            }
#else
            var policy = new FeaturePolicy(new LicenseService());
#if FREE
            using (var db = new JsonStore(folder))
            {
                var s = new EntryService(db, policy);
                Check(!s.CanMultiSelect && s.Entries.Count == 2 && s.Deleted.Count == 1, "upgrade and free policy");
                Reject<IOException>(() => new JsonStore(folder), "exclusive lock");
                Guid a = s.Entries[0].Id, b = s.Entries[1].Id;
                Reject<InvalidOperationException>(() => s.Remove(a,b), "no batch bypass");
                Reject<InvalidOperationException>(() => s.Rename(Guid.NewGuid(),"x"), "stale id");
                Check(SearchService.Matches(s.Entries[1],"LINK.URL"), "actual filename");
                using (var form = new MainForm(s))
                {
                    form.Opacity = 0;
                    form.ShowInTaskbar = false;
                    form.Show();
                    Application.DoEvents();

                    var grid = Field<DataGridView>(form,"grid");
                    Field<TextBox>(form,"searchBox").Text = " nEEdle ";
                    Check(!grid.MultiSelect && grid.RowCount == 1 && (int)grid.Rows[0].Cells[0].Value == 2, "filtered ordinal");
                    grid.CurrentCell = grid.Rows[0].Cells[1];
                    grid.Rows[0].Selected = true;
                    typeof(MainForm).GetMethod("RemoveSelected", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form,null);
                    Check(s.Entries.Single().Id == a && s.Deleted[0].Entry.Id == b, "filtered removal identity");
                    using (var recent = new RecentlyDeletedDialog(s,form.Font,true))
                    {
                        var deletedGrid = Field<DataGridView>(recent,"grid");
                        Check(!deletedGrid.MultiSelect && (Guid)deletedGrid.Rows[0].Tag == b, "history identity");
                    }
                }
                Reject<InvalidOperationException>(() => s.PermanentlyRemove(b,s.Deleted[1].Entry.Id), "no batch purge bypass");
                Check(s.Restore(b) && s.Entries.Last().Id == b, "restore");
                s.Move(a,null);
                s.Move(a,b);
                s.Move(b,a);
                Check(s.Entries[0].Id == b, "move by id");
                s.RecordOpened(a);
                Check(s.Entries[1].UpdatedDate == DateTime.Today.ToString("yyyy-MM-dd"), "open metadata");
                string json = Path.Combine(folder,"entries.json");
                using (File.Open(json,FileMode.Open,FileAccess.Read,FileShare.Read))
                    Reject<IOException>(() => s.Import(ProductRules.DefaultSheetId,new[]{file},failures,out full), "failed commit");
                Check(s.Entries.Count == 2 && Directory.GetFiles(Path.Combine(folder,"Shortcuts")).Length == 3, "rollback");
            }
            using (var db = new JsonStore(Path.Combine(root,"shell")))
            {
                var s = new EntryService(db,policy);
                string log = Path.Combine(root,"opened.txt");
                Check(s.Import(ProductRules.DefaultSheetId,new[]{Path.Combine(root,"OpenProbe.exe")},failures,out full)==1, "probe import");
                Guid probe = s.Entries.Single().Id;
                s.Open(probe);
                Check(System.Threading.SpinWait.SpinUntil(() => File.Exists(log) && new FileInfo(log).Length == 1, 5000), "open shortcut");
                s.Remove(probe);
                s.OpenDeleted(probe);
                Check(System.Threading.SpinWait.SpinUntil(() => new FileInfo(log).Length == 2, 5000) &&
                    s.Entries.Count == 0 && s.Deleted.Count == 1, "history opens without restore");
            }
            string legacy = Path.Combine(root,"legacy");
            Directory.CreateDirectory(legacy);
            string path = Path.Combine(legacy,"entries.json");
            string id = Guid.NewGuid().ToString();
            string original = "[{\"Id\":\""+id+"\",\"Name\":\"legacy\",\"SourcePath\":\"x.txt\"}]";
            File.WriteAllText(path,original);
            using (var db = new JsonStore(legacy))
                Check(db.Data.Active[0].SheetId == ProductRules.DefaultSheetId && db.Data.Active[0].Id.ToString() == id &&
                    File.ReadAllText(Directory.GetFiles(Path.Combine(legacy,"Backups"),"entries.json",SearchOption.AllDirectories).Single()) == original, "legacy migration and backup");
            File.WriteAllText(path,"{\"SchemaVersion\":99,\"Active\":[],\"Deleted\":[]}");
            Reject<SerializationException>(() => new JsonStore(legacy), "future schema rejected");
            Check(File.ReadAllText(path).Contains("99"), "future schema unchanged");
#else
            using (var db = new JsonStore(Path.Combine(root,"limits")))
            {
                var s = new EntryService(db,policy);
                Check(s.CanMultiSelect, "batch preview policy");
                var sheet = ProductRules.DefaultSheetId;
                Check(s.Import(sheet,Enumerable.Repeat(url,101).ToArray(),failures,out full)==0 && full &&
                    Directory.GetFiles(Path.Combine(root,"limits","Shortcuts")).Length==0, "overflow no side effects");
                Check(s.Import(sheet,Enumerable.Repeat(url,100).ToArray(),failures,out full)==100 && !full,"exact capacity");
                var ids = s.Entries.Select(x => x.Id).ToArray();
                Reject<InvalidOperationException>(() => s.Remove(ids.Take(31).ToArray()),"31 rejected");
                Check(s.Remove(ids.Take(30).ToArray()) == 0 && s.Deleted.Count == 30,"30 accepted");
                Check(s.Remove(ids[30]) == 1 && s.Deleted.Count == 30,"history eviction");
                Check(s.PermanentlyRemove(ids[30],ids[0]) && File.Exists(url) && File.ReadAllText(file)=="keep","purge preserves sources");
                string lnk = Directory.GetFiles(Path.Combine(folder,"Shortcuts"),"*.lnk").First();
                Check(s.Import(sheet,new[]{lnk},failures,out full)==1 &&
                    File.ReadAllBytes(lnk).SequenceEqual(File.ReadAllBytes(db.Shortcuts.ShortcutPath(s.Entries.Last()))),"lnk copied intact");
            }
#endif
#endif
        }

        static T Field<T>(Form form, string field)
        {
            return (T)form.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
        }
    }
}
