# Placeholder parts

[← Wiki home](Home.md)

> **Some materials sit on stock parts only so they aren't left unusable.** In real life they need a part that
> RealTPS doesn't have yet, with a different shape, a different look and a different construction. Until those
> parts exist, the stock heat shields stand in for them. They work in the thermal model, but the part you see
> isn't what that material would really be fitted to.
>
> **A note from me:** I'm not a 3D modeller. I'm doing my best to learn how to make these shields, and new parts
> will come when I can make them properly. Until then, this is how it stays.

At first, a material with no part that fit it was simply left off the stock parts. I changed that so every material
can be used. A material that no part lists is still allowed (it's loaded, but nobody can pick it, and `validate`
warns about it), but none of the shipped ones is like that anymore.

## Every material, checked against its stock part

| Material | Stock parts | Fit | Why |
|---|---|---|---|
| Cork-phenolic | rigid shields, KV pods | good | Generic early ablator; any blunt shield |
| Phenolic-fibreglass | rigid shields, KV pods | good | Mercury-type blunt heat shield |
| Avcoat 5026-39 | rigid shields, KV pods | good | Apollo and Orion blunt capsule shields |
| SLA-561V | rigid shields | good | Mars aeroshells (blunt sphere-cones); a flat stock shield is a fair stand-in |
| Carbon-phenolic | rigid shields | good | Probe forebodies (sphere-cones); fair stand-in |
| SIRCA-15 | 0.625 m and 1.25 m shields | good | Small probes; already limited to the small shields |
| PICA | rigid shields | good | Stardust, MSL, Dragon-type forebody shields |
| C-PICA | rigid shields, KV pods | good | Conformal forebody shield (Varda) |
| HEEET | rigid shields from 1.25 m | good | Tiled forebody of entry probes |
| Intumescent composite | rigid shields | good | Fictional; no real part to match |
| Gen 1, Gen 2, Gen 3 blankets | inflatable shield | good | The stock inflatable is a HIAD |
| **LI-900 silica tile** | rigid shields | **placeholder** | Real tiles line the belly of a winged vehicle: white and black tiles with gaps, not a round brown shield |
| **TUFROC** | rigid shields | **placeholder** | Made for wing leading edges and nose caps (from general knowledge; I haven't checked it against a source yet) |
| **RCC** | rigid shields (all five) | **placeholder** | A grey hot structure shaped as a nose cap or wing leading edge, with insulation behind it |
| **UHTC (ZrB2-SiC)** | 0.625 m and 1.25 m shields | **placeholder** | A small, sharp ceramic edge or nose tip |
| ADEPT carbon fabric | Umbrella shields (6 m and 2 m), RealTPS's own | good | Its own rib-supported umbrella; it left the stock inflatable |

LI-900 and TUFROC were already on the rigid shields (tiles laid out on a disc was an assumption from the start), so
their data didn't change, only their descriptions. RCC, UHTC and the ADEPT fabric had no part before; RCC and UHTC
sit on the stock parts, and the ADEPT fabric got its own part.

The parts RealTPS ships (the Laminated, Low-Profile, Dished, Tiled and Block capsule shields, Umbrella and
Stacked-Ring)
list only the materials that fit them ([Materials](Materials.md)). None of the four placeholders is on them: those
are spaceplane materials, and spaceplane parts don't exist yet.

## What each placeholder needs from its own part

This is the spec for the parts I still need to make. When one exists, it replaces the stock stand-in (see the last
section). The ADEPT fabric already has its part (the section after these).

### RCC (reinforced carbon-carbon)

- **Stand-in now:** HeatShield0, HeatShield1, HeatShield1p5, HeatShield2, HeatShield3 (`rigid_disc`).
- **Real part:** the nose cap or wing leading edge of a spaceplane. Grey, glossy coated carbon. The RCC is the
  structure itself, with insulation behind it, inside the part.
- **Part to make:** host class `hot_structure_panel`, capabilities `hot_structure` and `internal_insulation`. A
  nose cap about 1.25 m across, or a leading-edge segment that fits the stock wings. The insulation behind the
  panel is the part's `backConductance` (low) and, if needed, a `structureLimitTemp` for the frame.
- **On the stand-in:** there's nothing insulating behind it, so the plate under it reaches about 1600 K in low
  orbit (below its own 2030 K limit). Light vehicles on large shields get through low-orbit entries; dense capsules
  and Mun returns fail by surface temperature. Same niche as TUFROC, a bit hotter.

### UHTC (ZrB2-SiC ultra-high-temperature ceramic)

- **Stand-in now:** HeatShield0 and HeatShield1 only (`rigid_disc`). Large ceramic plates wouldn't be believable:
  the material is dense and brittle.
- **Real part:** the sharp nose tip or leading edge of a hypersonic vehicle. Small.
- **Part to make:** host class `hot_structure_panel`, capabilities `hot_structure` and `sharp_leading_edge`. A
  nose tip for 0.625 m, or a thin edge strip.
- **On the stand-in:** survives low orbit even on the heavy 1.25 m capsule (about 2220 K) and fails on Mun
  returns, where the surface would go past its 2600 K limit. Heavy (28 kg/m² fixed) and expensive.

### LI-900 silica tile

- **Stand-in now:** all rigid shields.
- **Real part:** a tiled belly panel for spaceplanes (Shuttle-type black tiles), or tiles on Mk2/Mk3 fuselage
  parts.
- **Part to make:** a flat or gently curved tile panel. The data doesn't need to change (class `rigid_disc` is
  enough, or a new class if the part is very different).

