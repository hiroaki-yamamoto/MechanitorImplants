using RimWorld;
using Verse;

namespace MechanitorImplants
{
  /// <summary>
  /// Surgical worker that extracts a <c>BodyPartsMechtech</c> implant from a
  /// pawn, decrementing stackable <see cref="Hediff_Level"/> implants and
  /// enforcing descending-order tier removal.
  /// </summary>
  public class Recipe_RemoveMechtechImplant : Recipe_MechtechImplantSurgery
  {
    /// <inheritdoc />
    public override IEnumerable<BodyPartRecord?> GetPartsToApplyOn(
      Pawn pawn,
      RecipeDef recipe)
    {
      MechtechSurgeryExtension? ext = GetExtension(recipe);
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
        if (!MechtechSurgeryUtility.IsMatchingRemoveTarget(
          pawn,
          recipe,
          ext,
          hediff))
        {
          continue;
        }

        if (EvaluateHediffRemove(hediff, ext)
          == RemoveEligibility.NotApplicable)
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
          yieldedParts ??= [];
          if (yieldedParts.Add(hediff.Part))
          {
            yield return hediff.Part;
          }
        }
      }
    }

    /// <inheritdoc />
    protected override AcceptanceReport EvaluateAvailability(
      Pawn pawn,
      BodyPartRecord? part,
      MechtechSurgeryExtension ext)
    {
      if (part != null)
      {
        return EvaluatePartReport(pawn, part, ext);
      }

      bool foundBlockedByHigherTier = false;
      List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
      for (int i = 0; i < hediffs.Count; i++)
      {
        Hediff hediff = hediffs[i];
        if (!MechtechSurgeryUtility.IsMatchingRemoveTarget(
          pawn,
          recipe,
          ext,
          hediff))
        {
          continue;
        }

        RemoveEligibility eligibility = EvaluateHediffRemove(hediff, ext);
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

      if (part != null && pawn.health.hediffSet.PartIsMissing(part))
      {
        return;
      }

      MechtechSurgeryExtension? ext = GetExtension(recipe);
      if (ext == null)
      {
        return;
      }

      Hediff? hediff = MechtechSurgeryUtility.FindHediffOnPart(
        pawn,
        part,
        ext.hediffDef,
        requireVisible: true);
      if (hediff == null
        || EvaluateHediffRemove(hediff, ext) != RemoveEligibility.Eligible)
      {
        return;
      }

      SpawnExtractedImplant(pawn, billDoer, ext);

      if (hediff is Hediff_Level levelHediff
        && ext.canUpgrade
        && levelHediff.level > 1)
      {
        MechtechSurgeryUtility.AdjustHediffLevel(pawn, levelHediff, delta: -1);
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

    private static RemoveEligibility EvaluateHediffRemove(
      Hediff? hediff,
      MechtechSurgeryExtension ext)
    {
      (bool hasHediff, bool isLevelHediff, int level) =
        MechtechSurgeryUtility.GetHediffLevelState(hediff);

      return MechtechImplantRules.EvaluateRemove(
        hasHediff,
        hediff?.Visible ?? false,
        isLevelHediff,
        level,
        ext.ToTierSpec());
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

      return EvaluateHediffRemove(hediff, ext) switch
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
