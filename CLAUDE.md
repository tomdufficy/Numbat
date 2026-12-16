# Numbat: notes for Claude Code

Numbat is a Rhino 8 plugin (RhinoCommon, C#) of architectural modelling and analysis commands, all prefixed `nb`. It is distributed through McNeel's Yak package server as `Numbat`. It supports Rhino 8.21 or later, on Windows only.

## Layout

```
src/Numbat/Numbat.slnx               solution
src/Numbat/Numbat/Numbat.csproj      single project: net48 + net8.0 -> Numbat.rhp. <Version> lives here.
src/Numbat/Numbat/manifest.yml       Yak manifest (version injected at build time)
src/Numbat/Numbat/UI/               Numbat's shared Eto UI kit (Kit*, Display): colours, fonts, icons, buttons, dialogs
src/Numbat/Numbat/Commands/
  Analysis/                          nbGFA (live GFA window + nbGFAAssign/Check/Help), nbAF (Abstandsflächen window + helpers)
  Modelling/                         nbHandrail, nbPavementPlacer, nbRandomColour, nbTextureShuffle
  Utilities/                         nbAnon (find and anonymise a phrase everywhere in the file)
  Preview/                           in rework, Debug builds only: nbStair*, nbPV (see "Preview commands")
  Demo/                              DemoSite: the one example district every <command>Demo builds (DemoSite.txt, embedded)
scripts/Build-YakPackage.ps1         build + package into dist/*.yak (used by CI and locally)
.github/workflows/ci.yml             build + package on push to main and on every PR; .yak uploaded as an artifact
.github/workflows/release.yml        on tag v*: verify -> test Yak server -> approval -> Yak + GitHub Release
.github/actions/setup-yak/           downloads the pinned Yak CLI (one place to change its version)
.github/dependabot.yml               monthly GitHub Actions updates (NuGet deliberately excluded)
.claude/skills/release/              /release: the release procedure
docs/audit-2026-11.md                audit backlog of known issues per command
docs/nbGFA.md                        nbGFA user guide, embedded in the plugin and shown by nbGFAHelp
docs/nbAF.md                         nbAF user guide, embedded in the plugin and shown by nbAFHelp
docs/nbAnon.md                       nbAnon user guide, embedded in the plugin and shown by nbAnonHelp
docs/nbHandrail.md                   nbHandrail user guide, embedded in the plugin and shown by the window's ? button
docs/food4rhino.md                   what is on the Food4Rhino page, and when it needs updating (checked at every release)
docs/images/                         PNGs of the guides' diagrams, exported from code for GitHub
previews/                            animated previews of the tools (three.js, rendered headless; see "Animated previews")
assets/demos/                        the previews' output (<tool>.webp for the README, <tool>.gif for Food4Rhino) and older hand-made GIFs
docs/sources/                        legal texts behind nbAF's rules (PDFs ship with the plugin) and the rules table
CHANGELOG.md                         Keep a Changelog; [Unreleased] is always current
```

Larger commands each get a folder and follow this split:
- `Nb<Name>Command.cs` handles the Rhino command, prompts and options.
- `*Parameters` / `*Settings` holds user inputs.
- `*Solver` does the pure maths and validation.
- `*Builder` creates geometry.
- `*Geometry` / `*Solution` are the result containers.
- `*PreviewConduit` draws the live preview.
- `*Bake` adds objects, layers and blocks to the document.

Keep new commands in this shape.

Each tool has one discoverable command (`nbGFA`, `nbTextureShuffle`, ...). Helper commands that a window already covers (`nbGFAAssign`, `nbGFACheck`, `nbGFAHelp`) get `[CommandStyle(Style.Hidden)]`: they work when typed in full but stay out of autocomplete, so typing `nb` only lists the main tools.

**Demo commands are optional.** When developing or reworking a tool, suggest (don't add unasked) a hidden `<command>Demo` (for example `nbGFADemo`) if a ready-made test case would help users try it. When the maintainer wants one, it ships in every build, is `[CommandStyle(Style.Hidden)]`, has no options, builds plain example geometry (not registered with the tool, which starts empty as it would for a user) on a layer named `<command> demo`, replaces only that layer's contents when run again, works in any metric unit, zooms to the result and prints which command to run next. Mention it in the tool's README section and user guide.

**Every demo uses the same geometry.** All current and future demo commands (`nbAFDemo`, `nbGFADemo`, ...) build the nbAFDemo district and nothing else (the one exception, decided by the maintainer: `nbHandrailDemo` builds one example handrail per style, because a generator's demo shows its output): call `DemoSite.Add` (`Commands/Demo/`) with the demo's own layer name. Never give a demo its own example blocks, and never copy or change the site data for one tool; the rules for that data are under nbAF below.

## Shared UI kit (`src/Numbat/Numbat/UI/`)

New and reworked windows and dialogs use the kit so all of Numbat looks and behaves the same. nbGFA, nbAF, nbAnon, nbTextureShuffle and nbHandrail are on it; the others move over as they are reworked, and new commands start on it.
- Take colours from `Kit.Colours` at paint time (never cache them), so Rhino's light/dark mode and the display options apply live. Don't hard-code colours or fonts in commands.
- Fonts come from `KitFonts`, icons from `KitIcons`, buttons and cards from `KitPaint` / `KitControls`, dialogs from `KitDialog`. Sizes are in design px; `KitCanvas` applies `Kit.Scale`.
- `Display.Load()` applies the saved interface size and outline options; call it before showing a kit window.
- Every window derives from `KitWindow` and every dialog from `KitDialog`. They keep the normal Windows title bar (a custom-drawn one looked worse) with Numbat's mark as the window icon (`KitMark`: logo-brown rounded square, white lower-case "nb", drawn in code). The title is always `<command> – <full name>`, for example `nbGFA – Gross Floor Area` or `nbAF – Abstandsflächen` (German names keep their umlauts). Guides are `<that title> · Guide`; dialogs are `<command> – <what it edits>`.
- Every section of a kit window opens and closes: draw its heading with `KitPaint.SectionToggle` (chevron right when closed, down when open, optional count badge) and keep the state in a `KitSections` (one settings key per window, e.g. `af.closed`, `gfa.closed`). Section-level buttons (Add, Reset) stay visible on a closed section. Size the content by measuring the same layout code that paints it (`KitCanvas.Measure`), not by a separate height sum.
- Inside the window, a `KitPaint.Header` band shows the command name with the window-level buttons on the right, in this order from the right: ⋯ (menu), ? (guide), the eye (for a tool with a viewport preview), then view toggles. Pass `null` as the letters: the mark is already in the title bar.
- A tool that draws in the viewports registers with `KitPreview`: only one tool's preview is shown at a time, the window opened or brought back last, so colours never mix. Its window shows the eye (`KitIcon.Eye` / `EyeClosed`, which toggles `KitPreview`) and enables its conduit only while its window is open and `KitPreview.IsShown` is true. Draw tool colours in a display conduit (like `AfPreviewConduit`, `GfaPreviewConduit`), not as object colours: conduits show in every display mode and leave the user's objects unchanged.
- Windows built from native Eto controls (text boxes, grids; nbAnon) use the same parts as controls from `KitNative.cs`: `KitHeaderBar` for the header band, `KitSection` for each collapsible section (heading, count badge, section buttons, content; state in the window's `KitSections`), and `KitGridText` for read-only grid columns (fixed width, "…" for long text, full text in a `KitTip` on hover, so a grid never widens its window). Use `KitTip` wherever a native control needs a tip that changes as the mouse moves: the native tooltip is only looked up when the mouse enters a control. `KitSection` insets by 4 px for the heading's hover area, so its layout gets 12 px side padding instead of 16.
- A window opens at the height its content needs, as far as the screen allows, so it has no scrollbar by default; long lists scroll inside themselves. Keep the window's own scrolling as the fallback when the user makes it smaller or the interface size is large, rather than locking the minimum size to the content (a window taller than the screen can't be used).
- Hover tips explain limits and problems with the numbers behind them (how far over or under, in which unit, how many objects), like nbAF's clash rows and nbGFA's uses and status line.
- No how-to or instruction text in window footers. A footer holds status (for example limits met / broken) and the copyright only. Explain how things work in hover tips, the empty state of a list, or the user guide.
- Keep kit types `internal` and free of command-specific code.
- The accent comes from the Numbat logo palette (ink #2D2B28, tan #C79C69, cream #FFFBEA, brown #6C4B33, rust #A9714B): brown in light mode, tan in dark mode. Tan and rust are too light for text on light backgrounds. Keep every text/background pair at 4.5:1 contrast or better.

nbGFA keeps its user guide in `docs/nbGFA.md`. Update it in the same change as any change to nbGFA's commands, window, menus, units or GFA rules, written for architects (plain steps, no code).

Guides are shown in Rhino by `KitHelpWindow`, which renders a small Markdown subset (`#`, `##`, `- ` bullets, paragraphs, and images as `![caption](images/name.png)` on a line of their own). Keep guides to that subset; tables belong in other docs. An image is drawn in code by the command (the `images` callback of `KitHelpWindow.Show`, e.g. `AfDiagrams.Create`), so it follows light and dark mode; the PNG in `docs/images/` is only for GitHub. It is exported from the same code with `AfDiagrams.SavePng` in light mode at scale 2 (in Rhino, for example with the Rhino MCP `run_csharp` tool and reflection, since the class is internal). Export it again whenever a diagram changes. Prefix every per-user plugin setting of a command with its own prefix (`af.` for nbAF) so commands don't share window positions or colours.

## Animated previews (`previews/`)

The README's animations are generated, not recorded: short scenes drawn with three.js and rendered in a headless Edge, so they can be made again whenever a tool changes. No Rhino is involved. They are illustrations of how a tool works, not output of its code.
- `npm install` once in `previews/`, then `npm run render` (all scenes) or `npm run render -- nbAF` (one). Needs Node, Microsoft Edge and ffmpeg on the PATH. `npm run serve` plays the scenes in a browser.
- Each scene writes `assets/demos/<scene>.webp` for the README and `<scene>.gif` for Food4Rhino. Keep a README preview under about 1 MB.
- One scene per tool in `previews/scenes/<tool>.js`. Files starting with `_` are shared code or drafts and are not rendered: `_nbAF.js` (nbAF's story, window and layouts), `_afGeometry.js` (Abstandsflächen from storey volumes, following the rules in `docs/nbAF.md`), `_draft-nbAF-demo.js` (nbAF on nbAFDemo's district, parked), `_textureShuffle.js` (nbTextureShuffle's window and a procedural, tiling wood texture), `_draft-nbTextureShuffle-cubes.js` (the seat-cube version, parked), `_handrailModels.js` (nbHandrail's six styles as three.js models, for its README scene and its style-picker drawings).
- nbAF, nbGFA and nbAnon share one model (the four buildings of `LAYOUTS.grid` in `_nbAF.js`) and camera, so the previews read as one set; nbTextureShuffle needs a close-up of timber boards instead. A new preview starts from the shared model unless its tool needs something else.
- `stage.js` holds the shared look (camera, light, drawing helpers); `kit.js` recreates the UI kit in HTML: `Kit.cs` light palette, `KitFonts` sizes, `KitPaint` parts and `KitIcons`. A tool's window in a preview copies its view's layout code (for nbAF, `AfView.Body`), with the same texts and coordinates.
- Shown interactions use the same cues everywhere: a ring where a click lands, a keycap for keys (Shift, Delete), a selection box for window selection.
- Render a tool's preview again in the same change as anything that changes how its window or viewport preview looks, and check the frames (`previews/.frames/<scene>/`) before committing.
- Still images for the plugin itself come from the same pipeline: `npm run thumbs` (`thumbs.mjs`, `thumbs.html`) renders nbHandrail's style-picker drawings from `scenes/_handrailModels.js` into `src/Numbat/Numbat/Commands/Modelling/NumbatHandrail/Thumbnails/` (light and dark, 336×204, transparent) and a contact sheet to `previews/.frames/thumbs/sheet.png`. Render them again whenever a style's default dimensions change. `server.mjs` is the static server both scripts share.

## nbAF (`Commands/Analysis/NumbatAf/`)

Abstandsflächen to HBauO § 6 (Hamburg, 2025 text). nbAF and nbGFA expect the same geometry: stacked closed volumes, one per storey or part; roofs may be separate volumes.
- `AfModel` holds the live state. The truth lives on the objects: tracked volumes carry `numbat.af.role` (any value marks them; nbAF writes `tracked`, older files may say target/context) and `numbat.af.plot` user strings. Rule values are doc strings (section `numbat.af`), colours are per-user settings. There is no target building: every building is checked against every other. Plots are optional.
- Recalculation runs only while the window is open, and only reads the document. `AfPreviewConduit` draws the result; `nbAFBake` writes it to `nbAF::` layers (one undo step), `nbAFClear` deletes it. Don't write output from idle or window events.
- Output is one closed curve per building face (`AfFace`: all walls of a building facing the same way, areas unioned and clipped to outside the own footprint), never per wall or as surfaces. The checks run on these face regions. Clashes are numbered markers plus the window's list; depth labels are opt-in (`AfColours.ShowLabels`), drawn as plan text sized to fit each wall's area (`AfSolver.Labels`: deepest first, colliding or covered ones dropped, hidden on screen below 8 px).
- `AfBuildings` (volumes to buildings, no boolean union), `AfWalls` (façades, H, area outlines per wall), `AfSolver` (faces, checks), `AfExporter` (DXF R12 / SVG / JPG), `AfRules`, `AfSources`, `AfColours`, `AfDiagrams` (the guide's diagrams of the basic principles, numbers from the `AfRules` defaults).
- Rule values vary between Landesbauordnungen: keep them settings in `AfRules`, never constants, and name where a default comes from. Keep the rules table in `docs/sources/README.md` and the guide `docs/nbAF.md` up to date in the same change as any change to the rules, checks, window or export. Every source has a saved copy (where it may be redistributed) and its date in both `docs/sources/README.md` and `AfSources.cs`.
- Model check (`AfBuildings`, `AfModel`): volumes closer than the join gap (`AfRules.JoinGapMm`, default 10 mm, a doc setting outside HBauO) are one building; pairs of buildings closer than `AfRules.NearMissM` (20 cm) are `NearMisses`, reviewed in `NearMissDialog` (Join = Rhino group of the two closest volumes, Keep apart = `numbat.af.apart` user string). Open objects and leaning walls (2–15°) are counted, flags between near-miss buildings get a `Note`. Every `Flag` has a `Why` (rule and numbers, shown on hover and in bakes/exports); `IsCheck` flags (amber, e.g. near a road centre) aren't clashes and aren't baked or exported. Road centre lines are curves with the `numbat.af.road` user string. Building colours come from `AfModel.AssignColours` (buildings within 40 m never share one). Walls are flat within 5 mm and face the same way within 1°. Never change the user's geometry to fix these.
- The demo site (`Commands/Demo/DemoSite.txt`, embedded, built by `DemoSite`) is nbAFDemo's district, and every demo uses it (see "Every demo uses the same geometry"): plain coordinates of a hand-made district mass model, only moved to the origin by whole metres and stored at micrometre precision. Rounding or rotating it creates slivers and off-parallel walls, so don't. Its real modelling artifacts are kept on purpose: 5 gaps of 0.1 mm and 7 overlaps of 1–2 cm². Never put names, layers or other data from a source file into it. The demo adds plain geometry and doesn't register it: nbAF always starts empty, and the user adds volumes in the window. It has flat roofs only and no plots, so it doesn't exercise roofs, gables or the plot check.
- Expected with the HBauO defaults, in a mm model, after adding all demo volumes: 445 volumes; join gap 10 mm: 23 buildings, 2 clashes (Overlap B1/B10 11.7 m², Overlap B19 23.3 m²), 0 near-misses; join gap 0: 24 buildings, 6 clashes (4 of them noted as a 0.13 mm gap), 1 near-miss; 0 skipped faces; about 1 s per recalculation.

## nbHandrail (`Commands/Modelling/NumbatHandrail/`)

A handrail along a flat path of straight runs, in one of six styles (`HandrailStyle`: Bars, Glass, Tube, Cable, Panel, ZigZag).
- Flow: `NumbatHandrailCommand` shows `HandrailWindow` semi-modally straight away (preselected polylines become the path, a preselected baked handrail opens for editing). The window leads through steps: Path (Select curves / Draw, via `PushPickButton`; a dashed ghost railing until a style is clicked), Style (`HandrailStylePicker`: large 2×3 tiles while choosing, sliding to a compact 3×2 strip on the first click, which opens Options and Details), then the options. Enter bakes the highlighted style at any point once there is a path. The bake runs in `RunCommand` after the window closes, so it is one undo step. `-nbHandrail` is the scripted fallback, with the command-line prompts.
- `HandrailSettings` holds every value in mm with one field table (`Fields`) that drives per-user memory (one set per style, `handrail.<style>.<key>`), presets and the copy stored on a baked handrail. Never rename a field key: presets and baked handrails use them. `Defaults(style)` must give a handrail that can be baked as it is.
- `HandrailPath` (runs of nodes; every node gets a post) → `HandrailSolver` (posts, equal bays per segment, clear spans; pure maths) → `HandrailBuilder` (boxes, cylinders, spheres; box rails extruded from a mitred plan outline) → `HandrailGeometry` (members: repeated ones carry a shape key and transform) → `HandrailPreviewConduit` / `HandrailBake` (one block, repeated members as nested blocks, sub-layers per part, user strings `numbat.handrail.*` for editing).
- `HandrailPresets`: one JSON file per preset in the plugin's settings folder (`Handrail presets`), user-wide; import and export as files.
- Built for flat runs now; slopes, stairs and curves are planned. Keep the solver working on nodes and segments so they can be added there.

## Preview commands (`Commands/Preview/`)

Commands being reworked live in `src/Numbat/Numbat/Commands/Preview/`. The csproj compiles that folder only in Debug builds, so they can be developed and tested in Rhino (Debug build, launch profile or dragged-in `bin/Debug/.../Numbat.rhp`) but are absent from Release builds and the Yak package. CI builds Debug too, so they keep compiling.
- Don't list preview commands in the README command list. The README's "Commands in rework" section names them.
- No CHANGELOG entry for work on a preview command, except when it is withdrawn or returns.
- To release one: `git mv` its folder back under `Commands/Modelling` or `Commands/Analysis`, add its README section and demo, and add an "Added" (or "Changed") CHANGELOG entry saying it is back. Before 1.0 that is a minor bump.
- Their demo GIFs stay in `assets/demos/` meanwhile.

## Build and package

```powershell
dotnet build src/Numbat/Numbat/Numbat.csproj -c Release
./scripts/Build-YakPackage.ps1     # -> dist/numbat-<version>-rh8_21-win.yak
```

The build must stay at zero warnings. The package holds `net48/` and `net8.0/` subfolders with `manifest.yml` at the root, which is McNeel's multi-target layout. The RhinoCommon package version sets the Yak distribution tag (`rh8_21`), and therefore the minimum Rhino version. Only raise it deliberately, and say so in the changelog. The platform tag is `win` because Numbat is officially Windows-only. Keeping the code free of Windows-only APIs still matters, in case Mac support is added later.

## Testing in Rhino

There are no automated tests yet. To verify a change:
1. Build Debug, then run the "Rhino 8 - netcore" launch profile (`Properties/launchSettings.json`), or drag `Numbat.rhp` into Rhino 8. To test the packaged build, drag the `.yak` from `dist/` or from a CI artifact into Rhino.
2. If the Rhino MCP tools (`mcp__Rhino_MCP_Platform__*`) are available, use them to run the command (`run_command`), inspect the objects created (`list_objects`) and take a viewport screenshot (`get_viewport_image`).
3. Test in a mm model and in a metres model. Unit handling is the most common bug class here.
4. If Numbat is also installed from the Package Manager, loading the Debug `Numbat.rhp` takes over Numbat's registration, and it stays that way after Rhino restarts. When done, load the installed package's `Numbat.rhp` once (under `%APPDATA%\McNeel\Rhinoceros\packages\8.0\Numbat\<version>\net8.0`), so the maintainer's Rhino uses the release again.

## Rhino / McNeel conventions

- Use the `RhinoDoc doc` passed to `RunCommand`, never `RhinoDoc.ActiveDoc`.
- Make every document change inside `RunCommand` so Undo works. Don't add geometry from a modeless form's Closed event after the command has returned. Use `ShowSemiModal(doc, RhinoEtoApp.MainWindow)` or `ShowModal(RhinoEtoApp.MainWindow)` for Eto dialogs.
- Disable display conduits in a `finally` block so cancel or exception never leaves a preview stuck on.
- Never hardcode millimetre values. Define defaults in mm and scale them with `RhinoMath.UnitScale(UnitSystem.Millimeters, doc.ModelUnitSystem)`. Report lengths and areas with their units.
- Use `doc.ModelAbsoluteTolerance` / `doc.ModelAngleToleranceRadians` for tolerances.
- Validate layer names with `Layer.IsValidName`. Check `doc.Layers.Add` and `doc.InstanceDefinitions.Add` for a `-1` return. Don't overwrite the properties of existing layers.
- Use Eto for UI and clipboard access, not WinForms. Numbat ships Windows-only, but Eto keeps the Mac option open. `System.Drawing.Color` is fine.
- The code must compile for net48: no APIs newer than .NET Framework 4.8.
- Where practical, give dialog-driven commands a scripted fallback (`RunMode.Scripted` uses command-line options).

API reference, checked locally first:
- RhinoCommon XML docs: `~/.nuget/packages/rhinocommon/<version>/lib/net48/RhinoCommon.xml`, with `Eto.xml` and `Rhino.UI` in the same folder. Grep it for signatures and remarks.
- Guides: https://developer.rhino3d.com/guides/rhinocommon/
- API: https://developer.rhino3d.com/api/rhinocommon/
- Eto: https://developer.rhino3d.com/guides/eto/
- Yak: https://developer.rhino3d.com/guides/yak/ (the CLI reference and multi-targeted packages pages)
- Target frameworks: https://developer.rhino3d.com/guides/rhinocommon/moving-to-dotnet-core/
- Samples: https://github.com/mcneel/rhino-developer-samples

## Repo, CI and release best practice

The setup that predates Claude Code was not presumed correct. When touching repo structure, CI or release tooling, follow current official guidance over what is already there, and say so when changing it.
- GitHub Actions: https://docs.github.com/en/actions
  - Keep `permissions:` minimal.
  - Secrets: `YAK_TOKEN`, a non-expiring key from `yak login --ci`. It is stored only in the `yak-test` and `yak` environments, both limited to `v*` tags, never as a repo-level secret.
  - The `yak` environment requires the maintainer's approval. Never weaken or bypass that.
  - Security hardening: https://docs.github.com/en/actions/security-for-github-actions/security-guides/security-hardening-for-github-actions
- GitHub Releases: https://docs.github.com/en/repositories/releasing-projects-on-github
- Dependabot: https://docs.github.com/en/code-security/dependabot/working-with-dependabot/keeping-your-actions-up-to-date-with-dependabot
- Conventional Commits: https://www.conventionalcommits.org/ · Keep a Changelog: https://keepachangelog.com/ · SemVer: https://semver.org/

When unsure what current guidance says, fetch the page rather than relying on memory.

## Git workflow

- `main` is always buildable and is the only long-lived branch.
- Do work on short branches (`feat/nbpv-facing`, `fix/nbhandrail-units`, `chore/...`) and merge them through a PR once CI is green. Squash merges keep main's history to one line per change.
- Use Conventional Commits, scoped to the command where relevant: `feat(nbStair): add landing depth option`, `fix(nbHandrail): scale defaults to model units`, `docs:`, `ci:`, `refactor:`, `chore(release): v0.4.0-beta.1`.
- In the same commit or PR as any user-visible change:
  - add an entry under `## [Unreleased]` in `CHANGELOG.md`, written for users
  - update the command's README section if its behaviour, inputs or limitations changed. New commands need a README section and an "Added" entry.
  - tick off the item in `docs/audit-2026-11.md` if the change resolves one.
- Never push, merge, tag or publish without an explicit go-ahead.

## Be proactive about commits, versions and releases

The maintainer wants Claude to keep track of this without being asked:
- At the end of a coherent unit of work, suggest a commit with a proposed message. Don't let unrelated changes pile up uncommitted.
- When making a change, say which SemVer bump it implies and keep a running view of the next version, based on `[Unreleased]`.
- Say when it's a good time to open or merge a PR or to cut a release (a finished feature, a batch of fixes worth shipping), and when it isn't (half-finished work, an untested build).

## Versioning

SemVer. `<Version>` in `Numbat.csproj` is the single source of truth, and the tag must be `v<Version>`. CI enforces this.
- Before 1.0, bump the minor for a new command, a new feature or a breaking change, and the patch for fixes only.
- From 1.0, standard SemVer applies: major for breaking changes, minor for features, patch for fixes.
- Pre-releases are `-beta.N`. Increment N for each publish of the same base version, and restart at `-beta.1` for a new base version. Users need "Include pre-releases" to see them.
- Changes that only touch CI, docs or the repo don't need a release on their own. They ship with the next one.
- A Yak version can never be overwritten or re-pushed, so every publish needs a new version.
- To release, use `/release` (`.claude/skills/release/SKILL.md`).
