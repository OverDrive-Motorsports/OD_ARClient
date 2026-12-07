# UI

Responsible for visual display. Scripts in this folder are **passive**: they
display data and emit events (click, value change...), but never make
decisions and never access the backend directly.
[Logic](../../Logic/Doc/README.md) feeds the UI and reacts to its events.

## Structure

```
UI/
├── Atoms/       Small runtime graphics (RoundedImage, ODHomepageSurface, ODNavigationIcon, ODTrackLine, ODToggleSwitch, ODFadeIn, ODCloseDot)
├── Molecules/   ODSegmentedControl, ContentGridItem
├── Organisms/   Page sections (ODChampionshipPanel, tiles, profile, calendar, tab bar, replay track map, error popup, driver picker...)
├── Telemetry/   Telemetry widgets (see below)
│   ├── Core/      ODTelemetryWidget (shared base + Parts), ODTelemetryStyle (formats, colours, number formats)
│   └── Widgets/   One file per widget: ODSpeedWidget, ODPedalsWidget, ODSectorsWidget, ODLapTimeWidget
├── Theme/       Design tokens and runtime builders (ODDesign, ODRuntimeUI, ODChampionshipTheme, ODSpring, ODTypeScaled)
├── Resources/   Shaders and DM Sans font assets loaded via Resources.Load
└── Prefabs/     Screens/ — the full-screen prefabs placed in the scene
```

## Design system (OverDrive VR v2)

The championship catalogue, championship pages (hors direct, live week-end,
live course, replay), replay gallery, profile / settings, error popup and
navigation bar follow the Canva design "OverDrive VR – v2" (pages
01 · Fondations and 01 · Composants):

- `Theme/ODDesign.cs` holds the tokens and runtime builders. Mockups draw a
  window at 1920 x 1200 px; `ODDesign.Px()` turns design px into window units
  (the window is 1200 x 750 units, `ODDesign.WindowSize`).
- Typeface: DM Sans (`Art/Fonts/DMSans`, OFL), TextMesh Pro assets generated
  by `Editor/ODFontAssetsSetup.cs` into `Resources/Fonts`.
- `Theme/ODChampionshipTheme.cs` applies the materials: glass window tinted by
  the championship, white 7 % plateaux, ornament bar, status pills.
- Frosted glass (`Resources/Shaders/ODGlass.shader`): `Core/Services/ODPassthroughBlur`
  blurs the Quest 3 passthrough camera and stitches each frame into a
  world-anchored panorama (`ODGlassPanorama.shader`); the glass looks it up in
  the direction behind each pixel, so it stays frosted when the panel leaves
  the camera's field of view. Pages that show glass call `Acquire` / `Release`.
- Controls: `Molecules/ODSegmentedControl` (recessed track, white 24 % pill;
  `solidPill` for the Profile / Settings switch), `Atoms/ODToggleSwitch`
  (identity blue), `ODHoverState` (gaze ring, press scale) on design buttons.
- Page layouts sit next to their display code:
  `Organisms/ODChampionshipPanel.Layout.cs`, `Organisms/ODChampionshipTile.cs`,
  `Organisms/ODProfileView.cs`, `Logic/Menu/ODCategoriesPage.cs`,
  `Logic/Menu/ODReplayCatalog.cs`.
- Replays: the championship header's "▶ Replays" capsule (every state but the
  replay page) opens the gallery: a search field, then two sections,
  "Replays" (everything available) and "Mes replays" (saved with the card's
  star, kept on the headset in PlayerPrefs — no user endpoint yet). Simple
  glass cards, no motion (`Organisms/ODReplayTile.cs`). Picking one shows the
  broadcast page (championship panel in its replay state: video card,
  podium, circuit line, "Final result"), whose back arrow returns to the
  gallery. The championship state (hors week-end / week-end / live) is
  decided by the backend data; without the backend, a popup offers to retry.
  Only the profile and settings pages still show placeholder content.
- Widget catalogue: the "Telemetry" button of the championship page (live
  and replay states) opens `Organisms/ODWidgetCatalogView` in a window of
  its own (`Logic/Menu/ODWidgetCatalogPage`): it opens right in front of the
  user, closer than the other windows (0.9 m), centred on where they look,
  without moving the windows behind it, with no window bar; the race
  keeps running.
  Side bar (title, search, categories with counts, widgets in the user's
  space), the selected category in the centre as widget cards (still
  previews in the Small format: one sample of raw data, not animated), the
  picked widget on the right (still preview in the picked format, format
  Small / Large, "Add to my space"). Previews use made-up data; placed
  widgets show the backend telemetry of the session (see Logic/Doc). The
  close button returns to the race in one action. "Add to my space" puts the
  widget, live, in front of the user
  (`Logic/Telemetry/ODWidgetSpace`), beside the catalogue rather than behind
  it: a window of its own with a Horizon OS-style control bar centred under
  it — the grab handle (hidden at rest, shown while the widget is pointed at)
  and, on its right, a dot (shown and hidden with the handle) that grows into a × button under the ray
  (`Atoms/ODCloseDot`) and removes the widget.

