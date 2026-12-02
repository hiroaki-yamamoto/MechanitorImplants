using System;

namespace MechanitorImplants
{
  /// <summary>
  /// Immutable tier and stacking specification extracted from an implant's
  /// <c>CompProperties_UseEffectInstallImplant</c> and linked
  /// <c>HediffDef</c>.
  /// </summary>
  /// <param name="CanUpgrade">
  /// Whether installing additional implants increments a <c>Hediff_Level</c>.
  /// </param>
  /// <param name="RequiresExistingHediff">
  /// Whether an existing matching <c>Hediff</c> is required before installing.
  /// </param>
  /// <param name="MinSeverity">
  /// Minimum existing level required to install this implant tier.
  /// </param>
  /// <param name="MaxSeverity">
  /// Exclusive upper level bound for this implant tier (matches vanilla
  /// <c>CompProperties_UseEffectInstallImplant.maxSeverity</c> semantics).
  /// </param>
  /// <param name="HediffMaxSeverity">
  /// Maximum severity/level supported by the linked <c>HediffDef</c>.
  /// </param>
  public readonly record struct ImplantTierSpec(
    bool CanUpgrade,
    bool RequiresExistingHediff,
    float MinSeverity,
    float MaxSeverity,
    float HediffMaxSeverity);

  /// <summary>
  /// Result of evaluating whether a mechanitor implant can be surgically
  /// installed onto a pawn's target body part.
  /// </summary>
  public enum InstallEligibility
  {
    /// <summary>The implant can be installed on the target.</summary>
    Eligible,
    /// <summary>
    /// An existing <c>Hediff</c> of the linked type is required first.
    /// </summary>
    RequiresExistingHediff,
    /// <summary>
    /// The existing <c>Hediff_Level</c> is below <c>MinSeverity</c>.
    /// </summary>
    BelowMinLevel,
    /// <summary>
    /// A non-upgradeable implant of this type is already present.
    /// </summary>
    AlreadyInstalled,
    /// <summary>
    /// The implant or tier maximum level has already been reached.
    /// </summary>
    MaxLevelReached,
    /// <summary>
    /// An existing matching <c>Hediff</c> is not a <c>Hediff_Level</c>.
    /// </summary>
    IncompatibleHediffType
  }

  /// <summary>
  /// Result of evaluating whether a mechanitor implant can be surgically
  /// removed from a pawn's body part.
  /// </summary>
  public enum RemoveEligibility
  {
    /// <summary>One unit of the implant can be surgically removed.</summary>
    Eligible,
    /// <summary>
    /// The implant is absent, hidden, or belongs to a strictly higher tier
    /// than the current stack level.
    /// </summary>
    NotApplicable,
    /// <summary>
    /// A higher-tier implant stack is currently active and must be removed
    /// first.
    /// </summary>
    MustRemoveHigherTierFirst
  }

  /// <summary>
  /// Pure, thread-safe decision rules for implant qualification and tiered
  /// install/remove state transitions.
  /// </summary>
  public static class MechtechImplantRules
  {
    /// <summary>
    /// Determines whether an item qualifies for surgical install/remove recipe
    /// generation.
    /// </summary>
    /// <param name="isWithinMechtechCategory">
    /// True if the item belongs to <c>BodyPartsMechtech</c> or a subcategory.
    /// </param>
    /// <param name="hasInstallImplantComp">
    /// True if the item defines <c>CompProperties_UseEffectInstallImplant</c>.
    /// </param>
    /// <param name="hasLinkedHediff">
    /// True if the install comp specifies a non-null <c>hediffDef</c>.
    /// </param>
    /// <returns>True when all qualification conditions hold.</returns>
    public static bool IsQualifyingImplant(
      bool isWithinMechtechCategory,
      bool hasInstallImplantComp,
      bool hasLinkedHediff)
    {
      return isWithinMechtechCategory
        && hasInstallImplantComp
        && hasLinkedHediff;
    }

