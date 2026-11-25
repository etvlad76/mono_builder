using Engine.Runtime.Diagnostics;

namespace Engine.Runtime;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Any(arg => string.Equals(arg, "--selftest", StringComparison.OrdinalIgnoreCase)))
        {
            return SelfTest.Run();
        }

        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--dump-skins", StringComparison.OrdinalIgnoreCase))
            {
                EngineGame.DumpSkinsDirectory = args[i + 1];
            }
        }

        using var game = new EngineGame();
        game.Run();
        return 0;
    }
}
