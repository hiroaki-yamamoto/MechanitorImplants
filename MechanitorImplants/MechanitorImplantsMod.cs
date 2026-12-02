using Verse;

namespace MechanitorImplants
{
  /// <summary>
  /// Entry point for the Mechanitor Implants mod. Captures the mod's
  /// <see cref="ModContentPack"/> so dynamically generated recipes are
  /// properly attributed.
  /// </summary>
  public class MechanitorImplantsMod : Mod
  {
    private static volatile ModContentPack? _modContent;

    /// <summary>
    /// The active <see cref="ModContentPack"/> instance for this mod, or
    /// <c>null</c> if the mod has not been initialized yet.
    /// </summary>
    public static ModContentPack? ModContent => _modContent;

    /// <summary>
    /// Initializes a new instance of <see cref="MechanitorImplantsMod"/>.
    /// </summary>
    /// <param name="content">The mod content pack from RimWorld.</param>
    public MechanitorImplantsMod(ModContentPack content) : base(content)
    {
      _modContent = content;
      // Patch during CreateModClasses (before LoadModXML and
      // DefGenerator.GenerateImpliedDefs_PreResolve);
      // StaticConstructorOnStartup runs too late, after ImpliedRecipeDefs
      // has already completed.
      HarmonyBootstrap.EnsurePatched();
    }
  }
}
