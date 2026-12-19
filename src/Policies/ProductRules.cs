using System;

namespace DeskToDo
{
    internal static class ProductRules
    {
        internal const int ActiveLimit = 100;
        internal const int DeletedLimit = 30;
        internal static readonly Guid DefaultSheetId = new Guid("9e69c4af-3bb3-44ab-98e0-2c173e4a8e53");
        internal const int DeleteBatchLimit = 30;
        internal const string DeleteBatchLimitMessage = "一次性删除条数过多！";
    }
}
