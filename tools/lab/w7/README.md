# w7: the order fitter (agent W7, 12/24 - 12/25)

Author: Claude. Gathered 12/25/2026; see `..\README.md`.

Finds an order of a world material's triangles that gives retail's index lists, lightmap charts and averages at once. Used on we04 and we02.

- `lab7\`: the current one, for lists with doubled triangles too. `XFitD.cs` anneals (`fitd`), `XChart.cs` lays out a volume's charts from an order,
  `XSum.cs` the averages, `XNb.cs` compares its links with the ones lmpack finds, `XWin.cs` / `XStr.cs` say where a triangle may stand and which strip
  comes first. `lab6\` and `lab\`: older states, only the files that differ from lab7's, not buildable; `lab` does not handle doubled triangles.
- `py\`, `work\`: helpers. `putord.py` writes an order into a .wld, `merge.py` takes a material from another folder, `joinch.py` joins two charts that
  undrawn triangles connect, `kick.py` / `evo*.sh` run many searches, `chk2.sh` checks a folder. `matest.sh`, `ma1.sh`, `stepchk.py`, `ent.py` are the
  proofs of lmtexel.csv's alpha column (29ff801); `stepchk.py` reads the art to learn the DXT3 rounding and writes nothing.

**Build:** `bash lab7/b.sh <new work folder>` in Git Bash. It copies `src` there, puts `lab7\src.patch` on the copy (what the fitter needs written out by
lmtools) and compiles it with the files here into `lab.exe`; `src` stays as it is. The patch was made on c325b60: where `StripSim.cs`,
`JointOrder.cs` or `WalkJoinD.cs` have changed since, it may have to be made again.

**Run** (`<m>` a master, `<f>` a folder with the world's .wld and .aid, `<k>` the material's number in it):

1. `lab.exe walkjoind <m> <f> <data> <out> <world> <k> -links -all -charts -exactstrips -show s.txt -order o.txt` with `W3_START=2 W3_IDX=1` writes the
   material's lists to `s.txt`; `W7_DUMP=<file>` and `W7_SUMS=<file>` in the same run write its volumes' charts and its averages.
2. `lab.exe fitd s.txt <list> <order file, or - for the source's> <seed> <seconds> <heat> <out> [charts]` anneals from there; 0 is right, and the order goes to
   `<out>`. `W7_FULL` and `W7_SUM` name the two files of step 1 (`W7_SUMONLY=13.5,11.5`: only those averages), `TURN="<list>:2>1,..."` which strip comes
   before which (`strd` finds them: ask some hundred decodings, a rule from few of them was false), `EXTRA=a-b,...` triangles that must stay in order.
   A volume's own average: `py\volgoal.py <dump> <laid-out .wld> <vol> <retail volume .ape> <steps>` prints it as one more goal to put behind the averages
   file, `W7_SUMONLY` then names the volume too (`9`). The steps are how far pasm's reciprocal of the corner count lies from 1/n; a bake tells them.
3. `py\putord.py` writes the order into a .wld; then `lmpack -check` and walkjoind's own check decide, not the fitter.

Two of retail's charts may be one that undrawn triangles connect (`py\joinch.py` on the dump). Most paths in `py\` and `work\` are still one PC's.
