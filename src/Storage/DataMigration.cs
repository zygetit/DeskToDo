using System;
using System.IO;
using System.Linq;

namespace DeskToDo
{
    internal static class DataMigration
    {
        public static ListData FromLegacy(ListData loaded, string dataPath, ShortcutService shortcuts)
        {
            var migrated = new ListData(JsonStore.CurrentSchemaVersion,
                loaded.Active.Select(entry => entry.WithSheet(ProductRules.DefaultSheetId)).ToList(),
                loaded.Deleted.Select(item => new DeletedEntry(item.Entry.WithSheet(ProductRules.DefaultSheetId), item.DeletedDate)).ToList());
            BackUpBeforeMigration(loaded, dataPath, shortcuts);
            return migrated;
        }

        private static void BackUpBeforeMigration(ListData original, string dataPath, ShortcutService shortcuts)
        {
            string backup = Path.Combine(Path.GetDirectoryName(dataPath), "Backups", "before-schema-1-" + Guid.NewGuid().ToString("N"));
            string backupShortcuts = Path.Combine(backup, "Shortcuts");
            Directory.CreateDirectory(backupShortcuts);
            foreach (Entry entry in original.Active.Concat(original.Deleted.Select(item => item.Entry)))
            {
                string shortcut = shortcuts.ShortcutPath(entry);
                if (File.Exists(shortcut))
                    File.Copy(shortcut, Path.Combine(backupShortcuts, Path.GetFileName(shortcut)));
            }
            File.Copy(dataPath, Path.Combine(backup, "entries.json"));
        }
    }
}
