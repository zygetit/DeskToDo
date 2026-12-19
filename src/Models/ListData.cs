using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;

namespace DeskToDo
{
    [DataContract]
    internal sealed class Entry
    {
        [DataMember(IsRequired = true)] public Guid Id { get; private set; }
        [DataMember(IsRequired = true)] public string Name { get; private set; }
        [DataMember(IsRequired = true)] public string SourcePath { get; private set; }
        [DataMember] public bool InternetShortcut { get; private set; }
        [DataMember(EmitDefaultValue = false)] public string UpdatedDate { get; private set; }
        [DataMember(EmitDefaultValue = false)] public Guid SheetId { get; private set; }
        [DataMember(EmitDefaultValue = false)] public string CurrentFileName { get; private set; }
        [DataMember(EmitDefaultValue = false)] public bool HasCustomName { get; private set; }
        public string FileName { get { return CurrentFileName ?? SourceName(SourcePath); } }

        public Entry(Guid id, string name, string sourcePath, bool internetShortcut, string updatedDate, Guid sheetId,
            string currentFileName = null, bool hasCustomName = false)
        {
            Id = id;
            Name = name;
            SourcePath = sourcePath;
            InternetShortcut = internetShortcut;
            UpdatedDate = updatedDate;
            SheetId = sheetId;
            CurrentFileName = currentFileName;
            HasCustomName = hasCustomName;
        }

        public Entry WithName(string name)
        {
            return new Entry(Id, name, SourcePath, InternetShortcut, UpdatedDate, SheetId, CurrentFileName, name != FileName);
        }

        public Entry WithOpenDetails(string fileName, string date)
        {
            string actualName = fileName ?? FileName;
            if (actualName == FileName && date == UpdatedDate)
                return this;
            bool customName = HasCustomName || Name != FileName;
            return new Entry(Id, customName ? Name : actualName, SourcePath, InternetShortcut, date, SheetId,
                actualName, customName);
        }

        public Entry WithSheet(Guid sheetId)
        {
            return new Entry(Id, Name, SourcePath, InternetShortcut, UpdatedDate, sheetId, CurrentFileName, HasCustomName);
        }

        public static string SourceName(string path)
        {
            string name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return string.IsNullOrEmpty(name) ? path : name;
        }
    }

    [DataContract]
    internal sealed class DeletedEntry
    {
        [DataMember(IsRequired = true)] public Entry Entry { get; private set; }
        [DataMember(IsRequired = true)] public string DeletedDate { get; private set; }
        [DataMember(EmitDefaultValue = false)] public Guid OriginalSheetId { get; private set; }

        public DeletedEntry(Entry entry, string deletedDate)
        {
            Entry = entry;
            DeletedDate = deletedDate;
            OriginalSheetId = entry.SheetId;
        }
    }

    [DataContract]
    internal sealed class ListData
    {
        [DataMember(IsRequired = true)] public List<Entry> Active { get; private set; }
        [DataMember(IsRequired = true)] public List<DeletedEntry> Deleted { get; private set; }
        [DataMember(EmitDefaultValue = false)] public int SchemaVersion { get; private set; }

        public ListData(int schemaVersion, List<Entry> active, List<DeletedEntry> deleted)
        {
            Active = active;
            Deleted = deleted;
            SchemaVersion = schemaVersion;
        }
    }
}
