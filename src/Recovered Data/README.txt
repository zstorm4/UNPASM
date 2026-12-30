RECOVERED DATA: what unpasm reads besides the master file
==========================================================

What this folder is
-------------------
pasm bakes a world's lightmaps and vertex colours from that world's source (.wld and .aid). The compiled world in the
master file keeps the geometry but drops much of what the bake read:
  - the lightmap-only lights and the sky;
  - which surfaces blocked light;
  - the source's triangle order;
  - the art's vertex colours;
  - and more.
unpasm's step 3 (worlds) decompiles each world from the master. It then puts that lost data back from
Worlds\<world>.txt in this folder, so that pasm's bake of the decompiled source looks like retail's. Keep this folder
beside unpasm.exe (or name another with --data <folder>). unpasm downloads Worlds\ and Tables\ from
https://github.com/zstorm4/Metal-Arms-Light-Map-Recovery-Data-Files at runtime (see unpasm's README).

  Worlds\<world>.txt   one file for each of the 58 worlds: 44 campaign worlds and 14 multiplayer worlds (we01-we15)
  Tables\              the small tables the steps read (at the end of this file)
  Animations\          what the animations' 30 fps rebuild found (at the end of this file); optional
  Meshes\              the object meshes' solved orders (at the end of this file); optional
  Script Includes\     the script include library (at the end of this file)
  README.txt           this file

Nothing in here is game data copied from the master: it is settings, light lists, triangle lists and small tables.

This is the clean published copy. The development copy (Code\unpasm\Recovered\<world>.txt in the project) also
holds the work notes: why each line is there, which pasm bakes proved it, and the scores. The published copy is made
from it with Code\tools\clean_recovered.py, which keeps the header, the light lines and every "#! " line, in their
order, and gives "#! from" a plain origin. unpasm reads no note but the header, so both copies give the same .wld and
.aid byte for byte. The examples below show some notes from the development copy; the files here have none.

