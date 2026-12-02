using Xunit;

namespace MechanitorImplants.Tests
{
  public class ManualRecipeIndexTests
  {
    [Fact]
    public void EmptyIndex_ReturnsFalseForAllQueries()
    {
      ManualRecipeIndex<string, string> index = new();

      Assert.False(index.HasManualInstall("MechlinkImplant", "Mechlink"));
      Assert.False(index.HasManualRemove("MechlinkImplant", "Mechlink"));
    }

    [Fact]
    public void AddInstallAndRemove_AreTrackedIndependently()
    {
      ManualRecipeIndex<string, string> index = new();
      index.AddInstall("ControlSublinkImplant", "ControlSublink");
      index.AddRemove("ControlSublinkImplant", "ControlSublinkHigh");

      Assert.True(
        index.HasManualInstall("ControlSublinkImplant", "ControlSublink"));
      Assert.False(
        index.HasManualRemove("ControlSublinkImplant", "ControlSublink"));

      Assert.False(
        index.HasManualInstall("ControlSublinkImplant", "ControlSublinkHigh"));
      Assert.True(
        index.HasManualRemove("ControlSublinkImplant", "ControlSublinkHigh"));
    }

    [Fact]
    public void DuplicateAdditions_AreIdempotentAndDistinguishPairs()
    {
      ManualRecipeIndex<string, string> index = new();
      index.AddInstall("RemoteRepairerImplant", "RemoteRepairer");
      index.AddInstall("RemoteRepairerImplant", "RemoteRepairer");

      Assert.True(
        index.HasManualInstall("RemoteRepairerImplant", "RemoteRepairer"));
      Assert.False(
        index.HasManualInstall("RemoteRepairerImplant", "RemoteShielder"));
      Assert.False(
        index.HasManualInstall("RemoteShielderImplant", "RemoteRepairer"));
    }

    [Fact]
    public void PopulatedIndex_SupportsConcurrentReadsSafely()
    {
      ManualRecipeIndex<int, int> index = new();
      for (int i = 0; i < 200; i++)
      {
        index.AddInstall(i, i * 10);
        index.AddRemove(i, i * 10 + 1);
      }

      Parallel.For(0, 1000, iteration =>
      {
        int key = iteration % 200;
        Assert.True(index.HasManualInstall(key, key * 10));
        Assert.False(index.HasManualInstall(key, key * 10 + 1));
        Assert.True(index.HasManualRemove(key, key * 10 + 1));
        Assert.False(index.HasManualRemove(key, key * 10));
      });
    }
  }
}
