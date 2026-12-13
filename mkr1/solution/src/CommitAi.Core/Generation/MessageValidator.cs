using CommitAi.Core.Notations;

namespace CommitAi.Core.Generation;

public static class MessageValidator
{
    /// <summary>Returns human-readable problems; an empty list means the message is acceptable.</summary>
    public static IReadOnlyList<string> Validate(string message, Notation notation)
    {
        if (string.IsNullOrWhiteSpace(message))
            return ["The message is empty."];

        var problems = new List<string>();
        var lines = message.Replace("\r\n", "\n").Split('\n');
        var subject = lines[0];

        if (subject.Length > notation.MaxSubjectLength)
            problems.Add($"The subject line is {subject.Length} characters long; the maximum is {notation.MaxSubjectLength}.");

        if (notation.SubjectPattern is { } pattern && !pattern.IsMatch(subject))
            problems.Add($"The subject line does not follow the '{notation.Style}' notation (expected to match {pattern}).");

        if (lines.Length > 1)
        {
            if (!notation.AllowBody)
                problems.Add("Only a subject line is allowed, but the message has a body.");
            else if (lines[1].Length > 0)
                problems.Add("The subject line must be followed by a blank line before the body.");
        }

        return problems;
    }
}
