namespace MechanitorImplants
{
  /// <summary>
  /// Hash-indexed lookup of manually defined (non-generated) install and
  /// remove recipes so duplicate detection runs in O(1) time per implant
  /// rather than rescanning all recipes.
  /// </summary>
  /// <typeparam name="THediff">Hediff identifier type.</typeparam>
  /// <typeparam name="TThing">Implant item identifier type.</typeparam>
  /// <remarks>
  /// Populate during recipe generation on a single thread; once populated,
  /// concurrent read queries (<see cref="HasManualInstall"/> and
  /// <see cref="HasManualRemove"/>) are thread-safe.
  /// </remarks>
  internal sealed class ManualRecipeIndex<THediff, TThing>
    where THediff : notnull
    where TThing : notnull
  {
    private readonly HashSet<(THediff Hediff, TThing Thing)> _installKeys = [];
    private readonly HashSet<(THediff Hediff, TThing Thing)> _removeKeys = [];

    /// <summary>
    /// Records a manual install recipe pairing <paramref name="hediff"/> with
    /// ingredient <paramref name="thing"/>.
    /// </summary>
    public void AddInstall(THediff hediff, TThing thing)
    {
      _installKeys.Add((hediff, thing));
    }

    /// <summary>
    /// Records a manual remove recipe pairing <paramref name="hediff"/> with
    /// hyperlinked implant <paramref name="thing"/>.
    /// </summary>
    public void AddRemove(THediff hediff, TThing thing)
    {
      _removeKeys.Add((hediff, thing));
    }

    /// <summary>
    /// Returns true if a manual install recipe already exists for
    /// (<paramref name="hediff"/>, <paramref name="thing"/>).
    /// </summary>
    public bool HasManualInstall(THediff hediff, TThing thing)
    {
      return _installKeys.Contains((hediff, thing));
    }

    /// <summary>
    /// Returns true if a manual remove recipe already exists for
    /// (<paramref name="hediff"/>, <paramref name="thing"/>).
    /// </summary>
    public bool HasManualRemove(THediff hediff, TThing thing)
    {
      return _removeKeys.Contains((hediff, thing));
    }
  }
}