    /// <summary>
    /// Evaluates whether an implant matching <paramref name="spec"/> can be
    /// installed given the current <c>Hediff</c> state on the target part.
    /// </summary>
    /// <param name="hasHediff">
    /// True if a matching <c>Hediff</c> already exists on the target part.
    /// </param>
    /// <param name="isLevelHediff">
    /// True if the existing <c>Hediff</c> is a <c>Hediff_Level</c>.
    /// </param>
    /// <param name="currentLevel">
    /// Current integer level when <paramref name="isLevelHediff"/> is true.
    /// </param>
    /// <param name="spec">Tier and stacking configuration.</param>
    /// <returns>An <see cref="InstallEligibility"/> classification.</returns>
    public static InstallEligibility EvaluateInstall(
      bool hasHediff,
      bool isLevelHediff,
      int currentLevel,
      ImplantTierSpec spec)
    {
      if (!hasHediff)
      {
        if (spec.RequiresExistingHediff)
        {
          return InstallEligibility.RequiresExistingHediff;
        }
        if (spec.MinSeverity > 0f)
        {
          return InstallEligibility.BelowMinLevel;
        }
        if (spec.MaxSeverity <= 0f)
        {
          return InstallEligibility.MaxLevelReached;
        }
        return InstallEligibility.Eligible;
      }

      if (!spec.CanUpgrade)
      {
        return InstallEligibility.AlreadyInstalled;
      }
      if (!isLevelHediff)
      {
        return InstallEligibility.IncompatibleHediffType;
      }

      float effectiveMax = Math.Min(spec.MaxSeverity, spec.HediffMaxSeverity);
      if (currentLevel >= effectiveMax)
      {
        return InstallEligibility.MaxLevelReached;
      }
      if (currentLevel < spec.MinSeverity)
      {
        return InstallEligibility.BelowMinLevel;
      }
      return InstallEligibility.Eligible;
    }

    /// <summary>
    /// Evaluates whether one unit of an implant matching
    /// <paramref name="spec"/> can be surgically removed from the current
    /// <c>Hediff</c> state. Removal is the exact inverse of
    /// <see cref="EvaluateInstall"/> from <c>currentLevel - 1</c>.
    /// </summary>
    /// <param name="hasHediff">
    /// True if a matching <c>Hediff</c> exists on the target part.
    /// </param>
    /// <param name="isVisible">
    /// True if the matching <c>Hediff</c> is visible (<c>Hediff.Visible</c>).
    /// </param>
    /// <param name="isLevelHediff">
    /// True if the matching <c>Hediff</c> is a <c>Hediff_Level</c>.
    /// </param>
    /// <param name="currentLevel">
    /// Current integer level when <paramref name="isLevelHediff"/> is true.
    /// </param>
    /// <param name="spec">Tier and stacking configuration.</param>
    /// <returns>A <see cref="RemoveEligibility"/> classification.</returns>
    public static RemoveEligibility EvaluateRemove(
      bool hasHediff,
      bool isVisible,
      bool isLevelHediff,
      int currentLevel,
      ImplantTierSpec spec)
    {
      if (!hasHediff || !isVisible)
      {
        return RemoveEligibility.NotApplicable;
      }

      if (!spec.CanUpgrade || !isLevelHediff)
      {
        return RemoveEligibility.Eligible;
      }

      if (currentLevel <= 0)
      {
        return RemoveEligibility.NotApplicable;
      }

      if (currentLevel == 1)
      {
        if (spec.RequiresExistingHediff
          || spec.MinSeverity > 0f
          || spec.MaxSeverity <= 0f)
        {
          return RemoveEligibility.NotApplicable;
        }
        return RemoveEligibility.Eligible;
      }

      int previousLevel = currentLevel - 1;
      if (spec.MinSeverity > previousLevel)
      {
        return RemoveEligibility.NotApplicable;
      }
      if (previousLevel >= spec.MaxSeverity)
      {
        return RemoveEligibility.MustRemoveHigherTierFirst;
      }

      return RemoveEligibility.Eligible;
    }
  }
}
