Add SceneDump.cs to src/lmtools and these lines to the command switch in src/lmtools/Program.cs:
				case "lmshapes":	return SceneDump.ShapeDump( asArgs );
				case "lmobj":		return SceneDump.ObjDump( asArgs );
				case "lmverts":		return SceneDump.VertDump( asArgs );
				case "lmscene":		return SceneDump.Run( asArgs );
