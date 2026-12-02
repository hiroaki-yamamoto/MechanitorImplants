---
id: spec
title: MechanitorImplants Detailed Specification
source: .agents/memories/requirements.md
target_rimworld_version: 1.7.5026
target_framework: net10.0
---

# MechanitorImplants Detailed Specification

## 1. Overview

### 1.1 Purpose
**MechanitorImplants** is a RimWorld mod (requiring the **Biotech** DLC) that enables mechanitor implants to be **surgically installed** and **surgically removed** via a Pawn's **Health → Operations** tab, behaving identically to standard RimWorld surgical implants while preserving all mechanitor tier, stacking, and prerequisite mechanics.

### 1.2 Scope
In scope:
- Automatic discovery of all `ThingDef` items belonging to the `Body Parts/Mechtech` (`BodyPartsMechtech`) category that grant a linked `HediffDef` upon normal installation (`CompProperties_UseEffectInstallImplant`), including items added by third-party mods.
- Dynamic generation of surgical installation and surgical removal `RecipeDef`s for every qualifying implant.
- Custom `Recipe_Surgery` workers handling:
  - Standard surgical installation mechanics (anesthesia, medicine, surgery success/failure, violation checks, tales).
  - Stackable `Hediff_Level` implants (incrementing stack level by +1 on install, decrementing by -1 on remove, removing the `Hediff` when level reaches 0).
  - Tiered implants sharing a single `HediffDef` (e.g., `ControlSublink` for levels 1–3 and `ControlSublinkHigh` for levels 4–6), including strict **descending-order removal** enforcement.
  - `Mechlink`-specific behavior (psychic sensitivity check, mechanitor component lifecycle, confirmation warnings, starting-mech quest state).

Out of scope:
- Modifying self-installation (`CompUsableImplant`) behavior.
- Modifying crafting recipes (`TableMachining` / `recipeMaker`) of mechanitor implants.
- Supporting non-humanlike pawns (unless a third-party mod defines a race with `race.Humanlike == true`).

---

## 2. Target Environment & Mod Structure

### 2.1 Runtime & Dependencies
- **RimWorld Version**: 1.7 (`1.7.5026 rev1164`, running on `.NET 10`; compiled against `Krafs.Rimworld.Ref` `1.7.5014-unstable`).
- **Required DLC**: `Ludeon.RimWorld.Biotech` (provides `Hediff_Mechlink`, `Hediff_Level` mechanitor implants, and mechanitor mechanics).
- **Required Mod Dependency**: `brrainz.harmony` (`0Harmony.dll`; compiled against `Lib.Harmony` `3.0.0-rc.8` with `ExcludeAssets="runtime"`) for patching `RecipeDefGenerator.ImpliedRecipeDefs` cleanly during def generation.
- **C# Target Framework**: `net10.0` (matching `MechanitorImplants/MechanitorImplants.csproj`, with `InternalsVisibleTo("MechanitorImplants.Tests")`).

### 2.2 Mod Directory Layout
```text
MechanitorImplants/
├── LoadFolders.xml                                    # Maps v1.7 load folders ("/" and "1.7")
├── MechanitorImplants.slnx                            # Solution containing mod and test projects
├── 1.7/
│   └── Assemblies/
│       └── MechanitorImplants.dll                     # Compiled Release assembly
├── About/
│   └── About.xml                                      # Mod metadata, packageId (hyamamoto.MechanitorImplants), supportedVersions (1.7), modDependencies, loadAfter
├── Languages/
│   ├── English/
│   │   └── Keyed/
│   │       └── MechanitorImplants.xml
│   └── Japanese/
│       └── Keyed/
│           └── MechanitorImplants.xml
├── MechanitorImplants/                                # C# mod project (net10.0)
│   ├── MechanitorImplants.csproj
│   ├── MechanitorImplantsMod.cs
│   ├── HarmonyBootstrap.cs
│   ├── ManualRecipeIndex.cs
│   ├── MechtechImplantRules.cs
│   ├── MechtechRecipeGenerator.cs
│   ├── MechtechSurgeryExtension.cs
│   ├── MechtechSurgeryUtility.cs
│   ├── Recipe_MechtechImplantSurgery.cs
│   ├── Recipe_InstallMechtechImplant.cs
│   └── Recipe_RemoveMechtechImplant.cs
└── MechanitorImplants.Tests/                          # xUnit test project (net10.0)
    ├── MechanitorImplants.Tests.csproj
    ├── HarmonyBootstrapTests.cs
    ├── ManualRecipeIndexTests.cs
    └── MechtechImplantRulesTests.cs
```

### 2.3 Reference Vanilla Definitions (Biotech 1.7)
The table below lists all qualifying vanilla Biotech implants verified in `Data/Biotech/Defs/HediffDefs/Hediffs_Mechanitor.xml`:

| Implant `ThingDef` | Linked `HediffDef` | `Hediff` Class | `bodyPart` | `canUpgrade` | `requiresExistingHediff` | `minSeverity` | `maxSeverity` (Comp / Hediff) | `userMustHaveHediff` | `requiresPsychicallySensitive` |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `Mechlink` | `MechlinkImplant` | `Hediff_Mechlink` | `Brain` | `false` | `false` | `0` | `float.MaxValue` / `1` | `null` | `true` |
| `ControlSublink` | `ControlSublinkImplant` | `Hediff_Level` | `Brain` | `true` | `false` | `0` | `3` / `6` | `MechlinkImplant` | `false` |
| `ControlSublinkHigh` | `ControlSublinkImplant` | `Hediff_Level` | `Brain` | `true` | `true` | `3` | `float.MaxValue` / `6` | `MechlinkImplant` | `false` |
| `RemoteRepairer` | `RemoteRepairerImplant` | `Hediff_Level` | `Brain` | `true` | `false` | `0` | `float.MaxValue` / `3` | `MechlinkImplant` | `false` |
| `MechFormfeeder` | `MechFormfeederImplant` | `Hediff_Level` | `Brain` | `true` | `false` | `0` | `float.MaxValue` / `6` | `MechlinkImplant` | `false` |
| `RemoteShielder` | `RemoteShielderImplant` | `Hediff_Level` | `Brain` | `true` | `false` | `0` | `float.MaxValue` / `3` | `MechlinkImplant` | `false` |
| `RepairProbe` | `RepairProbeImplant` | `Hediff_Level` | `Brain` | `true` | `false` | `0` | `float.MaxValue` / `6` | `MechlinkImplant` | `false` |

