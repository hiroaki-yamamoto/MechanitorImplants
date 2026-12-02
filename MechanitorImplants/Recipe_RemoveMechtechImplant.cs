using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MechanitorImplants
{
  /// <summary>
  /// Surgical worker that extracts a <c>BodyPartsMechtech</c> implant from a
  /// pawn, decrementing stackable <see cref="Hediff_Level"/> implants and
  /// enforcing descending-order tier removal.
  /// </summary>
  public class Recipe_RemoveMechtechImplant : Recipe_Surgery
  {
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

      List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
      HashSet<BodyPartRecord>? yieldedParts = null;
      bool yieldedNullPart = false;

      for (int i = 0; i < hediffs.Count; i++)
      {
        Hediff hediff = hediffs[i];
        if (hediff.def != ext.hediffDef || !hediff.Visible)
        {
          continue;
        }

        if (recipe.targetsBodyPart)
        {
          if (hediff.Part == null
            || hediff.Part.def != ext.targetBodyPart
            || pawn.health.hediffSet.PartIsMissing(hediff.Part))
          {
            continue;
          }
        }
        else if (hediff.Part != null)
        {
          continue;
        }

        (bool hasHediff, bool isLevelHediff, int level) =
          MechtechSurgeryUtility.GetHediffLevelState(hediff);
        RemoveEligibility eligibility = MechtechImplantRules.EvaluateRemove(
          hasHediff,
          hediff.Visible,
          isLevelHediff,
          level,
          ext.ToTierSpec());

        if (eligibility == RemoveEligibility.NotApplicable)
        {
          continue;
        }

        // Yield both Eligible and MustRemoveHigherTierFirst parts so the
        // Operations menu can display the disabled higher-tier warning.
        if (hediff.Part == null)
        {
          if (!yieldedNullPart)
          {
            yieldedNullPart = true;
            yield return null;
          }
        }
        else
        {
          yieldedParts ??= new HashSet<BodyPartRecord>();
          if (yieldedParts.Add(hediff.Part))
          {
            yield return hediff.Part;
          }
        }
      }
    }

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

      if (part != null)
      {
        return EvaluatePartReport(pawn, part, ext);
      }

      bool foundBlockedByHigherTier = false;
      List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
      for (int i = 0; i < hediffs.Count; i++)
      {
        Hediff hediff = hediffs[i];
        if (hediff.def != ext.hediffDef || !hediff.Visible)
        {
          continue;
        }

        if (recipe.targetsBodyPart)
        {
          if (hediff.Part == null
            || hediff.Part.def != ext.targetBodyPart
            || pawn.health.hediffSet.PartIsMissing(hediff.Part))
          {
            continue;
          }
        }
        else if (hediff.Part != null)
        {
          continue;
        }

        (bool hasHediff, bool isLevelHediff, int level) =
          MechtechSurgeryUtility.GetHediffLevelState(hediff);
        RemoveEligibility eligibility = MechtechImplantRules.EvaluateRemove(
          hasHediff,
          hediff.Visible,
          isLevelHediff,
          level,
          ext.ToTierSpec());

        if (eligibility == RemoveEligibility.Eligible)
        {
          return true;
        }
        if (eligibility == RemoveEligibility.MustRemoveHigherTierFirst)
        {
          foundBlockedByHigherTier = true;
        }
      }

      if (foundBlockedByHigherTier)
      {
        return "MechanitorImplants_MustRemoveHigherTierFirst".Translate();
      }

      return false;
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
    public override void ApplyOnPawn(
      Pawn pawn,
      BodyPartRecord? part,
      Pawn? billDoer,
      List<Thing> ingredients,
      Bill bill)
    {
      if (part != null)
      {
        MedicalRecipesUtility.IsClean(pawn, part);
      }

      bool isViolation = IsViolationOnPawn(pawn, part, Faction.OfPlayer);

      if (billDoer != null)
      {
        if (CheckSurgeryFail(billDoer, pawn, ingredients, part, bill))
        {
          return;
        }
        TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn);
      }

      if (part != null
        && !pawn.health.hediffSet.GetNotMissingParts().Contains(part))
      {
        return;
      }

      MechtechSurgeryExtension? ext =
        recipe.GetModExtension<MechtechSurgeryExtension>();
      if (ext == null)
      {
        return;
      }

      Hediff? hediff = MechtechSurgeryUtility.FindHediffOnPart(
        pawn,
        part,
        ext.hediffDef,
        requireVisible: true);
      if (hediff == null)
      {
        return;
      }

      (bool hasHediff, bool isLevelHediff, int level) =
        MechtechSurgeryUtility.GetHediffLevelState(hediff);
      if (MechtechImplantRules.EvaluateRemove(
        hasHediff,
        hediff.Visible,
        isLevelHediff,
        level,
        ext.ToTierSpec()) != RemoveEligibility.Eligible)
      {
        return;
      }

      SpawnExtractedImplant(pawn, billDoer, ext);

      if (hediff is Hediff_Level levelHediff && ext.canUpgrade)
      {
        if (levelHediff.level > 1)
        {
          levelHediff.ChangeLevel(-1);
          levelHediff.Severity = levelHediff.level;
          pawn.health.Notify_HediffChanged(levelHediff);
        }
        else
        {
          pawn.health.RemoveHediff(levelHediff);
        }
      }
      else
      {
        pawn.health.RemoveHediff(hediff);
      }

      if (isViolation)
      {
        ReportViolation(pawn, billDoer, pawn.HomeFaction, -70);
      }
    }

    private static AcceptanceReport EvaluatePartReport(
      Pawn pawn,
      BodyPartRecord part,
      MechtechSurgeryExtension ext)
    {
      Hediff? hediff = MechtechSurgeryUtility.FindHediffOnPart(
        pawn,
        part,
        ext.hediffDef,
        requireVisible: true);
      (bool hasHediff, bool isLevelHediff, int level) =
        MechtechSurgeryUtility.GetHediffLevelState(hediff);

      RemoveEligibility eligibility = MechtechImplantRules.EvaluateRemove(
        hasHediff,
        hediff?.Visible ?? false,
        isLevelHediff,
        level,
        ext.ToTierSpec());

      return eligibility switch
      {
        RemoveEligibility.Eligible => true,
        RemoveEligibility.MustRemoveHigherTierFirst =>
          "MechanitorImplants_MustRemoveHigherTierFirst".Translate(),
        _ => false
      };
    }

    private static void SpawnExtractedImplant(
      Pawn pawn,
      Pawn? billDoer,
      MechtechSurgeryExtension ext)
    {
      Thing extracted = ThingMaker.MakeThing(ext.implantThingDef);
      if (extracted is Mechlink mechlink)
      {
        mechlink.sentMechsToPlayer = pawn.IsColonist
          || pawn.IsPrisoner
          || pawn.IsSlave
          || QuestUtility.IsQuestLodger(pawn);
      }

      IntVec3 spawnPos = billDoer?.Position ?? pawn.Position;
      Map? spawnMap = billDoer?.Map ?? pawn.Map;
      if (spawnMap != null)
      {
        GenSpawn.Spawn(extracted, spawnPos, spawnMap);
      }
    }
  }
}
