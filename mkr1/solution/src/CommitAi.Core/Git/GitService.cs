using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using CliWrap;
using CliWrap.Buffered;

namespace CommitAi.Core.Git;

public sealed class GitException(string message) : Exception(message);

/// <summary>A changed file. <see cref="Diff"/> is filled in only for files whose content is sent to the model.</summary>
public sealed record ChangedFile(
    string Path,
    char Status,
    int? Added,
    int? Deleted,
    bool IsBinary,
    string? Diff = null,
    bool DiffTruncated = false);

/// <summary>Which change to look at: the index, or a commit that already exists (used by 'replay').</summary>
public sealed record DiffSource(IReadOnlyList<string> Args, string OldRevision, string NewRevision)
{
    private const string EmptyTree = "4b825dc642cb6eb9a060e54bf8d69288fbee4904";

    /// <summary>An empty revision in "&lt;rev&gt;:path" means the index.</summary>
    public static readonly DiffSource Staged = new(["--cached"], "HEAD", "");

    public static DiffSource Commit(string sha, string? parent) => new([parent ?? EmptyTree, sha], parent ?? EmptyTree, sha);
}

public sealed record CommitInfo(string Sha, string? Parent, string Message);

/// <summary>Thin wrapper over the git executable. Arguments are passed as a list, so there are no quoting issues.</summary>
public sealed class GitService(string workingDirectory)
{
    private static readonly UTF8Encoding Utf8 = new(false);

    public string WorkingDirectory { get; } = workingDirectory;

    public async Task<BufferedCommandResult> RunAsync(IEnumerable<string> args, string? stdin = null, CancellationToken ct = default)
    {
        var command = Cli.Wrap("git")
            .WithArguments(["-c", "core.quotepath=false", .. args])
            .WithWorkingDirectory(WorkingDirectory)
            .WithValidation(CommandResultValidation.None);
        if (stdin is not null) command = command.WithStandardInputPipe(PipeSource.FromString(stdin, Utf8));

        try
        {
            return await command.ExecuteBufferedAsync(Utf8, ct);
        }
        catch (Win32Exception)
        {
            throw new GitException("git was not found. Install git and make sure it is on your PATH.");
        }
    }

    private async Task<string> RunOkAsync(IReadOnlyList<string> args, CancellationToken ct)
    {
        var result = await RunAsync(args, null, ct);
        return result.ExitCode == 0
            ? result.StandardOutput
            : throw new GitException($"git {args[0]} failed: {result.StandardError.Trim()}");
    }

    public async Task<string> GetRepoRootAsync(CancellationToken ct = default)
    {
        var result = await RunAsync(["rev-parse", "--show-toplevel"], null, ct);
        return result.ExitCode == 0 ? result.StandardOutput.Trim() : throw new GitException("Not inside a git repository.");
    }

    public async Task<string?> GetBranchAsync(CancellationToken ct = default)
    {
        var result = await RunAsync(["branch", "--show-current"], null, ct);
        var name = result.StandardOutput.Trim();
        return result.ExitCode == 0 && name.Length > 0 ? name : null;
    }

    public Task StageAllAsync(CancellationToken ct = default) => RunOkAsync(["add", "-A"], ct);

    /// <summary>Changed files with line counts. Renames are reported as delete + add to keep parsing simple.</summary>
    public async Task<IReadOnlyList<ChangedFile>> GetChangedFilesAsync(DiffSource source, CancellationToken ct = default)
    {
        var nameStatus = await RunOkAsync(["diff", .. source.Args, "--no-renames", "--name-status", "-z"], ct);
        var numStat = await RunOkAsync(["diff", .. source.Args, "--no-renames", "--numstat", "-z"], ct);

        var stats = numStat.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(record => record.Split('\t', 3))
            .Where(parts => parts.Length == 3)
            .ToDictionary(parts => parts[2], parts => (Added: Count(parts[0]), Deleted: Count(parts[1])));

        return nameStatus.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Chunk(2)
            .Where(pair => pair.Length == 2)
            .Select(pair =>
            {
                var found = stats.TryGetValue(pair[1], out var s);
                return new ChangedFile(pair[1], pair[0][0], s.Added, s.Deleted, IsBinary: found && s.Added is null);
            })
            .ToList();

        // git prints "-" instead of a number for binary files.
        static int? Count(string value) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
    }

