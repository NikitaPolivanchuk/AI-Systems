using System.Text;
using Spectre.Console;

namespace CommitAi.Cli;

/// <summary>
/// Terminal output on top of Spectre.Console. Everything meant for a human goes to stderr so that stdout
/// stays clean for the message itself (git commit -m "$(commitai --dry-run)"). Tables go to stdout.
/// </summary>
internal static class Ui
{
    private static readonly IAnsiConsole Err;

    /// <summary>Console bound to stdout, for reports such as 'stats' and 'config'.</summary>
    public static IAnsiConsole Out => AnsiConsole.Console;

    static Ui()
    {
        try { Console.OutputEncoding = new UTF8Encoding(false); } catch (IOException) { /* no console attached */ }
        Err = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(Console.Error) });
    }

    // The *Interpolated helpers escape the inserted text, so paths and messages containing '[' are safe.
    public static void Info(string text) => Err.WriteLine(text);
    public static void Dim(string text) => Err.MarkupLineInterpolated($"[grey]{text}[/]");
    public static void Success(string text) => Err.MarkupLineInterpolated($"[green]{text}[/]");
    public static void Warn(string text) => Err.MarkupLineInterpolated($"[yellow]{text}[/]");
    public static void Error(string text) => Err.MarkupLineInterpolated($"[red bold]error:[/] {text}");

    public static void Box(string message)
    {
        var panel = new Panel(new Text(message))
        {
            Header = new PanelHeader("commit message"),
            Border = BoxBorder.Rounded,
            Padding = new Padding(1, 0, 1, 0),
        };
        Err.Write(panel);
    }

    /// <summary>Two-column report on stdout. Text() renders literally: values may contain '[', which is markup otherwise.</summary>
    public static void Table(string left, string right, IEnumerable<(string Label, string Value)> rows)
    {
        var table = new Table().Border(TableBorder.Rounded).AddColumn(left).AddColumn(right);
        foreach (var (label, value) in rows) table.AddRow(new Text(label), new Text(value));
        Out.Write(table);
    }

    /// <summary>Shows a spinner on stderr while the work runs.</summary>
    public static Task<T> SpinAsync<T>(string label, Func<Task<T>> work) =>
        Err.Status().Spinner(Spinner.Known.Dots).StartAsync(label, _ => work());

    /// <summary>Waits for one of the given keys (case-insensitive). Enter selects <paramref name="onEnter"/>, Esc selects <paramref name="onEscape"/>.</summary>
    public static async Task<char> ChooseAsync(string prompt, string keys, char onEnter, char onEscape, CancellationToken ct)
    {
        // Text() does not parse markup, so the [A]ccept brackets are printed literally.
        Err.Write(new Text(prompt + " ", new Style(decoration: Decoration.Bold)));

        while (true)
        {
            while (!Console.KeyAvailable)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Delay(40, ct);
            }

            var key = Console.ReadKey(intercept: true);
            var choice = key.Key switch
            {
                ConsoleKey.Enter => onEnter,
                ConsoleKey.Escape => onEscape,
                _ => char.ToLowerInvariant(key.KeyChar),
            };
            if (keys.Contains(choice))
            {
                Err.WriteLine(choice.ToString());
                return choice;
            }
        }
    }
}
