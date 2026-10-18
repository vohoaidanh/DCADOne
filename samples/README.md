# Sample projects

- `headlamp.dcad` — low beam circuit: battery, fuse/relay box with fuse and relay, dash switch, two lamps,
  splice, ground point, inline connector, 14 wires, 2 sheets, 2 harnesses with topology.

The sample is **generated**: `tests/Dcad.IO.Project.Tests/HeadlampSample.cs` builds it through commands and
compares it byte for byte with these files. After an intended change, regenerate with
`DCAD_UPDATE_GOLDEN=1 dotnet test --project tests/Dcad.IO.Project.Tests` and review the diff.
Later milestones use it as golden input (nets, harness lengths, reports).
