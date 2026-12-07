using Mono.Cecil;

var resolver = new DefaultAssemblyResolver();
foreach (var directory in args.Skip(1)) resolver.AddSearchDirectory(Path.GetFullPath(directory));
using var module = ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = resolver });
var seen = new HashSet<string>();
var issues = new HashSet<string>();
var edition = module.GetType("BigWalk.Shared.ReleaseInfo").Fields.Single(f => f.Name == "Edition").Constant as string;
if (edition == "laser")
{
    var excluded = new HashSet<string> { "Movement", "TuningOverride", "NightVision", "MapIcons", "MapMath", "WorldMapView", "WorldMarkers", "MinimapCamera", "MarkerCatalog" };
    foreach (var type in module.Types.SelectMany(Flatten))
        if (excluded.Contains(type.Name)) issues.Add($"NON-LASER FEATURE: {type.FullName}");
    foreach (var type in module.GetTypeReferences())
        if (type.FullName is "PlayerTunings" or "UnityEngine.Light" or "UnityEngine.Rendering.Universal.ColorAdjustments" or "UnityEngine.RenderTexture")
            issues.Add($"NON-LASER REFERENCE: {type.FullName}");
    if (module.Resources.Count != 0) issues.Add("Laser-only assembly contains unexpected embedded resources.");
}
foreach (var type in module.Types.SelectMany(Flatten))
    foreach (var method in type.Methods.Where(m => m.HasBody)) Check(method, method.FullName, 0);
foreach (var issue in issues) Console.WriteLine(issue);
Console.WriteLine($"Audited {seen.Count} methods; {issues.Count} stripped, missing or unsafe Unity calls.");
if (issues.Count == 0) Console.WriteLine($"PASS: {edition} edition compatibility and feature isolation.");
return issues.Count == 0 ? 0 : 1;

void Check(MethodDefinition method, string path, int depth)
{
    if (!seen.Add(method.FullName) || !method.HasBody || depth > 16) return;
    if (method.Body.Instructions.Any(i => i.Operand is string s && s == "Method unstripping failed"))
        issues.Add($"STRIPPED: {path}");
    foreach (var instruction in method.Body.Instructions)
    {
        if (instruction.Operand is not MethodReference called || !called.DeclaringType.FullName.StartsWith("UnityEngine.")) continue;
        // Stripped generic Marshal<T> instantiations are not safe to invoke in this
        // IL2CPP player even when the regenerated managed wrapper has a body.
        if (called is GenericInstanceMethod && called.DeclaringType.FullName == "UnityEngine.Object/MarshalledUnityObject")
            issues.Add($"UNSAFE MARSHAL: {path} -> {called.FullName}");
        try
        {
            var resolved = called.Resolve();
            if (resolved == null) issues.Add($"MISSING: {path} -> {called.FullName}");
            else Check(resolved, path + " -> " + called.FullName, depth + 1);
        }
        catch (AssemblyResolutionException) { }
    }
}

static IEnumerable<TypeDefinition> Flatten(TypeDefinition type)
{
    yield return type;
    foreach (var nested in type.NestedTypes.SelectMany(Flatten)) yield return nested;
}