A world file is plain text. A line is one of:
  - a light line (no leading #): a lightmap-only light;
  - a "#! <directive> ..." line: data that unpasm applies;
  - any other "# ..." line: a note for people (history, scores, who made the line and why). unpasm ignores notes,
    except the header (the first line).
Lines may come in any order: unpasm gathers each kind by its prefix. Where order matters (the "#! order" and
"#! apetris" lines), it is the order of those lines among themselves.


Where a file comes from
-----------------------
Campaign worlds (44)
  Made from the designers' exported .wld/.aid: compared with a decompile of the master alone, and only what differs
  written down. The designers' files themselves are not part of this folder; only these data lines are. Hand edits
  and fitted lines were added later.

Multiplayer worlds (14)
  No designers' source exists.
  - Lights were fitted to retail's lightmaps or placed by hand; some were carried across from a campaign level that
    shares the geometry.
  - The sky and suns were fitted.
  - Everything was then tuned one pasm bake at a time.
  - Their "#! order" lines were fitted by hand.

The four kinds of line. Every line is one of these, and the development copy's notes say which:
  designers'  Taken from the designers' source (campaign only): order, mtlorder, clear, colors, aid,
              vertrad / novertrad, some noblock, "#! light", and the designers' own lights.
  fitted      Found by fitting to retail's lightmaps: the lmfitNNN lights, suns, sky "#! aid" lines, and the
              multiplayer order lines.
  hand edit   Found by hand and proven in a pasm bake: apetris edits, noblock, nofold, fold, backs, orderwind,
              turnfold, u1tag, snapcells, and changed lamp strengths. Each has a dated "#" note above it in the
              development copy.
  derived     Made by a tool from the master and the other lines: apetris -turn and sha256.


EXAMPLE 1: a campaign world (Town, wedttown_01.txt; shortened, "..." = more of the same)
-----------------------------------------------------------------------------------------
Lines marked [from X] are not in Town's file. They are borrowed from world X so that every line type appears once.

  # wedttown_01: floor 0/0/0; sky h 0/0/0 z 0/0/0
      The header. It holds the world's name, its ambient floor (r/g/b, 0-255) and its sky, and it is always line 1.
      In the shipped files the floor and sky here are 0: the sky is in the "#! aid" lines instead (below).
  #! sha256 61558DD25988F0927025A1CF4A81ADBEC0326AAC675FD2533E96DF91A76F9298
      The SHA-256 of the retail world's bytes in the master. The file is used only when this matches.
  #! from the designers' source .wld and .aid (unpasm lmdata)
      Free text: what the file was first made from.
  # 11/20: the 20 Fill*onlylm lamps x1.2 (0.3 -> 0.36) to retail's lightmaps (...; pasm builds f29, f30: 4.37 -> 4.23)
      A note: why a line changed, which pasm builds proved it, and the scores before and after (development copy
      only).

  Omni02*onlylm04 1 -194.174362 13.6347752 192.191 0 0 0 40 0.792156935 0.6 0.427451 0.6
      A lightmap-only light, here an omni. The fields are: name, type, x y z, dx dy dz, radius, r g b (0-1),
      intensity.
  Omni01*onlylm34 0 387.915436 -162.62384 -194.16655 0.2525273 0.943729639 0.2135516 30 0.95 0.94 0.76 0.8 0.75049156 0.7853982
      [from Mines 2] A spot: type 0, with a direction and two more numbers, the inner and outer cone angles (radians).
  #! light 3 0.152941182 0.152941182 0.196078449 or=0x20
      A light the compiled world DOES keep, whose "lights the lightmap" flag (0x20) the compile lost. The light is
      found by type and place; an ambient (type 3) is found by its colour instead, and a sun (type 2) by its direction.
  #! light 0 5369.778 -623.2701 7446.349 dir=-1.95594084,-0.907306552,0.905394554
      [from Rocket 1] The same kind of fix: that spot's direction exactly as the designers wrote it. It is not unit
      length, and pasm's cone uses it as it is.

  #! aid light_map_skylight_detail=1
  #! aid light_map_skylight_horiz_red=123   ...
      A line of the world's .aid (pasm's per-world bake settings). It replaces the line unpasm measured, or is added.
      Here it is a sky fitted to retail's lightmaps (Town's designers' .aid has none).

  #! clear vol03:008 tedt_wat1
      World material 8 of volume 3 (texture tedt_wat1, the water) does not block light (*nolmblock in the source).
  #! clear obj024 go01tcard01
      [from we01] Placed object 24 (mesh go01tcard01) is left out of the bake entirely (*nolmuse): it is not lit and
      casts no shadow.
  #! noblock obj004 gocrbldgls1
      [from Ruins 1] Placed object 4 (the glass) is lit but casts no shadow.

  #! vertrad vol00:005 tedt_met01
      This unlit material IS lit by vertex colours (pasm's vertex radiosity). Going by the master's colours, unpasm
      would guess that it is not.
  #! novertrad vol19:008 tedt_lite01
      The opposite: this material is NOT vertex-lit (its colours are the art's own), where unpasm would guess it is.
  #! colors vol02 0 000000*432
      The art's colours of vertex-lit vertices. The master no longer holds them; it holds the baked result instead.
      This line covers segment vol02 from vertex 0: 432 vertices of 000000 (black). Several colours may follow,
      each written "rrggbb" or "rrggbb*n".

  #! mtlorder 0.0=559 0.1=2200 0.2=2380 ...
      Each compiled material's place in the designers' order (volume.material=place). pasm lays out a volume's
      lightmap charts in its materials' order, so this sets where each material's charts land.
  #! order 6.0.1.0+6 6.0.0.0+6 4.1.1.52 6.1.1.4 ...
      The source's triangle order. Each triangle is named as the master holds it, volume.material.cluster.triangle,
      and "+n" means n triangles in a row. pasm seeds its lightmap charts in source order, so this order sets the
      chart layout.
  #! orderwind
      [from we14] Where a face and its back share corners, each takes the place of the compiled triangle that winds
      the same way. Without this line, the first one in the source takes the first place, whichever way it faces.
  #! lmlights first
      [from Research 2] The lightmap-only lights are written before the game's own. pasm adds a corner's lights up in
      the file's order, and the last bit of the sum can turn on it. An unpasm before 12/29/26 does not know this line.

  #! turnfold
      Two-sided faces are kept by their front, where the compiled order shows which one is the front.
  #! nofold lm
      [from Ruins 1] Two-sided lightmapped materials keep their back faces as separate triangles. "#! nofold" alone
      does this for every material, and "#! nofold volNN:MM" for that one material. "#! fold volNN:MM" does the
      reverse for one material.
  #! backs vol09 8 0,1,2,...,17.1,16.1,18,...
      [from Station 1] Material 8 of vol09 is made one-sided, with its backs written out after its fronts in this
      order. "t" is the back of front t, and "t.r" is that back turned r corners on (pasm's own cut order at the
      vis cells).

  #! apetris -turn vol08 44 6,7,8,9,10,11,12,13,14,15
      A triangle edit, replayed on the decompiled world. In segment vol08, material 44, triangles 6-15 are turned
      to face their front: corners 0 and 1 are swapped and the normals negated.
  #! apetris -flip vol00 4 67,68,74,75
      [from Ruins 1] Triangles turned over: corners 1 and 2 are swapped and the normals negated.
  #! apetris -drop vol18 3 188
      [from Morbot 1] A triangle removed.

  #! u1tag
      [from Repair 1] Unlit materials get their segment's lightmap name in their lightmap slot. Without it, pasm
      merges them across volumes, which moved where the lit materials' charts went.
  #! snapcells
      [from Trace] As the last step, each vertex that is off by less than 0.02 is stepped back onto its own side of
      the vis cell walls. This stops pasm cutting already-cut triangles into dark slivers. The line may carry
      optional numbers: "<in> <out> <limit>".


EXAMPLE 2: a multiplayer world (we01, we01multi01.txt; shortened)
-----------------------------------------------------------------
  # we01multi01: floor 0/0/0; sky h 0/0/0 z 0/0/0
  #! sha256 B50A5A10ACDF0E9950F5F1239E1D454E633D8E0F4C4775F07A5A36AFA0B5E237
  #! from lights fitted to retail's lightmaps and refined in pasm bakes
  # 12/04: vol13 (lm12) order (...)
      Header, hash, origin and a note (development copy only), as in Example 1. There is no designers' source: every light and order line
      was fitted or placed by hand.

  lmfit002 1 49.605 147.400 354.645 0 0 0 40.000 0.8889 1 0.6308 2.051400
      A fitted omni. "lmfitNNN" means the light was fitted. Other "lm..." names are hand-placed lights; designers'
      lights keep their own names.
  lmfit001 2 0 0 0 -0.33367 -0.738 -0.58653 0 1 0.6902 0.5014 0.76897
      [from we03] A fitted sun: type 2, with a direction and no place or radius.
      A light line may end with keyed values:
        - "flags=0x230": hex. 0x10 = lightmap-only, 0x20 = lights the lightmap, 0x200 = casts shadows. When no flags
          are given, they are 0x30.
        - "id=<n>" and "motif=<n>".
      "\s" in a name stands for a space.
  #! aid light_map_skylight_detail=1   (and the six horiz/zenith colours, and intens)
      The fitted sky.
  #! aid light_map_mbs=12
      [from we08] The lightmap budget. It appears only where the computed budget must be overridden; normally
      unpasm works it out from the source's area for retail's texel size.

  #! clear vol01:028 tewrflrb_02
      A floor material that does not block light.
  #! apetris -nolmblockbox vol11 21 -99999 270 -99999 99999 180.5 99999
      Material 21's triangles inside a box are moved into a copy that does not block light. The numbers are x0 x1
      z0 z1, then y0 y1 for the triangle's lowest corner. This is for one surface that blocked the light in one
      place and not in another (we01's red rock).
  #! apetris -vertrad vol15 9 0,1,2,3,...
      [from we02] These triangles are moved into a vertex-lit copy of the material, with black art colours. This is
      for slivers too thin for a lightmap chart.

  #! colors vol11 1813 000000*439
      Multiplayer worlds have no art colours to recover, so their vertex-lit surfaces get black. That is what the
      designers gave such surfaces in 99.2% of the campaign sources. Where a campaign level shares the geometry, its
      own colours are used instead (we05 takes them from Research 4).
  #! order 0.0.1.0+12 0.0.0.0+5 0.0.0.8+6 ...
      Hand-fitted chart order. The development copy's notes above it explain each change.


REFERENCE: every line type
==========================
Each entry gives the line and what it means, then "impl:" with where unpasm (src\ beside dist\) reads and applies it:
  - read: Recovery.cs, LmRecovery._FromFile;
  - applied: Worlds.cs (step 3), LightData.cs, Decompile.cs, ApeTris.cs, Uncut.cs.

Ids used below:
  volNN:MMM       material MMM of world volume mesh NN in the compiled world (the recover report's numbering)
  objNNN          the NNNth static placed mesh of the compiled world (a mesh shape with a mesh name and flag 0x8)
  <segment> <m> <t>
                  a segment of the DECOMPILED source (vol00, vol01, ...), with its material index and triangle index
                  in the order they are written, counting the edits made by earlier lines

Header and identity
  # <world>: floor r/g/b; sky h r/g/b z r/g/b
      impl: LightsFile.ParseLights (Recovery.cs). A floor above 0 adds an ambient *onlylm light "lmambient"
      (_Ambient). A sky above 0.004 is written to the .aid (SkyAid). Shipped files keep both at 0.
  #! sha256 <hex>
      impl: FromStore compares it with the world's bytes in your master. With no match the file is ignored: the world is
      written from the master alone and unpasm says so (pasm's bake of it will lack the lightmap-only lights).
  #! from <text>
      impl: shown in the recover report (Worlds\<world>\<world>_recover.txt).

Lights
  <name> <type> x y z dx dy dz radius r g b intensity [inner outer] [flags=0x..] [id=..] [motif=..]
      A light that pasm strips from the compiled world (lightmap-only, *onlylm). Type 0 = spot, 1 = omni, 2 = sun,
      3 = ambient.
      impl: ParseLights; a line with fewer than 13 fields is skipped. The name "\e" means empty and "\hX" means
      "#X". The light is added to the decompiled world's lights (DecompileWorld.ExtraLights).
  #! light <type> <x> <y> <z> (or=0x.. | clear=0x.. | remove | dir=dx,dy,dz)
      A change to a light the compiled world keeps. The light is found by type and place (under 0.05 away); an
      ambient is found by its colour and a sun by its direction.
      impl: LmData.ApplyLightFixes (LightData.cs).

Bake settings
  #! aid <key>=<value>
      impl: LmData.ApplyAid. It replaces the key in the measured .aid (LightMapSettings.Measure), or appends it.

Blocking
  #! clear volNN:MMM <texture>
      The world material does not block light.
      impl: MtlFlags = MAT_DO_NOT_BLOCK_LM.
  #! clear objNNN <mesh>
      The object is left out of the bake (*nolmuse).
      impl: NoLMUse.
  #! noblock objNNN <mesh>
      The object is lit but casts no shadow.
      impl: NoBlock. pasm takes an object's shadow from its OBJECT flags, never from its materials, so *nolmblock
      on the object's material does nothing.
  #! area volNN:MMM <tex> r g b i
      A material's area light.
      impl: MtlLight. None in the shipped files.
  #! arealight <seg> <tex> r g b i x y z
      Kept as data only, never applied. None in the shipped files.

Vertex colours
  #! vertrad volNN:MMM <texture>
  #! novertrad volNN:MMM <texture>
      impl: VertRad -> Decompile.VertRadOverride. It forces the decompiler's choice of vertex-lit (*vertrad) or not.
  #! colors <segment> <first vertex> <rrggbb>[*n] ...
      impl: LmData.ApplyColors (LightData.cs), straight after the decompile. When these lines are present, no
      .max scene is read (--art).
  #! vrtests
      The decompiler's two extra tests on vertex-lit materials (Decompile.VrTests), per world. None in the shipped files.

Faces and folding
These decide which triangles the decompiled source has, and are applied inside the decompile.
  #! turnfold
      impl: Decompile.TurnFold. Decompile.cs explains how pasm's compiled order shows the fronts.
  #! fold volNN:MM
      impl: Decompile.ForceFold.
  #! nofold   |   #! nofold lm   |   #! nofold volNN:MM
      impl: Decompile.NoFoldAll / NoFoldLM / NoFold.

Triangle edits
These are applied after the decompile, in file order, each through ApeTris.Run.
  #! apetris -turn <segment> <m> <t,...>
      Corners 0 and 1 swapped and normals negated: a back made a front again.
  #! apetris -flip <segment> <m> <t,...>
      Corners 1 and 2 swapped and normals negated.
  #! apetris -drop <segment> <m> <t,...>
      Triangles removed.
  #! apetris -step <segment> <m> <t> <corner> <x|y|z> <n>
      That corner's vertex moved n floats along the axis (n < 0: toward minus), for every triangle on it: a corner
      pasm's own cut left one float short of the others on a vis cell's plane, so that pasm files the sliver in the
      next volume. None in the shipped files.
  #! apetris -vertrad <segment> <m> <t,...>
      Triangles moved into a *vertrad copy of the material, with black colours.
  #! apetris -nolmblockbox <segment> <m> x0 x1 z0 z1 [y0 y1]
      Triangles in the box moved into a *nolmblock copy.
  #! apetris -nolmblockcut ...
      The same, but cutting triangles at the box; the order lines then place each piece by the triangle it came
      from. None in the shipped files.
  impl:
    - The edit itself: ApeTris.cs. The edits are replayed in Worlds.cs.
    - "-turn" lines come first: they move no triangle, so the numbers in later lines still hold.
    - An edit that fails stops the world ("triangle edit failed").

Order
Applied after the triangle edits.
  #! order <vol>.<mtl>.<cluster>.<tri>[+n] ...
      impl: LmData.ApplyOrder (LightData.cs). Each decompiled triangle is found in the compiled world by its
      corners and takes that triangle's place. A cut piece takes its parent's place.
  #! mtlorder <vol>.<mtl>=<place> ...
      impl: MtlOrder -> ApplyOrder, which sorts each segment's materials by their kind's place.
  #! orderwind
      impl: LmData.OrderWind (_TakeWind).

Last steps
Applied in this order.
  #! snapcells [<in> <out> <limit>]
      impl: LmData.SnapCells (LightData.cs). The defaults are 0.0004, 0.0007 and 0.02.
  #! u1tag
      impl: LmData.TagUnlitSlot.
  #! backs <segment> <m> <t>[.<r>],...
      impl: LmData.WriteBacks. The line must name every front of the material once.
  #! uncut [oneseg|topo|v2|v3|samevol]
  #! uncutveto / uncutset / uncutkeep / uncutunits / uncutorder ...
      Cut pieces put back together (LmUncut.ApplyFrom, Uncut.cs; a 12/08 prototype). None in the shipped files.


THE WHOLE PIPELINE
==================
1. Decompile and recover: unpasm's step 3 (unpasm <master> <output folder>, or --steps worlds).
   a. Read the world from the master. Find Worlds\<world>.txt in this folder and check its sha256.
   b. Decompile, with the blocking, vertex-lit and folding lines in force and the file's lights added.
   c. Apply the rest, in this order:
      - put the art colours back ("#! colors");
      - fix the kept lights ("#! light");
      - replay the "#! apetris" edits;
      - sort by "#! order", "#! mtlorder" and "#! orderwind";
      - then snapcells, u1tag, backs and uncut.
   d. Write <world>.wld and <world>.aid where Tables\pasmlayout.csv puts them (the top of pasm's local folder). The
      .aid holds:
      - the measured settings: the texel size as retail's, light_map_detail from the master entry's flags, and
        the budget from the source's own area;
      - the sky;
      - the "#! aid" lines.
   e. Write these beside them, in Worlds\<world>\ of the output:
      - <world>_recover.txt: what was applied;
      - <world>_lights.txt: the file's lights as a plain lights file;
      - <world>_vertrad.txt: the master's baked vertex colours;
      - <world>_instlight.txt.
2. pasm bakes the .wld/.aid from its local folder into a new master, as it did in 2003 (lightmaps at
   light_map_detail=2).


Changing a file
---------------
Edit a copy: copy this whole folder, change Worlds\<world>.txt there, and run unpasm with --data <that folder>. Keep
the "#! sha256" line (the file is used only for the world it names); a "# " note line is allowed anywhere but line 1. Never put
the designers' art (textures, scenes) into these files.


Tables\
-------
  pasmlayout.csv   "<file name>,<folder>": the folder of pasm's local folder each file is written to ("." = the
                   top). The texture folders matter to the bake: pasm's lightmapper looks for a transparency
                   mask only in TGA\ and some of its subfolders, and a few textures sit on purpose where it
                   does not look (TGA\root, TGA\Levels\MULTIPLAYER).
  lmpass.csv       "<mesh>,<texture>,<copy>": retail's bake let light through that mesh. The mesh is pointed at
                   a copy of its mask texture, written where the lightmapper does not look; the game draws the same.
  lmtexel.csv      "<texture>,<r>,<g>,<b>": the colour written into a mask texture's top-left texel, the one
                   texel pasm's lightmapper reads from a mask (its colour tints the light passing through).
  standinrecipes.csv  the same, for stand-ins built by a recipe from Meshes\standin_<placed mesh>.txt (its rows take the
                   place of standins.csv's for the same mesh; an unpasm before 12/29/26 does not read it).
  standins.csv     "<placed mesh>,<mesh the game draws> [...]": meshes a world places that the master lacks,
                   written as the mesh the game draws there, so the bake has them.
  blenderlayout.csv  "<file name>,<folder>", as pasmlayout.csv: the textures' folders in a Blender project's tree
                   (Textures\..., one row a texture). Read only with --layout blender, in place of pasmlayout.csv:
                   each texture it names goes to its folder; every other file goes where unpasm writes it with no
                   layout (a texture to TGA\, a mesh to APE\, a world to Worlds\<world>\, another asset to its
                   type's folder: CAM\, CSV\, ...). Such an output is not laid out for pasm. Without this file,
                   --layout blender stops with an error that names it; nothing else needs it.


Animations\
-----------
unpasm's animation step first rebuilds each animation as a 30 fps source of true rotations: the frames the Max
exporter left out are searched for until pasm's own key test keeps exactly the keys the master holds. The search
takes seconds for most animations and minutes for some, so what it found is saved here, in any number of .txt files:

  <animation> <SHA-256 of its compiled bytes in the master> <threshold> [<bone>:<frames> ...]
  <animation> <SHA-256 of its compiled bytes in the master> none

  threshold   the .aid's key threshold the source needs; -1: pasm's own (no .aid line)
  bone        the bone's index in the compiled animation
  frames      the 1/30 s frames that bone's source leaves out, e.g. 26,42 or 127-129, or - for none. A bone that is
              not named leaves out only the frames inside its held poses (the search's first try)
  none        the search found no such source: unpasm does not search again, and writes the animation the older way

  ardcwalkf01 26AD323BB766900CAFB9A8709667942A99495D196231045B272C8D22A110015C 0.5 3:37 4:26,42 10:10
  afhu_walk01 97E2922A4B28A470DE250A4648AFB8865A0280636D5B8E13B3A704B7C53AC6E9 -1

A line is used only for an animation with those compiled bytes (the name is for people), and the source built from
it is kept only when unpasm's port of pasm compiles it back to those bytes: a wrong line costs time, never a wrong
file. Without this folder, or for an animation with no line, unpasm searches for a limited number of steps.
Lines starting with # are comments. `lmtools mtx30 <mst> -hints <file>` writes the lines.

Meshes\
-------
Meshes\<mesh>.txt: what the mesh step's searches found for that mesh (its triangles' order and first corners, its
materials' order, and by how many float steps its positions and normals differ from the plain transform's), so that they
are put back in seconds instead of searched for in hours. Numbers of triangles and steps only, no value of the master.
  base   the SHA-1 of the mesh as unpasm decompiles it with no search: another master, or another unpasm, and the
         file is not used
  out    the SHA-1 of the .ape it gives
  right  how many display lists, material averages and spheres come out as compiled (checked again each time)
Where any of the three fails, or without this folder, unpasm searches the mesh as before.
`lmtools meshorders <mst> <APE folder> <Meshes folder>` writes the files from a full run's output; src\core\MeshOrders.cs
describes the lines.

Script Includes\
----------------
The Small include library (*.inc) the scripts are decompiled against. unpasm copies it to SMA\small_include
in the output, where pasm's script compiler finds it. SOURCE.txt says where it came from.
