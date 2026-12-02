using System.Collections.Generic;
using System.Threading;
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
    private static int _patched;

    /// <summary>
    /// Applies the Harmony postfix on
    /// <see cref="RecipeDefGenerator.ImpliedRecipeDefs"/> once in a
    /// thread-safe manner. Must be called from
    /// <see cref="MechanitorImplantsMod"/> construction, before implied defs
    /// are generated.
    /// </summary>
    public static void EnsurePatched()
    {
      if (Interlocked.CompareExchange(ref _patched, 1, 0) != 0)
      {
        return;
      }

      var target = AccessTools.Method(
        typeof(RecipeDefGenerator),
        nameof(RecipeDefGenerator.ImpliedRecipeDefs),
        new[] { typeof(bool) });
      var postfix = AccessTools.Method(
        typeof(HarmonyBootstrap),
        nameof(ImpliedRecipeDefsPostfix));

      if (target == null || postfix == null)
      {
        Log.Error(
          "[MechanitorImplants] Failed to locate RecipeDefGenerator.ImpliedRecipeDefs or postfix method; surgery recipes will not be generated.");
        return;
      }

      Harmony harmony = new Harmony("hyamamoto.MechanitorImplants");
      harmony.Patch(target, postfix: new HarmonyMethod(postfix));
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
