# Telemetry widgets: data flow and how to change them

The widgets the user adds from the catalogue ("Telemetry" button of the race
page) and places around them: Speed, Pedals, Sectors, Lap time, each in a
Small (440 x 440) and a Large (920 x 440 design px) format.

## 1. Who does what

```
ODSportPage (race page)
 ├── ODWidgetCatalogPage ─ ODWidgetCatalogView        catalogue window, still previews
 │                         └── ODMockTelemetry.Sample()   made-up frame, previews only
 └── ODWidgetSpace                                    placed widgets, one window each
      ├── ODTelemetryFeed                             backend telemetry of the session
      │    ├── replay: RaceReplay at ODReplayPlayer.RaceTime
      │    └── live:   /race/laps, /race/position, /telemetry/speed|engine
      │         └── ODTelemetryMapper                 rows → DriverTelemetry → TelemetryFrame
      ├── ODDriverPickerView                          "Assigned driver" panel (one open at a time)
      └── ODTelemetryWidget (Speed, Pedals, ...)      draws a TelemetryFrame
```

| Layer | Files | Role |
|---|---|---|
| Data | `Data/Entities/Telemetry/*`, `Data/Mappers/ODTelemetryMapper.cs` | What a widget shows (`TelemetryFrame`, `LapTiming`), a session's cars (`DriverTelemetry`, `TelemetryTimeline`), what a widget follows (`WidgetTarget`); the stateless conversion from backend rows |
| Logic | `Logic/Telemetry/*`, `Logic/Menu/ODWidgetCatalogPage.cs` | Which source, which car each widget follows, when to refresh, where windows go |
| UI | `UI/Telemetry/*`, `UI/Organisms/ODDriverPickerView.cs` | Drawing only: no request, no decision |

## 2. One frame, step by step

1. `ODSportPage.SyncTelemetry` points the feed at the replay
   (`PlayReplay`) or the live session (`FollowLive`).
2. Ten times a second the feed moves its clock (`Version`) and the running
   order (`Order`, `OrderVersion`).
3. `ODWidgetSpace.Update` sees the new `Version` and, for each widget,
   `Refresh`:
   - resolves its targets to car numbers (`Feed.Resolve`: P1 → the leader's
     number, or a fixed car);
   - asks the feed for its frame (`Feed.Fill(number, rival, frame, out message)`);
   - on another car: `ShowTarget` (header pill) and `Restart` (forget the
     previous car's values);
   - on a status change: `ShowStatus` ("Loading telemetry for VER…");
   - when Ready: `widget.Show(frame)`.
4. `ODTelemetryWidget.Show` hands the frame's parts to the widget —
   `OnTrace(trace)`, `OnTiming(timing, rival)`, `OnCar(car, first)` — and
   then calls `Tick(dt)` every rendered frame, so values ease smoothly
   between the 10 Hz samples.

`ODTelemetryMapper.Fill` is **stateless**: it computes the frame at any time
from the car's samples alone. That is why rewinding or seeking a replay just
works, and why a widget never shows the end of a lap the car has not driven.

## 3. Changing how a widget looks

Everything is drawn in code at build time, in **design px** measured from the
card's top-left corner, header included (`ODDesign.Px`: 1 design px = 0.625
canvas units). The numbers in the code can be compared directly with the
mockups (1920 x 1200 px window).

