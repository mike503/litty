using System.Reflection;

namespace Litty.App;

public static class AppVersion
{
    public static string SemVer { get; } =
        typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion
            ?.Split('+')[0]
        ?? typeof(AppVersion).Assembly.GetName().Version?.ToString(3)
        ?? "0.0.0";

    public static string ProductTitle => $"litty {SemVer}";
}
