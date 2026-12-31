RECOVERED DATA: what unpasm reads besides the mst
=================================================

Keep this folder beside unpasm.exe (or name another with --data <folder>).

As it comes in the zip it holds only:
  Script Includes\     the Small include library the game's scripts are decompiled against. unpasm copies it to
                       SMA\small_include in its output, for pasm to compile the scripts with (SOURCE.txt says where it is from).
  README.txt           this file

On its first run (and whenever there is a newer commit) unpasm downloads the rest from
https://github.com/zstorm4/Metal-Arms-Light-Map-Recovery-Data-Files into this folder:
  Worlds\<world>.txt   what each world's compiled form no longer holds about its bake: the lightmap-only lights, the sky,
                       which surfaces blocked light, the triangles' order, the art's vertex colours, and more. One file a
                       world: the 58 Xbox worlds, the two E3 2003 levels, and we16multi16 (the GameCube-only level).
  Tables\              small tables the steps read (pasm's folders, mask textures, stand-in meshes, ...)
  Meshes\              the object meshes' triangle orders, so that pasm compiles them to retail's bytes
  Animations\          the animations' saved search results (30 fps output without searching)
  download.txt         the commit downloaded

Nothing in there is game data copied from an mst: it is settings, light lists, triangle lists and small tables, each
used only for the world or mesh whose bytes it names (a hash).

FORMAT.txt in that repository describes every line type of the world files, where each file came from, the tables, and
the whole pipeline. unpasm's README.md ("The Recovered Data folder") says how the download works (--offline, --data,
--update-data).
