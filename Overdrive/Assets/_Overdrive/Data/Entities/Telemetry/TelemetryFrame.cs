/**
 ##
 ## OverDrive 2026
 ## All Technical rights reserved
 ##
 ## TelemetryFrame - Everything the telemetry widgets show, as one frame of
 ## the feed:
 ##   • car — CarTelemetry, the live sample of the followed car (speed,
 ##     pedals, where it is on the lap);
 ##   • trace — LapTrace, its last lap sampled along the distance;
 ##   • timing / rival — LapTiming of the followed car and of the compared one.
 ## Filled from the backend telemetry by ODTelemetryMapper, or made up by
 ## ODMockTelemetry for the catalogue previews. Pure data: no MonoBehaviour, no logic.
 ##
 */

using System;

[Serializable]
public class TelemetryFrame
{
    public CarTelemetry car;
    public LapTrace trace = new();
    public LapTiming timing = new();
    public LapTiming rival = new();
}

[Serializable]
public struct CarTelemetry
{
    public float speedKmh;      // 0 – ~350
    public float throttle;      // 0 – 1
    public float brake;         // 0 – 1
    public float lapDistance;   // 0 – 1, share of the lap already driven
    public string location;     // "Sector 2" (backend), "Turn 6" (catalogue sample)
}

[Serializable]
public class LapTrace
{
    public float lapLengthKm;                           // 5.4
    public float[] sectorEnds = Array.Empty<float>();   // share of the lap where S1, S2... end
    // One value per slice of track, from the start line: the current lap up to the car,
    // the previous lap after it.
    // Every array has the same length (Bins); the mapper uses 240 points per lap.
    public float[] speed = Array.Empty<float>();        // km/h
    public float[] throttle = Array.Empty<float>();     // 0 – 1
    public float[] brake = Array.Empty<float>();        // 0 – 1

    public int Bins => speed.Length;
}
