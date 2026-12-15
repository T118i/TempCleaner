using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public interface IFileDeletionStrategy
{
    CleanupExecutionItemResult Delete(
        ValidatedFile file,
        CancellationToken cancellationToken = default
    );
}