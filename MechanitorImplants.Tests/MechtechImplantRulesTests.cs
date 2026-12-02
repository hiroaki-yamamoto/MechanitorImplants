using Xunit;

namespace MechanitorImplants.Tests
{
  public class MechtechImplantRulesTests
  {
    private static readonly ImplantTierSpec MechlinkSpec = new(
      CanUpgrade: false,
      RequiresExistingHediff: false,
      MinSeverity: 0f,
      MaxSeverity: float.MaxValue,
      HediffMaxSeverity: 1f);

    private static readonly ImplantTierSpec RemoteRepairerSpec = new(
      CanUpgrade: true,
      RequiresExistingHediff: false,
      MinSeverity: 0f,
      MaxSeverity: float.MaxValue,
      HediffMaxSeverity: 3f);

    private static readonly ImplantTierSpec ControlSublinkSpec = new(
      CanUpgrade: true,
      RequiresExistingHediff: false,
      MinSeverity: 0f,
      MaxSeverity: 3f,
      HediffMaxSeverity: 6f);

    private static readonly ImplantTierSpec ControlSublinkHighSpec = new(
      CanUpgrade: true,
      RequiresExistingHediff: true,
      MinSeverity: 3f,
      MaxSeverity: float.MaxValue,
      HediffMaxSeverity: 6f);

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    [InlineData(false, false, false, false)]
    public void IsQualifyingImplant_RequiresAllThreeConditions(
      bool inMechtechCategory,
      bool hasInstallComp,
      bool hasHediffDef,
      bool expected)
    {
      bool actual = MechtechImplantRules.IsQualifyingImplant(
        inMechtechCategory,
        hasInstallComp,
        hasHediffDef);

      Assert.Equal(expected, actual);
    }

    [Fact]
    public void NonStackableImplant_Mechlink_InstallsOnceAndRemovesCleanly()
    {
      Assert.Equal(
        InstallEligibility.Eligible,
        MechtechImplantRules.EvaluateInstall(false, false, 0, MechlinkSpec));
      Assert.Equal(
        InstallEligibility.AlreadyInstalled,
        MechtechImplantRules.EvaluateInstall(true, false, 1, MechlinkSpec));

      Assert.Equal(
        RemoveEligibility.NotApplicable,
        MechtechImplantRules.EvaluateRemove(
          false, true, false, 0, MechlinkSpec));
      Assert.Equal(
        RemoveEligibility.NotApplicable,
        MechtechImplantRules.EvaluateRemove(
          true, false, false, 1, MechlinkSpec));
      Assert.Equal(
        RemoveEligibility.Eligible,
        MechtechImplantRules.EvaluateRemove(
          true, true, false, 1, MechlinkSpec));
    }

    [Fact]
    public void SingleTierStackable_RemoteRepairer_StacksUpToMaxAndDecrements()
    {
      Assert.Equal(
        InstallEligibility.Eligible,
        MechtechImplantRules.EvaluateInstall(
          false, false, 0, RemoteRepairerSpec));
      Assert.Equal(
        InstallEligibility.Eligible,
        MechtechImplantRules.EvaluateInstall(
          true, true, 1, RemoteRepairerSpec));
      Assert.Equal(
        InstallEligibility.Eligible,
        MechtechImplantRules.EvaluateInstall(
          true, true, 2, RemoteRepairerSpec));
      Assert.Equal(
        InstallEligibility.MaxLevelReached,
        MechtechImplantRules.EvaluateInstall(
          true, true, 3, RemoteRepairerSpec));

      Assert.Equal(
        RemoveEligibility.NotApplicable,
        MechtechImplantRules.EvaluateRemove(
          false, true, false, 0, RemoteRepairerSpec));
      for (int level = 1; level <= 3; level++)
      {
        Assert.Equal(
          RemoveEligibility.Eligible,
          MechtechImplantRules.EvaluateRemove(
            true, true, true, level, RemoteRepairerSpec));
      }
    }

