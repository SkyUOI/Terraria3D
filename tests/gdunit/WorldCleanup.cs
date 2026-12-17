using System;
using Godot;

// Test-only barrier between disposable worlds. The native scene must already
// be gone before collecting the managed wrappers for its RefCounted objects.
public partial class WorldCleanup : RefCounted
{
    public void Drain()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }
}
