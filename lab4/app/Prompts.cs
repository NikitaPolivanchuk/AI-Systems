namespace AiCommit;

public static class Prompts
{
    public const string CommitSystem = """
        You write git commit messages in the Conventional Commits format.
        Rules:
        - First line: type(scope): subject
        - Types: feat, fix, refactor, docs, test, chore, perf, style, build, ci.
        - Choose the type by what the change does:
            - test: the diff only adds or changes tests. Never use feat or fix for test-only changes.
            - docs: only documentation (README, *.md, comments).
            - chore or build: dependency bumps and project or config files.
            - feat: new functionality. fix: a bug fix. refactor: restructuring without behavior change.
        - The scope is optional. The subject is imperative, lowercase, has no trailing period, and is at most 72 characters.
        - Add a body only if the change needs explanation. Separate it with a blank line and explain why, not what.
        - Describe only what the diff shows. Never invent details.
        - Output only the commit message: no quotes, no code fences, no commentary.
        /no_think
        """;

    public const string SummarizeSystem = """
        Summarize the change to one file in one or two sentences: what changed and, if obvious, why.
        Output only the summary.
        /no_think
        """;

    public static readonly (string Diff, string Message)[] Examples =
    [
        ("""
         diff --git a/src/auth.py b/src/auth.py
         --- a/src/auth.py
         +++ b/src/auth.py
         @@ -12,5 +12,6 @@ def login(user, password):
         -    if user.password == password:
         -        return True
         +    if not verify_hash(password, user.password_hash):
         +        raise AuthError("invalid credentials")
         +    return True
         """,
         """
         fix(auth): verify passwords against the stored hash

         Login compared the raw password with the stored value. Use verify_hash
         and raise AuthError on mismatch.
         """),
        ("""
         diff --git a/tests/test_slugify.py b/tests/test_slugify.py
         new file mode 100644
         --- /dev/null
         +++ b/tests/test_slugify.py
         @@ -0,0 +1,9 @@
         +from utils import slugify
         +
         +def test_lowercases_and_joins_words():
         +    assert slugify("Hello World") == "hello-world"
         +
         +def test_strips_punctuation():
         +    assert slugify("Hi, there!") == "hi-there"
         """,
         "test(slugify): cover lowercasing and punctuation stripping"),
        ("""
         diff --git a/cli.py b/cli.py
         --- a/cli.py
         +++ b/cli.py
         @@ -5,3 +5,4 @@ parser = argparse.ArgumentParser()
          parser.add_argument("path")
         +parser.add_argument("--verbose", action="store_true", help="print debug output")
         """,
         "feat(cli): add --verbose flag"),
    ];

    public static string UserPrompt(string diff, string? hint = null, string? requiredType = null) =>
        $"Write a commit message for this staged change:\n\n{diff}" +
        (requiredType is null ? "" : $"\n\nAll changed files are of one kind, so the commit type must be '{requiredType}'.") +
        (string.IsNullOrWhiteSpace(hint) ? "" : $"\n\nAdditional guidance from the author: {hint}");
}
