using CliWrap;
using CliWrap.Buffered;
using LibGit2Sharp;

namespace AiCommit;

public sealed class GitService : IDisposable
{
    private readonly Repository _repo;

    public GitService(string startPath)
    {
        var gitDir = Repository.Discover(startPath)
                    ?? throw new UserFacingException("This folder is not inside a git repository.");
        
        _repo = new Repository(gitDir);
    }

    public IReadOnlyList<FileChange> GetStagedChanges()
    {
        var headTree = _repo.Head.Tip?.Tree;
        using var patch = _repo.Diff.Compare<Patch>(headTree, DiffTargets.Index);

        return patch
            .Select(e => new FileChange(e.Path, e.Status.ToString(), e.LinesAdded, e.LinesDeleted,
                e.Patch, e.IsBinaryComparison))
            .ToList();
    }

    public async Task CommitAsync(string message, CancellationToken ct)
    {
        var result = await Cli.Wrap("git")
            .WithArguments(["commit", "-F", "-"])
            .WithWorkingDirectory(_repo.Info.WorkingDirectory)
            .WithStandardInputPipe(PipeSource.FromString(message))
            .WithValidation(CommandResultValidation.None)
            .ExecuteBufferedAsync(ct);

        if (result.ExitCode != 0)
        {
            throw new UserFacingException($"git commit failed:\n{result.StandardError}{result.StandardOutput}");
        }
    }

    public void Dispose() => _repo.Dispose();
}