
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public interface IDriveStorageProvider
{
    IReadOnlyList<DriveStorageSnapshot> GetCurrentSnapshots();
}
