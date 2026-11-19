namespace AiCommit;

public sealed record FileChange(
    string Path, string Status, int Added, int Deleted, string Patch, bool IsBinary)
{
    public bool Omitted { get; init; }
}

public sealed class UserFacingException(string message, Exception? inner = null)
    : Exception(message, inner);