    [Fact]
    public void ControlSublinkStandard_EnforcesTierCapAndDescendingRemoval()
    {
      Assert.Equal(
        InstallEligibility.Eligible,
        MechtechImplantRules.EvaluateInstall(
          false, false, 0, ControlSublinkSpec));
      Assert.Equal(
        InstallEligibility.Eligible,
        MechtechImplantRules.EvaluateInstall(
          true, true, 1, ControlSublinkSpec));
      Assert.Equal(
        InstallEligibility.Eligible,
        MechtechImplantRules.EvaluateInstall(
          true, true, 2, ControlSublinkSpec));
      for (int level = 3; level <= 6; level++)
      {
        Assert.Equal(
          InstallEligibility.MaxLevelReached,
          MechtechImplantRules.EvaluateInstall(
            true, true, level, ControlSublinkSpec));
      }

      Assert.Equal(
        RemoveEligibility.NotApplicable,
        MechtechImplantRules.EvaluateRemove(
          false, true, false, 0, ControlSublinkSpec));
      for (int level = 1; level <= 3; level++)
      {
        Assert.Equal(
          RemoveEligibility.Eligible,
          MechtechImplantRules.EvaluateRemove(
            true, true, true, level, ControlSublinkSpec));
      }
      for (int level = 4; level <= 6; level++)
      {
        Assert.Equal(
          RemoveEligibility.MustRemoveHigherTierFirst,
          MechtechImplantRules.EvaluateRemove(
            true, true, true, level, ControlSublinkSpec));
      }
    }

    [Fact]
    public void ControlSublinkHigh_RequiresLevel3AndOnlyRemovesLevels4To6()
    {
      Assert.Equal(
        InstallEligibility.RequiresExistingHediff,
        MechtechImplantRules.EvaluateInstall(
          false, false, 0, ControlSublinkHighSpec));
      Assert.Equal(
        InstallEligibility.BelowMinLevel,
        MechtechImplantRules.EvaluateInstall(
          true, true, 1, ControlSublinkHighSpec));
      Assert.Equal(
        InstallEligibility.BelowMinLevel,
        MechtechImplantRules.EvaluateInstall(
          true, true, 2, ControlSublinkHighSpec));
      for (int level = 3; level <= 5; level++)
      {
        Assert.Equal(
          InstallEligibility.Eligible,
          MechtechImplantRules.EvaluateInstall(
            true, true, level, ControlSublinkHighSpec));
      }
      Assert.Equal(
        InstallEligibility.MaxLevelReached,
        MechtechImplantRules.EvaluateInstall(
          true, true, 6, ControlSublinkHighSpec));

      Assert.Equal(
        RemoveEligibility.NotApplicable,
        MechtechImplantRules.EvaluateRemove(
          false, true, false, 0, ControlSublinkHighSpec));
      for (int level = 1; level <= 3; level++)
      {
        Assert.Equal(
          RemoveEligibility.NotApplicable,
          MechtechImplantRules.EvaluateRemove(
            true, true, true, level, ControlSublinkHighSpec));
      }
      for (int level = 4; level <= 6; level++)
      {
        Assert.Equal(
          RemoveEligibility.Eligible,
          MechtechImplantRules.EvaluateRemove(
            true, true, true, level, ControlSublinkHighSpec));
      }
    }

    [Fact]
    public void ThreeTierCustomImplants_InstallAscendingAndRemoveDescending()
    {
      ImplantTierSpec tier1 = new(true, false, 0f, 2f, 6f);
      ImplantTierSpec tier2 = new(true, true, 2f, 4f, 6f);
      ImplantTierSpec tier3 = new(true, true, 4f, 6f, 6f);
      ImplantTierSpec[] tiers = [tier1, tier2, tier3];

      // At every level L in 0..5, exactly one tier can install (L -> L+1).
      for (int level = 0; level < 6; level++)
      {
        int eligibleCount = 0;
        for (int t = 0; t < tiers.Length; t++)
        {
          InstallEligibility res = MechtechImplantRules.EvaluateInstall(
            level > 0,
            level > 0,
            level,
            tiers[t]);
          if (res == InstallEligibility.Eligible)
          {
            eligibleCount++;
            Assert.Equal(level / 2, t);
          }
        }
        Assert.Equal(1, eligibleCount);
      }

      // At every level L' in 1..6, exactly one tier can remove (L' -> L'-1),
      // and all lower tiers report MustRemoveHigherTierFirst.
      for (int level = 1; level <= 6; level++)
      {
        int expectedTier = (level - 1) / 2;
        for (int t = 0; t < tiers.Length; t++)
        {
          RemoveEligibility res = MechtechImplantRules.EvaluateRemove(
            true,
            true,
            true,
            level,
            tiers[t]);
          if (t == expectedTier)
          {
            Assert.Equal(RemoveEligibility.Eligible, res);
          }
          else if (t < expectedTier)
          {
            Assert.Equal(RemoveEligibility.MustRemoveHigherTierFirst, res);
          }
          else
          {
            Assert.Equal(RemoveEligibility.NotApplicable, res);
          }
        }
      }
    }

