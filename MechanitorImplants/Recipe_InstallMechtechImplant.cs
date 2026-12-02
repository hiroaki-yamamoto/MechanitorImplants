using System.Collections.Generic;
using RimWorld;
using RimWorld.QuestGen;
using Verse;
using Verse.Sound;

namespace MechanitorImplants
{
  /// <summary>
  /// Surgical worker that installs a <c>BodyPartsMechtech</c> implant onto a
  /// humanlike pawn, preserving vanilla stacking, tier prerequisites, and
  /// mechlink lifecycle behavior.
  /// </summary>
  public class Recipe_InstallMechtechImplant : Recipe_Surgery
  {
    /// <inheritdoc />
    public override AcceptanceReport AvailableReport(
      Thing thing,
      BodyPartRecord? part = null)
    {
      AcceptanceReport baseReport = base.AvailableReport(thing, part);
      if (!baseReport.Accepted)
      {
        return baseReport;
      }

      if (thing is not Pawn pawn
        || recipe.GetModExtension<MechtechSurgeryExtension>() is not { } ext)
      {
        return false;
      }

      if (ext.userMustHaveHediff != null
        && !pawn.health.hediffSet.HasHediff(ext.userMustHaveHediff))
      {
        return "MustHaveHediff".Translate(ext.userMustHaveHediff);
      }

      if (ext.requiresPsychicallySensitive
        && pawn.psychicEntropy != null
        && !pawn.psychicEntropy.IsPsychicallySensitive)
      {
        return "InstallImplantPsychicallyDeaf".Translate();
      }

      if (part != null)
      {
        return EvaluatePartReport(pawn, part, ext);
      }

      AcceptanceReport? firstReason = null;
      foreach (BodyPartRecord? candidate
        in MechtechSurgeryUtility.GetInstallCandidateParts(pawn, recipe, ext))
      {
        AcceptanceReport report = EvaluatePartReport(pawn, candidate, ext);
        if (report.Accepted)
        {
          return true;
        }
        if (firstReason == null && !report.Reason.NullOrEmpty())
        {
          firstReason = report;
        }
      }

      return firstReason ?? AcceptanceReport.WasRejected;
    }

    /// <inheritdoc />
    public override IEnumerable<BodyPartRecord?> GetPartsToApplyOn(
      Pawn pawn,
      RecipeDef recipe)
    {
      MechtechSurgeryExtension? ext =
        recipe.GetModExtension<MechtechSurgeryExtension>();
      if (ext == null)
      {
        yield break;
      }

      if (!recipe.targetsBodyPart)
      {
        if (CanTargetForInstall(pawn, null, recipe, ext))
        {
          yield return null;
        }
        yield break;
      }

      foreach (BodyPartRecord part
        in MedicalRecipesUtility.GetFixedPartsToApplyOn(
          recipe,
          pawn,
          record => CanTargetForInstall(pawn, record, recipe, ext)))
      {
        yield return part;
      }
    }

    /// <inheritdoc />
    public override bool AvailableOnNow(Thing thing, BodyPartRecord? part = null)
    {
      return base.AvailableOnNow(thing, part);
    }

    /// <inheritdoc />
    public override bool CompletableEver(Pawn surgeryTarget)
    {
      return base.CompletableEver(surgeryTarget)
        && AvailableReport(surgeryTarget, null).Accepted;
    }

    /// <inheritdoc />
    public override TaggedString GetConfirmation(Pawn pawn)
    {
      MechtechSurgeryExtension? ext =
        recipe.GetModExtension<MechtechSurgeryExtension>();
      if (ext != null && ext.isMechlink)
      {
        if (pawn.WorkTypeIsDisabled(WorkTypeDefOf.Smithing))
        {
          return "ConfirmInstallMechlink_Smithing".Translate();
        }
        if (pawn.WorkTagIsDisabled(WorkTags.Intellectual))
        {
          return "ConfirmInstallMechlink_Intellectual".Translate();
        }
      }
      return base.GetConfirmation(pawn);
    }

    /// <inheritdoc />
    public override void ApplyOnPawn(
      Pawn pawn,
      BodyPartRecord? part,
      Pawn? billDoer,
      List<Thing> ingredients,
      Bill bill)
    {
      if (billDoer != null)
      {
        if (CheckSurgeryFail(billDoer, pawn, ingredients, part, bill))
        {
          return;
        }
        TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn);
      }

      MechtechSurgeryExtension? ext =
        recipe.GetModExtension<MechtechSurgeryExtension>();
      if (ext == null)
      {
        Log.Warning(
          $"[MechanitorImplants] Missing MechtechSurgeryExtension on {recipe.defName}.");
        return;
      }

      if (!ValidatePreMutation(pawn, part, ext))
      {
        Log.Warning(
          $"[MechanitorImplants] Aborted {recipe.defName} on {pawn.LabelShort}: preconditions no longer met.");
        return;
      }

      Hediff? existing =
        MechtechSurgeryUtility.FindHediffOnPart(pawn, part, ext.hediffDef);
      if (existing == null)
      {
        pawn.health.AddHediff(ext.hediffDef, part);
      }
      else if (ext.canUpgrade && existing is Hediff_Level levelHediff)
      {
        levelHediff.ChangeLevel(1);
        levelHediff.Severity = levelHediff.level;
        pawn.health.Notify_HediffChanged(levelHediff);
      }

