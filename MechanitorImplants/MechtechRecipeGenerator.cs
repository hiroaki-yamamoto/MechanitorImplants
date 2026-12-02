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
    private const string MedicineCategoryDefName = "Medicine";
    private const string MedicalOperationSpeedDefName =
      "MedicalOperationSpeed";
    private const string SurgeryOutcomeBaseDefName = "SurgeryOutcomeBase";
    private const string InstallPrefix = "MechanitorImplants_Install_";
    private const string RemovePrefix = "MechanitorImplants_Remove_";

    // RecipeDef.uiIconThing has no public setter, yet HealthCardUtility reads
    // RecipeDef.UIIconThing (uiIconThing ?? ProducedThingDef) to render icons
    // in the Operations menu. FieldRefAccess resolves the field once at type
    // initialization and emits a direct field accessor.
    private static readonly AccessTools.FieldRef<RecipeDef, ThingDef?>
      RecipeUiIconThingRef =
        AccessTools.FieldRefAccess<RecipeDef, ThingDef?>("uiIconThing");

    // During ImpliedRecipeDefs, ThingFilter.ResolveReferences has not run on
    // XML-loaded third-party recipes yet, so ThingFilter.AllowedThingDefs is
    // empty. Reading ThingFilter.thingDefs is the only way to detect manual
    // third-party install recipes without false positives.
    private static readonly AccessTools.FieldRef<ThingFilter, List<ThingDef>?>
      FilterThingDefsRef =
        AccessTools.FieldRefAccess<ThingFilter, List<ThingDef>?>("thingDefs");

    private readonly record struct QualifyingImplant(
      ThingDef ThingDef,
      CompProperties_UseEffectInstallImplant InstallProps);

    private readonly record struct GenerationContext(
      List<ThingDef> HumanlikeUsers,
      List<ThingDef> MedicineDefs,
      ThingCategoryDef? MedicineCategory,
      StatDef? MedicalOperationSpeed,
      SurgeryOutcomeEffectDef? SurgeryOutcome,
      bool HotReload);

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

      ThingCategoryDef? medicineCategory =
        ThingCategoryDefOf.Medicine
          ?? DefDatabase<ThingCategoryDef>.GetNamedSilentFail(
            MedicineCategoryDefName);

      // Single-pass scan over ThingDefs to collect humanlike users, medicine
      // items, and qualifying implants without copying the full DefDatabase.
      List<ThingDef> humanlikeUsers = [];
      List<ThingDef> medicineDefs = [];
      List<QualifyingImplant> qualifyingImplants = [];
      HashSet<HediffDef> qualifyingHediffs = [];

      List<ThingDef> allThingDefs =
        DefDatabase<ThingDef>.AllDefsListForReading;
      for (int i = 0; i < allThingDefs.Count; i++)
      {
        ThingDef thingDef = allThingDefs[i];
        if (thingDef.race?.Humanlike == true)
        {
          humanlikeUsers.Add(thingDef);
        }

        if (medicineCategory != null
          && thingDef.IsWithinCategory(medicineCategory))
        {
          medicineDefs.Add(thingDef);
        }

        if (!thingDef.IsWithinCategory(mechtechCategory))
        {
          continue;
        }

        CompProperties_UseEffectInstallImplant? installProps =
          thingDef.GetCompProperties<CompProperties_UseEffectInstallImplant>();
        if (MechtechImplantRules.IsQualifyingImplant(
            isWithinMechtechCategory: true,
            hasInstallImplantComp: installProps != null,
            hasLinkedHediff: installProps?.hediffDef != null)
          && installProps != null)
        {
          qualifyingImplants.Add(
            new QualifyingImplant(thingDef, installProps));
          qualifyingHediffs.Add(installProps.hediffDef);
        }
      }

      if (humanlikeUsers.Count == 0 || qualifyingImplants.Count == 0)
      {
        yield break;
      }

      // Build an O(1) lookup index of manual third-party recipes relevant to
      // our qualifying HediffDefs in a single pass over RecipeDefs.
      ManualRecipeIndex<HediffDef, ThingDef> manualIndex =
        BuildManualRecipeIndex(qualifyingHediffs);

      GenerationContext context = new(
        HumanlikeUsers: humanlikeUsers,
        MedicineDefs: medicineDefs,
        MedicineCategory: medicineCategory,
        MedicalOperationSpeed: DefDatabase<StatDef>.GetNamedSilentFail(
          MedicalOperationSpeedDefName),
        SurgeryOutcome:
          DefDatabase<SurgeryOutcomeEffectDef>.GetNamedSilentFail(
            SurgeryOutcomeBaseDefName),
        HotReload: hotReload);

      for (int i = 0; i < qualifyingImplants.Count; i++)
      {
        QualifyingImplant item = qualifyingImplants[i];
        MechtechSurgeryExtension extension =
          BuildExtension(item.ThingDef, item.InstallProps);

        if (!manualIndex.HasManualInstall(extension.hediffDef, item.ThingDef))
        {
          yield return BuildInstallRecipe(item.ThingDef, extension, context);
        }

        if (!manualIndex.HasManualRemove(extension.hediffDef, item.ThingDef))
        {
          yield return BuildRemoveRecipe(item.ThingDef, extension, context);
        }
      }
    }

    private static ManualRecipeIndex<HediffDef, ThingDef>
      BuildManualRecipeIndex(HashSet<HediffDef> qualifyingHediffs)
    {
      ManualRecipeIndex<HediffDef, ThingDef> index = new();
      List<RecipeDef> allRecipes =
        DefDatabase<RecipeDef>.AllDefsListForReading;

      for (int i = 0; i < allRecipes.Count; i++)
      {
        RecipeDef recipe = allRecipes[i];
        if (recipe.generated)
        {
          continue;
        }

        if (recipe.addsHediff != null
          && qualifyingHediffs.Contains(recipe.addsHediff))
        {
          IndexManualInstallIngredients(recipe, recipe.addsHediff, index);
        }

        if (recipe.removesHediff != null
          && qualifyingHediffs.Contains(recipe.removesHediff)
          && recipe.descriptionHyperlinks != null)
        {
          List<DefHyperlink> links = recipe.descriptionHyperlinks;
          for (int j = 0; j < links.Count; j++)
          {
            if (links[j].def is ThingDef linkThing)
            {
              index.AddRemove(recipe.removesHediff, linkThing);
            }
          }
        }
      }

      return index;
    }

    private static void IndexManualInstallIngredients(
      RecipeDef recipe,
      HediffDef addsHediff,
      ManualRecipeIndex<HediffDef, ThingDef> index)
    {
      if (recipe.ingredients == null)
      {
        return;
      }

      for (int i = 0; i < recipe.ingredients.Count; i++)
      {
        ThingFilter? filter = recipe.ingredients[i].filter;
        if (filter == null)
        {
          continue;
        }

        if (filter.AllowedDefCount > 0)
        {
          foreach (ThingDef allowed in filter.AllowedThingDefs)
          {
            index.AddInstall(addsHediff, allowed);
          }
        }

        List<ThingDef>? unresolvedDefs = FilterThingDefsRef(filter);
        if (unresolvedDefs != null)
        {
          for (int j = 0; j < unresolvedDefs.Count; j++)
          {
            ThingDef? def = unresolvedDefs[j];
            if (def != null)
            {
              index.AddInstall(addsHediff, def);
            }
          }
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
      CompProperties_UseEffectPlaySound? soundProps =
        thingDef.GetCompProperties<CompProperties_UseEffectPlaySound>();
      CompProperties_UseEffectGiveQuest? questProps =
        thingDef.GetCompProperties<CompProperties_UseEffectGiveQuest>();

      bool isMechlink = typeof(Mechlink).IsAssignableFrom(thingDef.thingClass)
        || hediffDef == HediffDefOf.MechlinkImplant;

      return new MechtechSurgeryExtension(
        implantThingDef: thingDef,
        hediffDef: hediffDef,
        targetBodyPart: installProps.bodyPart ?? hediffDef.defaultInstallPart,
        canUpgrade: installProps.canUpgrade,
        requiresExistingHediff: installProps.requiresExistingHediff,
        minSeverity: installProps.minSeverity,
        maxSeverity: installProps.maxSeverity,
        requiresPsychicallySensitive:
          installProps.requiresPsychicallySensitive,
        userMustHaveHediff: usableProps?.userMustHaveHediff,
        isMechlink: isMechlink,
        soundOnUsed: soundProps?.soundOnUsed,
        giveQuestProps: questProps);
    }

    private static RecipeDef BuildInstallRecipe(
      ThingDef thingDef,
      MechtechSurgeryExtension extension,
      GenerationContext context)
    {
      string defName = InstallPrefix + thingDef.defName;
      RecipeDef recipe = GetOrCreateRecipe(defName, context.HotReload);

      ApplyCommonSurgeryFields(recipe, thingDef, extension, context);

      recipe.workerClass = typeof(Recipe_InstallMechtechImplant);
      recipe.label =
        "MechanitorImplants_InstallLabel".Translate(thingDef.label);
      recipe.description =
        "MechanitorImplants_InstallDesc".Translate(thingDef.label);
      recipe.jobString =
        "MechanitorImplants_InstallJob".Translate(thingDef.label);
      recipe.developmentalStageFilter =
        DevelopmentalStage.Child | DevelopmentalStage.Adult;
      recipe.isViolation = false;
      recipe.addsHediff = extension.hediffDef;
      recipe.removesHediff = null;
      recipe.ingredients =
      [
        CreateMedicineIngredient(
          context.MedicineDefs,
          context.MedicineCategory,
          2f),
        CreateThingIngredient(thingDef, 1f)
      ];
      recipe.fixedIngredientFilter = CreateFixedIngredientFilter(
        context.MedicineDefs,
        thingDef);
      recipe.defaultIngredientFilter = null;

      return recipe;
    }

    private static RecipeDef BuildRemoveRecipe(
      ThingDef thingDef,
      MechtechSurgeryExtension extension,
      GenerationContext context)
    {
      string defName = RemovePrefix + thingDef.defName;
      RecipeDef recipe = GetOrCreateRecipe(defName, context.HotReload);

      ApplyCommonSurgeryFields(recipe, thingDef, extension, context);

      recipe.workerClass = typeof(Recipe_RemoveMechtechImplant);
      recipe.label =
        "MechanitorImplants_RemoveLabel".Translate(thingDef.label);
      recipe.description =
        "MechanitorImplants_RemoveDesc".Translate(thingDef.label);
      recipe.jobString =
        "MechanitorImplants_RemoveJob".Translate(thingDef.label);
      recipe.developmentalStageFilter = null;
      recipe.isViolation = true;
      recipe.addsHediff = null;
      recipe.removesHediff = extension.hediffDef;
      recipe.ingredients =
      [
        CreateMedicineIngredient(
          context.MedicineDefs,
          context.MedicineCategory,
          1f)
      ];
      recipe.fixedIngredientFilter = CreateFixedIngredientFilter(
        context.MedicineDefs,
        implantThingDef: null);
      recipe.defaultIngredientFilter = null;

      return recipe;
    }

    private static RecipeDef GetOrCreateRecipe(string defName, bool hotReload)
    {
      if (hotReload)
      {
        RecipeDef? existing =
          DefDatabase<RecipeDef>.GetNamedSilentFail(defName);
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
      GenerationContext context)
    {
      recipe.effectWorking = EffecterDefOf.Surgery;
      recipe.soundWorking = SoundDefOf.Recipe_Surgery;
      recipe.workSpeedStat = context.MedicalOperationSpeed;
      recipe.workSkill = SkillDefOf.Medicine;
      recipe.workSkillLearnFactor = 16f;
      recipe.surgeryOutcomeEffect = context.SurgeryOutcome;
      recipe.workAmount = 2500f;
      recipe.skillRequirements =
      [
        new SkillRequirement { skill = SkillDefOf.Medicine, minLevel = 5 }
      ];
      recipe.recipeUsers = new List<ThingDef>(context.HumanlikeUsers);
      recipe.targetsBodyPart = extension.targetBodyPart != null;
      recipe.appliedOnFixedBodyParts = extension.targetBodyPart != null
        ? [extension.targetBodyPart]
        : [];
      recipe.dontShowIfAnyIngredientMissing = false;
      recipe.modContentPack = MechanitorImplantsMod.ModContent;
      recipe.modExtensions = [extension];
      recipe.descriptionHyperlinks =
      [
        new DefHyperlink(thingDef),
        new DefHyperlink(extension.hediffDef)
      ];
      RecipeUiIconThingRef(recipe) = thingDef;
    }

    private static IngredientCount CreateMedicineIngredient(
      List<ThingDef> medicineDefs,
      ThingCategoryDef? medicineCategory,
      float count)
    {
      IngredientCount ing = new();
      ing.SetBaseCount(count);
      AllowAll(ing.filter, medicineDefs);
      if (medicineCategory != null)
      {
        ing.filter.customSummary = medicineCategory.label;
      }
      return ing;
    }

    private static IngredientCount CreateThingIngredient(
      ThingDef thingDef,
      float count)
    {
      IngredientCount ing = new();
      ing.SetBaseCount(count);
      ing.filter.SetAllow(thingDef, true);
      return ing;
    }

    private static ThingFilter CreateFixedIngredientFilter(
      List<ThingDef> medicineDefs,
      ThingDef? implantThingDef)
    {
      ThingFilter filter = new();
      AllowAll(filter, medicineDefs);
      if (implantThingDef != null)
      {
        filter.SetAllow(implantThingDef, true);
      }
      return filter;
    }

    private static void AllowAll(ThingFilter filter, List<ThingDef> defs)
    {
      for (int i = 0; i < defs.Count; i++)
      {
        filter.SetAllow(defs[i], true);
      }
    }
  }
}
