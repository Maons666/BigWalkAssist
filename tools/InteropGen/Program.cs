using AsmResolver.DotNet;
using Il2CppInterop.Generator;
using Il2CppInterop.Generator.Runners;
using Il2CppInterop.Common;
using Microsoft.Extensions.Logging;

var options = new GeneratorOptions
{
    Source = Directory.GetFiles(args[0], "*.dll").Select(AssemblyDefinition.FromFile).ToList(),
    OutputDir = Path.GetFullPath(args[1]),
    UnityBaseLibsDir = Path.GetFullPath(args[2]),
    GameAssemblyPath = Path.GetFullPath(args[3]),
    Parallel = false
};
Directory.CreateDirectory(options.OutputDir);
Il2CppInteropGenerator.Create(options).AddLogger(new ConsoleLog()).AddInteropAssemblyGenerator().Run();

sealed class ConsoleLog : ILogger
{
    public IDisposable BeginScope<TState>(TState state) => null;
    public bool IsEnabled(LogLevel level) => level >= LogLevel.Information;
    public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception error, Func<TState, Exception, string> format)
    {
        if (IsEnabled(level)) Console.WriteLine($"[{level}] {format(state, error)} {error}");
    }
}
