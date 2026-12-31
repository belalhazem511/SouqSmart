using SouqSmart.Infrastructure.AdminBootstrap;

namespace Souq.AdminBootstrap;

public static class Program
{
    public static Task<int> Main(string[] args) =>
        AdminBootstrapCli.RunAsync(
            args,
            new SystemAdminBootstrapConsole(),
            Environment.GetEnvironmentVariable,
            name => Environment.SetEnvironmentVariable(name, null));
}
