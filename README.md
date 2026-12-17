<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/brand/numbat-icon-tile.svg">
    <img src="assets/brand/numbat-icon.svg" width="160" alt="Numbat logo">
  </picture>
</p>

# Numbat

Architectural modelling and analysis tools for Rhino 8. Every command starts with `nb`, so typing `nb` in Rhino lists them all.

| Command | What it does |
|---|---|
| [`nbGFA`](#nbgfa) | Live gross floor area tracking by use, with limits and a total target. |
| [`nbAF`](#nbaf) | Live Abstandsflächen (setback areas, HBauO § 6) with clash checks against neighbours and plots. |
| [`nbAnon`](#nbanon) | Finds names (your company's, a client's) everywhere in a file and anonymises them. |
| [`nbTextureShuffle`](#nbtextureshuffle) | Breaks up repeating textures by shuffling their mapping. |
| [`nbHandrail`](#nbhandrail) | Configurable handrails with rails, posts, infill and panels. |
| [`nbPavementPlacer`](#nbpavementplacer) | Arrays a paving module along curves. |
| [`nbRandomColour`](#nbrandomcolour) | Randomises layer colours. |
| [`nbPaper`](#nbpaper) | Draws paper sheets (A0–A4 or custom) at a drawing scale on your plan, each with a layout at that scale. |

## Installation

Requires Rhino 8.21 or later on Windows.

In Rhino, open the **Package Manager**, tick **Include pre-releases**, search for **Numbat** and click **Install**. What changed in each version is in the [changelog](CHANGELOG.md).

## nbGFA

Tracks gross floor area while you model. Model each storey as one closed box and give it a use (Residential, Office, ..., or Unassigned while you decide). A floating window shows each use's GFA and share of the total, flags uses outside their limits (% or m²) with the numbers on hover, and warns when the total is off its target. GFA is reported in m².

<p align="center">
  <img src="assets/demos/nbGFA.webp" width="900" alt="nbGFA: selecting buildings and clicking a use assigns them; Office goes over its 40% limit until its set-back storeys move to Residential">
</p>

The full guide is in [docs/nbGFA.md](docs/nbGFA.md), and in Rhino behind the window's **?** button.

Everything is done from the window. These helper commands are for macros and keyboard users. They don't appear as you type, but work when typed in full:

| Command | What it does |
|---|---|
| `nbGFAAssign` | Select volumes, then pick a use (or Exclude) on the command line. |
| `nbGFACheck` | Checks assigned volumes: open, tilted, no flat bottom, overlapping. |
| `nbGFAHelp` | Opens the guide. |
| `nbGFADemo` | Adds an example district (some 450 storey volumes, the same as `nbAFDemo`) to try nbGFA on. |

## nbAF

Draws the Abstandsflächen of a massing model: the areas in front of outer walls that German building codes require to be kept free. Model buildings the same way as for nbGFA (one closed box per storey, stacked; a pitched roof can be its own volume), and add them in the nbAF window. nbAF shows one Abstandsfläche per building face (stepped walls joined, as the Hamburg FAQ asks) as a live preview, checks every building against every other, and numbers and lists the clashes, explaining each one: overlapping areas, areas reaching into another building, and areas reaching another building's plot.

<p align="center">
  <img src="assets/demos/nbAF.webp" width="900" alt="nbAF: adding four buildings shows two clashes in the window and the model; deleting two set-back storeys clears them">
</p>

- **Rules:** Hamburg, HBauO § 6 (2025 text). Depth 0.4 H, at least 2.50 m (0.2 H in GE/GI). Roofs under 70° add a third of their height to H, steeper roofs all of it, and gable walls count up to the ridge. Every value can be changed in the window, for example when a Bebauungsplan sets other depths, and is saved in the file.
- **Roads:** add road centre lines and nbAF flags Abstandsflächen reaching past a road's middle (§ 6 Abs. 2).
- **Model check:** what looks exact often isn't. Volumes closer than 10 mm count as one building, buildings that almost touch are listed for you to join or keep apart, and Colour by building shows what nbAF counts as one building.
- **Bake** adds the result to `nbAF::` layers as closed curves, one per building face, in one undo step, with depth dimensions if you turned them on. **Export** saves a 2D top view as DXF, SVG (1:500) or JPG, in metres, with a legend: light blue Abstandsflächen, red clash zones, blue dashed plots, black footprints, and optional clash numbers, notes and dimensions.
- Not covered yet: Baulasten, boundary walls, ignorable projections, dormers and sloping ground.

The full guide, which starts with diagrams of the basic principles, is in [docs/nbAF.md](docs/nbAF.md), and in Rhino behind the window's **?** button. The legal texts, with saved copies, and which paragraphs are implemented are listed in [docs/sources/](docs/sources/README.md).

Everything is done from the window. These helper commands are for macros and keyboard users. They don't appear as you type, but work when typed in full:

| Command | What it does |
|---|---|
| `nbAFAdd` | Pick volumes to track. |
| `nbAFSetPlot` | Set a building's plot curve, for example `nbAFSetPlot B2`. |
| `nbAFAddRoad` | Pick curves to use as road centre lines. |
| `nbAFBake` | Bake the current result to the `nbAF` layers. |
| `nbAFClear` | Delete everything nbAF baked. The buildings stay tracked. |
| `nbAFSources` | List the legal texts and open the saved copy or the live page. |
| `nbAFHelp` | Opens the guide. |
| `nbAFDemo` | Adds an example district (some 450 storey volumes) to try nbAF on. Add them in the window like your own volumes. |

## nbAnon

Finds words or phrases, such as your company's or a client's name and city (separate several with commas), everywhere a Rhino file keeps text, and replaces them before you share the file. It looks in layer names, blocks (including everything inside nested blocks), object names, hyperlinks and user text, text and dimensions, groups, document user text and notes, named views, CPlanes, positions, layer states and layouts, linetypes, hatch and dimension styles, materials, and reports file paths. You review every place it was found, untick what should stay, and choose a random code (1 to 8 characters), a random word, your own text or nothing as the replacement. Random codes and words can stay the same everywhere or differ in every place, like code words. All changes are one undo step, and the list can be saved as a report.

<p align="center">
  <img src="assets/demos/nbAnon.webp" width="900" alt="nbAnon: finding ACME and Odense in eight places, unticking one, and anonymising the rest; the names in the model change">
</p>

The guide is in [docs/nbAnon.md](docs/nbAnon.md), and in Rhino behind the window's **?** button (or `nbAnonHelp`).

## nbTextureShuffle

Breaks up obviously repeating textures such as brick, stone or timber cladding. Select surfaces, polysurfaces, meshes or SubDs, open the window and click **Shuffle** as often as you like. Each click moves their box mapping by a new random amount and is one undo step.

<p align="center">
  <img src="assets/demos/nbTextureShuffle.webp" width="900" alt="nbTextureShuffle: timber boards that all show the same grain and knots are shuffled until each looks like a different piece of wood">
</p>

- **Repeat X / Y / Z**: the size of one texture repeat. Changing it resizes the selection's mapping straight away.
- **Align to**: World keeps neighbouring objects continuous; Object follows each object's largest flat face.
- **Same for all selected**: every selected object moves by the same amount; off, each gets its own.
- **Shift up to / along**: how far, and in which directions, the texture may move.
- **Straighten** puts the mapping back at its starting position. **Remove mapping** returns to Rhino's default mapping.

For macros, `-nbTextureShuffle` shuffles the selected objects once with the window's saved settings.

## nbHandrail

Builds a handrail along points you pick. Options include top and bottom rails, posts, vertical or zig-zag infill, framed panels, sheets, end tabs and support feet.

<p align="center">
  <img src="assets/demos/nbHandrail.gif" width="900" alt="nbHandrail: picking points and adjusting the handrail options">
</p>

## nbPavementPlacer

Arrays a paving module along curves, with options for rows, gaps, rotation, scale variation, side and start point.

<p align="center">
  <img src="assets/demos/nbPavementPlacer.gif" width="640" alt="nbPavementPlacer: placing pavers along a curve and adjusting the options">
</p>

## nbRandomColour

Randomises layer colours, either per layer or per top-level layer group, with lighter shades for the layers nested inside.

## nbPaper

Draws paper sheets at a drawing scale, for example A1 at 1:200, on a 1:1 plan, and makes a layout for each one. Put your plans inside the sheets, and the layouts are already set up at the right scale.

- Choose **Sheet** (A0 to A4, or a custom size in mm on paper), **Orientation**, **Scale** (pick one or type any 1:N) and **Padding** (the margin in mm on paper between the sheet's edge and the printable area). The popup shows the sheet's size in the model's units as you change them.
- **Plane** is where the sheets go: Top (the default), the active construction plane, a named construction plane or a named view. Each layout looks straight down onto that plane, with the sheet's top edge at the top of the page.
- Click **Place**, then click each sheet's centre. Sheets follow the mouse and are placed one after another until you press Enter. **Rotate** turns them by an angle or along two points; **AlignToLine** lines their bottom edge up with a line or curve you pick. The turn is kept for every sheet that follows, so a plan can stay on real north in the model and still come out upright on its layout.
- Each sheet is an outline, an inner rectangle for the printable area (when there is padding) and its name, grouped on a layer named `nbPaper`. Names are numbered on from a prefix ("A1-01 · 1:200", "A1-02 · 1:200", ...); change the prefix under **Name**. The name is written above the sheet's top left corner, outside the sheet so it never prints.
- With **Make a layout for each sheet**, each sheet gets a layout of the same name, the size of the paper, with one detail that fills the printable area at the scale, centred on the sheet and locked. In Rhino 9 the layouts of one run go into a layout group named after the prefix ("A1"), so you can print or export them together; Rhino 8 has no layout groups.
- Moved or turned a sheet, or renamed a layout? Run `nbPaperSync`: each detail follows its sheet again, and a layout's new name is copied to its sheet. A copied sheet has no layout of its own.
- Undo removes the sheets but not their layouts; delete those in the Layouts panel.

For macros, `-nbPaper` asks for the centres on the command line, with the sheet, orientation, scale, padding, plane (Top or the active construction plane), layouts, name prefix and label as options.

## Commands in rework

nbStair, nbStairStraight, nbStairSpiral and nbPV are withdrawn for now while they are rebuilt to a more professional standard. They will return in a later release. nbProgramBlocks and nbTemplate have been retired.

## Building from source

Requires the .NET 8 SDK on Windows.

```powershell
dotnet build src/Numbat/Numbat/Numbat.csproj -c Release   # build the plug-in
./scripts/Build-YakPackage.ps1                            # build and package into dist/*.yak
```

To try a build, drag `Numbat.rhp` from `bin/` into Rhino. Debug builds also contain the commands in rework. Conventions, CI and the release process are described in [CLAUDE.md](CLAUDE.md).

## License

MIT. See [LICENSE](LICENSE).
