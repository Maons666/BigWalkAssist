# Third-party components

This installation package includes the unmodified official BepInEx Unity IL2CPP Windows x64 build be.785, with its bundled runtime and libraries. BigWalk.Assist links dynamically to those libraries. No modification or debugging restriction is imposed on replacement interface-compatible libraries.

- **BepInEx** — Copyright BepInEx Team. LGPL-2.1-or-later. License: `licenses/BepInEx-LGPL-2.1.txt`. Corresponding source: https://github.com/BepInEx/BepInEx/tree/6abdba47eeebe08552282e7a58ef0f4a9ab60b62
- **Il2CppInterop** — BepInEx contributors. LGPL-3.0. License and accompanying GPL text: `licenses/Il2CppInterop-LGPL-3.0.txt`. Source: https://github.com/BepInEx/Il2CppInterop
- **.NET runtime** — Copyright .NET Foundation and contributors, Microsoft Corporation. MIT and third-party notices. Source and notices: https://github.com/dotnet/runtime/tree/v6.0.7
- **Unity Doorstop** — https://github.com/NeighTools/UnityDoorstop
- **Harmony / HarmonyX** — https://github.com/BepInEx/HarmonyX
- **MonoMod** — https://github.com/MonoMod/MonoMod
- **Mono.Cecil** — https://github.com/jbevain/cecil
- **Cpp2IL / LibCpp2IL** — https://github.com/SamboyCoding/Cpp2IL
- **AsmResolver** — https://github.com/Washi1337/AsmResolver
- **Iced** — https://github.com/icedland/iced
- **Dobby** — https://github.com/jmpews/Dobby

The Unity base-library archive is fetched from BepInEx's public Unity library service and used to generate local interop references. The package does not include Big Walk's GameAssembly.dll, metadata, assets, saves, or generated game assemblies. The BigWalk.Assist source and build scripts are available at https://github.com/Maons666/BigWalkAssist.
