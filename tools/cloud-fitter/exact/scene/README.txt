Add SceneDump.cs to src/lmtools and these lines to the command switch in src/lmtools/Program.cs:
				case "lmshapes":	return SceneDump.ShapeDump( asArgs );
				case "lmobj":		return SceneDump.ObjDump( asArgs );
				case "lmverts":		return SceneDump.VertDump( asArgs );
				case "lmscene":		return SceneDump.Run( asArgs );
				case "lmobjtri":	return SceneDump.ObjTri( asArgs );
				case "lmobjpages":	return SceneDump.ObjPages( asArgs );
				case "lmstat":		return SceneDump.StatList( asArgs );
				case "lmperm":		return SceneDump.PermFind( asArgs );
				case "apelist":		return SceneDump.ApeTris( asArgs );
For ../order, add OrderTools.cs as well:
				case "wldfind":		return OrderTools.WldFind( asArgs );
				case "wldtex":		return OrderTools.WldTex( asArgs );
				case "ordsearch":	return OrderTools.OrdSearch( asArgs );
				case "ordsolve":	return OrderTools.OrdSolve( asArgs );
Set UNPASM_LOCAL to pasm's local folder (placed objects are read from its .ape files). For worlds whose placed objects have
lightmap pages of their own, run `lmobjpages <mst> <world> <local>/APE <scene.bin>.obj` after lmscene.