### TUFROC

- **Stand-in now:** all rigid shields.
- **Real part:** a wing leading edge or nose cap, like RCC.
- **Part to make:** the same parts as RCC can carry it.

## Placeholders that got their own part

### ADEPT carbon fabric

- **Was on:** the stock inflatable shield (`inflatable_blanket`), which is an inflated stack, not a rib-supported
  umbrella.
- **Now on:** the Umbrella shields, 6 m open and 2 m open (`rtpsShieldAdept`, `rtpsShieldAdeptSmall`): carbon
  cloth on eight ribs that open like an umbrella, 70° from the axis (inspired by NASA's ADEPT). Host class `deployable_rib_fabric`,
  capabilities `rib_supported_fabric` and `two_sided_radiation`, animation `RTPS_ADEPT_Deploy`, open radius 3 m and
  1 m. The material requires that class and those capabilities again, so it is offered nowhere else.
- **Taken off the stock inflatable.** Craft saved with the fabric on it load with the Gen 1 blanket in the editor;
  vessels already flying keep their fabric.
- **No unlock of its own any more.** It's the only material of the Umbrella shields, so it is their baseline and comes
  with the part, at Aerospace Tech (Aerospace Composites with Community Tech Tree).
- **The rib limit (900 K) is not a bond limit.** The solver has no radiation from the back face of the cloth, so
  the layer behind it follows the cloth: 1300 to 1800 K on orbital entries and Mun returns. With
  `structureLimitTemp = 900` every orbital entry would fail. 900 K is the part's `substrateMaxTemp`, the limit of
  the bare ribs once the cloth is gone. `two_sided_radiation` is a compatibility tag for now, not physics.
- **In the model:** a 1.5 t craft on the 6 m Umbrella takes both Mun returns with about a quarter of the cloth eroded
  (2304 K on the steep one); a 4 t craft gets through the long Mun return at 2387 K and fails the steep one; the
  2 m Umbrella behaves like the 6 m one at the same mass per area. Nothing faster survives
  (`docs/sources/MISSION_TEST_MATRIX.md`).

## When a dedicated part exists

1. The model and textures are exported from Blender to `.mu` and DDS (the Blender source and its exporter are kept
   outside the repository). With them: attach nodes, mass, size, which axis is the protected face, which direction
   is cell 1, the animation name and open radius (deployables), and the tech node and cost.
2. The part goes in `GameData/RealTPS/Parts/<Part>/`, and its `RTPS_HOST` in `data/hosts/realtps-parts.cfg`, with
   the class and capabilities listed above.
3. The material gets its `requiredHostCapabilities` back (listed above).
4. The stock stand-in loses the material: the material doesn't fit it, and the dedicated part replaces it. Saved
   craft that used it on the stand-in fall back to the stand-in's baseline in the editor.
5. Run `RtpsTool generate`, `validate` and the tests, and update the simulator rows in
   `docs/sources/MISSION_TEST_MATRIX.md`.
