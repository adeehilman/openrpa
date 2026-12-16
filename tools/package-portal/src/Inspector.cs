using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace PackagePortal;

/// <summary>Public surface of an activity package DLL, read from metadata (the DLL is never loaded).</summary>
public class ApiSurface
{
    /// <summary>Public classes that are workflow activities (full type name).</summary>
    public List<string> Activities { get; set; } = new();
    /// <summary>"Namespace.Type.Property : PropertyType" for every public property of every public type.</summary>
    public List<string> Members { get; set; } = new();
    public List<string> PublicTypes { get; set; } = new();
}

public static class Inspector
{
    private static readonly HashSet<string> ActivityBases = new()
    {
        "System.Activities.Activity", "System.Activities.Activity`1",
        "System.Activities.CodeActivity", "System.Activities.CodeActivity`1",
        "System.Activities.NativeActivity", "System.Activities.NativeActivity`1",
        "System.Activities.AsyncCodeActivity", "System.Activities.AsyncCodeActivity`1",
        "OpenRPA.UIKit.UIKitTargetActivity",
        "OpenRPA.Interfaces.AsyncTaskCodeActivity", "OpenRPA.Interfaces.AsyncTaskCodeActivity`1",
        "OpenRPA.Interfaces.BreakableLoop",
    };

    public static ApiSurface Read(string dllPath)
    {
        using var stream = File.OpenRead(dllPath);
        using var pe = new PEReader(stream);
        var md = pe.GetMetadataReader();
        var provider = new TypeNameProvider(md);
        var surface = new ApiSurface();
        var baseOf = new Dictionary<string, string>();
        var publicTypes = new List<(string name, TypeDefinition def)>();

        foreach (var handle in md.TypeDefinitions)
        {
            var def = md.GetTypeDefinition(handle);
            var name = FullName(md, def);
            var baseName = def.BaseType.IsNil ? null : provider.NameOf(def.BaseType);
            if (baseName != null) baseOf[name] = baseName;
            var visibility = def.Attributes & TypeAttributes.VisibilityMask;
            if (visibility == TypeAttributes.Public) publicTypes.Add((name, def));
        }

        foreach (var (name, def) in publicTypes)
        {
            surface.PublicTypes.Add(name);
            bool isAbstract = (def.Attributes & TypeAttributes.Abstract) != 0;
            bool isClass = (def.Attributes & TypeAttributes.Interface) == 0;
            if (isClass && !isAbstract && IsActivity(name, baseOf)) surface.Activities.Add(name);
            foreach (var ph in def.GetProperties())
            {
                var prop = md.GetPropertyDefinition(ph);
                var accessors = prop.GetAccessors();
                var getter = accessors.Getter.IsNil ? (MethodDefinition?)null : md.GetMethodDefinition(accessors.Getter);
                if (getter == null || (getter.Value.Attributes & MethodAttributes.MemberAccessMask) != MethodAttributes.Public) continue;
                var sig = prop.DecodeSignature(provider, null);
                surface.Members.Add(name + "." + md.GetString(prop.Name) + " : " + sig.ReturnType);
            }
        }
        surface.Activities.Sort();
        surface.Members.Sort();
        surface.PublicTypes.Sort();
        return surface;
    }

    private static bool IsActivity(string name, Dictionary<string, string> baseOf)
    {
        var current = name;
        for (int i = 0; i < 20 && current != null; i++)
        {
            if (!baseOf.TryGetValue(current, out var b)) return false;
            var generic = b.Contains('<') ? b.Substring(0, b.IndexOf('<')) : b;
            if (ActivityBases.Contains(b) || ActivityBases.Contains(generic)) return true;
            current = generic;
        }
        return false;
    }

    public static string FullName(MetadataReader md, TypeDefinition def)
    {
        var name = md.GetString(def.Name);
        if (!def.GetDeclaringType().IsNil)
            return FullName(md, md.GetTypeDefinition(def.GetDeclaringType())) + "+" + name;
        var ns = md.GetString(def.Namespace);
        return string.IsNullOrEmpty(ns) ? name : ns + "." + name;
    }