## Driver picker

`Organisms/ODDriverPickerView` — design "Pilote associé": the car a widget
follows. Its own window (520 px wide) on the widget's right, tops aligned,
in the widget's plane (2 mm in front, so the ray meets it first over a
neighbour), joined to the driver pill by a gold line: title and "<Widget> ·
this widget", close button, for two cars the "Followed" (white) / "Compared"
(gold) chips, search (code, name, number or "P3"), AUTOMATIC ("Follow the
leader", or "the leaders" for P1 and P2), FIXED DRIVER · RUNNING ORDER
(scrolling rows "P1 ▌VER Max Verstappen", P1 in gold, rows moved rather than
rebuilt when the order changes), the current choice on a lighter row with a
check (white followed, gold compared). Built at each opening, destroyed when
closed. View only: `Logic/Telemetry/ODWidgetSpace` fills it and listens to
`Picked`, `LeadersPicked` and `Closed`. There is no
crown symbol in `ODNavigationIcon`, so the leader row uses the trophy.

## Telemetry widgets

Design "Widgets télémétrie". Every widget derives from
`Telemetry/Core/ODTelemetryWidget`, which owns what they share:

- two formats (`WidgetFormat`, declared in Data `WidgetCatalog.cs`): Small 440 x 440, Large 920 x 440 design px, so
  they line up in a grid (`ODTelemetryStyle.SizeOf`);
- the frame: frosted glass card with one even tint — no gradient, no sheen,
  even rim (`ODTelemetryStyle.ApplyGlass` → `ODChampionshipTheme.ApplyPlainGlass`,
  also used by the catalogue window and the driver picker), radius 52,
  translucent recessed boxes inside (`Panel`); in the catalogue the previews
  are light cards (`Nest`), not a second frosted glass that would look like a
  hole through the window;
- the header: caps title and followed-driver pill with team colour, code and
  number ("VER 1", or "VER 1 / HAM" with the compared car in gold), written
  from each frame (`LapTiming.driverCode` / `driverNumber`); in the space the pill opens the driver
  picker (`EnablePicker`, `DriverPillClicked`), and while it is open the pill
  and card get a gold rim with a gold line to the picker (`SetPickerOpen`);
  `ShowTarget` writes the target, `Restart` forgets the previous car's values;
- the data path: Logic (`Logic/Telemetry/ODWidgetSpace`) pushes each
  `TelemetryFrame` with `Show()`; the base hands its parts to the widget
  (`OnCar`, `OnTrace`, `OnTiming`) and calls `Tick` every frame for easing;
  `ShowStill()` paints one frame and stops ticking (catalogue previews);
  `ShowStatus()` hides the content under a message while the feed is
  loading, has no data or lost the connection (the header stays), and the
  next frame is shown without easing;
- the live parts (`ODTelemetryWidget.Parts.cs`): `LiveText` (rewritten only
  when the value changes), `Eased`, `Bar`, `Trace` — monospaced digits and
  fixed boxes, so values move without flicker or layout shift.

Per widget: Speed (readout, lap min/top bar; large: the lap's speed trace,
bright up to the car and dimmed after it, sector marks redrawn when the real
sector ends are known), Pedals (two bars; large: both pedals over the running
lap and a lap summary), Sectors (S1–S3 with the F1 colour code; large: 24
mini-sectors of two cars), Lap time (running clock, best, delta; large: last
five laps).

Where to change colours, sizes, formats or one widget's layout:
[Logic/Doc/Telemetry-Widgets.md](../../Logic/Doc/Telemetry-Widgets.md#3-changing-how-a-widget-looks).

To add a widget: create `Telemetry/Widgets/ODXxxWidget.cs` deriving from
`ODTelemetryWidget`, give it a `Title`, build `BuildSmall` / `BuildLarge` in
design px on the card (header included, `Pad` margins), override the data
hooks it needs, then list it in `Logic/Menu/ODWidgetCatalogPage` (its type
in `Widgets`, its definition — category, name, description — in
`DefaultCatalog`).

## Allowed dependencies

None towards Core/Data/Logic. UI may use Interaction only for input-related
rendering (e.g. hover visual feedback), never for decision-making.
