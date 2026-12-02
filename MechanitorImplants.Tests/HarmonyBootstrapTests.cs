using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Xunit;

namespace MechanitorImplants.Tests
{
  public class HarmonyBootstrapTests
  {
    [Fact]
    public void HarmonyBootstrap_DoesNotUseStaticConstructorOnStartup()
    {
      // StaticConstructorOnStartup runs after
      // DefGenerator.GenerateImpliedDefs_PreResolve, which would cause
      // RecipeDefGenerator.ImpliedRecipeDefs to miss our postfix.
      WithModMetadata((peReader, reader) =>
      {
        TypeDefinition bootstrapType = FindType(reader, "HarmonyBootstrap");

        bool hasStaticConstructorOnStartup = false;
        foreach (CustomAttributeHandle attrHandle
          in bootstrapType.GetCustomAttributes())
        {
          CustomAttribute attr = reader.GetCustomAttribute(attrHandle);
          if (attr.Constructor.Kind != HandleKind.MemberReference)
          {
            continue;
          }
          MemberReference ctorRef = reader.GetMemberReference(
            (MemberReferenceHandle)attr.Constructor);
          if (ctorRef.Parent.Kind != HandleKind.TypeReference)
          {
            continue;
          }
          TypeReference attrType = reader.GetTypeReference(
            (TypeReferenceHandle)ctorRef.Parent);
          if (reader.GetString(attrType.Name) == "StaticConstructorOnStartup")
          {
            hasStaticConstructorOnStartup = true;
          }
        }

        Assert.False(hasStaticConstructorOnStartup);
      });
    }

    [Fact]
    public void MechanitorImplantsMod_CallsEnsurePatchedInConstructor()
    {
      WithModMetadata((peReader, reader) =>
      {
        TypeDefinition modType = FindType(reader, "MechanitorImplantsMod");
        MethodDefinition ctor = modType.GetMethods()
          .Select(reader.GetMethodDefinition)
          .First(m => reader.GetString(m.Name) == ".ctor");

        MethodBodyBlock body =
          peReader.GetMethodBody(ctor.RelativeVirtualAddress);
        byte[]? il = body.GetILBytes();
        Assert.NotNull(il);

        TypeDefinition bootstrapType = FindType(reader, "HarmonyBootstrap");
        MethodDefinitionHandle ensurePatchedHandle = bootstrapType
          .GetMethods()
          .First(h =>
            reader.GetString(reader.GetMethodDefinition(h).Name)
              == "EnsurePatched");

        int ensurePatchedToken = MetadataTokens.GetToken(ensurePatchedHandle);

        bool callsEnsurePatched = false;
        for (int i = 0; i <= il!.Length - 5; i++)
        {
          if (il[i] == 0x28
            && BitConverter.ToInt32(il, i + 1) == ensurePatchedToken)
          {
            callsEnsurePatched = true;
            break;
          }
        }

        Assert.True(callsEnsurePatched);
      });
    }

    [Fact]
    public void HarmonyBootstrap_DoesNotUseAccessToolsMethodReflection()
    {
      WithModMetadata((_, reader) =>
      {
        bool referencesAccessToolsMethod = reader.MemberReferences
          .Select(reader.GetMemberReference)
          .Where(mr => mr.Parent.Kind == HandleKind.TypeReference)
          .Any(mr =>
          {
            TypeReference parent =
              reader.GetTypeReference((TypeReferenceHandle)mr.Parent);
            return reader.GetString(parent.Name) == "AccessTools"
              && reader.GetString(mr.Name) == "Method";
          });

        Assert.False(referencesAccessToolsMethod);
      });
    }

    [Fact]
    public void MechtechSurgeryExtension_AllInstanceFieldsAreInitOnly()
    {
      WithModMetadata((_, reader) =>
      {
        TypeDefinition extType = FindType(reader, "MechtechSurgeryExtension");
        List<FieldDefinition> instanceFields = extType.GetFields()
          .Select(reader.GetFieldDefinition)
          .Where(f => !f.Attributes.HasFlag(FieldAttributes.Static))
          .ToList();

        Assert.NotEmpty(instanceFields);
        Assert.All(
          instanceFields,
          field => Assert.True(
            field.Attributes.HasFlag(FieldAttributes.InitOnly),
            $"Field '{reader.GetString(field.Name)}' must be readonly."));
      });
    }

    [Fact]
    public void MechtechRecipeGenerator_DoesNotUseCategoryFieldReflection()
    {
      WithModMetadata((_, reader) =>
      {
        TypeDefinition genType = FindType(reader, "MechtechRecipeGenerator");
        bool hasCategoryRefField = genType.GetFields()
          .Select(reader.GetFieldDefinition)
          .Any(f => reader.GetString(f.Name).Contains(
            "FilterCategories",
            StringComparison.Ordinal));

        Assert.False(hasCategoryRefField);
      });
    }

    private static void WithModMetadata(
      Action<PEReader, MetadataReader> inspect)
    {
      string assemblyPath = typeof(MechtechImplantRules).Assembly.Location;
      using FileStream stream = File.OpenRead(assemblyPath);
      using PEReader peReader = new(stream);
      MetadataReader reader = peReader.GetMetadataReader();
      inspect(peReader, reader);
    }

    private static TypeDefinition FindType(
      MetadataReader reader,
      string typeName)
    {
      TypeDefinition found = reader.TypeDefinitions
        .Select(reader.GetTypeDefinition)
        .FirstOrDefault(td =>
          reader.GetString(td.Namespace) == "MechanitorImplants"
          && reader.GetString(td.Name) == typeName);

      Assert.False(found.Equals(default(TypeDefinition)));
      return found;
    }
  }
}
