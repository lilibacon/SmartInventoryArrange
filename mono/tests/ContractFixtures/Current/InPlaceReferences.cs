using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

internal static class InPlaceReferences
{
    [ModuleInitializer]
    internal static void Register()
    {
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            if (name.Name is not ("0Harmony" or "Newtonsoft.Json")) return null;
            var game = Environment.GetEnvironmentVariable("PROBABLY_STOLEN_MONO_DIR")
                ?? throw new InvalidOperationException("Missing game directory");
            return context.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(
                game, "Probably Stolen_Data", "Managed", name.Name + ".dll")));
        };
    }
}
