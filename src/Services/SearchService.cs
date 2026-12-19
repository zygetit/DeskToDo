using System;

namespace DeskToDo
{
    internal static class SearchService
    {
        public static bool Matches(Entry entry, string query)
        {
            return entry.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || entry.FileName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
