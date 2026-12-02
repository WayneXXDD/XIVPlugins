using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;

if (args.Length != 1) throw new ArgumentException("Expected plugin DLL.");
var bytes = File.ReadAllBytes(args[0]);
foreach (var encoding in new[] { Encoding.UTF8, Encoding.Unicode })
{
    var text = encoding.GetString(bytes);
    if (text.Contains("@gmail.com", StringComparison.OrdinalIgnoreCase) ||
        text.Contains(@"C:\Users\", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("/home/runner/work/", StringComparison.OrdinalIgnoreCase))
        throw new InvalidDataException("Private contact or machine path found in plugin binary.");
}
using var pe = new PEReader(new MemoryStream(bytes));
var reader = pe.GetMetadataReader();
var assembly = reader.GetAssemblyDefinition();
if (reader.GetString(assembly.Name) != "PortraitFixer" || assembly.Version != new Version(1, 0, 1, 8))
    throw new InvalidDataException("Plugin assembly identity or version changed.");
var dalamud = reader.AssemblyReferences.Select(reader.GetAssemblyReference)
    .Single(reference => reader.GetString(reference.Name) == "Dalamud");
if (dalamud.Version.Major != 15) throw new InvalidDataException("Expected Dalamud API 15.");
var provider = new TypeNames();
var expectedParams = new[] { "FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule*", "System.Int32" };
CheckMethod("RaptureGearsetDelegate", "Invoke");
CheckMethod("Plugin", "OnUpdateGearset");
if (pe.ReadDebugDirectory().Any(entry => entry.Type != DebugDirectoryEntryType.Reproducible)) throw new InvalidDataException("Debug metadata must not be packaged.");
Console.WriteLine("Verified PortraitFixer 1.0.1.8, API 15, int(RaptureGearsetModule*, int), and binary privacy checks.");

void CheckMethod(string typeName, string methodName)
{
    var type = reader.TypeDefinitions.Select(reader.GetTypeDefinition)
        .Single(definition => reader.GetString(definition.Name) == typeName);
    var method = type.GetMethods().Select(reader.GetMethodDefinition)
        .Single(definition => reader.GetString(definition.Name) == methodName);
    var signature = method.DecodeSignature(provider, (object?)null);
    if (signature.ReturnType != "System.Int32" || !signature.ParameterTypes.SequenceEqual(expectedParams))
        throw new InvalidDataException("Gearset hook signature does not match the current native function.");
}

sealed class TypeNames : ISignatureTypeProvider<string, object?>
{
    public string GetArrayType(string element, ArrayShape shape) => element + "[]";
    public string GetByReferenceType(string element) => element + "&";
    public string GetFunctionPointerType(MethodSignature<string> signature) => "function*";
    public string GetGenericInstantiation(string type, ImmutableArray<string> arguments) => type + "<" + string.Join(",", arguments) + ">";
    public string GetGenericMethodParameter(object? context, int index) => "!!" + index;
    public string GetGenericTypeParameter(object? context, int index) => "!" + index;
    public string GetModifiedType(string modifier, string type, bool required) => type;
    public string GetPinnedType(string element) => element;
    public string GetPointerType(string element) => element + "*";
    public string GetPrimitiveType(PrimitiveTypeCode code) => code switch {
        PrimitiveTypeCode.Int32 => "System.Int32", PrimitiveTypeCode.Void => "System.Void", _ => code.ToString()
    };
    public string GetSZArrayType(string element) => element + "[]";
    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte kind) {
        var type = reader.GetTypeDefinition(handle);
        return reader.GetString(type.Namespace) + "." + reader.GetString(type.Name);
    }
    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte kind) {
        var type = reader.GetTypeReference(handle);
        return reader.GetString(type.Namespace) + "." + reader.GetString(type.Name);
    }
    public string GetTypeFromSpecification(MetadataReader reader, object? context, TypeSpecificationHandle handle, byte kind)
        => reader.GetTypeSpecification(handle).DecodeSignature(this, context);
}
