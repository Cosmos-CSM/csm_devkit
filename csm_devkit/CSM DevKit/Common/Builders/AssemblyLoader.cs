using System.Reflection;
using System.Runtime.Loader;

using CSharp_Database_Extension.Abstractions.Bases;

using CSharp_Extension.Common.Utils.Abstractions.Interfaces;

namespace CSM_DevKit.Common.Builders;

public sealed class AssemblyLoader : AssemblyLoadContext {
    private readonly AssemblyDependencyResolver _resolver;

    private static readonly HashSet<string> SharedAssemblyNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            typeof(DatabaseDesignerBase<>).Assembly.GetName().Name!,
            typeof(IConsoleUtils).Assembly.GetName().Name!
        };

    public AssemblyLoader(string assemblyPath)
        : base(
            $"CSM:{Path.GetFileNameWithoutExtension(assemblyPath)}",
            isCollectible: false) {
        _resolver = new AssemblyDependencyResolver(
            Path.GetFullPath(assemblyPath)
        );
    }

    protected override Assembly? Load(AssemblyName assemblyName) {
        if (assemblyName.Name is not null &&
            SharedAssemblyNames.Contains(assemblyName.Name)) {
            Assembly? sharedAssembly =
                AssemblyLoadContext.Default.Assemblies.FirstOrDefault(
                    assembly =>
                        string.Equals(
                            assembly.GetName().Name,
                            assemblyName.Name,
                            StringComparison.OrdinalIgnoreCase
                        )
                );

            return sharedAssembly
                ?? throw new FileNotFoundException(
                    $"Shared assembly '{assemblyName.Name}' is not loaded " +
                    "in AssemblyLoadContext.Default."
                );
        }

        string? assemblyPath =
            _resolver.ResolveAssemblyToPath(assemblyName);

        return assemblyPath is null
            ? null
            : LoadFromAssemblyPath(assemblyPath);
    }

    protected override nint LoadUnmanagedDll(string unmanagedDllName) {
        string? unmanagedPath =
            _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);

        return unmanagedPath is null
            ? nint.Zero
            : LoadUnmanagedDllFromPath(unmanagedPath);
    }
}