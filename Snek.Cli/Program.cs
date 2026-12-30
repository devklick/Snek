using System.Diagnostics.CodeAnalysis;
using Snek.Cli.Args;
using Snek.Core;

namespace Snek.Cli;

class Program
{
    async static Task Main(string[] args)
    {
        var cliArgs = new CliArgs(args);

        HandleArgs(cliArgs);

        var console = new CliConsole();
        try
        {
            await new Game(cliArgs.GameSettings, console).Play();
        }
        finally
        {
            // Leave the terminal how we found it
            Console.ResetColor();
            Console.Clear();
            Console.CursorVisible = true;
        }
    }

    private static void HandleArgs(CliArgs cliArgs)
    {
        if (cliArgs.RequiresHelp)
        {
            HandleHelp(cliArgs);
        }
        if (cliArgs.HasError)
        {
            HandleError(cliArgs);
        }
    }

    [DoesNotReturn]
    private static void HandleHelp(CliArgs cliArgs)
    {
        Console.WriteLine(cliArgs.HelpInfo.ToString());
        Environment.Exit(0);
    }

    [DoesNotReturn]
    private static void HandleError(CliArgs cliArgs)
    {
        Console.WriteLine(string.Join(Environment.NewLine, cliArgs.Errors));
        Console.WriteLine(Environment.NewLine);
        Console.WriteLine(cliArgs.HelpInfo.ToString());
        Environment.Exit(1);
    }
}