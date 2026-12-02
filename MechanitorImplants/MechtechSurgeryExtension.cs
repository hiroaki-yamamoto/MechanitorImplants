using RimWorld;
using Verse;

namespace MechanitorImplants
{
  /// <summary>
  /// Stores immutable resolved implant metadata on dynamically generated
  /// install and remove <see cref="RecipeDef"/> instances so runtime surgery
  /// checks operate in O(1) time without rescanning item comps and are safe
  /// for concurrent read access across threads.
  /// </summary>
  public sealed class MechtechSurgeryExtension : DefModExtension
  {
    /// <summary>
    /// The implant item consumed on install or spawned on remove.
    /// </summary>
    public readonly ThingDef implantThingDef;

    /// <summary>The linked <see cref="HediffDef"/> added or removed.</summary>
    public readonly HediffDef hediffDef;

    /// <summary>
    /// Target body part definition, or <c>null</c> if the implant targets the
    /// whole pawn.
    /// </summary>
    public readonly BodyPartDef? targetBodyPart;

    /// <summary>
    /// Whether repeated installations increment a <see cref="Hediff_Level"/>.
    /// </summary>
    public readonly bool canUpgrade;

    /// <summary>
    /// Whether an existing matching <see cref="Hediff"/> is required to
    /// install.
    /// </summary>
    public readonly bool requiresExistingHediff;

    /// <summary>Minimum existing level required by this tier.</summary>
    public readonly float minSeverity;

    /// <summary>Exclusive upper level cap for this tier.</summary>
    public readonly float maxSeverity;

    /// <summary>Whether the recipient must be psychically sensitive.</summary>
    public readonly bool requiresPsychicallySensitive;

    /// <summary>
    /// Prerequisite <see cref="HediffDef"/> copied from
    /// <c>CompProperties_Usable</c>.
    /// </summary>
    public readonly HediffDef? userMustHaveHediff;

    /// <summary>
    /// Whether this implant represents a mechanitor <c>Mechlink</c>.
    /// </summary>
    public readonly bool isMechlink;

    /// <summary>
    /// Cached install sound from <c>CompProperties_UseEffectPlaySound</c>, or
    /// <c>null</c> if none is configured.
    /// </summary>
    public readonly SoundDef? soundOnUsed;

    /// <summary>
    /// Cached quest grant properties from
    /// <c>CompProperties_UseEffectGiveQuest</c>, or <c>null</c> if none is
    /// configured.
    /// </summary>
    public readonly CompProperties_UseEffectGiveQuest? giveQuestProps;

    private readonly ImplantTierSpec _tierSpec;

    /// <summary>
    /// Initializes an immutable <see cref="MechtechSurgeryExtension"/> from
    /// resolved def metadata.
    /// </summary>
    public MechtechSurgeryExtension(
      ThingDef implantThingDef,
      HediffDef hediffDef,
      BodyPartDef? targetBodyPart,
      bool canUpgrade,
      bool requiresExistingHediff,
      float minSeverity,
      float maxSeverity,
      bool requiresPsychicallySensitive,
      HediffDef? userMustHaveHediff,
      bool isMechlink,
      SoundDef? soundOnUsed,
      CompProperties_UseEffectGiveQuest? giveQuestProps)
    {
      this.implantThingDef = implantThingDef;
      this.hediffDef = hediffDef;
      this.targetBodyPart = targetBodyPart;
      this.canUpgrade = canUpgrade;
      this.requiresExistingHediff = requiresExistingHediff;
      this.minSeverity = minSeverity;
      this.maxSeverity = maxSeverity;
      this.requiresPsychicallySensitive = requiresPsychicallySensitive;
      this.userMustHaveHediff = userMustHaveHediff;
      this.isMechlink = isMechlink;
      this.soundOnUsed = soundOnUsed;
      this.giveQuestProps = giveQuestProps;
      _tierSpec = new ImplantTierSpec(
        canUpgrade,
        requiresExistingHediff,
        minSeverity,
        maxSeverity,
        hediffDef.maxSeverity);
    }

    /// <summary>
    /// Returns the cached immutable <see cref="ImplantTierSpec"/> value for
    /// transition eligibility evaluation.
    /// </summary>
    public ImplantTierSpec ToTierSpec() => _tierSpec;
  }
}
