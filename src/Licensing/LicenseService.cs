using System;

namespace DeskToDo
{
    internal interface ILicenseService
    {
        bool HasPro { get; }
    }

    // No network, account or license file in this release.
    internal sealed class LicenseService : ILicenseService
    {
        public bool HasPro
        {
            get
            {
#if BATCH_PREVIEW
                return true;
#else
                return false;
#endif
            }
        }
    }
}
