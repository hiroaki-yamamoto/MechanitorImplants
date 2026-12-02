using Verse;

namespace MechanitorImplants
{
  /// <summary>
  /// Stores immutable resolved implant metadata on dynamically generated
  /// install and remove <see cref="RecipeDef"/> instances so runtime surgery
  /// checks operate without rescanning item comps.
  /// </summary>
  public class MechtechSurgeryExtension : DefModExtension
  {
    /// <summary>The implant item consumed on install or spawned on remove.</summary>
    public ThingDef implantThingDef = null!;

    /// <summary>The linked <see cref="HediffDef"/> added or removed.</summary>
    public HediffDef hediffDef = null!;

    /// <summary>
    /// Target body part definition, or <c>null</c> if the implant targets the
    /// whole pawn.
    /// </summary>
    public BodyPartDef? targetBodyPart;

    /// <summary>Whether repeated installations increment a <see cref="Hediff_Level"/>.</summary>
    public bool canUpgrade;

    /// <summary>Whether an existing matching <see cref="Hediff"/> is required to install.</summary>
    public bool requiresExistingHediff;

    /// <summary>Minimum existing level required by this tier.</summary>
    public float minSeverity;

    /// <summary>Exclusive upper level cap for this tier.</summary>
    public float maxSeverity = float.MaxValue;

    /// <summary>Whether the recipient must be psychically sensitive.</summary>
    public bool requiresPsychicallySensitive;

    /// <summary>Prerequisite <see cref="HediffDef"/> copied from <c>CompProperties_Usable</c>.</summary>
    public HediffDef? userMustHaveHediff;

    /// <summary>Whether this implant represents a mechanitor <c>Mechlink</c>.</summary>
    public bool isMechlink;

    /// <summary>
    /// Builds a pure <see cref="ImplantTierSpec"/> value for transition
    /// eligibility evaluation.
    /// </summary>
    /// <returns>An <see cref="ImplantTierSpec"/> mirroring this extension.</returns>
    public ImplantTierSpec ToTierSpec()
    {
      return new ImplantTierSpec(
        canUpgrade,
        requiresExistingHediff,
        minSeverity,
        maxSeverity,
        hediffDef.maxSeverity);
    }
  }
}