    [Fact]
    public void FractionalMaxSeverity_RemovalIsExactInverseOfInstall()
    {
      ImplantTierSpec spec = new(true, false, 0f, 3.5f, 6f);

      for (int level = 0; level < 6; level++)
      {
        bool canInstall = MechtechImplantRules.EvaluateInstall(
          level > 0,
          level > 0,
          level,
          spec) == InstallEligibility.Eligible;
        bool canRemove = MechtechImplantRules.EvaluateRemove(
          true,
          true,
          true,
          level + 1,
          spec) == RemoveEligibility.Eligible;

        Assert.Equal(canInstall, canRemove);
      }
    }

    [Fact]
    public void NonLevelHediffWithUpgradeFlag_RejectsInstallAllowsRemove()
    {
      Assert.Equal(
        InstallEligibility.IncompatibleHediffType,
        MechtechImplantRules.EvaluateInstall(
          true, false, 1, ControlSublinkSpec));
      Assert.Equal(
        RemoveEligibility.Eligible,
        MechtechImplantRules.EvaluateRemove(
          true, true, false, 1, ControlSublinkSpec));
    }

    [Fact]
    public void BoundarySeverities_EnforceZeroAndNonPositiveLimits()
    {
      ImplantTierSpec zeroCapSpec = new(true, false, 0f, 0f, 6f);
      ImplantTierSpec zeroHediffCapSpec = new(true, false, 0f, 3f, 0f);
      ImplantTierSpec positiveMinNoReqSpec = new(true, false, 2f, 4f, 6f);

      Assert.Equal(
        InstallEligibility.MaxLevelReached,
        MechtechImplantRules.EvaluateInstall(false, false, 0, zeroCapSpec));
      Assert.Equal(
        InstallEligibility.MaxLevelReached,
        MechtechImplantRules.EvaluateInstall(
          false, false, 0, zeroHediffCapSpec));
      Assert.Equal(
        InstallEligibility.BelowMinLevel,
        MechtechImplantRules.EvaluateInstall(
          false, false, 0, positiveMinNoReqSpec));

      Assert.Equal(
        RemoveEligibility.NotApplicable,
        MechtechImplantRules.EvaluateRemove(true, true, true, 0, zeroCapSpec));
      Assert.Equal(
        RemoveEligibility.NotApplicable,
        MechtechImplantRules.EvaluateRemove(true, true, true, 1, zeroCapSpec));
      Assert.Equal(
        RemoveEligibility.NotApplicable,
        MechtechImplantRules.EvaluateRemove(
          true, true, true, 1, positiveMinNoReqSpec));
    }

    [Fact]
    public void EvaluateInstallAndRemove_AreThreadSafeUnderParallelExecution()
    {
      Parallel.For(0, 1000, i =>
      {
        int level = i % 7;
        bool hasHediff = level > 0;
        InstallEligibility stdInstall = MechtechImplantRules.EvaluateInstall(
          hasHediff, hasHediff, level, ControlSublinkSpec);
        RemoveEligibility stdRemove = MechtechImplantRules.EvaluateRemove(
          hasHediff, true, hasHediff, level, ControlSublinkSpec);

        if (level < 3)
        {
          Assert.Equal(InstallEligibility.Eligible, stdInstall);
        }
        else
        {
          Assert.Equal(InstallEligibility.MaxLevelReached, stdInstall);
        }

        if (level == 0)
        {
          Assert.Equal(RemoveEligibility.NotApplicable, stdRemove);
        }
        else if (level <= 3)
        {
          Assert.Equal(RemoveEligibility.Eligible, stdRemove);
        }
        else
        {
          Assert.Equal(RemoveEligibility.MustRemoveHigherTierFirst, stdRemove);
        }
      });
    }
  }
}
