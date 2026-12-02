using RimWorld;
using Verse;

namespace MechanitorImplants
{
  /// <summary>
  /// Shared stateless base worker for mechanitor implant install and remove
  /// surgeries. Delegates <c>AvailableOnNow</c> directly to
  /// <see cref="Recipe_Surgery"/> so the Operations menu can render disabled
  /// <see cref="AvailableReport"/> reasons.
  /// </summary>
  public abstract class Recipe_MechtechImplantSurgery : Recipe_Surgery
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
        || GetExtension(recipe) is not { } ext)
      {
        return false;
      }

      return EvaluateAvailability(pawn, part, ext);
    }

    /// <inheritdoc />
    public override bool CompletableEver(Pawn surgeryTarget)
    {
      return base.CompletableEver(surgeryTarget)
        && AvailableReport(surgeryTarget, null).Accepted;
    }

    /// <summary>
    /// Evaluates surgery-specific availability for a validated
    /// <paramref name="pawn"/> and resolved <paramref name="ext"/>.
    /// </summary>
    protected abstract AcceptanceReport EvaluateAvailability(
      Pawn pawn,
      BodyPartRecord? part,
      MechtechSurgeryExtension ext);

    /// <summary>
    /// Retrieves the <see cref="MechtechSurgeryExtension"/> attached to
    /// <paramref name="recipeDef"/>, if present.
    /// </summary>
    protected static MechtechSurgeryExtension? GetExtension(
      RecipeDef recipeDef)
    {
      return recipeDef.GetModExtension<MechtechSurgeryExtension>();
    }
  }
}
