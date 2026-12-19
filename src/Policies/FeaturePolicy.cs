using System;

namespace DeskToDo
{
    internal enum Feature { MultiSelect, BatchDelete, BatchPurge }

    internal sealed class FeaturePolicy
    {
        private readonly ILicenseService license;

        public FeaturePolicy(ILicenseService license)
        {
            this.license = license;
        }

        public bool Allows(Feature feature)
        {
            switch (feature)
            {
                case Feature.MultiSelect:
                case Feature.BatchDelete:
                case Feature.BatchPurge:
                    return license.HasPro;
                default:
                    return false;
            }
        }

        public void CheckDeletion(int count, Feature feature)
        {
            if (count > ProductRules.DeleteBatchLimit)
                throw new InvalidOperationException(ProductRules.DeleteBatchLimitMessage);
            if (count > 1 && (!Allows(Feature.MultiSelect) || !Allows(feature)))
                throw new InvalidOperationException("当前版本未启用批量管理。");
        }
    }
}