      TriggerInstallEffects(pawn, ext, ingredients);
    }

    private static AcceptanceReport EvaluatePartReport(
      Pawn pawn,
      BodyPartRecord? part,
      MechtechSurgeryExtension ext)
    {
      Hediff? existing =
        MechtechSurgeryUtility.FindHediffOnPart(pawn, part, ext.hediffDef);
      (bool hasHediff, bool isLevelHediff, int level) =
        MechtechSurgeryUtility.GetHediffLevelState(existing);

      InstallEligibility eligibility = MechtechImplantRules.EvaluateInstall(
        hasHediff,
        isLevelHediff,
        level,
        ext.ToTierSpec());

      return eligibility switch
      {
        InstallEligibility.Eligible => true,
        InstallEligibility.RequiresExistingHediff =>
          "InstallImplantHediffRequired".Translate(ext.hediffDef.label),
        InstallEligibility.BelowMinLevel =>
          "InstallImplantMinLevel".Translate(ext.minSeverity),
        _ => false
      };
    }

    private static bool CanTargetForInstall(
      Pawn pawn,
      BodyPartRecord? part,
      RecipeDef recipe,
      MechtechSurgeryExtension ext)
    {
      if (part != null
        && pawn.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(part))
      {
        return false;
      }

      if (!MechtechSurgeryUtility.ArePartHediffsCompatible(pawn, part, recipe))
      {
        return false;
      }

      Hediff? existing =
        MechtechSurgeryUtility.FindHediffOnPart(pawn, part, ext.hediffDef);
      (bool hasHediff, bool isLevelHediff, int level) =
        MechtechSurgeryUtility.GetHediffLevelState(existing);

      InstallEligibility eligibility = MechtechImplantRules.EvaluateInstall(
        hasHediff,
        isLevelHediff,
        level,
        ext.ToTierSpec());

      // Return true for Eligible, RequiresExistingHediff, and BelowMinLevel so
      // the Operations tab displays the disabled reason via AvailableReport.
      return eligibility == InstallEligibility.Eligible
        || eligibility == InstallEligibility.RequiresExistingHediff
        || eligibility == InstallEligibility.BelowMinLevel;
    }

    private static bool ValidatePreMutation(
      Pawn pawn,
      BodyPartRecord? part,
      MechtechSurgeryExtension ext)
    {
      if (part != null && pawn.health.hediffSet.PartIsMissing(part))
      {
        return false;
      }

      if (ext.userMustHaveHediff != null
        && !pawn.health.hediffSet.HasHediff(ext.userMustHaveHediff))
      {
        return false;
      }

      if (ext.requiresPsychicallySensitive
        && pawn.psychicEntropy != null
        && !pawn.psychicEntropy.IsPsychicallySensitive)
      {
        return false;
      }

      Hediff? existing =
        MechtechSurgeryUtility.FindHediffOnPart(pawn, part, ext.hediffDef);
      (bool hasHediff, bool isLevelHediff, int level) =
        MechtechSurgeryUtility.GetHediffLevelState(existing);

      return MechtechImplantRules.EvaluateInstall(
        hasHediff,
        isLevelHediff,
        level,
        ext.ToTierSpec()) == InstallEligibility.Eligible;
    }

    private static void TriggerInstallEffects(
      Pawn pawn,
      MechtechSurgeryExtension ext,
      List<Thing>? ingredients)
    {
      CompProperties_UseEffectPlaySound? soundProps =
        ext.implantThingDef.GetCompProperties<CompProperties_UseEffectPlaySound>();
      if (soundProps?.soundOnUsed != null
        && pawn.MapHeld != null
        && pawn.MapHeld == Find.CurrentMap)
      {
        soundProps.soundOnUsed.PlayOneShot(
          SoundInfo.InMap(new TargetInfo(pawn.PositionHeld, pawn.MapHeld)));
      }

      if (!ext.isMechlink
        || !pawn.IsFreeColonist
        || QuestUtility.HasExtraHomeFaction(pawn)
        || pawn.Map == null)
      {
        return;
      }

      CompProperties_UseEffectGiveQuest? questProps =
        ext.implantThingDef.GetCompProperties<CompProperties_UseEffectGiveQuest>();
      if (questProps?.quest == null)
      {
        return;
      }

      if (questProps.skipIfMechlinkAlreadySentMechs
        && HasMechlinkAlreadySentMechs(ingredients))
      {
        return;
      }

      Slate slate = new Slate();
      slate.Set("points", StorytellerUtility.DefaultThreatPointsNow(pawn.Map));
      slate.Set("asker", pawn);
      slate.Set("map", pawn.Map);
      if (questProps.discovered.HasValue)
      {
        slate.Set("discovered", questProps.discovered.Value);
      }

      Quest quest =
        QuestUtility.GenerateQuestAndMakeAvailable(questProps.quest, slate);
      if (!quest.hidden && quest.root.sendAvailableLetter)
      {
        QuestUtility.SendLetterQuestAvailable(quest);
      }
    }

    private static bool HasMechlinkAlreadySentMechs(List<Thing>? ingredients)
    {
      if (ingredients == null)
      {
        return false;
      }

      for (int i = 0; i < ingredients.Count; i++)
      {
        if (ingredients[i] is Mechlink mechlink && mechlink.sentMechsToPlayer)
        {
          return true;
        }
      }
      return false;
    }
  }
}