    /// <summary>Hunks of one file, without the git header lines.</summary>
    public async Task<string> GetFileDiffAsync(DiffSource source, string path, int contextLines, CancellationToken ct = default) =>
        HunksOnly(await RunOkAsync(["diff", .. source.Args, "--no-renames", "--no-color", "--no-ext-diff", $"-U{contextLines}", "--", $":(top,literal){path}"], ct));

    /// <summary>Content of a file at a revision (empty revision = index); null when it does not exist there.</summary>
    public async Task<string?> GetFileContentAsync(string revision, string path, CancellationToken ct = default)
    {
        var result = await RunAsync(["show", $"{revision}:{path}"], null, ct);
        return result.ExitCode == 0 ? result.StandardOutput : null;
    }

    /// <summary>Diff of two arbitrary texts, through temporary files.</summary>
    public async Task<string> DiffTextsAsync(string oldText, string newText, int contextLines, CancellationToken ct = default)
    {
        var dir = Directory.CreateTempSubdirectory("commitai-");
        try
        {
            var (oldFile, newFile) = (Path.Combine(dir.FullName, "old"), Path.Combine(dir.FullName, "new"));
            await File.WriteAllTextAsync(oldFile, oldText, Utf8, ct);
            await File.WriteAllTextAsync(newFile, newText, Utf8, ct);
            // Exit code 1 only means "the files differ".
            var result = await RunAsync(["diff", "--no-index", "--no-color", "--no-ext-diff", $"-U{contextLines}", "--", oldFile, newFile], null, ct);
            return result.ExitCode <= 1 ? HunksOnly(result.StandardOutput) : throw new GitException($"git diff failed: {result.StandardError.Trim()}");
        }
        finally
        {
            try { dir.Delete(recursive: true); } catch (IOException) { /* best effort */ }
        }
    }

    private static string HunksOnly(string diff)
    {
        var first = diff.IndexOf("\n@@", StringComparison.Ordinal);
        return first < 0 ? string.Empty : diff[(first + 1)..].Replace("\r\n", "\n").TrimEnd();
    }

    public async Task<IReadOnlyList<string>> GetRecentSubjectsAsync(int count, CancellationToken ct = default)
    {
        if (count <= 0) return [];
        var result = await RunAsync(["log", $"-n{count}", "--format=%s"], null, ct);
        return result.ExitCode != 0 // empty repository
            ? []
            : result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>The last non-merge commits, newest first.</summary>
    public async Task<IReadOnlyList<CommitInfo>> GetCommitsAsync(int count, CancellationToken ct = default)
    {
        var log = await RunOkAsync(["log", "--no-merges", $"-n{count}", "-z", "--format=%H%x1f%P%x1f%B"], ct);
        return log.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(record => record.Split('\x1f', 3))
            .Select(p => new CommitInfo(p[0].Trim(), p[1].Split(' ')[0] is { Length: > 0 } parent ? parent : null, p[2].Trim()))
            .ToList();
    }

    public Task<BufferedCommandResult> CommitAsync(string message, CancellationToken ct = default) =>
        RunAsync(["commit", "-F", "-"], message.TrimEnd() + "\n", ct);

    /// <summary>
    /// Opens the git editor, optionally with a message pre-filled, and returns git's exit code. The editor needs the
    /// user's terminal, but CliWrap always redirects the streams, so this uses Process directly.
    /// </summary>
    public async Task<int> CommitWithEditorAsync(string? message, CancellationToken ct = default)
    {
        string? file = null;
        try
        {
            string[] args = ["commit", "--verbose"];
            if (message is not null)
            {
                file = Path.GetTempFileName();
                await File.WriteAllTextAsync(file, message.TrimEnd() + "\n", Utf8, ct);
                args = ["commit", "-F", file, "--edit"];
            }

            using var process = Process.Start(new ProcessStartInfo("git", args) { WorkingDirectory = WorkingDirectory, UseShellExecute = false })
                                ?? throw new GitException("Could not start git.");
            await process.WaitForExitAsync(ct);
            return process.ExitCode;
        }
        finally
        {
            if (file is not null) try { File.Delete(file); } catch (IOException) { /* best effort */ }
        }
    }

    public async Task<string> GetHeadMessageAsync(CancellationToken ct = default) =>
        (await RunOkAsync(["log", "-1", "--format=%B"], ct)).Trim();
}
