using Mono.Cecil;
using System.Text.RegularExpressions;

using var module = ModuleDefinition.ReadModule(args[0]);
var pattern = args.Length > 1 ? args[1] : ".";
foreach (var type in module.Types.SelectMany(Flatten).Where(t => Regex.IsMatch(t.FullName, pattern, RegexOptions.IgnoreCase)))
{
    Console.WriteLine($"TYPE {type.FullName} : {type.BaseType}");
    foreach (var field in type.Fields.Where(f => args.Length <= 2 && !f.Name.StartsWith("Native")))
        Console.WriteLine($"  FIELD {field.FieldType} {field.Name}{(field.HasConstant ? " = " + field.Constant : "")}");
    foreach (var prop in type.Properties.Where(_ => args.Length <= 2))
        Console.WriteLine($"  PROP {prop.PropertyType} {prop.Name}");
    foreach (var method in type.Methods.Where(m => args.Length > 2 ? Regex.IsMatch(m.Name, args[2]) : !m.IsGetter && !m.IsSetter))
    {
        var address = method.CustomAttributes.FirstOrDefault(a => a.AttributeType.Name == "AddressAttribute");
        var attrs = address == null ? "" : string.Join(" ", address.Fields.Select(f => $"{f.Name}={f.Argument.Value}"));
        Console.WriteLine($"  METHOD {method.ReturnType} {method.Name}({string.Join(", ", method.Parameters.Select(p => $"{p.ParameterType} {p.Name}"))}) {attrs}");
        if (args.Length > 2 && Regex.IsMatch(method.Name, args[2]) && method.HasBody)
            foreach (var instruction in method.Body.Instructions) Console.WriteLine($"    {instruction}");
    }
}

static IEnumerable<TypeDefinition> Flatten(TypeDefinition type)
{
    yield return type;
    foreach (var nested in type.NestedTypes.SelectMany(Flatten)) yield return nested;
}
