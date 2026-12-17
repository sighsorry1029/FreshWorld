# Embedded ServerSync

FreshWorld embeds the pinned ServerSync library with ILRepack 2.0.44.1 and internalizes it.

- Upstream: https://github.com/blaxxun-boop/ServerSync/tree/c57c2aa54e07cdcc7630d6068699ea781622323e
- Common build `valheim-1.0.32-r2` uses original Valheim 1.0.32 assemblies.
- DLL SHA-256 `b4228ff5275b02fb5ef3e939fb798b10e4178f84c565cee6dc0373731a653f72`
- Assembly version `1.0.0.0` and file version `1.0.0.2`.
- License: MIT-0; see `../../third_party/ServerSync.LICENSE.txt`.
- The fixed DLL is unchanged. FreshWorld's scoped integration is in `Configuration/ConfigSynchronization.cs`.

This build preserves login message ordering and avoids leaking temporary PlayFab queues. FreshWorld checks the V2 login buffer and the PlayFab wrapper before removing its guards.

`ILRepack.targets` always reads the compiler's intermediate DLL and this pinned input. It finishes before Debug installation or Release packaging. No build downloads or replaces ServerSync from a global latest path.