    /// <summary>What the new version removed or changed compared with the previous one (breaks old workflows).</summary>
    public static List<string> Breaking(ApiSurface previous, ApiSurface current)
    {
        var result = new List<string>();
        foreach (var t in previous.PublicTypes.Except(current.PublicTypes)) result.Add("Class dihapus atau diganti nama: " + t);
        var currentMembers = new HashSet<string>(current.Members);
        var currentNames = current.Members.Select(m => m.Split(" : ")[0]).ToHashSet();
        foreach (var m in previous.Members.Where(m => !currentMembers.Contains(m)))
        {
            var memberName = m.Split(" : ")[0];
            if (!previous.PublicTypes.Contains(memberName.Substring(0, memberName.LastIndexOf('.'))) ||
                !current.PublicTypes.Contains(memberName.Substring(0, memberName.LastIndexOf('.')))) continue;
            result.Add(currentNames.Contains(memberName) ? "Tipe properti berubah: " + m : "Properti dihapus atau diganti nama: " + m);
        }
        return result;
    }

    private sealed class TypeNameProvider : ISignatureTypeProvider<string, object>
    {
        private readonly MetadataReader _md;
        public TypeNameProvider(MetadataReader md) { _md = md; }

        public string NameOf(EntityHandle handle)
        {
            switch (handle.Kind)
            {
                case HandleKind.TypeDefinition: return GetTypeFromDefinition(_md, (TypeDefinitionHandle)handle, 0);
                case HandleKind.TypeReference: return GetTypeFromReference(_md, (TypeReferenceHandle)handle, 0);
                case HandleKind.TypeSpecification:
                    return _md.GetTypeSpecification((TypeSpecificationHandle)handle).DecodeSignature(this, null);
                default: return "?";
            }
        }

        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => "System." + typeCode switch
        {
            PrimitiveTypeCode.Boolean => "Boolean", PrimitiveTypeCode.Byte => "Byte", PrimitiveTypeCode.SByte => "SByte",
            PrimitiveTypeCode.Char => "Char", PrimitiveTypeCode.Int16 => "Int16", PrimitiveTypeCode.UInt16 => "UInt16",
            PrimitiveTypeCode.Int32 => "Int32", PrimitiveTypeCode.UInt32 => "UInt32", PrimitiveTypeCode.Int64 => "Int64",
            PrimitiveTypeCode.UInt64 => "UInt64", PrimitiveTypeCode.Single => "Single", PrimitiveTypeCode.Double => "Double",
            PrimitiveTypeCode.String => "String", PrimitiveTypeCode.Object => "Object", PrimitiveTypeCode.Void => "Void",
            PrimitiveTypeCode.IntPtr => "IntPtr", PrimitiveTypeCode.UIntPtr => "UIntPtr", PrimitiveTypeCode.TypedReference => "TypedReference",
            _ => typeCode.ToString(),
        };
        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => FullName(reader, reader.GetTypeDefinition(handle));
        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
        {
            var r = reader.GetTypeReference(handle);
            var name = reader.GetString(r.Name);
            if (r.ResolutionScope.Kind == HandleKind.TypeReference)
                return GetTypeFromReference(reader, (TypeReferenceHandle)r.ResolutionScope, rawTypeKind) + "+" + name;
            var ns = reader.GetString(r.Namespace);
            return string.IsNullOrEmpty(ns) ? name : ns + "." + name;
        }
        public string GetTypeFromSpecification(MetadataReader reader, object genericContext, TypeSpecificationHandle handle, byte rawTypeKind)
            => reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
        public string GetSZArrayType(string elementType) => elementType + "[]";
        public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[" + new string(',', shape.Rank - 1) + "]";
        public string GetByReferenceType(string elementType) => elementType + "&";
        public string GetPointerType(string elementType) => elementType + "*";
        public string GetPinnedType(string elementType) => elementType;
        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => genericType + "<" + string.Join(",", typeArguments) + ">";
        public string GetGenericTypeParameter(object genericContext, int index) => "!" + index;
        public string GetGenericMethodParameter(object genericContext, int index) => "!!" + index;
        public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr";
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
    }
}
