# Mechanitor Implants

> [!NOTE]
> **AI Disclosure:** Artificial Intelligence (AI) was used in the development of this mod and its documentation.

## Overview

We have all been there in the late game: your stockpile room has evolved into a dense, hyper-compressed museum of 40 different leathers, piles of tainted flak vests, stray components, and suspiciously labeled meat stacks. Somewhere in that glorious mess—probably buried under three stacks of steel and a masterwork wooden stool—sits a tiny mechanitor implant.

In vanilla RimWorld, installing that implant means zooming all the way in, squinting at shelf after shelf until you finally spot the right pixel, selecting your mechanitor, carefully right-clicking the exact item without accidentally ordering them to haul corn instead, and repeating that miniature treasure hunt every single time you want to stack another sublink.

**Mechanitor Implants** puts an end to warehouse pixel-hunting. It lets you install—and surgically remove—Biotech mechanitor implants through a pawn's **Health → Operations** tab, just like any standard bionic or archotech part. Queue the operation, let your colony haul the implant to the medical bed, and let your doctor handle the rest.

## Features

- **Surgical Installation & Removal:** Adds install and remove bills to the **Health → Operations** tab for all qualifying mechanitor implants (while leaving vanilla right-click self-installation intact if you ever miss the warehouse scavenger hunt).
- **Works Beyond Colonists:** Because installation is handled as a standard surgery, doctors can install mechanitor implants into downed pawns, prisoners, or slaves—not just active colonists.
- **Full Stack & Multi-Tier Support:** Properly handles stackable implants (incrementing on install, decrementing one level at a time on removal) and multi-tier implants such as **Control Sublinks**, enforcing tier prerequisites on install and **descending-order removal** (higher-tier sublinks must be removed before lower-tier ones).
- **Vanilla Mechanics Preserved:** Retains psychic sensitivity checks, Mechlink work-type warnings (when Smithing or Intellectual work is disabled), sound effects, clean mechanitor unlinking upon Mechlink removal, and starting-mech quest protections (extracted Mechlinks will not re-trigger duplicate starting-mech quests).
- **Automatic Mod Compatibility:** Dynamically discovers implants placed in the `Body Parts/Mechtech` category (including subcategories) added by third-party mods, and automatically skips duplicate recipe generation if another mod already defines manual surgery recipes for the same implant.
- **Languages:** Includes English and Japanese translations.

## Requirements & Load Order

- **RimWorld:** 1.7
- **Required DLC:** Biotech
- **Required Mod:** [Harmony](https://github.com/pardeike/HarmonyRimWorld/releases/latest) (`brrainz.harmony`)

**Load Order:** Place **Mechanitor Implants** after **Harmony** and **Biotech**.

## How to Use

1. Select a humanlike pawn and open the **Health** tab, then switch to **Operations**.
2. Click **Add bill** and select **Install \<implant\>** or **Remove \<implant\>**.
3. Wait for a doctor with **Medicine skill 5 or higher** to perform the operation.

### Surgery Details & Caveats

- **Ingredients:**
  - **Install:** Requires **2 medicine** and **1 implant**.
  - **Remove:** Requires **1 medicine** and extracts **1 implant** upon success.
- **Prerequisites Still Apply:**
  - A pawn must be **psychically sensitive** to receive a Mechlink.
  - Sublinks and other upgrades still require an existing **Mechlink** (and any lower-tier prerequisites).
  - You cannot remove a lower-tier implant while a higher-tier level of the same implant is still installed (for example, remove high control sublinks before standard control sublinks).
- **Standard Surgery Rules:** Failed surgeries can injure the patient without installing or extracting the implant. Removing an implant from a non-colonist (such as a prisoner or guest) is treated as a faction violation, matching vanilla implant removal.
- **Smart Bill Cleanup:** If you queue multiple stackable install or remove bills and hit a tier cap or lose a prerequisite before the later bills run, invalid leftover bills are automatically cleared.

## Contributing

Due to maintenance cost considerations, **GitHub Issues are not accepted** for this repository (please do not open issues for bug reports, questions, or feature requests).

However, **Pull Requests are welcome!** If you have a bug fix, compatibility improvement, or translation update, feel free to fork the repository and submit a Pull Request.

## License

This project is licensed under the [MIT License](LICENSE.md).
