using System.Text.RegularExpressions;

namespace AiCommit;

public static partial class MessageValidator
{
    [GeneratedRegex(@"<think>.*?</think>", RegexOptions.Singleline)]
    private static partial Regex ThinkBlock();

    [GeneratedRegex(@"^(feat|fix|refactor|docs|test|chore|perf|style|build|ci|revert)(\([^)\s]+\))?!?: \S")]
    private static partial Regex SubjectFormat();
    
    public static string Clean(string raw)
    {
        var text = ThinkBlock().Replace(raw, "").Trim();
        if (text.StartsWith("```"))
        {
            var lines = text
                .ReplaceLineEndings("\n")
                .Split('\n')
                .Skip(1)
                .ToList();
            
            if (lines.Count > 0 && lines[^1].TrimStart().StartsWith("```"))
            {
                lines.RemoveAt(lines.Count - 1);
            }
            
            text = string.Join('\n', lines).Trim();
        }
        return text;
    }

    public static IReadOnlyList<string> Validate(string message, string? expectedType = null)
    {
        var problems = new List<string>();
        var lines = message.ReplaceLineEndings("\n").Split('\n');
        var subject = lines[0];

        if (!SubjectFormat().IsMatch(subject))
        {
            problems.Add("the first line must look like 'type(scope): subject' with a valid type");
        }
        if (subject.Length > 72)
        {
            problems.Add($"the subject is {subject.Length} characters, the limit is 72");
        }
        if (subject.EndsWith('.'))
        {
            problems.Add("the subject must not end with a period");
        }
        if (lines.Length > 1 && lines[1].Length != 0)
        {
            problems.Add("a blank line must separate the subject from the body");
        }
        if (expectedType is not null 
            && !message.StartsWith(expectedType + "(") 
            && !message.StartsWith(expectedType + ":"))
        {
            problems.Add($"the type must be '{expectedType}'");
        }
        
        return problems;
    }
}