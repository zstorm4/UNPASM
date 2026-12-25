# l1: lightmap simulator and light solver (agent L1)

Author: Claude. Gathered 12/25/2026; see `..\README.md`.

Simulates pasm's lightmap bake on pasm's own cut triangles, with sky, sun, lamps and the single bounce, and solves a world's lights as the designers'
whole-number values. Prepare a world with `prep.sh`, solve the sky with `cs`, find and fit lamps with `cs6` and `csj`, then confirm every result in a pasm
bake.

- `cs6\`: the main simulator and lamp fitter. `sim10b.cs` is Work5's with a zero-area fix in MinDist and a cache for sky and sun; `l6.inc` is agent
  L6's fitter with L1's modes (`scan`, `who`, `reach`), the bounce and the correction from a no-lamps bake. Build: `bash mkv.sh` in the folder.
- `csj\simj.cs`: the joint least-squares fitter, from the earlier agent on worker 1.
  Build: `csc -optimize -unsafe -platform:x64 -out:simj.exe simj.cs IntelSse.cs`
- `cs\`: the sky tools, single files built with `-platform:x64`; `ev3.cs` with `dxt.cs` needs `-platform:x86`. `skyvote.cs` and `simcheck.cs` are
  the older states of `skyvote2.cs` and `simcheck2.cs`.

`IntelSse.cs` is `src\core\IntelSse.cs`. `Hemisphere.h` (pasm's) and `nvDXTlib.lib` must be supplied.
