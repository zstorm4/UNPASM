// GcAdd.cs - worlds only a GameCube mst has, added to an Xbox mst's output (unpasm <xbox .mst> <output> --gc <gamecube .mst>).
//
// we16multi16 is on the EUR, GER and FR GameCube discs only.  A GameCube world is added when the recovered data holds a data
// file for it keyed to the disc's own bytes (its #! sha256) and the Xbox mst has no world of that name.  The GameCube mst is
// extracted on its own into <output>_gc_temp (textures, meshes, worlds, tables and AI graphs, as for any mst), and from it go
// into the output only:
//   - the world's .wld and .aid (its data file's lines, its geometry lines included, applied as for any world; then its
//     "#! xbaid" lines, the Xbox's own lightmapper settings, e.g. a finer budget than the disc's) and its Worlds\<world>\ reports;
//   - the files its "#! gcneeds" line names that the output does not have yet (meshes, textures, its table and AI graph), each
//     with its .aid.  A file the Xbox output has is never replaced (the stand-in pickups stay; the Xbox's own textures stay).
// Then the temporary folder is deleted.  No GameCube mst, a GameCube mst without such a world, or an Xbox mst given as the
// GameCube one: a line saying so, nothing changed...
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class GcAdd {
		public const string TEMP_SUFFIX = "_gc_temp";

		public static int Run( string sGcMst, string sXbMst, string sOut ) {
			List<string> Worlds = new List<string>();
			try {
				using( Mst G = new Mst( sGcMst ) )
				using( Mst X = new Mst( sXbMst ) ) {
					if( !G.IsGameCube ) {
						Console.WriteLine( "unpasm: --gc {0} is not a GameCube mst: nothing added.", sGcMst );
						return 0;
					}
					if( X.IsGameCube ) {
						Console.WriteLine( "unpasm: --gc adds GameCube worlds to an Xbox mst's output; {0} is a GameCube mst: nothing added.", sXbMst );
						return 0;
					}
					foreach( MstEntry e in G.Entries.Where( x => x.Ext == "wld" ) ) {
						string sWorld = e.Base.ToLowerInvariant();
						if( X.Find( e.Name ) != null ) continue;
						string sFile = Path.Combine( DataFiles.Worlds, sWorld + ".txt" );
						if( !File.Exists( sFile ) ) continue;
						string sHash = File.ReadLines( sFile ).Where( s => s.StartsWith( "#! sha256 " ) ).Select( s => s.Substring( 10 ).Trim() ).FirstOrDefault();
						if( sHash != null && sHash.Equals( LmRecovery.Hash( G.ReadRaw( e ) ), StringComparison.OrdinalIgnoreCase ) ) Worlds.Add( sWorld );
					}
				}
			} catch( Exception e ) {
				Console.Error.WriteLine( "unpasm: --gc {0}: {1}", sGcMst, e.Message );
				return 2;
			}
			if( Worlds.Count == 0 ) {
				Console.WriteLine( "unpasm: {0} has no world the Xbox mst lacks with recovery data for it: nothing added.", sGcMst );
				Program.Summary = "no GameCube-only world with recovery data";
				return 0;
			}
			string sTemp = sOut.TrimEnd( Path.DirectorySeparatorChar, '/' ) + TEMP_SUFFIX;
			int nFailed = 0;
			try {
				if( Directory.Exists( sTemp ) ) Directory.Delete( sTemp, true );
				Console.WriteLine( "unpasm: the GameCube mst's {0} extracted into {1} first.", string.Join( ", ", Worlds ), sTemp );
				nFailed += Textures.Run( sGcMst, sTemp, null, null ) != 0 ? 1 : 0;
				nFailed += Meshes.Run( sGcMst, sTemp ) != 0 ? 1 : 0;
				Unpasm.Worlds.Only = new HashSet<string>( Worlds, StringComparer.OrdinalIgnoreCase );
				try {
					nFailed += Unpasm.Worlds.Run( sGcMst, sTemp, null ) != 0 ? 1 : 0;
				} finally {
					Unpasm.Worlds.Only = null;
				}
				nFailed += AssetCommands.Run( sGcMst, sTemp, new[] { "csv", "gt" }, "auto" ) != 0 ? 1 : 0;
				Dictionary<string, string> Have = _Files( sOut ), Temp = _Files( sTemp );
				List<string> Added = new List<string>();
				foreach( string sWorld in Worlds ) {
					string[] asData = File.ReadAllLines( Path.Combine( DataFiles.Worlds, sWorld + ".txt" ) );
					List<string> XbAid = asData.Where( s => s.StartsWith( "#! xbaid " ) ).Select( s => s.Substring( 9 ).Trim() ).ToList();
					List<string> Needs = asData.Where( s => s.StartsWith( "#! gcneeds " ) ).SelectMany( s => s.Substring( 11 ).Split( new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries ) ).ToList();
					// (the world: .wld and .aid where the temporary output has them, the Xbox's lightmapper settings on its .aid)...
					foreach( string sExt in new[] { ".wld", ".aid" } ) {
						string sFrom;
						if( !Temp.TryGetValue( sWorld + sExt, out sFrom ) ) throw new FileNotFoundException( sWorld + sExt + " was not written" );
						string sTo = Path.Combine( sOut, sFrom.Substring( sTemp.Length ).TrimStart( Path.DirectorySeparatorChar ) );
						Directory.CreateDirectory( Path.GetDirectoryName( sTo ) );
						if( sExt == ".aid" ) File.WriteAllText( sTo, LmData.ApplyAid( File.ReadAllText( sFrom ), XbAid ) );
						else File.Copy( sFrom, sTo, true );
						Added.Add( sTo.Substring( sOut.Length ).TrimStart( Path.DirectorySeparatorChar ) );
					}
					string sReports = Path.Combine( sTemp, "Worlds", sWorld );
					if( Directory.Exists( sReports ) ) {
						foreach( string f in Directory.GetFiles( sReports ) ) {
							string sTo = Path.Combine( sOut, "Worlds", sWorld, Path.GetFileName( f ) );
							Directory.CreateDirectory( Path.GetDirectoryName( sTo ) );
							File.Copy( f, sTo, true );
						}
					}
					// (the files it needs that the output lacks, each with its .aid)...
					foreach( string sName in Needs ) {
						if( Have.ContainsKey( sName ) ) continue;
						string sFrom;
						if( !Temp.TryGetValue( sName, out sFrom ) ) {
							Console.Error.WriteLine( "unpasm: {0} needs {1}, which the GameCube mst's extraction did not write", sWorld, sName );
							nFailed++;
							continue;
						}
						foreach( string f in new[] { sFrom, Path.ChangeExtension( sFrom, ".aid" ) }.Distinct().Where( File.Exists ) ) {
							string sTo = Path.Combine( sOut, f.Substring( sTemp.Length ).TrimStart( Path.DirectorySeparatorChar ) );
							if( File.Exists( sTo ) ) continue;
							Directory.CreateDirectory( Path.GetDirectoryName( sTo ) );
							File.Copy( f, sTo );
							Added.Add( sTo.Substring( sOut.Length ).TrimStart( Path.DirectorySeparatorChar ) );
						}
						Have[sName] = sFrom;
					}
					Console.WriteLine( "unpasm: {0} added from the GameCube mst with {1} files it needs; its .aid takes the Xbox settings {2}", sWorld,
						Needs.Count, XbAid.Count > 0 ? string.Join( " ", XbAid ) : "(none: the disc's)" );
				}
				File.WriteAllLines( Path.Combine( sOut, "_gamecube_worlds.txt" ), new[] {
					"Worlds only a GameCube mst has, added by unpasm --gc " + sGcMst + ": " + string.Join( " ", Worlds ),
					"Files added (the output's own files are never replaced):" }.Concat( Added.Select( s => "  " + s ) ) );
				Program.Summary = string.Format( "{0} GameCube-only world{1} added ({2}), {3} files", Worlds.Count, Worlds.Count == 1 ? "" : "s", string.Join( " ", Worlds ), Added.Count );
			} catch( Exception e ) {
				Console.Error.WriteLine( "unpasm: --gc: {0}", e.Message );
				nFailed++;
			} finally {
				foreach( string d in new[] { sTemp, sTemp + StandIn.BAKE_ONLY_SUFFIX, sTemp + Program.RETAIL_LIGHTMAPS_SUFFIX } ) {
					try { if( Directory.Exists( d ) ) Directory.Delete( d, true ); } catch( Exception ) { }
				}
			}
			return nFailed > 0 ? 2 : 0;
		}

		// Every file of a folder tree by its name (the first one found where two share it)...
		static Dictionary<string, string> _Files( string sRoot ) {
			Dictionary<string, string> D = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			if( !Directory.Exists( sRoot ) ) return D;
			foreach( string f in Directory.EnumerateFiles( sRoot, "*", SearchOption.AllDirectories ).OrderBy( x => x, StringComparer.OrdinalIgnoreCase ) ) {
				string n = Path.GetFileName( f );
				if( !D.ContainsKey( n ) ) D[n] = f;
			}
			return D;
		}
	}
}
