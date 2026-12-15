namespace TempCleaner.Core.Models;

public sealed record FileIdentity(
    uint VolumeSerialNumber,
    ulong FileIndex,
    uint LinkCount
);