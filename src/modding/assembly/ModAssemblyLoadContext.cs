using System.Reflection;
using System.Runtime.Loader;

namespace Terraria3D.modding.assembly;

/// <summary>
/// Isolated AssemblyLoadContext for a single mod. Each mod gets its own
/// context so that assemblies can be loaded and unloaded independently.
/// Uses <c>isCollectible: true</c> for clean garbage collection after unload.
/// </summary>
public class ModAssemblyLoadContext : AssemblyLoadContext
{
    private readonly AssemblyDependencyResolver _resolver;
    private readonly string _modDir;

    public ModAssemblyLoadContext(string modDir)
        : base(isCollectible: true)
    {
        _modDir = modDir;
        _resolver = new AssemblyDependencyResolver(modDir);
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        // 1. Try the mod's local dependency resolver
        string? path = _resolver.ResolveAssemblyToPath(assemblyName);
        if (path != null)
            return LoadFromAssemblyPath(path);

        // 2. Check a shared Libraries/ directory for library mods
        string sharedPath = System.IO.Path.Combine(
            _modDir, "..", "Libraries", assemblyName.Name + ".dll");
        if (System.IO.File.Exists(sharedPath))
            return LoadFromAssemblyPath(sharedPath);

        // 3. Fall back to the default context (Godot assemblies, game assembly)
        return Default.LoadFromAssemblyName(assemblyName);
    }

    protected override nint LoadUnmanagedDll(string unmanagedDllName)
    {
        string path = System.IO.Path.Combine(_modDir, unmanagedDllName);
        return System.IO.File.Exists(path)
            ? LoadUnmanagedDllFromPath(path)
            : nint.Zero;
    }
}
