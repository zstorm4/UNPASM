# siminputs: the light simulators' input tools (earlier light agents; from `Instances\w1\work` and `Output\lmverify\simw`)

Author: Claude. Gathered 12/25/2026; see `..\README.md`.

`awalk2`: a source .wld's triangles in pasm's order, with corners and texture; `alights`: its lights at full float precision; `objtris`, `objtris2`,
`objvtx`: placed objects' triangles and corners as pasm's lightmapper takes them; `ev`, `ev2`: finished texels for any sky or sun from the simulator's
float terms, through pasm's DXT encoder (`dxt.cs` is in `..\l1\cs`); `greymask.py`, `amb.py` and lmverify's set-up scripts. The first group is
given an unpasm / lmtools program on its command line and loads its classes from it. These are the likely sources of the programs the agents run: nobody has compared them with those programs.
