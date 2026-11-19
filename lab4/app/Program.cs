using AiCommit;
using Spectre.Console.Cli;

var app = new CommandApp<CommitCommand>();
app.Configure(c => c.SetApplicationName("aicommit"));
return await app.RunAsync(args);