> **Important vanilla observation**: None of the vanilla mechanitor `HediffDef`s define `<spawnThingOnRemoved>`. Furthermore, `ControlSublink` and `ControlSublinkHigh` share the single `HediffDef` `ControlSublinkImplant`. Therefore, item extraction cannot rely on `HediffDef.spawnThingOnRemoved` or vanilla `Recipe_RemoveImplant`; each generated removal recipe must explicitly track and spawn its own `ThingDef`.

---

## 3. Implant Qualification Criteria

A `ThingDef` qualifies for surgical install and remove recipe generation if and only if **all** of the following conditions hold:

1. **Category Membership (`Body Parts/Mechtech`)**:
   - Let `mechtechCategory` be `DefDatabase<ThingCategoryDef>.GetNamedSilentFail("BodyPartsMechtech")`.
   - `mechtechCategory != null && thingDef.IsWithinCategory(mechtechCategory)` must be `true`.
   - Using `IsWithinCategory` handles both direct membership (`<li>BodyPartsMechtech</li>`) and any modded sub-categories whose parent is `BodyPartsMechtech`.
2. **Linked Implant Hediff**:
   - `CompProperties_UseEffectInstallImplant installProps = thingDef.GetCompProperties<CompProperties_UseEffectInstallImplant>();`
   - `installProps != null && installProps.hediffDef != null`.
   - Using `GetCompProperties<CompProperties_UseEffectInstallImplant>()` supports both `CompUseEffect_InstallImplant` and subclasses such as `CompUseEffect_InstallImplantMechlink` or custom modded subclasses.

Non-implant items in `BodyPartsMechtech` (if any exist without `CompProperties_UseEffectInstallImplant` or with a null `hediffDef`) are safely ignored.

---

## 4. Dynamic Recipe Generation

### 4.1 Lifecycle Integration
- **Entry Point & Patching**:
  - `MechanitorImplantsMod(ModContentPack content)` captures `ModContent` and calls `HarmonyBootstrap.EnsurePatched()` during `CreateModClasses` (before `LoadModXML` and `DefGenerator.GenerateImpliedDefs_PreResolve`). `[StaticConstructorOnStartup]` is intentionally **not** used because it runs after `ImpliedRecipeDefs`.
  - `HarmonyBootstrap.EnsurePatched()` uses a `Lock` (`PatchLock`) with double-checked locking (`_patched`) and Harmony ID `"hyamamoto.MechanitorImplants"` to attach a `Postfix` (`ImpliedRecipeDefsPostfix`) on `RimWorld.RecipeDefGenerator.ImpliedRecipeDefs(bool hotReload)`.
  - Target and postfix `MethodInfo`s are resolved via strongly-typed delegates rather than `AccessTools.Method` string reflection.
- **Rationale**:
  - `DefGenerator.GenerateImpliedDefs_PreResolve(bool hotReload)` invokes `RecipeDefGenerator.ImpliedRecipeDefs(hotReload)` **after** XML cross-references are resolved (`ResolveAllWantedCrossReferences`) and **before** `ResolveReferences()`, `ShortHashGiver`, and lazy caching of `ThingDef.AllRecipes` (`allRecipesCached`).
  - Returning generated `RecipeDef`s from `ImpliedRecipeDefs` ensures `DefGenerator.AddImpliedDef` registers them identically to vanilla implied recipes and cleanly supports `hotReload = true`.
- **Guards**:
  - If `!ModsConfig.BiotechActive`, yield nothing.
  - If `BodyPartsMechtech` is not found in `DefDatabase<ThingCategoryDef>`, yield nothing.
  - If no humanlike `ThingDef`s (`td.race?.Humanlike == true`) or no qualifying implants are found, yield nothing.

### 4.2 Naming, Idempotency & Third-Party Duplicate Detection
For each qualifying `ThingDef`:
- **Install Recipe `defName`**: `MechanitorImplants_Install_{thingDef.defName}`
- **Remove Recipe `defName`**: `MechanitorImplants_Remove_{thingDef.defName}`
- If `hotReload == true`, look up an existing `RecipeDef` via `DefDatabase<RecipeDef>.GetNamedSilentFail(defName)` and update/reuse it in place instead of allocating a duplicate.
- **Third-Party Duplicate Check (`ManualRecipeIndex<HediffDef, ThingDef>`)**:
  - `MechtechRecipeGenerator.BuildManualRecipeIndex` performs a single pass over `DefDatabase<RecipeDef>.AllDefsListForReading` for non-generated recipes (`!recipe.generated`) whose `addsHediff` or `removesHediff` belongs to the discovered `qualifyingHediffs` set, enabling $O(1)$ lookup per implant:
    - **Install**: Because `ThingFilter.ResolveReferences` has not yet run on XML-loaded third-party recipes during `ImpliedRecipeDefs`, `ThingFilter.AllowedThingDefs` may be empty. `IndexManualInstallIngredients` therefore indexes both `filter.AllowedThingDefs` (when `filter.AllowedDefCount > 0`) and the unresolved `ThingFilter.thingDefs` field (accessed via `AccessTools.FieldRefAccess<ThingFilter, List<ThingDef>?>("thingDefs")`) for each ingredient in `recipe.ingredients`. If `(extension.hediffDef, thingDef)` is present, `MechanitorImplants_Install_{thingDef.defName}` is skipped. (Category filters on unresolved recipes are not reflected.)
    - **Remove**: Indexes every `ThingDef` present in `recipe.descriptionHyperlinks` on non-generated recipes with matching `removesHediff`. If `(extension.hediffDef, thingDef)` is present, `MechanitorImplants_Remove_{thingDef.defName}` is skipped.

