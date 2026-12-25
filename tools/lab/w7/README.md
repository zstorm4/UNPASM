# w7: the order fitter (agent W7, 12/24 - 12/25)

Author: Claude. Gathered 12/25/2026; see `..\README.md`.

Finds an order of a world material's triangles that gives retail's index lists, lightmap charts and averages at once. Used on we04 and we02.

- `lab7\`: the current one, for lists with doubled triangles too. `XFitD.cs` anneals (`fitd`), `XChart.cs` lays out a volume's charts from an order,
  `XSum.cs` the averages, `XNb.cs` compares its links with the ones lmpack finds, `XWin.cs` / `XStr.cs` say where a triangle may stand and which strip
  comes first. `lab6\` and `lab\`: only the files that differ from lab7's; `lab` does not handle doubled triangles.
- `py\`, `work\`: helpers. `putord.py` writes an order into a .wld, `merge.py` takes a material from another folder, `joinch.py` joins two charts that
  undrawn triangles connect, `kick.py` / `evo*.sh` run many searches, `chk2.sh` checks a folder. `matest.sh`, `ma1.sh`, `stepchk.py`, `ent.py` are the
  proofs of lmtexel.csv's alpha column (29ff801); `stepchk.py` reads the art to learn the DXT3 rounding and writes nothing.

**Build:** `bash lab7/b.sh` compiles it with a copy of the we02 agent's lmtools source (`srcw7`, patched by `py\patchlab.py`). That source is not here yet:
it is merged after we02. **Run:** `walkjoin ... -show <file>` writes the lists, then `lab.exe fitd <file> <list> <order or -> <seed> <seconds> <heat> <out>
[charts]`; `W7_FULL`, `W7_SUM`, `TURN` and `EXTRA` name the charts, the averages and extra rules. Always check the result with `lmpack -check`: the
chart model needs four or more rings of triangles about a volume (`W7_RINGS`) to be right.
