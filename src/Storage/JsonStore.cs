using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace DeskToDo
{
    internal sealed class JsonStore : IDisposable
    {
        internal const int CurrentSchemaVersion = 1;
        private static readonly DataContractJsonSerializer Serializer = new DataContractJsonSerializer(typeof(ListData));
        private static readonly DataContractJsonSerializer LegacySerializer = new DataContractJsonSerializer(typeof(List<Entry>));

        private readonly FileStream lease;
        private readonly string dataPath;
        public readonly ShortcutService Shortcuts;
        public ListData Data { get; private set; }

        public JsonStore(string directory)
        {
            dataPath = Path.Combine(directory, "entries.json");
            Shortcuts = new ShortcutService(directory);
            Directory.CreateDirectory(Path.Combine(directory, "Shortcuts"));
            try
            {
                lease = new FileStream(Path.Combine(directory, "desk.todo.lock"),
                    FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException error)
            {
                throw new IOException("无法锁定数据目录，请检查是否已有窗口在运行。", error);
            }

            try
            {
                Data = LoadAndMigrate();
            }
            catch
            {
                lease.Dispose();
                throw;
            }
        }

        private ListData LoadAndMigrate()
        {
            if (!File.Exists(dataPath))
                return new ListData(CurrentSchemaVersion, new List<Entry>(), new List<DeletedEntry>());

            ListData loaded = ReadData();
            if (loaded.SchemaVersion == CurrentSchemaVersion)
                return loaded;

            var migrated = DataMigration.FromLegacy(loaded, dataPath, Shortcuts);
            WriteData(migrated);
            return migrated;
        }

        private ListData ReadData()
        {
            using (FileStream file = File.OpenRead(dataPath))
            using (XmlDictionaryReader reader = JsonReaderWriterFactory.CreateJsonReader(file, XmlDictionaryReaderQuotas.Max))
            {
                reader.MoveToContent();
                ListData loaded = reader.GetAttribute("type") == "array"
                    ? new ListData(0, (List<Entry>)LegacySerializer.ReadObject(reader), new List<DeletedEntry>())
                    : (ListData)Serializer.ReadObject(reader);
                var ids = new HashSet<Guid>();
                if (loaded == null || loaded.Active == null || loaded.Deleted == null
                    || loaded.Active.Exists(entry => InvalidEntry(entry, ids))
                    || loaded.Deleted.Exists(item => item == null || string.IsNullOrWhiteSpace(item.DeletedDate)
                        || InvalidEntry(item.Entry, ids)))
                    throw new SerializationException("列表数据无效。请检查 " + dataPath);
                if (loaded.SchemaVersion < 0 || loaded.SchemaVersion > CurrentSchemaVersion)
                    throw new SerializationException("不支持此清单的数据格式版本。请使用对应版本的 DeskToDo。");
                if (loaded.SchemaVersion == CurrentSchemaVersion
                    && (loaded.Active.Exists(entry => entry.SheetId != ProductRules.DefaultSheetId)
                        || loaded.Deleted.Exists(item => item.OriginalSheetId != ProductRules.DefaultSheetId || item.Entry.SheetId != item.OriginalSheetId)))
                    throw new SerializationException("列表中的标签页数据无效。请检查 " + dataPath);
                return loaded;
            }
        }

        private static bool InvalidEntry(Entry entry, HashSet<Guid> ids)
        {
            return entry == null || entry.Id == Guid.Empty || !ids.Add(entry.Id)
                || string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(entry.SourcePath);
        }

        public void Commit(List<Entry> active, List<DeletedEntry> deleted)
        {
            var next = new ListData(CurrentSchemaVersion, active, deleted);
            WriteData(next);
            Data = next;
        }

        private void WriteData(ListData data)
        {
            // Never truncate or remove an unrelated file left by another writer.
            string temporaryPath = dataPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    Serializer.WriteObject(file, data);
                    file.Flush(true);
                }

                if (File.Exists(dataPath))
                    File.Replace(temporaryPath, dataPath, null);
                else
                    File.Move(temporaryPath, dataPath);
            }
            finally
            {
                LocalFiles.TryDelete(temporaryPath);
            }
        }

        public void Dispose()
        {
            lease.Dispose();
        }
    }
}
