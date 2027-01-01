using System.Reflection;

namespace QuantForge.Application;

internal static class HostAssembly
{
    private static readonly Assembly _entry = Assembly.GetEntryAssembly()
        ?? throw new InvalidOperationException("Impossible d'identifier le programme hôte.");

    public static string Role => _entry.GetName().Name == "QuantForge.Console" ? "consoleAssembly" : "hostAssembly";
    public static string Path => _entry.Location;
}
