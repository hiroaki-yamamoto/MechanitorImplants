using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MechanitorImplants
{
  /// <summary>
  /// Applies Harmony patches during mod initialization so mechanitor surgery
  /// recipes are generated alongside vanilla implied recipes before
  /// <see cref="DefGenerator.GenerateImpliedDefs_PreResolve"/> executes.
  /// </summary>
  public static class HarmonyBootstrap
  {
    private const string HarmonyId = "hyamamoto.MechanitorImplants";

    private static readonly Lock PatchLock = new();
    private static volatile bool _patched;

    /// <summary>
    /// Applies the Harmony postfix on
    /// <see cref="RecipeDefGenerator.ImpliedRecipeDefs"/> once in a
    /// thread-safe manner. Concurrent callers wait until patching completes
    /// before returning. Must be called from
    /// <see cref="MechanitorImplantsMod"/> construction, before implied defs
    /// are generated.
    /// </summary>
    public static void EnsurePatched()
    {
      if (_patched)
      {
        return;
      }

      lock (PatchLock)
      {
        if (_patched)
        {
          return;
        }

        // Resolve MethodInfo via strongly-typed delegates rather than
        // string-based reflection so signature mismatches fail at build time.
        MethodInfo target =
          ((Func<bool, IEnumerable<RecipeDef>>)
            RecipeDefGenerator.ImpliedRecipeDefs).Method;
        MethodInfo postfix =
          ((Func<IEnumerable<RecipeDef>?, bool, IEnumerable<RecipeDef>>)
            ImpliedRecipeDefsPostfix).Method;

        Harmony harmony = new(HarmonyId);
        harmony.Patch(target, postfix: new HarmonyMethod(postfix));
        _patched = true;
      }
    }

    private static IEnumerable<RecipeDef> ImpliedRecipeDefsPostfix(
      IEnumerable<RecipeDef>? __result,
      bool hotReload)
    {
      if (__result != null)
      {
        foreach (RecipeDef recipe in __result)
        {
          yield return recipe;
        }
      }

      foreach (RecipeDef generated
        in MechtechRecipeGenerator.GenerateRecipes(hotReload))
      {
        yield return generated;
      }
    }
  }
}
