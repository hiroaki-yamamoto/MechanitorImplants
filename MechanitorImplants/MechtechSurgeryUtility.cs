using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MechanitorImplants
{
  /// <summary>
  /// Shared lookup and state-inspection helpers used by both mechanitor
  /// implant install and remove surgery workers.
  /// </summary>
  internal static class MechtechSurgeryUtility
  {
    /// <summary>
    /// Finds the first <see cref="Hediff"/> matching <paramref name="hediffDef"/>
    /// on <paramref name="part"/> (or on the whole pawn when
    /// <paramref name="part"/> is <c>null</c>).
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

      foreach (BodyPartRecord record in pawn.health.hediffSet.GetNotMissingParts())
      {
        if (record.def != ext.targetBodyPart)
        {
          continue;
        }
        if (pawn.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(record))
        {
          continue;
        }
        yield return record;
      }
    }

    /// <summary>
    /// Checks whether all <see cref="Hediff"/>s currently on
    /// <paramref name="part"/> are compatible with <paramref name="recipe"/>.
    /// </summary>
    public static bool ArePartHediffsCompatible(
      Pawn pawn,
      BodyPartRecord? part,
      RecipeDef recipe)
    {
      List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
      for (int i = 0; i < hediffs.Count; i++)
      {
        Hediff hediff = hediffs[i];
        if (hediff.Part == part && !recipe.CompatibleWithHediff(hediff.def))
        {
          return false;
        }
      }
      return true;
    }
  }
}
