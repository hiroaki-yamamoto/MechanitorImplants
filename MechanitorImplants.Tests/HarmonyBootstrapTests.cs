using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace MechanitorImplants.Tests
{
  public class HarmonyBootstrapTests
  {
    [Fact]
    public void HarmonyBootstrap_DoesNotUseStaticConstructorOnStartup()
    {
      // StaticConstructorOnStartup runs after DefGenerator.GenerateImpliedDefs_PreResolve,
      // which would cause RecipeDefGenerator.ImpliedRecipeDefs to miss our postfix.
      string assemblyPath = typeof(MechtechImplantRules).Assembly.Location;
      using FileStream stream = File.OpenRead(assemblyPath);
      using PEReader peReader = new PEReader(stream);
      MetadataReader reader = peReader.GetMetadataReader();

      TypeDefinition bootstrapType = reader.TypeDefinitions
        .Select(reader.GetTypeDefinition)
        .FirstOrDefault(td =>
          reader.GetString(td.Namespace) == "MechanitorImplants"
          && reader.GetString(td.Name) == "HarmonyBootstrap");

      Assert.False(bootstrapType.Equals(default(TypeDefinition)));

      bool hasStaticConstructorOnStartup = false;
      foreach (CustomAttributeHandle attrHandle in bootstrapType.GetCustomAttributes())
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
    }

    [Fact]
    public void MechanitorImplantsMod_CallsEnsurePatchedInConstructor()
    {
      string assemblyPath = typeof(MechtechImplantRules).Assembly.Location;
      using FileStream stream = File.OpenRead(assemblyPath);
      using PEReader peReader = new PEReader(stream);
      MetadataReader reader = peReader.GetMetadataReader();

      TypeDefinition modType = reader.TypeDefinitions
        .Select(reader.GetTypeDefinition)
        .FirstOrDefault(td =>
          reader.GetString(td.Namespace) == "MechanitorImplants"
          && reader.GetString(td.Name) == "MechanitorImplantsMod");

      Assert.False(modType.Equals(default(TypeDefinition)));

      MethodDefinition ctor = modType.GetMethods()
        .Select(reader.GetMethodDefinition)
        .First(m => reader.GetString(m.Name) == ".ctor");

      MethodBodyBlock body = peReader.GetMethodBody(ctor.RelativeVirtualAddress);
      byte[]? il = body.GetILBytes();
      Assert.NotNull(il);

      // Verify the constructor IL contains a call (opcode 0x28) to EnsurePatched.
      MethodDefinition ensurePatched = reader.TypeDefinitions
        .Select(reader.GetTypeDefinition)
        .First(td =>
          reader.GetString(td.Namespace) == "MechanitorImplants"
          && reader.GetString(td.Name) == "HarmonyBootstrap")
        .GetMethods()
        .Select(reader.GetMethodDefinition)
        .First(m => reader.GetString(m.Name) == "EnsurePatched");

      int ensurePatchedToken =
        System.Reflection.Metadata.Ecma335.MetadataTokens.GetToken(
          reader.MethodDefinitions.First(
            h => reader.GetMethodDefinition(h).Equals(ensurePatched)));

      bool callsEnsurePatched = false;
      for (int i = 0; i <= il!.Length - 5; i++)
      {
        if (il[i] == 0x28 && BitConverter.ToInt32(il, i + 1) == ensurePatchedToken)
        {
          callsEnsurePatched = true;
          break;
        }
      }

      Assert.True(callsEnsurePatched);
    }
  }
}
