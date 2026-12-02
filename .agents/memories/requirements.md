---
id: requirements
title: Requirement Analysis
content: Requirement Analysis memo for this mod
---

# Overview
This project aims to create a mod that allows mechanitor implants from the
RimWorld Biotech DLC to be installed and removed via surgery.

## Conditions for Surgically Implantable Implants

The implant must meet all of the following conditions:

- The implant belongs to `Body Parts/Mechtech` (including subcategories).
- When installed normally, the implant grants its linked Hediff to the
  equipped Pawn.

# Functional Requirements
- Add surgeries to the Pawn's Operations tab to allow the surgical
  installation of implants that meet the "Conditions for Surgically
  Implantable Implants" mentioned above.
- **Note**: These mechanitor implants also include those added by other
  mods. If another mod already manually defines an install or remove recipe
  for the same implant and Hediff, duplicate recipe generation for that
  operation is skipped.
- When performed, the surgery behaves identically to standard implant
  installation (including allowing surgery on non-colonists such as prisoners,
  slaves, or downed pawns, and preserving Mechlink-specific confirmation,
  sound, and starting-mech quest behavior).
  - After the surgery, the patient gains the Hediff corresponding to the
    implant.
    - If the Hediff stacks (`Hediff_Level`), each installation surgery
      increments the Hediff stack level by 1 (up to the tier and Hediff
      maximum).
- Like other implants, installed implants can be removed via surgery.
  - After the surgery, the patient loses the Hediff corresponding to the
    implant (or its stack level decreases by 1 if it stacks), and 1 implant
    item is extracted just like other implants.
  - If the Hediff stacks, each removal surgery decrements the stack level by
    1 and removes the Hediff entirely once the level reaches 0.
- **Note**: Like installation surgery, removal surgery behaves identically
  to standard implant removal (including violation checks and marking
  extracted Mechlinks so they do not re-trigger the starting-mech quest).
- When the required implant differs depending on the Hediff count (e.g.,
  Control sublink), implants must be removed in descending order starting
  from the one required to achieve the higher level. In other words, you
  must implement the feature so that a lower-level implant cannot be
  removed while the patient still has a Hediff stack count higher than
  what that lower-level implant allows.