| To change | Where |
|---|---|
| Colours shared by every widget (text, labels, tracks, grid, throttle blue, brake red, purple/green/yellow) | `UI/Telemetry/Core/ODTelemetryStyle.cs` — e.g. `ThrottleColour`, `Label`, `Well` |
| Widget sizes, corner radius, side margin | `ODTelemetryStyle`: `Square`, `Gap`, `Radius`, `Pad` |
| Number and time formats ("1:34.012", "+0.108", "5.4 km"), light digits | `ODTelemetryStyle`: `LapClock`, `Diff`, `Km`, `Digits`, `Light` |
| Glass tint of widgets, catalogue and picker (flat, no gradient) | `ODTelemetryStyle`: `GlassTint`, `ApplyGlass`, `ApplyNestedGlass` (previews) |
| Frosted card, header title, driver pill, status message | `UI/Telemetry/Core/ODTelemetryWidget.cs` (`Build`, `BuildPill`) |
| Control bar under a placed widget (handle, close dot): sizes in metres | `Logic/Telemetry/ODWidgetSpace.cs`: `BarWidth`, `BarThickness`, `BarGap`, `ButtonSize`, `ButtonGap` |
| Handle colours, hidden-at-rest fade and hold time, grab behaviour | `Interaction/XR/WindowHandle.cs`: `BarIdle`, `BarGrab`, `ShowSeconds`, `HoldSeconds` |
| Close dot (dot size and colour, grow time, × disc) | `UI/Atoms/ODCloseDot.cs`: `DotRatio`, `DotColour`, `GrowSeconds` |
| Building blocks (big readout, caps stat, name/value line, recessed box) | `ODTelemetryWidget.cs`: `Readout`, `Stat`, `Pair`, `Panel`, `Tint` |
| Gauge bars, line charts, easing speed | `ODTelemetryWidget.Parts.cs`: `Bar`, `Trace` (line thickness 3.4 px), `Eased` |
| One widget's layout | `UI/Telemetry/Widgets/ODXxxWidget.cs`: `BuildSmall` / `BuildLarge` |
| One widget's behaviour (what is written, when) | same file: `OnCar`, `OnTrace`, `OnTiming`, `Tick`, `Paint` |
| Driver picker | `UI/Organisms/ODDriverPickerView.cs` (size constants at the top) |
| Catalogue names and descriptions | `Logic/Menu/ODWidgetCatalogPage.cs`: `DefaultCatalog` |
| Preview values in the catalogue | `Logic/Telemetry/ODMockTelemetry.cs` (seeded simulation: `Seed`, `ShownLapPace`, `PreviewSeconds`) |

Each widget file starts with constants for its large layout (for example
`ODSpeedWidget`: `PlotX`, `PlotY`, `PlotH`, `VMin`, `VMax`), so moving a chart
or changing its scale is usually one number.

Example: make the Speed readout smaller in the Small format. In
`ODSpeedWidget.BuildSmall`,

```csharp
_speed = Readout(card, 0f, 113f, w, 170f, 150f, TextAlignmentOptions.Center);
//                     x    y    w  box h  font px
```

change `150f` (font size, design px) and, if needed, `113f` (top of the box).

Rules that keep the widgets smooth (follow them when editing):

- write labels through `LiveText` (`Changed(key)` / `Number(value)`), never
  `label.text = ...` every frame: strings are rebuilt only when the value
  changes;
- numbers go through `Digits(...)` (monospaced digits), so a changing value
  never makes the text shift;
- keep the content inside the card passed to `BuildSmall` / `BuildLarge`:
  `ShowStatus` hides that card as one piece.

### Seeing the result

- In the headset or in Play mode: open a replay, press "Telemetry", add the
  widget, then use its driver pill to change the car.
- The catalogue previews show every widget with the made-up sample, whatever
  the session has: press "Telemetry" (live or replay state of the race page).

## 4. Adding a widget

1. Create `UI/Telemetry/Widgets/ODXxxWidget.cs` deriving from
   `ODTelemetryWidget`: a `Title`, `BuildSmall` and `BuildLarge`, the data
   hooks it needs (`ComparesRival => true` if it shows two cars: the header
   then shows "VER 1 / HAM" and the picker offers two slots).
2. If it needs data the frame doesn't carry, add the field to
   `TelemetryFrame` / `LapTiming`, fill it in `ODTelemetryMapper.Fill`
   (backend) and in `ODMockTelemetry.Publish` (preview).
3. List it in `ODWidgetCatalogPage`: its type in `Widgets`, its definition
   (category, name, description, suggested) in `DefaultCatalog`.

## 5. States

| Status | When | What the widget shows |
|---|---|---|
| Loading | no session yet, order not known, car not fetched yet | message, header kept |
| Ready | a sample around the current time | values |
| NoData | the session has no telemetry for the car (at all, or at this time) | message |
| ConnectionLost | 2 failed live polls in a row | red message; values come back with the next answer |

Outside Ready the values are hidden, never left frozen on screen.

## 6. Not done yet

- Saved layouts and presets (widgets are lost when the app closes).
- Live mode was only checked against the route contracts, not a running
  live session.
