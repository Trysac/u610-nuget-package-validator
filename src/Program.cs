namespace Trysac.NugetPackageValidator;

/// <summary>Entry point for the CLI build configuration.</summary>
public static class Program
{
    /// <summary>Main entry point.</summary>
    public static int Main(string[] args) => Cli.Run(args, Console.Out, Console.Error);
}