### 4.3 `MechtechSurgeryExtension` (`DefModExtension`)
Each generated `RecipeDef` attaches an immutable `MechtechSurgeryExtension` instance (all public instance fields are `readonly`) caching resolved metadata and an `ImplantTierSpec` (`ToTierSpec()`), so runtime checks run in $O(1)$ without re-scanning comps:

| Field | Type | Description |
| --- | --- | --- |
| `implantThingDef` | `ThingDef` | The implant item consumed by install or spawned by remove. |
| `hediffDef` | `HediffDef` | The linked `HediffDef` applied or removed. |
| `targetBodyPart` | `BodyPartDef?` | Resolved from `installProps.bodyPart ?? installProps.hediffDef.defaultInstallPart`. May be `null` if a modded implant targets the whole pawn. |
| `canUpgrade` | `bool` | Copied from `installProps.canUpgrade`. |
| `requiresExistingHediff` | `bool` | Copied from `installProps.requiresExistingHediff`. |
| `minSeverity` | `float` | Copied from `installProps.minSeverity` (vanilla default `0f`). |
| `maxSeverity` | `float` | Copied from `installProps.maxSeverity` (vanilla default `float.MaxValue`). |
| `requiresPsychicallySensitive` | `bool` | Copied from `installProps.requiresPsychicallySensitive`. |
| `userMustHaveHediff` | `HediffDef?` | Copied from `thingDef.GetCompProperties<CompProperties_Usable>()?.userMustHaveHediff`. |
| `isMechlink` | `bool` | `true` if `typeof(Mechlink).IsAssignableFrom(thingDef.thingClass)` or `installProps.hediffDef == HediffDefOf.MechlinkImplant`. |
| `soundOnUsed` | `SoundDef?` | Cached from `thingDef.GetCompProperties<CompProperties_UseEffectPlaySound>()?.soundOnUsed`. |
| `giveQuestProps` | `CompProperties_UseEffectGiveQuest?` | Cached from `thingDef.GetCompProperties<CompProperties_UseEffectGiveQuest>()`. |

### 4.4 Generated `RecipeDef` Field Matrix
All generated recipes mirror vanilla `SurgeryFlesh`, `SurgeryInstallImplantBase`, and `SurgeryRemoveImplantBase` (`Data/Core/Defs/HediffDefs/BodyParts/Hediffs_BodyParts_Base.xml` & `Recipes_Surgery_Misc.xml`):

| Property | Install Recipe (`MechanitorImplants_Install_*`) | Remove Recipe (`MechanitorImplants_Remove_*`) |
| --- | --- | --- |
| `workerClass` | `typeof(Recipe_InstallMechtechImplant)` | `typeof(Recipe_RemoveMechtechImplant)` |
| `label` | `"MechanitorImplants_InstallLabel".Translate(thingDef.label)` (e.g. `install {0}`) | `"MechanitorImplants_RemoveLabel".Translate(thingDef.label)` (e.g. `remove {0}`) |
| `description` | `"MechanitorImplants_InstallDesc".Translate(thingDef.label)` (e.g. `Install {0}.`) | `"MechanitorImplants_RemoveDesc".Translate(thingDef.label)` (e.g. `Remove {0}.`) |
| `jobString` | `"MechanitorImplants_InstallJob".Translate(thingDef.label)` (e.g. `Installing {0}.`) | `"MechanitorImplants_RemoveJob".Translate(thingDef.label)` (e.g. `Removing {0}.`) |
| `effectWorking` | `EffecterDefOf.Surgery` | `EffecterDefOf.Surgery` |
| `soundWorking` | `SoundDefOf.Recipe_Surgery` | `SoundDefOf.Recipe_Surgery` |
| `workSpeedStat` | `StatDef` `"MedicalOperationSpeed"` | `StatDef` `"MedicalOperationSpeed"` |
| `workSkill` | `SkillDefOf.Medicine` | `SkillDefOf.Medicine` |
| `workSkillLearnFactor` | `16f` | `16f` |
| `surgeryOutcomeEffect` | `SurgeryOutcomeEffectDef` `"SurgeryOutcomeBase"` | `SurgeryOutcomeEffectDef` `"SurgeryOutcomeBase"` |
| `workAmount` | `2500f` | `2500f` |
| `skillRequirements` | `[Medicine >= 5]` | `[Medicine >= 5]` |
| `developmentalStageFilter` | `DevelopmentalStage.Child \| DevelopmentalStage.Adult` | `null` (matches `SurgeryRemoveImplantBase`) |
| `isViolation` | `false` | `true` |
| `recipeUsers` | Copy of all `ThingDef`s where `td.race?.Humanlike == true` (covers `Human`, `CreepJoiner`, and modded humanlikes) | Copy of all `ThingDef`s where `td.race?.Humanlike == true` |
| `targetsBodyPart` | `targetBodyPart != null` | `targetBodyPart != null` |
| `appliedOnFixedBodyParts` | `[targetBodyPart]` if non-null; else `[]` (empty list) | `[targetBodyPart]` if non-null; else `[]` (empty list) |
| `addsHediff` | `extension.hediffDef` | `null` |
| `removesHediff` | `null` | `extension.hediffDef` |
| `ingredients` | 1) Pre-expanded `Medicine` defs × `2` (`customSummary = medicineCategory.label`)<br>2) `thingDef` × `1` | 1) Pre-expanded `Medicine` defs × `1` (`customSummary = medicineCategory.label`) |
| `fixedIngredientFilter` | Explicitly allows all `Medicine`-category `ThingDef`s and `thingDef` | Explicitly allows all `Medicine`-category `ThingDef`s |
| `defaultIngredientFilter` | `null` | `null` |
| `dontShowIfAnyIngredientMissing` | `false` (matches `SurgeryInstallImplantBase`) | `false` |
| `uiIconThing` | `thingDef` (assigned via `AccessTools.FieldRefAccess`) | `thingDef` (assigned via `AccessTools.FieldRefAccess`) |
| `descriptionHyperlinks` | `[thingDef, extension.hediffDef]` | `[thingDef, extension.hediffDef]` |
| `modContentPack` | `MechanitorImplantsMod.ModContent` | `MechanitorImplantsMod.ModContent` |
| `modExtensions` | `[extension]` | `[extension]` |

