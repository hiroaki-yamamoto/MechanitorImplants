---
id: requirements
title: Requirement Analysis
content: Requirement Analysis memo for this mod
---

# Overview
This project aims to create a mod that allows mechanitor implants from the
RimWorld Biotech DLC to be installed via surgery.

## Conditions for Surgically Implantable Implants

The implant must meet all of the following conditions:

- The implant belongs to `Body Parts/Mechtech`.
- When installed normally, the implant grants its linked Hediff to the
  equipped Pawn.

# Functional Requirements
- Add surgeries to the Pawn's Operations tab to allow the surgical
  installation of implants that meet the "Conditions for Surgically
  Implantable Implants" mentioned above.
- **Note**: These mechanitor implants also include those added by other
  mods.
- When performed, the surgery behaves identically to standard implant
  installation.
  - After the surgery, the patient gains the Hediff corresponding to the
    implant.
    - If the Hediff stacks, the number of Hediffs gained after surgery
      increases according to the stack count.
- Like other implants, installed implants can be removed via surgery.
  - After the surgery, the patient loses the Hediff corresponding to the
    implant, and the implant item is extracted just like other implants.
- If the Hediff stacks, the number of Hediffs lost after surgery increases
  according to the stack count.
- **Note**: Like installation surgery, removal surgery behaves identically
  to standard implant removal.
- When the required implant differs depending on the Hediff count (e.g.,
  Control sublink), implants must be removed in descending order starting
  from the one required to achieve the higher level. In other words, you
  must implement the feature so that a lower-level implant cannot be
  removed while the patient still has a Hediff stack count higher than
  what that lower-level implant allows.
