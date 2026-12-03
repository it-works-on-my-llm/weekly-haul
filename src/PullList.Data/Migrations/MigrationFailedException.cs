using System.Globalization;

namespace PullList.Data;

/// <summary>
/// A migration step or the integrity check after the steps failed. The whole
/// upgrade was rolled back, so the database is unchanged.
/// </summary>
public sealed class MigrationFailedException : Exception
{
    /// <summary>Creates the exception for the step that failed.</summary>
    public MigrationFailedException(int version, string stepName, string? backupPath, Exception innerException)
        : base(
            string.Format(
                CultureInfo.InvariantCulture,
                "Upgrading the database failed at step {0} ({1}); the database was left unchanged.",
                version,
                stepName),
            innerException)
    {
        Version = version;
        StepName = stepName;
        BackupPath = backupPath;
    }

    /// <summary>The version of the step that failed, or the target version for the integrity check and commit.</summary>
    public int Version { get; }

    /// <summary>The step's name, "integrity check" or "commit".</summary>
    public string StepName { get; }

    /// <summary>The backup made before the upgrade, or null if none was needed.</summary>
    public string? BackupPath { get; }
}