> **Note on `recipeUsers`**: Collecting all `ThingDef`s with `td.race?.Humanlike == true` at generation time ensures `Human`, Anomaly's `CreepJoiner`, and any modded humanlike races automatically receive the surgery recipes without hardcoding `DefName`s.

---

## 5. Mathematical Model for Tiered & Stacked Implants

Implemented in `MechtechImplantRules` using `ImplantTierSpec(CanUpgrade, RequiresExistingHediff, MinSeverity, MaxSeverity, HediffMaxSeverity)`.
Let a `Hediff` instance $h$ on the target body part have current integer level $L \ge 0$ (where $L = 0$ if $h$ is absent, $L = 1$ if $h$ is not a `Hediff_Level`, and $L = h_{\text{level}}.\text{level}$ if $h$ is a `Hediff_Level`).
Let `effMax` be $\min(\text{spec.MaxSeverity},\ \text{spec.HediffMaxSeverity})$.

### 5.1 Installation Transition ($L \to L + 1$)
`MechtechImplantRules.EvaluateInstall` returns `InstallEligibility`:
- If $h$ is absent:
  - `spec.RequiresExistingHediff` → `RequiresExistingHediff`
  - Else if `spec.MinSeverity > 0f` → `BelowMinLevel`
  - Else if `effMax <= 0f` → `MaxLevelReached`
  - Else → `Eligible`
- If $h$ is present:
  - `!spec.CanUpgrade` → `AlreadyInstalled`
  - Else if $h$ is not `Hediff_Level` → `IncompatibleHediffType`
  - Else if `L >= effMax` → `MaxLevelReached`
  - Else if `L < spec.MinSeverity` → `BelowMinLevel`
  - Else → `Eligible`

### 5.2 Removal Transition ($L' \to L' - 1$)
Removing implant $T$ from state $L'$ is the **exact inverse** of installing $T$ from $L = L' - 1 \to L'$ (checked against `spec.MaxSeverity`). `MechtechImplantRules.EvaluateRemove` returns `RemoveEligibility` (`Eligible`, `NotApplicable`, or `MustRemoveHigherTierFirst`):
- If $h$ is absent or `!h.Visible` → `NotApplicable`.
- If `!spec.CanUpgrade` or $h$ is not `Hediff_Level` → `Eligible`.
- If $L' \le 0$ → `NotApplicable`.
- If $L' = 1$:
  - If `spec.RequiresExistingHediff || spec.MinSeverity > 0f || spec.MaxSeverity <= 0f` → `NotApplicable`; else → `Eligible`.
