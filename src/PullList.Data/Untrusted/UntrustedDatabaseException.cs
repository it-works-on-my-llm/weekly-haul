namespace PullList.Data;

/// <summary>
/// A file from outside the app was refused by <see cref="UntrustedSqlite.Open"/>.
/// <see cref="Exception.Message"/> is plain text for the user; <see cref="Reason"/>
/// is the short technical cause, for logs and tests.
/// </summary>
public sealed class UntrustedDatabaseException : Exception
{
    /// <summary>Creates the exception with a user message, a technical reason and an optional cause.</summary>
    public UntrustedDatabaseException(string message, string reason, Exception? innerException = null)
        : base(message, innerException)
    {
        Reason = reason;
    }

    /// <summary>Why the file was refused, such as "missing table gcd_issue" or "integrity: ...".</summary>
    public string Reason { get; }
}
