using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public interface ICleanupAuditLog
{
    void Append(CleanupAuditRecord record);
}