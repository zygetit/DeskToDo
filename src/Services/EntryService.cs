using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DeskToDo
{
    internal sealed class EntryService
    {
        private readonly JsonStore storage;
        private readonly FeaturePolicy policy;
        private List<Entry> entries { get { return storage.Data.Active; } }
        private List<DeletedEntry> deleted { get { return storage.Data.Deleted; } }

        public EntryService(JsonStore storage, FeaturePolicy policy)
        {
            this.storage = storage;
            this.policy = policy;
            if (deleted.Count > ProductRules.DeletedLimit)
                SaveWithHistoryLimit(entries, new List<DeletedEntry>(deleted));
        }

        public bool CanMultiSelect { get { return policy.Allows(Feature.MultiSelect); } }

        private int Find(Guid id, bool inHistory = false)
        {
            int index = inHistory ? deleted.FindIndex(x => x.Entry.Id == id) : entries.FindIndex(x => x.Id == id);
            if (index < 0)
                throw new InvalidOperationException("条目已不存在，请刷新列表。");
            return index;
        }

        private void Save(List<Entry> active, List<DeletedEntry> history = null)
        {
            storage.Commit(active, history ?? deleted);
        }

        public IReadOnlyList<Entry> Entries { get { return entries; } }
        public IReadOnlyList<DeletedEntry> Deleted { get { return deleted; } }

        public int Import(Guid sheetId, string[] paths, List<string> failures, out bool limitReached)
        {
            if (sheetId != ProductRules.DefaultSheetId)
                throw new ArgumentException("指定的标签页不存在。", "sheetId");
            int available = Math.Max(0, ProductRules.ActiveLimit - entries.Count);
            limitReached = paths.Length > available;
            if (limitReached)
                return 0;

            string importDate = CurrentDate();
            var added = new List<Entry>();
            foreach (string path in paths)
            {
                try
                {
                    added.Add(storage.Shortcuts.ImportOne(sheetId, path, importDate));
                }
                catch (Exception error)
                {
                    failures.Add(path + "\n" + error.Message);
                }
            }

            if (added.Count == 0)
                return 0;

            var updated = new List<Entry>(entries);
            updated.AddRange(added);
            try
            {
                Save(updated);
                return added.Count;
            }
            catch
            {
                foreach (Entry entry in added)
                    storage.Shortcuts.Remove(entry);
                throw;
            }
        }

        public void Rename(Guid id, string name)
        {
            int index = Find(id);
            name = name.Trim();
            if (name.Length == 0)
                throw new ArgumentException("名称不能为空。");
            if (entries[index].Name == name)
                return;

            var updated = new List<Entry>(entries);
            updated[index] = updated[index].WithName(name);
            Save(updated);
        }

        public void Move(Guid id, Guid? before)
        {
            int index = Find(id);
            int insertionIndex = before.HasValue ? Find(before.Value) : entries.Count;
            int destination = insertionIndex > index ? insertionIndex - 1 : insertionIndex;
            if (destination == index)
                return;

            var updated = new List<Entry>(entries);
            Entry entry = updated[index];
            updated.RemoveAt(index);
            updated.Insert(destination, entry);
            Save(updated);
        }

        public int Remove(params Guid[] ids)
        {
            var updated = new List<Entry>(entries);
            var history = new List<DeletedEntry>(deleted);
            string date = CurrentDate();
            foreach (int index in DeletionOrder(ids, false))
            {
                history.Insert(0, new DeletedEntry(updated[index], date));
                updated.RemoveAt(index);
            }
            return SaveWithHistoryLimit(updated, history);
        }

        private int SaveWithHistoryLimit(List<Entry> active, List<DeletedEntry> history)
        {
            int expiredCount = Math.Max(0, history.Count - ProductRules.DeletedLimit);
            List<DeletedEntry> expired = history.GetRange(history.Count - expiredCount, expiredCount);
            history.RemoveRange(history.Count - expiredCount, expiredCount);
            Save(active, history);
            foreach (DeletedEntry item in expired)
                storage.Shortcuts.Remove(item.Entry);
            return expiredCount;
        }

        public bool Restore(Guid id)
        {
            int index = Find(id, true);
            if (entries.Count >= ProductRules.ActiveLimit)
                return false;
            var updated = new List<Entry>(entries);
            DeletedEntry item = deleted[index];
            updated.Add(item.Entry.WithSheet(item.OriginalSheetId));
            RemoveDeleted(index, updated);
            return true;
        }

        public bool PermanentlyRemove(params Guid[] ids)
        {
            var history = new List<DeletedEntry>(deleted);
            var removed = new List<DeletedEntry>();
            foreach (int index in DeletionOrder(ids, true))
            {
                removed.Add(history[index]);
                history.RemoveAt(index);
            }
            Save(entries, history);
            bool cleaned = true;
            foreach (DeletedEntry item in removed)
                cleaned &= storage.Shortcuts.Remove(item.Entry);
            return cleaned;
        }

        private IEnumerable<int> DeletionOrder(Guid[] ids, bool inHistory)
        {
            policy.CheckDeletion(ids.Length, inHistory ? Feature.BatchPurge : Feature.BatchDelete);
            return ids.Distinct().Select(id => Find(id, inHistory)).OrderByDescending(index => index);
        }

        private void RemoveDeleted(int index, List<Entry> active)
        {
            var history = new List<DeletedEntry>(deleted);
            history.RemoveAt(index);
            Save(active, history);
        }

        public void Open(Guid id)
        {
            int index = Find(id);
            storage.Shortcuts.OpenShortcut(entries[index]);
        }

        public void OpenDeleted(Guid id)
        {
            int index = Find(id, true);
            storage.Shortcuts.OpenShortcut(deleted[index].Entry);
        }

        public void RecordOpened(Guid id)
        {
            int index = Find(id);
            Entry entry = entries[index];
            Entry refreshed = entry.WithOpenDetails(storage.Shortcuts.ReadTargetName(entry), CurrentDate());
            if (refreshed == entry)
                return;
            var updated = new List<Entry>(entries);
            updated[index] = refreshed;
            Save(updated);
        }

        public void RecordDeletedOpened(Guid id)
        {
            int index = Find(id, true);
            DeletedEntry item = deleted[index];
            Entry refreshed = item.Entry.WithOpenDetails(storage.Shortcuts.ReadTargetName(item.Entry), item.Entry.UpdatedDate);
            if (refreshed == item.Entry)
                return;
            var history = new List<DeletedEntry>(deleted);
            history[index] = new DeletedEntry(refreshed, item.DeletedDate);
            Save(entries, history);
        }

        private static string CurrentDate()
        {
            return DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }
}
