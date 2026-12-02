using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MechanitorImplants
{
  /// <summary>
  /// Discovers qualifying <c>BodyPartsMechtech</c> implants and generates
  /// surgical install and remove <see cref="RecipeDef"/> definitions.
  /// </summary>
  public static class MechtechRecipeGenerator
  {
    private const string MechtechCategoryDefName = "BodyPartsMechtech";
    private const string MedicalOperationSpeedDefName = "MedicalOperationSpeed";
    private const string SurgeryOutcomeBaseDefName = "SurgeryOutcomeBase";
    private const string InstallPrefix = "MechanitorImplants_Install_";
    private const string RemovePrefix = "MechanitorImplants_Remove_";

    private static readonly AccessTools.FieldRef<RecipeDef, ThingDef?>
      RecipeUiIconThingRef = AccessTools.FieldRefAccess<RecipeDef, ThingDef?>(
        "uiIconThing");

    private static readonly AccessTools.FieldRef<ThingFilter, List<string>?>
      FilterCategoriesRef =
        AccessTools.FieldRefAccess<ThingFilter, List<string>?>("categories");

    private static readonly AccessTools.FieldRef<ThingFilter, List<ThingDef>?>
      FilterThingDefsRef =
        AccessTools.FieldRefAccess<ThingFilter, List<ThingDef>?>("thingDefs");

    /// <summary>
    /// Generates surgical install and remove <see cref="RecipeDef"/>
    /// instances for every qualifying mechanitor implant in the active
    /// <see cref="DefDatabase{ThingDef}"/>.
    /// </summary>
    /// <param name="hotReload">
    /// True when RimWorld is performing a hot reload of defs; existing
    /// generated recipes are updated in place when present.
    /// </param>
    /// <returns>
    /// Newly created or updated <see cref="RecipeDef"/> instances.
    /// </returns>
    public static IEnumerable<RecipeDef> GenerateRecipes(bool hotReload)
    {
      if (!ModsConfig.BiotechActive)
      {
        yield break;
      }

      ThingCategoryDef? mechtechCategory =
        DefDatabase<ThingCategoryDef>.GetNamedSilentFail(
          MechtechCategoryDefName);
      if (mechtechCategory == null)
      {
        yield break;
      }

      List<ThingDef> humanlikeUsers = DefDatabase<ThingDef>
        .AllDefsListForReading
        .Where(td => td.race?.Humanlike == true)
        .ToList();
      if (humanlikeUsers.Count == 0)
      {
        yield break;
      }

      List<RecipeDef> manualRecipes = DefDatabase<RecipeDef>
        .AllDefsListForReading
        .Where(r => !r.generated)
        .ToList();

      SurgeryOutcomeEffectDef? surgeryOutcome =
        DefDatabase<SurgeryOutcomeEffectDef>.GetNamedSilentFail(
          SurgeryOutcomeBaseDefName);
      StatDef? medicalOperationSpeed =
        DefDatabase<StatDef>.GetNamedSilentFail(MedicalOperationSpeedDefName);

      // Snapshot to avoid issues if DefDatabase is mutated while iterating.
      List<ThingDef> allThingDefs = DefDatabase<ThingDef>
        .AllDefsListForReading
        .ToList();

      foreach (ThingDef thingDef in allThingDefs)
      {
        CompProperties_UseEffectInstallImplant? installProps =
          thingDef.GetCompProperties<CompProperties_UseEffectInstallImplant>();
        bool qualifies = MechtechImplantRules.IsQualifyingImplant(
          thingDef.IsWithinCategory(mechtechCategory),
          installProps != null,
          installProps?.hediffDef != null);
        if (!qualifies || installProps == null)
        {
          continue;
        }

        MechtechSurgeryExtension extension =
          BuildExtension(thingDef, installProps);

        if (!HasManualInstallRecipe(manualRecipes, thingDef, extension.hediffDef))
        {
          yield return BuildInstallRecipe(
            thingDef,
            extension,
            humanlikeUsers,
            medicalOperationSpeed,
            surgeryOutcome,
            hotReload);
        }

        if (!HasManualRemoveRecipe(manualRecipes, thingDef, extension.hediffDef))
        {
          yield return BuildRemoveRecipe(
            thingDef,
            extension,
            humanlikeUsers,
            medicalOperationSpeed,
            surgeryOutcome,
            hotReload);
        }
      }
    }

    private static MechtechSurgeryExtension BuildExtension(
      ThingDef thingDef,
      CompProperties_UseEffectInstallImplant installProps)
    {
      HediffDef hediffDef = installProps.hediffDef;
      CompProperties_Usable? usableProps =
        thingDef.GetCompProperties<CompProperties_Usable>();
      bool isMechlink = typeof(Mechlink).IsAssignableFrom(thingDef.thingClass)
        || hediffDef == HediffDefOf.MechlinkImplant;

      return new MechtechSurgeryExtension
      {
        implantThingDef = thingDef,
        hediffDef = hediffDef,
        targetBodyPart = installProps.bodyPart ?? hediffDef.defaultInstallPart,
        canUpgrade = installProps.canUpgrade,
        requiresExistingHediff = installProps.requiresExistingHediff,
        minSeverity = installProps.minSeverity,
        maxSeverity = installProps.maxSeverity,
        requiresPsychicallySensitive = installProps.requiresPsychicallySensitive,
        userMustHaveHediff = usableProps?.userMustHaveHediff,
        isMechlink = isMechlink
      };
    }

    private static bool HasManualInstallRecipe(
      List<RecipeDef> manualRecipes,
      ThingDef thingDef,
      HediffDef hediffDef)
    {
      for (int i = 0; i < manualRecipes.Count; i++)
      {
        RecipeDef recipe = manualRecipes[i];
        if (recipe.addsHediff == hediffDef && UsesThingIngredient(recipe, thingDef))
        {
          return true;
        }
      }
      return false;
    }

    private static bool HasManualRemoveRecipe(
      List<RecipeDef> manualRecipes,
      ThingDef thingDef,
      HediffDef hediffDef)
    {
      for (int i = 0; i < manualRecipes.Count; i++)
      {
        RecipeDef recipe = manualRecipes[i];
        if (recipe.removesHediff == hediffDef
          && recipe.descriptionHyperlinks != null
          && recipe.descriptionHyperlinks.Any(h => h.def == thingDef))
        {
          return true;
        }
      }
      return false;
    }

    private static bool UsesThingIngredient(RecipeDef recipe, ThingDef thingDef)
    {
      if (recipe.IsIngredient(thingDef))
      {
        return true;
      }

      // During ImpliedRecipeDefs, ThingFilter.ResolveReferences has not run
      // yet, so inspect raw unresolved thingDefs lists as well.
      if (recipe.ingredients == null)
      {
        return false;
      }

      for (int i = 0; i < recipe.ingredients.Count; i++)
      {
        ThingFilter? filter = recipe.ingredients[i].filter;
        if (filter == null)
        {
          continue;
        }
        List<ThingDef>? defs = FilterThingDefsRef(filter);
        if (defs != null && defs.Contains(thingDef))
        {
          return true;
        }
      }
      return false;
    }

    private static RecipeDef BuildInstallRecipe(
      ThingDef thingDef,
      MechtechSurgeryExtension extension,
      List<ThingDef> humanlikeUsers,
      StatDef? medicalOperationSpeed,
      SurgeryOutcomeEffectDef? surgeryOutcome,
      bool hotReload)
    {
      string defName = InstallPrefix + thingDef.defName;
      RecipeDef recipe = GetOrCreateRecipe(defName, hotReload);

      ApplyCommonSurgeryFields(
        recipe,
        thingDef,
        extension,
        humanlikeUsers,
        medicalOperationSpeed,
        surgeryOutcome);

      recipe.workerClass = typeof(Recipe_InstallMechtechImplant);
      recipe.label = "MechanitorImplants_InstallLabel".Translate(thingDef.label);
      recipe.description =
        "MechanitorImplants_InstallDesc".Translate(thingDef.label);
      recipe.jobString = "MechanitorImplants_InstallJob".Translate(thingDef.label);
      recipe.developmentalStageFilter =
        DevelopmentalStage.Child | DevelopmentalStage.Adult;
      recipe.isViolation = false;
      recipe.addsHediff = extension.hediffDef;
      recipe.removesHediff = null;
      recipe.ingredients = new List<IngredientCount>
      {
        CreateCategoryIngredient("Medicine", 2f),
        CreateThingIngredient(thingDef, 1f)
      };
      recipe.fixedIngredientFilter = CreateFilter(
        categories: new List<string> { "Medicine" },
        thingDefs: new List<ThingDef> { thingDef });
      recipe.defaultIngredientFilter = null;

      return recipe;
    }

    private static RecipeDef BuildRemoveRecipe(
      ThingDef thingDef,
      MechtechSurgeryExtension extension,
      List<ThingDef> humanlikeUsers,
      StatDef? medicalOperationSpeed,
      SurgeryOutcomeEffectDef? surgeryOutcome,
      bool hotReload)
    {
      string defName = RemovePrefix + thingDef.defName;
      RecipeDef recipe = GetOrCreateRecipe(defName, hotReload);

      ApplyCommonSurgeryFields(
        recipe,
        thingDef,
        extension,
        humanlikeUsers,
        medicalOperationSpeed,
        surgeryOutcome);

      recipe.workerClass = typeof(Recipe_RemoveMechtechImplant);
      recipe.label = "MechanitorImplants_RemoveLabel".Translate(thingDef.label);
      recipe.description =
        "MechanitorImplants_RemoveDesc".Translate(thingDef.label);
      recipe.jobString = "MechanitorImplants_RemoveJob".Translate(thingDef.label);
      recipe.developmentalStageFilter = null;
      recipe.isViolation = true;
      recipe.addsHediff = null;
      recipe.removesHediff = extension.hediffDef;
      recipe.ingredients = new List<IngredientCount>
      {
        CreateCategoryIngredient("Medicine", 1f)
      };
      recipe.fixedIngredientFilter = CreateFilter(
        categories: new List<string> { "Medicine" },
        thingDefs: null);
      recipe.defaultIngredientFilter = null;

      return recipe;
    }

    private static RecipeDef GetOrCreateRecipe(string defName, bool hotReload)
    {
      if (hotReload)
      {
        RecipeDef? existing = DefDatabase<RecipeDef>.GetNamedSilentFail(defName);
        if (existing != null)
        {
          return existing;
        }
      }
      return new RecipeDef { defName = defName };
    }

    private static void ApplyCommonSurgeryFields(
      RecipeDef recipe,
      ThingDef thingDef,
      MechtechSurgeryExtension extension,
      List<ThingDef> humanlikeUsers,
      StatDef? medicalOperationSpeed,
      SurgeryOutcomeEffectDef? surgeryOutcome)
    {
      recipe.effectWorking = EffecterDefOf.Surgery;
      recipe.soundWorking = SoundDefOf.Recipe_Surgery;
      recipe.workSpeedStat = medicalOperationSpeed;
      recipe.workSkill = SkillDefOf.Medicine;
      recipe.workSkillLearnFactor = 16f;
      recipe.surgeryOutcomeEffect = surgeryOutcome;
      recipe.workAmount = 2500f;
      recipe.skillRequirements = new List<SkillRequirement>
      {
        new SkillRequirement { skill = SkillDefOf.Medicine, minLevel = 5 }
      };
      recipe.recipeUsers = new List<ThingDef>(humanlikeUsers);
      recipe.targetsBodyPart = extension.targetBodyPart != null;
      recipe.appliedOnFixedBodyParts = extension.targetBodyPart != null
        ? new List<BodyPartDef> { extension.targetBodyPart }
        : new List<BodyPartDef>();
      recipe.dontShowIfAnyIngredientMissing = false;
      recipe.modContentPack = MechanitorImplantsMod.ModContent;
      recipe.modExtensions = new List<DefModExtension> { extension };
      recipe.descriptionHyperlinks = new List<DefHyperlink>
      {
        new DefHyperlink(thingDef),
        new DefHyperlink(extension.hediffDef)
      };
      RecipeUiIconThingRef(recipe) = thingDef;
    }

    private static IngredientCount CreateCategoryIngredient(
      string categoryDefName,
      float count)
    {
      IngredientCount ing = new IngredientCount();
      ing.SetBaseCount(count);
      ing.filter = CreateFilter(
        categories: new List<string> { categoryDefName },
        thingDefs: null);
      return ing;
    }

    private static IngredientCount CreateThingIngredient(
      ThingDef thingDef,
      float count)
    {
      IngredientCount ing = new IngredientCount();
      ing.SetBaseCount(count);
      ing.filter = CreateFilter(
        categories: null,
        thingDefs: new List<ThingDef> { thingDef });
      return ing;
    }

    private static ThingFilter CreateFilter(
      List<string>? categories,
      List<ThingDef>? thingDefs)
    {
      ThingFilter filter = new ThingFilter();
      if (categories != null)
      {
        FilterCategoriesRef(filter) = categories;
      }
      if (thingDefs != null)
      {
        FilterThingDefsRef(filter) = thingDefs;
      }
      return filter;
    }
  }
}