- If $L' \ge 2$, let `previousLevel = L' - 1`:
  - If `spec.MinSeverity > previousLevel` → `NotApplicable` (higher-tier implant does not apply at lower level).
  - If `previousLevel >= spec.MaxSeverity` → `MustRemoveHigherTierFirst` (lower-tier implant is blocked while a higher tier is active).
  - Else → `Eligible`.

### 5.3 Verification on Vanilla `ControlSublink` vs `ControlSublinkHigh`

| Current `ControlSublinkImplant` Level ($L'$) | `Remove control sublink (standard)` (`requiresExisting=false`, `min=0`, `max=3`) | `Remove control sublink (high)` (`requiresExisting=true`, `min=3`, `max=∞`) |
| --- | --- | --- |
| `0` (None) | Hidden (`NotApplicable`) | Hidden (`NotApplicable`) |
| `1` | **Eligible** ($1 \to 0$, removes Hediff, drops `ControlSublink`) | Hidden (`NotApplicable`: `requiresExistingHediff`, $L'=1$) |
| `2` | **Eligible** ($2 \to 1$, drops `ControlSublink`) | Hidden (`NotApplicable`: $L'-1 = 1 < 3$) |
| `3` | **Eligible** ($3 \to 2$, drops `ControlSublink`) | Hidden (`NotApplicable`: $L'-1 = 2 < 3$) |
| `4` | **Blocked** (`MustRemoveHigherTierFirst`: $L'-1 = 3 \ge 3$) | **Eligible** ($4 \to 3$, drops `ControlSublinkHigh`) |
| `5` | **Blocked** (`MustRemoveHigherTierFirst`: $L'-1 = 4 \ge 3$) | **Eligible** ($5 \to 4$, drops `ControlSublinkHigh`) |
| `6` | **Blocked** (`MustRemoveHigherTierFirst`: $L'-1 = 5 \ge 3$) | **Eligible** ($6 \to 5$, drops `ControlSublinkHigh`) |

This general rule automatically scales to any third-party mod that adds 3 or more tiers (e.g., an ultra-tier sublink with `requiresExistingHediff = true`, `minSeverity = 6`, `maxSeverity = 9`).

---

## 6. Runtime Surgery Behavior

Both workers inherit from `Recipe_MechtechImplantSurgery : Recipe_Surgery`, which shares:
- `AvailableReport(Thing thing, BodyPartRecord? part = null)`: evaluates `base.AvailableReport(thing, part)`, validates `thing is Pawn pawn` and `recipe.GetModExtension<MechtechSurgeryExtension>() is { } ext`, and delegates to `EvaluateAvailability(pawn, part, ext)`.
- `CompletableEver(Pawn surgeryTarget)`: returns `base.CompletableEver(surgeryTarget) && AvailableReport(surgeryTarget, null).Accepted`.
  - **Why this matters**: `Bill_Medical.CompletableEver` checks both `GetPartsToApplyOn(pawn, recipe).Contains(bill.part)` and `Recipe_Surgery.CompletableEver(pawn)`. If a player queues 4× `Install control sublink (standard)` (reaching tier cap 3 after 3 surgeries), or if a pawn loses `MechlinkImplant` before a queued sublink bill runs, `CompletableEver` becomes `false` and `WorkGiver_DoBill` automatically removes the stale bill via `BillStack.RemoveIncompletableBills()`.
- `AvailableOnNow`: **not** overridden (inherits `Recipe_Surgery.AvailableOnNow`, allowing `DrawMedOperationsTab` to render disabled `AvailableReport` reasons when `part != null`).

### 6.1 `Recipe_InstallMechtechImplant : Recipe_MechtechImplantSurgery`

#### 6.1.1 `EvaluateAvailability(Pawn pawn, BodyPartRecord? part, MechtechSurgeryExtension ext)`
Determines whether the surgery is valid or shows a disabled reason in the Operations menu:
1. **Prerequisite Hediff (`userMustHaveHediff`)**:
   - If `ext.userMustHaveHediff != null && !pawn.health.hediffSet.HasHediff(ext.userMustHaveHediff)`:
     - Return `"MustHaveHediff".Translate(ext.userMustHaveHediff)` (e.g., `"requires mechlink"`).
2. **Psychic Sensitivity (`requiresPsychicallySensitive`)**:
   - If `ext.requiresPsychicallySensitive && pawn.psychicEntropy != null && !pawn.psychicEntropy.IsPsychicallySensitive`:
     - Return `"InstallImplantPsychicallyDeaf".Translate()`.
3. **Non-Colonists**:
   - Explicitly **do not** enforce `CompProperties_UseEffectInstallImplant.allowNonColonists`. Prisoners, slaves, guests, and downed non-colonists are eligible for surgery just like standard bionics/implants (governed by normal `Recipe_Surgery` checks).
4. **Tier / Existing Hediff Check (`EvaluatePartReport`)**:
   - If `part != null`: evaluate `EvaluatePartReport(pawn, part, ext)` directly.
   - If `part == null`: iterate candidate parts from `MechtechSurgeryUtility.GetInstallCandidateParts(pawn, recipe, ext)` (all non-missing `ext.targetBodyPart` records without `PartOrAnyAncestorHasDirectlyAddedParts`, or `[null]` when `!recipe.targetsBodyPart || ext.targetBodyPart == null`):
     - Return `true` as soon as any candidate part is accepted.
     - Otherwise return the first non-empty rejection reason (`firstReason`), or `AcceptanceReport.WasRejected`.
   - `EvaluatePartReport` maps `MechtechImplantRules.EvaluateInstall(...)`:
     - `Eligible` → `true`
     - `RequiresExistingHediff` → `"InstallImplantHediffRequired".Translate(ext.hediffDef.label)`
     - `BelowMinLevel` → `"InstallImplantMinLevel".Translate(ext.minSeverity)`
     - `AlreadyInstalled`, `MaxLevelReached`, `IncompatibleHediffType` → `false`

#### 6.1.2 `GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)`
1. If `ext == null`: yield break.
2. If `!recipe.targetsBodyPart`: yield `null` only if `CanTargetForInstall(pawn, null, recipe, ext)` is true; otherwise yield break.
3. Otherwise use `MedicalRecipesUtility.GetFixedPartsToApplyOn(recipe, pawn, record => CanTargetForInstall(pawn, record, recipe, ext))`:
   - `record` must be in `pawn.health.hediffSet.GetNotMissingParts()`.
   - `CanTargetForInstall` checks:
     - `part == null || !pawn.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(part)` (matches vanilla `Recipe_InstallImplant`).
     - `MechtechSurgeryUtility.TryFindCompatibleHediffOnPart` confirms every `Hediff` on `part` satisfies `recipe.CompatibleWithHediff(h.def)` while locating the first matching `ext.hediffDef`.
     - `MechtechImplantRules.EvaluateInstall(...)` returns `Eligible`, `RequiresExistingHediff`, or `BelowMinLevel` (returning `false` for `AlreadyInstalled`, `MaxLevelReached`, and `IncompatibleHediffType`, hiding capped/already-installed parts and invalidating excess queued bills via `CompletableEver`).
   - Note: Missing `userMustHaveHediff`, psychically deaf, `RequiresExistingHediff`, or `BelowMinLevel` still yields the part so `DrawMedOperationsTab` reaches `GenerateSurgeryOption` and displays the disabled `AvailableReport` reason in the Operations menu.

#### 6.1.3 `GetConfirmation(Pawn pawn)`
- If `ext != null && ext.isMechlink`:
  - If `pawn.WorkTypeIsDisabled(WorkTypeDefOf.Smithing)`: return `"ConfirmInstallMechlink_Smithing".Translate()`.
  - If `pawn.WorkTagIsDisabled(WorkTags.Intellectual)`: return `"ConfirmInstallMechlink_Intellectual".Translate()`.
- Otherwise return `base.GetConfirmation(pawn)`.

#### 6.1.4 `ApplyOnPawn(Pawn pawn, BodyPartRecord? part, Pawn? billDoer, List<Thing> ingredients, Bill bill)`
1. **Surgery Failure Check**:
   - If `billDoer != null`:
     - If `CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)` returns `true`, abort immediately (`return;`).
     - Record `TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn)`.
2. **Defensive Pre-Mutation Validation (`TryValidateAndFindExisting`)**:
   - Verify `ext != null` (log warning and abort if missing).
   - Re-verify `part == null || !pawn.health.hediffSet.PartIsMissing(part)`, `userMustHaveHediff`, `requiresPsychicallySensitive`, and `MechtechImplantRules.EvaluateInstall(...) == InstallEligibility.Eligible`. If invalid (e.g., concurrent state change), log a warning and abort without mutating `Hediff`s.
3. **Apply Hediff**:
   - If `existing == null`:
     - `pawn.health.AddHediff(ext.hediffDef, part);`
     - (`Hediff_Level` constructor sets `level = 1`; `Hediff_Mechlink.PostAdd` updates `PawnComponentsUtility` and sends `LetterMechlinkInstalled`.)
   - Else if `ext.canUpgrade && existing is Hediff_Level levelHediff`:
     - Call `MechtechSurgeryUtility.AdjustHediffLevel(pawn, levelHediff, delta: 1)`:
       - `levelHediff.ChangeLevel(1);`
       - `levelHediff.Severity = levelHediff.level;` (immediately synchronizes severity and stage stat offsets on the current tick instead of waiting for `TickInterval`).
       - `pawn.health.Notify_HediffChanged(levelHediff);`
4. **Mechlink Item Effects (`TriggerInstallEffects`)**:
   - **Sound**: If `ext.soundOnUsed != null && pawn.MapHeld != null && pawn.MapHeld == Find.CurrentMap`, play `ext.soundOnUsed.PlayOneShot(SoundInfo.InMap(new TargetInfo(pawn.PositionHeld, pawn.MapHeld)))`.
   - **Quest**: If `ext.isMechlink && pawn.IsFreeColonist && !QuestUtility.HasExtraHomeFaction(pawn) && pawn.Map != null` and `ext.giveQuestProps?.quest != null`:
     - If `questProps.skipIfMechlinkAlreadySentMechs` and any `Mechlink` in `ingredients` has `sentMechsToPlayer == true`, skip quest generation.
     - Otherwise build a `Slate` (`points`, `asker`, `map`, and optional `discovered` when `questProps.discovered.HasValue`), call `QuestUtility.GenerateQuestAndMakeAvailable(questProps.quest, slate)`, and send the letter via `QuestUtility.SendLetterQuestAvailable(quest)` if `!quest.hidden && quest.root.sendAvailableLetter`.

---

### 6.2 `Recipe_RemoveMechtechImplant : Recipe_MechtechImplantSurgery`

#### 6.2.1 `GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)`
1. Retrieve `MechtechSurgeryExtension ext`. If null, yield break.
2. Iterate `pawn.health.hediffSet.hediffs`:
   - Filter via `MechtechSurgeryUtility.IsMatchingRemoveTarget(pawn, recipe, ext, hediff)`:
     - Require `hediff.def == ext.hediffDef && hediff.Visible`.
     - If `recipe.targetsBodyPart`, require `hediff.Part != null && hediff.Part.def == ext.targetBodyPart && !pawn.health.hediffSet.PartIsMissing(hediff.Part)`.
     - If `!recipe.targetsBodyPart`, require `hediff.Part == null`.
   - Evaluate `EvaluateHediffRemove(hediff, ext)` (`MechtechImplantRules.EvaluateRemove`):
     - If `RemoveEligibility.NotApplicable`: skip (completely hidden from menu, and `CompletableEver` becomes `false`).
     - If `RemoveEligibility.Eligible` or `RemoveEligibility.MustRemoveHigherTierFirst`: **yield `hediff.Part`** (deduplicated per `BodyPartRecord`, or once for `null`) so `AvailableReport` can render the disabled reason when a higher tier is active.

#### 6.2.2 `EvaluateAvailability(Pawn pawn, BodyPartRecord? part, MechtechSurgeryExtension ext)`
1. If `part != null`: evaluate `EvaluatePartReport(pawn, part, ext)` on the matching visible hediff on `part`:
   - `RemoveEligibility.Eligible` → `true`
   - `RemoveEligibility.MustRemoveHigherTierFirst` → `"MechanitorImplants_MustRemoveHigherTierFirst".Translate()`
   - Otherwise → `false`
2. If `part == null`: scan matching visible targets via `MechtechSurgeryUtility.IsMatchingRemoveTarget`:
   - Return `true` immediately if any target is `RemoveEligibility.Eligible`.
   - Otherwise, if any target returned `RemoveEligibility.MustRemoveHigherTierFirst`, return `"MechanitorImplants_MustRemoveHigherTierFirst".Translate()`.
   - Otherwise return `false`.
3. **Multi-bill safety**:
   - Because `CompletableEver` checks `base.CompletableEver(surgeryTarget) && AvailableReport(surgeryTarget, null).Accepted`, queueing 2× `Remove control sublink (high)` at level 4 stops after 4 → 3 (when `GetPartsToApplyOn` stops yielding `Brain`), and a queued lower-tier removal bill becomes rejected if the pawn is upgraded past its tier cap before surgery begins (`RemoveIncompletableBills()` cleans up stale bills).

#### 6.2.3 `ApplyOnPawn(Pawn pawn, BodyPartRecord? part, Pawn? billDoer, List<Thing> ingredients, Bill bill)`
Follows vanilla `Recipe_RemoveImplant.ApplyOnPawn` semantics with stack-aware and tier-aware removal:
1. If `part != null`, call `MedicalRecipesUtility.IsClean(pawn, part)` (matching `Recipe_RemoveImplant`).
2. Compute `bool isViolation = IsViolationOnPawn(pawn, part, Faction.OfPlayer);`.
3. If `billDoer != null`:
   - If `CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)` returns `true`, return immediately without removing the hediff, spawning the implant, or reporting a violation.
   - Record `TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn)`.
4. Verify `part == null || !pawn.health.hediffSet.PartIsMissing(part)`. If missing, return.
5. Retrieve `ext = GetExtension(recipe)` (return if null). Locate the matching visible `Hediff` on `part` via `MechtechSurgeryUtility.FindHediffOnPart(pawn, part, ext.hediffDef, requireVisible: true)` and verify `EvaluateHediffRemove(hediff, ext) == RemoveEligibility.Eligible`. If not found or no longer eligible, return without mutating or spawning.
6. **Extract Implant Item (`SpawnExtractedImplant`)**:
   - Create item: `Thing extracted = ThingMaker.MakeThing(ext.implantThingDef);`
   - If `extracted is Mechlink mechlink`:
     - Set `mechlink.sentMechsToPlayer = pawn.IsColonist || pawn.IsPrisoner || pawn.IsSlave || QuestUtility.IsQuestLodger(pawn);` (matches vanilla `JobDriver_RemoveMechlink` to prevent infinite starting-mech quest farming).
   - If `Map? spawnMap = billDoer?.Map ?? pawn.Map` is non-null, spawn at `billDoer?.Position ?? pawn.Position` via `GenSpawn.Spawn(extracted, spawnPos, spawnMap)`.
7. **Remove or Decrement Hediff**:
   - If `hediff is Hediff_Level levelHediff && ext.canUpgrade && levelHediff.level > 1`:
     - Call `MechtechSurgeryUtility.AdjustHediffLevel(pawn, levelHediff, delta: -1)` (`ChangeLevel(-1)`, `Severity = level`, `Notify_HediffChanged`).
   - Else:
     - `pawn.health.RemoveHediff(hediff);`
     - (For `MechlinkImplant`, `Hediff_Mechlink.PostRemoved()` automatically calls `pawn.mechanitor?.Notify_MechlinkRemoved()`, cleanly severing all `Overseer` mech links and removing the mechanitor tracker.)
8. **Violation Reporting**:
   - If `isViolation`, call `ReportViolation(pawn, billDoer, pawn.HomeFaction, -70)` (matching `Recipe_RemoveImplant`).

---

## 7. Edge Cases & Compatibility

1. **Modded Implants with Non-Stacking `Hediff_Implant`**:
   - If a mod adds a `BodyPartsMechtech` implant with `canUpgrade = false` and a standard `Hediff_Implant`, install adds it once (and hides further install bills on that part), and remove extracts 1 item and removes the `Hediff`.
2. **Modded Implants with 3+ Tiers**:
   - Because eligibility uses `requiresExistingHediff`, `minSeverity`, and `maxSeverity` directly via §5.1 and §5.2, any number of tiers sharing one `HediffDef` automatically install in ascending order and remove in descending order.
3. **Removing `Mechlink` While Sublinks Are Installed**:
   - Removing `Mechlink` removes `MechlinkImplant` and runs `Pawn_MechanitorTracker.Notify_MechlinkRemoved()`, unlinking controlled mechs. Any remaining sublinks (`ControlSublinkImplant`, etc.) remain removable via their own surgeries.
4. **Duplicate `RecipeDef` / Save Compatibility**:
   - Deterministic `defName`s (`MechanitorImplants_Install_{ThingDef.defName}`, `MechanitorImplants_Remove_{ThingDef.defName}`) guarantee stable save-game references for queued `Bill_Medical` bills across reloads.
5. **Performance & Thread Safety**:
   - `HarmonyBootstrap.EnsurePatched()` uses double-checked locking (`Lock`) so concurrent initialization calls synchronize safely.
   - `MechanitorImplantsMod.ModContent` uses a `volatile` backing field.
   - Recipe generation scans `DefDatabase<ThingDef>.AllDefsListForReading` and `DefDatabase<RecipeDef>.AllDefsListForReading` in single passes and builds `ManualRecipeIndex<HediffDef, ThingDef>` for $O(1)$ duplicate lookups.
   - `MechtechSurgeryExtension` stores immutable `readonly` fields directly on each `RecipeDef`, making `AvailableReport` and `GetPartsToApplyOn` $O(H)$ in the pawn's active `Hediff` count ($H \approx 10\text{–}50$) using indexed `for` loops without LINQ allocations on hot paths.
   - Workers (`Recipe_MechtechImplantSurgery`, `Recipe_InstallMechtechImplant`, `Recipe_RemoveMechtechImplant`) hold no mutable instance state across pawns (stateless beyond `RecipeWorker.recipe`).

---

## 8. Localization Keys

Defined in `Languages/English/Keyed/MechanitorImplants.xml` and `Languages/Japanese/Keyed/MechanitorImplants.xml`:

| Key | English | Japanese | Purpose |
| --- | --- | --- | --- |
| `MechanitorImplants_InstallLabel` | `install {0}` | `{0}を移植する` | Install `RecipeDef.label` |
| `MechanitorImplants_InstallDesc` | `Install {0}.` | `{0}を移植する。` | Install `RecipeDef.description` |
| `MechanitorImplants_InstallJob` | `Installing {0}.` | `{0}を移植中。` | Install `RecipeDef.jobString` |
| `MechanitorImplants_RemoveLabel` | `remove {0}` | `{0}を摘出する` | Remove `RecipeDef.label` |
| `MechanitorImplants_RemoveDesc` | `Remove {0}.` | `{0}を摘出する。` | Remove `RecipeDef.description` |
| `MechanitorImplants_RemoveJob` | `Removing {0}.` | `{0}を摘出中。` | Remove `RecipeDef.jobString` |
| `MechanitorImplants_MustRemoveHigherTierFirst` | `must remove higher-tier implant first` | `上位インプラントを先に摘出する必要があります` | Disabled reason in Operations tab when a lower-tier removal is blocked by a higher stack level |

Existing vanilla keys reused directly:
- `MustHaveHediff`, `InstallImplantPsychicallyDeaf`, `InstallImplantHediffRequired`, `InstallImplantMinLevel`, `ConfirmInstallMechlink_Smithing`, `ConfirmInstallMechlink_Intellectual`.

---

## 9. Verification & Test Plan

### 9.1 Automated Unit / Logic Tests (`MechanitorImplants.Tests`)
Implemented as an xUnit (`2.9.3`, `net10.0`) test project covering pure decision logic, indexing, and compiled assembly metadata/IL invariants:
1. **`MechtechImplantRulesTests`** (10 test methods/theories):
   - `IsQualifyingImplant_RequiresAllThreeConditions`: verifies all three qualification flags (`BodyPartsMechtech` membership, install comp presence, non-null `hediffDef`).
   - `NonStackableImplant_Mechlink_InstallsOnceAndRemovesCleanly`: verifies `Mechlink` 0→1 install, duplicate install rejection (`AlreadyInstalled`), visibility check, and 1→0 removal.
   - `SingleTierStackable_RemoteRepairer_StacksUpToMaxAndDecrements`: verifies `RemoteRepairer` 0→1→2→3, cap (`MaxLevelReached`), and removal eligibility for levels 1–3.
   - `ControlSublinkStandard_EnforcesTierCapAndDescendingRemoval`: verifies `ControlSublink` install cap at 3, removal at levels 1–3, and `MustRemoveHigherTierFirst` at levels 4–6.
   - `ControlSublinkHigh_RequiresLevel3AndOnlyRemovesLevels4To6`: verifies `RequiresExistingHediff` at 0, `BelowMinLevel` at 1–2, install at 3–5, cap at 6, `NotApplicable` removal at 1–3, and `Eligible` removal at 4–6.
   - `ThreeTierCustomImplants_InstallAscendingAndRemoveDescending`: verifies arbitrary 3-tier ascending installation and descending removal.
   - `FractionalMaxSeverity_RemovalIsExactInverseOfInstall`: verifies removal at `level + 1` is the exact inverse of install at `level` even with fractional bounds (`3.5f`).
   - `NonLevelHediffWithUpgradeFlag_RejectsInstallAllowsRemove`: verifies `IncompatibleHediffType` on install and `Eligible` on remove when an existing matching `Hediff` is not a `Hediff_Level`.
   - `BoundarySeverities_EnforceZeroAndNonPositiveLimits`: verifies non-positive `MaxSeverity`/`HediffMaxSeverity` caps and positive `MinSeverity` without `RequiresExistingHediff`.
   - `EvaluateInstallAndRemove_AreThreadSafeUnderParallelExecution`: stresses `EvaluateInstall` and `EvaluateRemove` concurrently via `Parallel.For`.
2. **`ManualRecipeIndexTests`** (4 test methods):
   - Verifies empty-query behavior, independent install/remove tracking, idempotency and pair discrimination, and concurrent `Parallel.For` read safety on `ManualRecipeIndex<THediff, TThing>`.
3. **`HarmonyBootstrapTests`** (5 test methods inspecting compiled `MechanitorImplants.dll` PE metadata/IL):
   - `HarmonyBootstrap_DoesNotUseStaticConstructorOnStartup`
   - `MechanitorImplantsMod_CallsEnsurePatchedInConstructor`
   - `HarmonyBootstrap_DoesNotUseAccessToolsMethodReflection`
   - `MechtechSurgeryExtension_AllInstanceFieldsAreInitOnly`
   - `MechtechRecipeGenerator_DoesNotUseCategoryFieldReflection`

### 9.2 In-Game Integration Scenarios (RimWorld 1.7 + Biotech)
1. **Vanilla Biotech Discovery**: All 7 vanilla Biotech mechanitor implants appear as install surgeries in a humanlike Pawn's Operations tab when eligible.
2. **Non-Colonist & Incapacitated Surgery**: A colonist doctor can surgically install `Mechlink` and sublinks onto a prisoner, slave, or downed colonist.
3. **Psychic Deafness & Mechlink Prerequisite**:
   - Psychically deaf pawn shows `Install mechlink` disabled with `psychically deaf`.
   - Pawn without `MechlinkImplant` shows sublinks/upgrades disabled with `requires mechlink`.
4. **Stacking Install & Removal**:
   - Installing `RemoteRepairer` 3 times yields `remote repairer x3` (matching distance stat offsets immediately on surgery completion).
   - Removing `RemoteRepairer` decrements `x3 → x2 → x1 → removed`, spawning 1 `RemoteRepairer` item per surgery.
5. **Descending Tier Removal (`ControlSublink` / `ControlSublinkHigh`)**:
   - At level 5 (`ControlSublinkImplant x5`), `Remove control sublink (standard)` is blocked (`must remove higher-tier implant first`) while `Remove control sublink (high)` succeeds (`5 → 4 → 3`), yielding 2× `ControlSublinkHigh`.
   - Once at level 3, `Remove control sublink (high)` disappears and `Remove control sublink (standard)` becomes enabled (`3 → 2 → 1 → 0`), yielding 3× `ControlSublink`.
6. **Queued Multi-Bill Safety**:
   - Queueing 4× `Install control sublink (standard)` stops cleanly at level 3 without exceeding tier cap or consuming the 4th item.
   - Queueing 2× `Remove control sublink (high)` at level 4 executes once (4 → 3) and does not execute the 2nd bill at level 3.
7. **Mechlink Removal & Re-Install**:
   - Surgically removing `Mechlink` removes `MechlinkImplant`, clears `Overseer` mech links, spawns 1 `Mechlink` with `sentMechsToPlayer == true`, and re-installing it does not duplicate the `MechanitorStartingMech` quest.
8. **Surgery Failure**:
   - Failing an install or remove surgery leaves the pawn's Hediff level unchanged, applies vanilla surgery failure injuries, and does not spawn a duplicate extracted implant.
9. **Third-Party Mod Compatibility**:
   - A synthetic test mod adding a `BodyPartsMechtech` implant (both non-stacking and multi-tier) automatically receives working install and remove surgeries.
