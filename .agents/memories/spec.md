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
- **RimWorld Version**: 1.7 (`1.7.5026 rev1164`, running on `.NET 10`).
- **Required DLC**: `Ludeon.RimWorld.Biotech` (provides `Hediff_Mechlink`, `Hediff_Level` mechanitor implants, and mechanitor mechanics).
- **Required Mod Dependency**: `brrainz.harmony` (`0Harmony.dll`) for patching `RecipeDefGenerator.ImpliedRecipeDefs` cleanly during def generation.
- **C# Target Framework**: `net10.0` (matching `MechanitorImplants/MechanitorImplants.csproj`).

### 2.2 Mod Directory Layout
```text
MechanitorImplants/
├── About/
│   └── About.xml                     # Mod metadata, packageId, supportedVersions (1.7), modDependencies
├── Assemblies/
│   └── MechanitorImplants.dll        # Compiled C# assembly
├── Languages/
│   ├── English/
│   │   └── Keyed/
│   │       └── MechanitorImplants.xml
│   └── Japanese/
│       └── Keyed/
│           └── MechanitorImplants.xml
└── Source/ (or MechanitorImplants/)  # C# project & source files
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
- **Mechanism**: Harmony `Postfix` on `RimWorld.RecipeDefGenerator.ImpliedRecipeDefs(bool hotReload)`.
- **Rationale**:
  - `DefGenerator.GenerateImpliedDefs_PreResolve(bool hotReload)` invokes `RecipeDefGenerator.ImpliedRecipeDefs(hotReload)` **after** XML cross-references are resolved (`ResolveAllWantedCrossReferences`) and **before** `ResolveReferences()`, `ShortHashGiver`, and lazy caching of `ThingDef.AllRecipes` (`allRecipesCached`).
  - Returning generated `RecipeDef`s from `ImpliedRecipeDefs` ensures `DefGenerator.AddImpliedDef` registers them identically to vanilla implied recipes and cleanly supports `hotReload = true`.
- **Guard**: If `!ModLister.BiotechActive` or `BodyPartsMechtech` is not found in `DefDatabase<ThingCategoryDef>`, yield nothing and log no errors.

### 4.2 Naming & Idempotency
For each qualifying `ThingDef`:
- **Install Recipe `defName`**: `MechanitorImplants_Install_{thingDef.defName}`
- **Remove Recipe `defName`**: `MechanitorImplants_Remove_{thingDef.defName}`
- If `hotReload == true`, look up existing `RecipeDef` via `DefDatabase<RecipeDef>.GetNamedSilentFail(defName)` and reuse/update it instead of allocating a duplicate.
- **Third-Party Duplicate Check (Install)**: If another mod already explicitly defines a non-generated `RecipeDef` where `r.addsHediff == installProps.hediffDef && r.IsIngredient(thingDef)`, skip generating `MechanitorImplants_Install_{thingDef.defName}` to avoid duplicate entries in the Operations menu. (Removal recipes are still generated unless a non-generated tier-aware removal recipe already exists for that `thingDef`.)

### 4.3 `MechtechSurgeryExtension` (`DefModExtension`)
Each generated `RecipeDef` attaches a `MechtechSurgeryExtension` instance storing immutable resolved metadata so runtime checks are $O(1)$ without re-scanning comps:

| Field | Type | Description |
| --- | --- | --- |
| `implantThingDef` | `ThingDef` | The implant item consumed by install or spawned by remove. |
| `hediffDef` | `HediffDef` | The linked `HediffDef` applied or removed. |
| `targetBodyPart` | `BodyPartDef` | Resolved from `installProps.bodyPart ?? installProps.hediffDef.defaultInstallPart`. May be `null` if a modded implant targets the whole pawn. |
| `canUpgrade` | `bool` | Copied from `installProps.canUpgrade`. |
| `requiresExistingHediff` | `bool` | Copied from `installProps.requiresExistingHediff`. |
| `minSeverity` | `float` | Copied from `installProps.minSeverity` (vanilla default `0f`). |
| `maxSeverity` | `float` | Copied from `installProps.maxSeverity` (vanilla default `float.MaxValue`). |
| `requiresPsychicallySensitive` | `bool` | Copied from `installProps.requiresPsychicallySensitive`. |
| `userMustHaveHediff` | `HediffDef` | Copied from `thingDef.GetCompProperties<CompProperties_Usable>()?.userMustHaveHediff`. |
| `isMechlink` | `bool` | `true` if `typeof(Mechlink).IsAssignableFrom(thingDef.thingClass)` or `installProps.hediffDef == HediffDefOf.MechlinkImplant`. |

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
| `workSpeedStat` | `StatDefOf.MedicalOperationSpeed` | `StatDefOf.MedicalOperationSpeed` |
| `workSkill` | `SkillDefOf.Medicine` | `SkillDefOf.Medicine` |
| `workSkillLearnFactor` | `16f` | `16f` |
| `surgeryOutcomeEffect` | `SurgeryOutcomeEffectDefOf.SurgeryOutcomeBase` | `SurgeryOutcomeEffectDefOf.SurgeryOutcomeBase` |
| `workAmount` | `2500f` | `2500f` |
| `skillRequirements` | `[Medicine >= 5]` | `[Medicine >= 5]` |
| `developmentalStageFilter` | `DevelopmentalStage.Child \| DevelopmentalStage.Adult` | `null` (inherits default; matches `SurgeryRemoveImplantBase`) |
| `isViolation` | `false` | `true` |
| `recipeUsers` | All `ThingDef`s where `td.race?.Humanlike == true` (covers `Human`, `CreepJoiner`, and modded humanlikes) | All `ThingDef`s where `td.race?.Humanlike == true` |
| `targetsBodyPart` | `targetBodyPart != null` | `targetBodyPart != null` |
| `appliedOnFixedBodyParts` | `[targetBodyPart]` if non-null; else `null` | `[targetBodyPart]` if non-null; else `null` |
| `addsHediff` | `installProps.hediffDef` | `null` |
| `removesHediff` | `null` | `installProps.hediffDef` |
| `ingredients` | 1) Category `Medicine` × `2`<br>2) `thingDef` × `1` | 1) Category `Medicine` × `1` |
| `fixedIngredientFilter` | Allows category `Medicine` and `thingDef` | Allows category `Medicine` |
| `dontShowIfAnyIngredientMissing` | `false` (matches `SurgeryInstallImplantBase`) | `false` |
| `uiIconThing` | `thingDef` | `thingDef` |
| `descriptionHyperlinks` | `[thingDef, installProps.hediffDef]` | `[thingDef, installProps.hediffDef]` |
| `modContentPack` | `MechanitorImplantsMod.Content` | `MechanitorImplantsMod.Content` |
| `modExtensions` | `[MechtechSurgeryExtension]` | `[MechtechSurgeryExtension]` |

> **Note on `recipeUsers`**: Collecting all `ThingDef`s with `td.race?.Humanlike == true` at generation time ensures `Human`, Anomaly's `CreepJoiner`, and any modded humanlike races automatically receive the surgery recipes without hardcoding `DefName`s.

---

## 5. Mathematical Model for Tiered & Stacked Implants

Let a `Hediff` instance $h$ on the target body part have current integer level $L \ge 0$ (where $L = 0$ if $h$ is absent, $L = 1$ if $h$ is not a `Hediff_Level`, and $L = h_{\text{level}}.\text{level}$ if $h$ is a `Hediff_Level`).
Let `effMax` be $\min(\text{ext.maxSeverity},\ \text{ext.hediffDef.maxSeverity})$ when `ext.hediffDef.hediffClass` is `Hediff_Level` (or `1` if `!ext.canUpgrade`).

### 5.1 Installation Transition ($L \to L + 1$)
Installing implant $T$ from state $L$ is **eligible** if and only if:
- If $L = 0$:
  - `!ext.requiresExistingHediff`
  - `ext.minSeverity <= 0f`
  - `ext.maxSeverity > 0f`
- If $L \ge 1$:
  - `ext.canUpgrade == true`
  - $h$ is `Hediff_Level`
  - `ext.minSeverity <= L`
  - `L < effMax` (i.e., `L < ext.maxSeverity` and `L < ext.hediffDef.maxSeverity`)

### 5.2 Removal Transition ($L' \to L' - 1$)
Removing implant $T$ from state $L'$ is the **exact inverse** of installing $T$ from $L = L' - 1 \to L'$. Therefore, removing $T$ when the pawn currently has $h$ at level $L' \ge 1$ is **eligible** if and only if:
- If `!ext.canUpgrade` or $h$ is not `Hediff_Level`:
  - $h$ exists on the part and `h.Visible` is `true`.
- If `ext.canUpgrade` and $h$ is `Hediff_Level`:
  - $L' \ge 1$ and `h.Visible` is `true`
  - If $L' = 1$: `!ext.requiresExistingHediff` and `ext.minSeverity <= 0f` and `ext.maxSeverity > 0f`
  - If $L' \ge 2$: `ext.minSeverity <= L' - 1` and `L' - 1 < ext.maxSeverity` (equivalently, $\text{ext.minSeverity} < L' \le \text{ext.maxSeverity}$ for integer levels when bounds are integers)

### 5.3 Verification on Vanilla `ControlSublink` vs `ControlSublinkHigh`

| Current `ControlSublinkImplant` Level ($L'$) | `Remove control sublink (standard)` (`requiresExisting=false`, `min=0`, `max=3`) | `Remove control sublink (high)` (`requiresExisting=true`, `min=3`, `max=∞`) |
| --- | --- | --- |
| `0` (None) | Hidden / Not eligible | Hidden / Not eligible |
| `1` | **Eligible** ($1 \to 0$, removes Hediff, drops `ControlSublink`) | Hidden / Not eligible (`requiresExistingHediff`, $L'=1$) |
| `2` | **Eligible** ($2 \to 1$, drops `ControlSublink`) | Hidden / Not eligible ($L'-1 = 1 < 3$) |
| `3` | **Eligible** ($3 \to 2$, drops `ControlSublink`) | Hidden / Not eligible ($L'-1 = 2 < 3$) |
| `4` | **Blocked** ($L'-1 = 3 \not< 3$) | **Eligible** ($4 \to 3$, drops `ControlSublinkHigh`) |
| `5` | **Blocked** ($L'-1 = 4 \not< 3$) | **Eligible** ($5 \to 4$, drops `ControlSublinkHigh`) |
| `6` | **Blocked** ($L'-1 = 5 \not< 3$) | **Eligible** ($6 \to 5$, drops `ControlSublinkHigh`) |

This general rule automatically scales to any third-party mod that adds 3 or more tiers (e.g., an ultra-tier sublink with `requiresExistingHediff = true`, `minSeverity = 6`, `maxSeverity = 9`).

---

## 6. Runtime Surgery Behavior

### 6.1 `Recipe_InstallMechtechImplant : Recipe_Surgery`

#### 6.1.1 `AvailableReport(Thing thing, BodyPartRecord part)`
Determines whether the surgery is valid or shows a disabled reason in the Operations menu:
1. Evaluate `AcceptanceReport baseReport = base.AvailableReport(thing, part);` — if `!baseReport.Accepted`, return `baseReport`.
2. If `thing is not Pawn pawn` or `recipe.GetModExtension<MechtechSurgeryExtension>() is not { } ext`, return `false`.
3. **Prerequisite Hediff (`userMustHaveHediff`)**:
   - If `ext.userMustHaveHediff != null && !pawn.health.hediffSet.HasHediff(ext.userMustHaveHediff)`:
     - Return `"MustHaveHediff".Translate(ext.userMustHaveHediff)` (e.g., `"requires mechlink"`).
4. **Psychic Sensitivity (`requiresPsychicallySensitive`)**:
   - If `ext.requiresPsychicallySensitive && pawn.psychicEntropy != null && !pawn.psychicEntropy.IsPsychicallySensitive`:
     - Return `"InstallImplantPsychicallyDeaf".Translate()`.
5. **Non-Colonists**:
   - Explicitly **do not** enforce `CompProperties_UseEffectInstallImplant.allowNonColonists`. Prisoners, slaves, guests, and downed non-colonists are eligible for surgery just like standard bionics/implants (governed by normal `Recipe_Surgery` checks).
6. **Tier / Existing Hediff Check**:
   - Resolve target body part `targetPart` (`part`, or first valid matching `ext.targetBodyPart` on `pawn` when `part == null`).
   - Find existing `Hediff` matching `ext.hediffDef` on `targetPart` (or anywhere on `pawn` if `!recipe.targetsBodyPart`).
   - If `existing == null`:
     - If `ext.requiresExistingHediff`: return `"InstallImplantHediffRequired".Translate(ext.hediffDef.label)`.
     - If `ext.minSeverity > 0f`: return `"InstallImplantMinLevel".Translate(ext.minSeverity)`.
   - If `existing is Hediff_Level levelHediff && ext.canUpgrade`:
     - If `levelHediff.level < ext.minSeverity`: return `"InstallImplantMinLevel".Translate(ext.minSeverity)`.
7. Return `true`.

#### 6.1.2 `GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)`
1. If `!recipe.targetsBodyPart`: yield `null` only if `CanTargetForInstall(pawn, null, recipe, ext)` is true; otherwise yield break.
2. Use `MedicalRecipesUtility.GetFixedPartsToApplyOn(recipe, pawn, record => CanTargetForInstall(pawn, record, recipe, ext))`:
   - `record` must be in `pawn.health.hediffSet.GetNotMissingParts()`.
   - `!pawn.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(record)` (matches vanilla `Recipe_InstallImplant`).
   - No `Hediff` on `record` that is incompatible (`!recipe.CompatibleWithHediff(h.def)`).
   - Existing `ext.hediffDef` on `record`:
     - If `existing != null && !ext.canUpgrade`: return `false` (already installed → hide from menu, `Bill_Medical.CompletableEver` becomes `false`).
     - If `existing is Hediff_Level lvl && (lvl.level >= ext.hediffDef.maxSeverity || lvl.level >= ext.maxSeverity)`: return `false` (max level reached for this implant/tier → hide from menu and auto-cancel excess queued bills via `CompletableEver` → `RemoveIncompletableBills`).
   - Note: Missing `userMustHaveHediff`, psychically deaf, `requiresExistingHediff`, or `level < ext.minSeverity` still returns `true` here so `DrawMedOperationsTab` reaches `GenerateSurgeryOption` and displays the disabled `AvailableReport` reason in the Operations menu.

#### 6.1.3 `AvailableOnNow(Thing thing, BodyPartRecord part)` & `CompletableEver(Pawn surgeryTarget)`
- `AvailableOnNow(Thing thing, BodyPartRecord part)`: delegates to `base.AvailableOnNow(thing, part)` (so `DrawMedOperationsTab` can still display disabled `AvailableReport` reasons when `part != null`).
- `CompletableEver(Pawn surgeryTarget)`: returns `base.CompletableEver(surgeryTarget) && AvailableReport(surgeryTarget, null).Accepted`.
  - **Why this matters**: `Bill_Medical.CompletableEver` checks both `GetPartsToApplyOn(pawn, recipe).Contains(bill.part)` and `Recipe_Surgery.CompletableEver(pawn)`. If a player queues 4× `Install control sublink (standard)` (reaching tier cap 3 after 3 surgeries), or if a pawn loses `MechlinkImplant` before a queued sublink bill runs, `CompletableEver` becomes `false` and `WorkGiver_DoBill` automatically removes the stale bill via `BillStack.RemoveIncompletableBills()`.

#### 6.1.4 `GetConfirmation(Pawn pawn)`
- If `ext.isMechlink`:
  - If `pawn.WorkTypeIsDisabled(WorkTypeDefOf.Smithing)`: return `"ConfirmInstallMechlink_Smithing".Translate()`.
  - If `pawn.WorkTagIsDisabled(WorkTags.Intellectual)`: return `"ConfirmInstallMechlink_Intellectual".Translate()`.
- Otherwise return `base.GetConfirmation(pawn)`.

#### 6.1.5 `ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)`
1. **Surgery Failure Check**:
   - If `billDoer != null`:
     - If `CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)` returns `true`, abort immediately (`return;`).
     - Record `TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn)`.
2. **Defensive Pre-Mutation Validation**:
   - Re-verify `part` is not missing (when `part != null`), `userMustHaveHediff`, `requiresPsychicallySensitive`, and §5.1 transition rules. If invalid (e.g., concurrent state change), log a warning and abort without mutating `Hediff`s.
3. **Apply Hediff**:
   - Find existing `Hediff` matching `ext.hediffDef` on `part` (or on `pawn` if `part == null`).
   - If `existing == null`:
     - `pawn.health.AddHediff(ext.hediffDef, part);`
     - (`Hediff_Level` constructor sets `level = 1`; `Hediff_Mechlink.PostAdd` updates `PawnComponentsUtility` and sends `LetterMechlinkInstalled`.)
   - Else if `ext.canUpgrade && existing is Hediff_Level lvl`:
     - `lvl.ChangeLevel(1);`
     - `lvl.Severity = lvl.level;` (immediately synchronizes severity and stage stat offsets on the current tick instead of waiting for `TickInterval`).
     - `pawn.health.Notify_HediffChanged(lvl);` (if available; otherwise `pawn.health.hediffSet.DirtyCache()` / capacity/stat dirtying as triggered by `Severity` change).
4. **Mechlink Item Effects (`CompUseEffect_PlaySound` / `CompUseEffect_GiveQuest`)**:
   - Play any `CompProperties_UseEffectPlaySound` sound configured on `ext.implantThingDef` (e.g., `MechlinkInstalled`) at `pawn`.
   - If `ext.isMechlink` and `pawn.IsFreeColonist && !QuestUtility.HasExtraHomeFaction(pawn)`:
     - Inspect `ingredients` for the consumed `Mechlink` instance; if present and `!mechlink.sentMechsToPlayer`, invoke `CompUseEffect_GiveQuest` (or trigger `QuestUtility.GenerateQuestAndMakeAvailable` per `CompProperties_UseEffectGiveQuest` when `skipIfMechlinkAlreadySentMechs` is respected).
     - Note: Previously extracted `Mechlink` items have `sentMechsToPlayer == true`, preventing duplicate starting-mech quests.

---

### 6.2 `Recipe_RemoveMechtechImplant : Recipe_Surgery`

#### 6.2.1 `GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)`
1. Retrieve `MechtechSurgeryExtension ext`. If null, yield break.
2. Iterate `pawn.health.hediffSet.hediffs`:
   - Match `hediff.def == ext.hediffDef && hediff.Visible`.
   - Match part constraint: if `recipe.targetsBodyPart`, require `hediff.Part != null && ext.targetBodyPart == hediff.Part.def` (and `pawn.health.hediffSet.GetNotMissingParts().Contains(hediff.Part)`); if `!recipe.targetsBodyPart`, match `hediff.Part == null`.
   - Tier filtering for `Hediff_Level` (`ext.canUpgrade && hediff is Hediff_Level lvl`):
     - If `lvl.level <= ext.minSeverity` or (`lvl.level == 1 && ext.requiresExistingHediff`): skip (higher-tier removal does not apply at lower levels → completely hidden from menu, and `CompletableEver` becomes `false`).
     - If `lvl.level > ext.maxSeverity`: **still yield `hediff.Part`** so `AvailableReport` can render the disabled reason in the Operations menu (see §6.2.2).
   - Yield `hediff.Part` (deduplicated per `BodyPartRecord`).

#### 6.2.2 `AvailableReport(Thing thing, BodyPartRecord part)`
1. Evaluate `base.AvailableReport(thing, part)` — if not accepted, return it.
2. If `thing is not Pawn pawn` or `ext == null`, return `false`.
3. **Descending-Order UX Feedback**:
   - Check matching visible `hediff`s for `ext.hediffDef` (on `part` if non-null, or any eligible part when `part == null`):
     - If `ext.canUpgrade && hediff is Hediff_Level lvl && lvl.level > ext.maxSeverity`:
       - Return `"MechanitorImplants_MustRemoveHigherTierFirst".Translate()`.
       - In `DrawMedOperationsTab`, because `GetPartsToApplyOn` yields `hediff.Part` and `AvailableOnNow` returns `true`, the Operations menu displays the lower-tier removal option **greyed out and non-clickable** (e.g., `remove control sublink (standard) (Brain) (must remove higher-tier implant first)`).
     - Conversely, if the pawn does not have `ext.hediffDef` at all, or has `lvl.level <= ext.minSeverity` for `ControlSublinkHigh`, `GetPartsToApplyOn` yields nothing so the non-applicable option is completely hidden.
4. Return `true`.

#### 6.2.3 `AvailableOnNow(Thing thing, BodyPartRecord part)` & `CompletableEver(Pawn surgeryTarget)`
- `AvailableOnNow(Thing thing, BodyPartRecord part)`: delegates to `base.AvailableOnNow(thing, part)` (allowing `GenerateSurgeryOption` to display disabled `AvailableReport` reasons).
- `CompletableEver(Pawn surgeryTarget)`: returns `base.CompletableEver(surgeryTarget) && AvailableReport(surgeryTarget, null).Accepted`.
- **Multi-bill safety**:
  - If a player queues 2× `Remove control sublink (high)` while at level 4, after the first surgery reduces level to 3, `GetPartsToApplyOn` stops yielding `Brain`, `CompletableEver` becomes `false`, and `WorkGiver_DoBill` removes the 2nd bill via `RemoveIncompletableBills()`.
  - If a lower-tier removal bill was queued at level 3 and the pawn was upgraded to level 4 before surgery began, `AvailableReport` becomes rejected, `CompletableEver` becomes `false`, and `RemoveIncompletableBills()` removes the invalid bill before execution.

#### 6.2.4 `ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)`
Follows vanilla `Recipe_RemoveImplant.ApplyOnPawn` semantics with stack-aware and tier-aware removal:
1. Call `MedicalRecipesUtility.IsClean(pawn, part)` (when `part != null`, matching `Recipe_RemoveImplant`).
2. Compute `bool isViolation = IsViolationOnPawn(pawn, part, Faction.OfPlayer);`.
3. If `billDoer != null`:
   - If `CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)` returns `true`, return immediately without removing the hediff, spawning the implant, or reporting a violation (matching vanilla `Recipe_RemoveImplant.ApplyOnPawn` control flow).
   - Record `TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn)`.
4. Verify `part == null || pawn.health.hediffSet.GetNotMissingParts().Contains(part)`. If missing, return.
5. Locate the matching `Hediff` on `part` (`h.def == ext.hediffDef && h.Part == part`) and re-validate §5.2. If not found or no longer eligible (e.g., another concurrent surgery lowered the stack), return without mutating or spawning.
6. **Extract Implant Item**:
   - Create item: `Thing extracted = ThingMaker.MakeThing(ext.implantThingDef);`
   - If `extracted is Mechlink mechlink`:
     - Set `mechlink.sentMechsToPlayer = pawn.IsColonist || pawn.IsPrisoner || pawn.IsSlave || QuestUtility.IsQuestLodger(pawn);` (matches vanilla `JobDriver_RemoveMechlink` to prevent infinite starting-mech quest farming).
   - Spawn at `(billDoer?.Position ?? pawn.Position, billDoer?.Map ?? pawn.Map)` via `GenSpawn.Spawn(extracted, pos, map)` (or `GenPlace.TryPlaceThing(..., ThingPlaceMode.Near)` — `GenSpawn.Spawn` at `billDoer.Position` matches vanilla `Recipe_RemoveImplant`).
7. **Remove or Decrement Hediff**:
   - If `hediff is Hediff_Level lvl && ext.canUpgrade`:
     - If `lvl.level > 1`:
       - `lvl.ChangeLevel(-1);`
       - `lvl.Severity = lvl.level;`
       - Notify hediff change / dirty hediff cache.
     - Else (`lvl.level <= 1`):
       - `pawn.health.RemoveHediff(lvl);`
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
   - Recipe generation runs once at startup (and on dev hot-reload) on the main Unity/RimWorld loading thread.
   - `MechtechSurgeryExtension` caches all resolved references directly on each `RecipeDef`, making `AvailableReport`, `AvailableOnNow`, and `GetPartsToApplyOn` $O(H)$ in the pawn's active `Hediff` count ($H \approx 10\text{–}50$) with zero allocations in hot paths where possible.
   - Workers hold no mutable instance state across pawns (stateless beyond `RecipeWorker.recipe`), avoiding race conditions.

---

## 8. Localization Keys

Define keyed translations in `Languages/English/Keyed/MechanitorImplants.xml` (and `Languages/Japanese/Keyed/MechanitorImplants.xml`):

| Key | English | Purpose |
| --- | --- | --- |
| `MechanitorImplants_InstallLabel` | `install {0}` | Install `RecipeDef.label` |
| `MechanitorImplants_InstallDesc` | `Install {0}.` | Install `RecipeDef.description` |
| `MechanitorImplants_InstallJob` | `Installing {0}.` | Install `RecipeDef.jobString` |
| `MechanitorImplants_RemoveLabel` | `remove {0}` | Remove `RecipeDef.label` |
| `MechanitorImplants_RemoveDesc` | `Remove {0}.` | Remove `RecipeDef.description` |
| `MechanitorImplants_RemoveJob` | `Removing {0}.` | Remove `RecipeDef.jobString` |
| `MechanitorImplants_MustRemoveHigherTierFirst` | `must remove higher-tier implant first` | Disabled reason in Operations tab when a lower-tier removal is blocked by a higher stack level |

Existing vanilla keys reused directly:
- `MustHaveHediff`, `InstallImplantPsychicallyDeaf`, `InstallImplantHediffRequired`, `InstallImplantMinLevel`, `ConfirmInstallMechlink_Smithing`, `ConfirmInstallMechlink_Intellectual`.

---

## 9. Verification & Test Plan

### 9.1 Automated Unit / Logic Tests
Extract pure decision functions (qualification filter, §5.1 install transition check, §5.2 remove transition check) into testable helper classes decoupled from Unity UI where practical, and cover with unit tests:
1. **Qualification Filter**:
   - Accepts `BodyPartsMechtech` + `CompProperties_UseEffectInstallImplant` with non-null `hediffDef`.
   - Accepts subcategories of `BodyPartsMechtech`.
   - Rejects non-`BodyPartsMechtech` implants (e.g., `BodyPartsBionic` like `Neurocalculator`).
   - Rejects `BodyPartsMechtech` items lacking `CompProperties_UseEffectInstallImplant` or having null `hediffDef`.
2. **Tiered Install & Remove Transitions**:
   - `ControlSublink` (levels 0→1→2→3 allowed; 3→4 blocked; remove allowed at 1, 2, 3; blocked at 4, 5, 6).
   - `ControlSublinkHigh` (levels 0, 1, 2 install blocked; 3→4→5→6 allowed; remove blocked at 1, 2, 3; allowed at 4, 5, 6).
   - Arbitrary 3-tier custom configuration.
   - Single-tier stackable implant (`RemoteRepairer`, 0→1→2→3 and 3→2→1→0).
   - Non-stackable implant (`Mechlink`, 0→1 and 1→0).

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
