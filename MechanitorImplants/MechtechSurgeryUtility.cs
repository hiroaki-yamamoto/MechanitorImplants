using Verse;

namespace MechanitorImplants
{
  /// <summary>
  /// Shared stateless lookup and state-transition helpers used by both
  /// mechanitor implant install and remove surgery workers.
  /// </summary>
  internal static class MechtechSurgeryUtility
  {
    /// <summary>
    /// Finds the first <see cref="Hediff"/> matching
    /// <paramref name="hediffDef"/> on <paramref name="part"/> (or on the
    /// whole pawn when <paramref name="part"/> is <c>null</c>).
    /// </summary>
    public static Hediff? FindHediffOnPart(
      Pawn pawn,
      BodyPartRecord? part,
      HediffDef hediffDef,
      bool requireVisible = false)
    {
      List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
      for (int i = 0; i < hediffs.Count; i++)
      {
        Hediff hediff = hediffs[i];
        if (hediff.def == hediffDef
          && hediff.Part == part
          && (!requireVisible || hediff.Visible))
        {
          return hediff;
        }
      }
      return null;
    }

    /// <summary>
    /// In a single pass over <paramref name="pawn"/>'s hediffs, verifies that
    /// every hediff on <paramref name="part"/> is compatible with
    /// <paramref name="recipe"/> and simultaneously locates the first matching
    /// <paramref name="hediffDef"/> on <paramref name="part"/>.
    /// </summary>
    /// <returns>
    /// <c>true</c> if all hediffs on <paramref name="part"/> are compatible;
    /// otherwise <c>false</c>.
    /// </returns>
    public static bool TryFindCompatibleHediffOnPart(
      Pawn pawn,
      BodyPartRecord? part,
      RecipeDef recipe,
      HediffDef hediffDef,
      out Hediff? matchingHediff)
    {
      matchingHediff = null;
      List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
      for (int i = 0; i < hediffs.Count; i++)
      {
        Hediff hediff = hediffs[i];
        if (hediff.Part != part)
        {
          continue;
        }
        if (!recipe.CompatibleWithHediff(hediff.def))
        {
          matchingHediff = null;
          return false;
        }
        if (matchingHediff == null && hediff.def == hediffDef)
        {
          matchingHediff = hediff;
        }
      }
      return true;
    }

    /// <summary>
    /// Extracts the integer level and <c>Hediff_Level</c> flag for an
    /// optional <see cref="Hediff"/>.
    /// </summary>
    public static (bool HasHediff, bool IsLevelHediff, int Level)
      GetHediffLevelState(Hediff? hediff)
    {
      if (hediff == null)
      {
        return (false, false, 0);
      }
      if (hediff is Hediff_Level levelHediff)
      {
        return (true, true, levelHediff.level);
      }
      return (true, false, 1);
    }

    /// <summary>
    /// Enumerates candidate target body parts for installing an implant when
    /// <c>part == null</c> is passed to <c>AvailableReport</c>.
    /// </summary>
    public static IEnumerable<BodyPartRecord?> GetInstallCandidateParts(
      Pawn pawn,
      RecipeDef recipe,
      MechtechSurgeryExtension ext)
    {
      if (!recipe.targetsBodyPart || ext.targetBodyPart == null)
      {
        yield return null;
        yield break;
      }

      HediffSet hediffSet = pawn.health.hediffSet;
      foreach (BodyPartRecord record in hediffSet.GetNotMissingParts())
      {
        if (record.def != ext.targetBodyPart)
        {
          continue;
        }
        if (hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(record))
        {
          continue;
        }
        yield return record;
      }
    }

    /// <summary>
    /// Determines whether <paramref name="hediff"/> is a visible removal
    /// candidate matching <paramref name="recipe"/> and <paramref name="ext"/>
    /// on a non-missing target body part.
    /// </summary>
    public static bool IsMatchingRemoveTarget(
      Pawn pawn,
      RecipeDef recipe,
      MechtechSurgeryExtension ext,
      Hediff hediff)
    {
      if (hediff.def != ext.hediffDef || !hediff.Visible)
      {
        return false;
      }

      if (recipe.targetsBodyPart)
      {
        return hediff.Part != null
          && hediff.Part.def == ext.targetBodyPart
          && !pawn.health.hediffSet.PartIsMissing(hediff.Part);
      }

      return hediff.Part == null;
    }

    /// <summary>
    /// Adjusts a <see cref="Hediff_Level"/> by <paramref name="delta"/> and
    /// synchronizes its severity and pawn health cache immediately on the
    /// current tick.
    /// </summary>
    public static void AdjustHediffLevel(
      Pawn pawn,
      Hediff_Level levelHediff,
      int delta)
    {
      levelHediff.ChangeLevel(delta);
      levelHediff.Severity = levelHediff.level;
      pawn.health.Notify_HediffChanged(levelHediff);
    }
  }
}
