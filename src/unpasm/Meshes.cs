//////////////////////////////////////////////////////////////////////////////////////
// Meshes.cs - step 2: every object mesh of the master as an .ape (and its .aid).
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/01/26 Claude      Created for the shipping build from the development unpasm's Program.cs (meshes).
// 12/10/26 Claude      The meshes shared out among processes of this exe, one a core (Child, _RunChildren): the same files.
// 12/22/26 Claude      Each mesh from its saved order in the recovered data's Meshes folder, when it has one (MeshOrders.cs).
// 12/29/26 Claude      An older version of a mesh the master has, for one world's bake, beside the output (StandIn.WriteBakeOnly).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class Meshes {
		// Every object mesh (.ape) decompiled to where the layout puts it (APE\<name>.ape), with its .aid when it has settings.
		// The meshes are shared out among processes of this exe, one a core (Child): each mesh is decompiled as it is alone, so
		// the files are the same as one process makes them (12/10: the step from 48 to some 8 minutes on 12 cores)...
		public static int Run( string sMst, string sOut ) {
			return _Run( sMst, sOut, null, null );
		}

		// unpasm --meshes-child <mst> <out> <claim folder> <k> <data folder>: one of those processes. It takes each mesh no other
		// has claimed in the claim folder, biggest first, and writes its report and counts there; Run's process prints them...
		public static int Child( string[] asArgs ) {
			DataFiles.Root = asArgs[5];
			Console.SetOut( new StreamWriter( Path.Combine( asArgs[3], "out_" + asArgs[4] + ".txt" ) ) { AutoFlush = true } );
			Console.SetError( new StreamWriter( Path.Combine( asArgs[3], "err_" + asArgs[4] + ".txt" ) ) { AutoFlush = true } );
			return _Run( asArgs[1], asArgs[2], asArgs[3], asArgs[4] );
		}

		static int _Run( string sMst, string sOut, string sClaimDir, string sChildNo ) {
			int nWritten = 0, nFailed = 0, nAids = 0, nStandIns = 0;
			bool bGameCube = false;
			// (the solved orders in the recovered data, when it has them: hours of search saved, the same files)
			MeshOrders.Folder = Directory.Exists( DataFiles.Meshes ) ? DataFiles.Meshes : null;
			using( Mst Master = new Mst( sMst ) ) {
				Decompile.SiblingMaster = Master.IsGameCube ? null : Master;
				bGameCube = Master.IsGameCube;
				// Which worlds place each mesh (their mesh shapes: the objects compiled and lightmapped with the level)...
				Dictionary<string, SortedSet<string>> PlacedBy = new Dictionary<string, SortedSet<string>>( StringComparer.OrdinalIgnoreCase );
				// (each placed mesh's "mesh" game data: the mesh the game draws in its place, a door's mesh=gosr_door1)
				Dictionary<string, string> DrawnAs = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
				HashSet<string> BakedInRetail = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
				foreach( MstEntry Entry in Master.Entries.Where( e => e.Ext == "wld" ) ) {
					XbWorld w = XbWorld.Read( Master, Entry );
					string sWorld = Entry.Base.ToLowerInvariant();
					foreach( XbShapeInit s in w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) ) ) {
						var Mesh = s.Data == null ? default( KeyValuePair<string, List<GameField>> ) : s.Data.Tables.FirstOrDefault( t => t.Key.Equals( "mesh", StringComparison.OrdinalIgnoreCase ) && t.Value.Count > 0 && t.Value[0].IsString );
						if( Mesh.Key != null && !DrawnAs.ContainsKey( s.MeshName ) ) {
							DrawnAs[s.MeshName] = Mesh.Value[0].Text;
						}
						// (a placement retail's bake lit: its own colour streams or lightmaps, so pasm had its .ape then)
						if( s.ColorStreams.Count > 0 || s.LightMaps.Any( l => !string.IsNullOrEmpty( l ) ) ) {
							BakedInRetail.Add( s.MeshName );
						}
						SortedSet<string> Worlds;
						if( !PlacedBy.TryGetValue( s.MeshName, out Worlds ) ) {
							PlacedBy[s.MeshName] = Worlds = new SortedSet<string>();
						}
						Worlds.Add( sWorld );
					}
				}
				// (the layout's folder: Tables\pasmlayout.csv, OutLayout.cs)
				Func<string, string> DirOf = sBase => Path.Combine( sOut, OutLayout.Folder( sBase + ".ape", "APE" ) );

				// Placed meshes the master lacks, written as a copy of the mesh the game draws in their place, so pasm's lightmapper
				// bakes the placement (it skips one whose .ape it can't find; retail's bakes had them: Repair 1's four gosr_door2
				// carry 427 baked colours each).  The mesh from standins.csv beside unpasm.exe (a swap in the game's code: a
				// vehiclerat placement is drawn as GRMRRata_00, vehiclerat.cpp), else the placement's mesh= game data (Door.cpp)...
				// (a recipe from standins.csv: the drawn mesh, others attached at its bones, its lights left out: StandIn.cs)
				Dictionary<string, StandInRecipe> StandIns = DataFiles.StandIns();
				List<string[]> LmPass = Master.IsGameCube ? new List<string[]>() : DataFiles.LmPass();	// (retail's Xbox bakes)
				List<StandInRecipe> Recipes = new List<StandInRecipe>();
				List<KeyValuePair<string, MstEntry>> Copies = new List<KeyValuePair<string, MstEntry>>();
				foreach( string sPlaced in PlacedBy.Keys.Where( k => Master.Find( k + ".ape" ) == null ).OrderBy( k => k, StringComparer.OrdinalIgnoreCase ) ) {
					StandInRecipe Recipe;
					string sDrawn;
					if( !StandIns.TryGetValue( sPlaced, out Recipe ) ) {
						if( !DrawnAs.TryGetValue( sPlaced, out sDrawn ) ) {
							continue;
						}
						Recipe = new StandInRecipe { Placed = sPlaced, Base = sDrawn };
					}
					// (only where the master shows the bake had the mesh: a placeholder pasm skipped stays skipped)
					if( !BakedInRetail.Contains( sPlaced ) && !Recipe.Cast ) {
						if( sClaimDir == null ) Console.WriteLine( "unpasm: {0} (placed, not in the master, drawn as {1}) has no baked lighting in any placement: no stand-in", sPlaced, Recipe );
						continue;
					}
					string sMissing = Recipe.Meshes.FirstOrDefault( m => Master.Find( m + ".ape" ) == null );
					if( sMissing != null ) {
						if( sClaimDir == null ) Console.WriteLine( "unpasm: {0} (placed, not in the master) is drawn as {1}, but {2} isn't in the master either: no stand-in", sPlaced, Recipe, sMissing );
						continue;
					}
					Copies.Add( new KeyValuePair<string, MstEntry>( sPlaced, Master.Find( Recipe.Base + ".ape" ) ) );
					if( !Recipe.Plain ) {
						Recipes.Add( Recipe );
					}
				}
				Func<string, ApeFile> Decompiled = sName => {
					string sNoAid;
					return Decompile.Mesh( XbMesh.Read( Master, Master.Find( sName + ".ape" ) ), out sNoAid );
				};

				List<KeyValuePair<string, MstEntry>> Jobs = Master.Entries.Where( e => e.Ext == "ape" )
						.Select( e => new KeyValuePair<string, MstEntry>( e.Base, e ) ).Concat( Copies ).ToList();
				int nJobs = Jobs.Count;
				// (the meshes by the child processes, here only their reports and counts; a child takes the biggest first)
				bool bParent = sClaimDir == null && Environment.ProcessorCount > 1 && nJobs > 1;
				if( bParent ) {
					nFailed += _RunChildren( sMst, sOut, Jobs, Math.Min( Environment.ProcessorCount, nJobs ), ref nWritten, ref nAids, ref nStandIns );
				}
				if( sClaimDir != null ) {
					Jobs = Jobs.OrderByDescending( j => j.Value.Bytes ).ThenBy( j => j.Key, StringComparer.Ordinal ).ToList();
				}
				foreach( KeyValuePair<string, MstEntry> Job in bParent ? new List<KeyValuePair<string, MstEntry>>() : Jobs ) {
					if( sClaimDir != null && !_Claim( sClaimDir, Job.Key ) ) {
						continue;
					}
					MstEntry Entry = Job.Value;
					bool bStandIn = !Job.Key.Equals( Entry.Base, StringComparison.OrdinalIgnoreCase );
					Program.Progress( nWritten + nFailed, nJobs, "{0} ({1} of {2})", Job.Key, nWritten + nFailed + 1, nJobs );
					try {
						string sAid;
						XbMesh Compiled = XbMesh.Read( Master, Entry );
						bool bLmUvs = Compiled.MadeLightmapUVs( Master, Entry );
						ApeFile Ape = Decompile.Mesh( Compiled, out sAid );
						StandInRecipe Recipe = bStandIn ? Recipes.FirstOrDefault( r => r.Placed.Equals( Job.Key, StringComparison.OrdinalIgnoreCase ) ) : null;
						if( Recipe != null ) {
							Ape = StandIn.Build( Recipe, Decompiled, () => PlacedBy[Recipe.Placed].Select( sW => XbWorld.Read( Master, Master.Find( sW + ".wld" ) ) ), sName => XbMesh.Read( Master, Master.Find( sName + ".ape" ) ) );
						}
						// (lmpass.csv: this mesh's mask texture as its own copy, which pasm's lightmapper doesn't find)...
						foreach( string[] p in LmPass.Where( p => p[0].Equals( Job.Key, StringComparison.OrdinalIgnoreCase ) ) ) {
							int nSet = 0;
							foreach( ApeSegment s in Ape.Segments ) foreach( ApeMaterial m in s.Materials ) foreach( ApeLayer l in m.Layers ) {
								for( int i = 0; i < l.Texnames.Length; i++ ) {
									if( l.Texnames[i] != null && l.Texnames[i].Equals( p[1], StringComparison.OrdinalIgnoreCase ) ) { l.Texnames[i] = p[2]; nSet++; }
								}
							}
							sAid += "# texture " + p[1] + " named " + p[2] + " (lmpass.csv: retail's bake let light through this mesh; the copy sits where pasm's lightmapper doesn't look)\r\n";
							Console.WriteLine( "unpasm: {0}.ape: {1} texture slots {2} -> {3} (lmpass.csv)", Job.Key, nSet, p[1], p[2] );
						}
						if( bStandIn ) {
							sAid += "# stand-in for the bake: " + Job.Key + " is placed but not in the master; the game draws " + (Recipe != null ? Recipe.ToString() : Entry.Base) + " in its place (unpasm, standins.csv / mesh= game data)\r\n";
						}
						// Lightmap UVs pasm made for this mesh (the master file entry's APE_ENTRY_FLAGS_LIGHTMAPUV): the
						// .aid asks for them again, so a level can lightmap its instances...
						if( bLmUvs ) {
							sAid += "generate_lightmap_uvs=1\r\n";
						}
						// Vertex radiosity (APE_ENTRY_FLAGS_VERTRAD): pasm has no setting and no .aid key for it.  It sets the flag in the
						// mesh's directory entry when it compiles a world that places the mesh vertex-lit (ApeToWorldFile.cpp 719,
						// CompileDlg.cpp 1476-1482) and keeps it from then on, so a note...
						if( (Entry.Flags & 0x1) != 0 ) {
							sAid += "# vertex radiosity: the master's entry has this flag (APE_ENTRY_FLAGS_VERTRAD); pasm sets it itself when it compiles a world that places this mesh vertex-lit\r\n";
							// (pasm refuses an .aid of only comments; this line is its default)
							if( !bLmUvs && sAid.Split( '\n' ).All( l => l.Trim() == "" || l.Contains( "#" ) ) ) {
								sAid += "generate_lightmap_uvs=0\r\n";
							}
						}
						// (a stand-in's .aid has its note; pasm refuses an .aid of only comments, so then its default too)
						if( bStandIn && sAid.Split( '\n' ).All( l => l.Trim() == "" || l.Contains( "#" ) ) ) {
							sAid += "generate_lightmap_uvs=0\r\n";
						}
						string sDir = DirOf( Job.Key );
						Directory.CreateDirectory( sDir );
						Ape.DropFlatMaterials();
						File.WriteAllBytes( Path.Combine( sDir, Job.Key + ".ape" ), Ape.Write() );
						if( sAid != "" ) {
							File.WriteAllText( Path.Combine( sDir, Job.Key + ".aid" ), sAid );
							nAids++;
						}
						nWritten++;
						if( bStandIn ) {
							nStandIns++;
							Console.WriteLine( "unpasm: {0}.ape written as {1} (placed by {2}, not in the master; the game draws that)", Job.Key, Recipe != null ? Recipe.ToString() : "a copy of " + Entry.Base, string.Join( ", ", PlacedBy[Job.Key] ) );
						}
					} catch( Exception e ) {
						Console.Error.WriteLine( "unpasm: {0}: {1}", Entry.Name, e.Message );
						nFailed++;
					}
					if( sClaimDir != null ) {
						File.WriteAllText( Path.Combine( sClaimDir, Job.Key + ".claim" ), "done" );
					}
				}
				// (a child: its counts for the parent, which writes the rest)
				if( sClaimDir != null ) {
					File.WriteAllLines( Path.Combine( sClaimDir, "stats_" + sChildNo + ".txt" ), new[] {
						string.Join( " ", new[] { nWritten, nAids, nFailed, nStandIns } ), string.Join( " ", _Counts() ) } );
					return nFailed > 0 ? 2 : 0;
				}

				StandIn.WriteBakeOnly( Master, sOut, StandIns, PlacedBy, Decompiled );
				Console.WriteLine( "unpasm: the worlds place {0} distinct meshes ({1} placed but not in the master file).", PlacedBy.Count, PlacedBy.Keys.Count( k => Master.Find( k + ".ape" ) == null ) );
			}
			Console.WriteLine( "unpasm: {0} stand-ins for placed meshes the master lacks (standins.csv, mesh= game data)", nStandIns );
			Console.WriteLine( "unpasm: {0} meshes written ({1} with an .aid) where {2} puts them; {3} failed.", nWritten, nAids, OutLayout.Describe(), nFailed );
			Program.Summary = string.Format( "{0} meshes ({1} stand-ins for placed meshes the master lacks){2}", nWritten, nStandIns, nFailed > 0 ? ", " + nFailed + " failed" : "" );
			if( bGameCube ) {
				Console.WriteLine( "unpasm: a GameCube master keeps positions, normals and texture coordinates rounded (a position to 1/2 down to 1/4096 as the mesh's size needs, a UV to 1/256, a normal to about a degree), and not the order of a mesh's triangles: the meshes are as near the art as that allows" );
			} else {
				Console.WriteLine( "unpasm: {0} rigid-segment vertices without an exact model-space position ({1} found by the wider search)", Decompile.ExactMisses, Decompile.ExactWide );
			}
			Console.WriteLine( "unpasm: {0} vertex copies pasm kept apart given a fraction of a colour step", Decompile.ColorNudges );
			Console.WriteLine( "unpasm: {0} unused vertices in no triangle pasm keeps", Decompile.OrphansUncovered );
			if( !bGameCube ) {
				Console.WriteLine( "unpasm: triangle order for NvTriStrip: {0} display lists solved ({1} already right), {2} not", StripOrder.Solved, StripOrder.Already, StripOrder.Unsolved );
			}
			Console.WriteLine( "unpasm: strip triangles drawn flipped from the art's winding: {0} written the art's way, {1} left out of collision", Decompile.FlipsWritten, Decompile.FlipsLeft );
			Console.WriteLine( "unpasm: unsolved display lists NvTriStrip would draw a face of the other way round: {0} put right, {1} not ({2} faces given a material of their own)", StripOrder.WindingFixed, StripOrder.WindingLeft, Decompile.FacesKeptApart );
			Console.WriteLine( "unpasm: {0} copies of triangles the stripper dropped written for their collision", Decompile.CopiesWritten );
			MeshOrders.PrintCounts();
			return nFailed > 0 ? 2 : 0;
		}

		// The decompiler's counts the summary prints, in one order (a child writes them, Run's process adds them up)...
		static int[] _Counts() {
			return new[] { Decompile.ExactMisses, Decompile.ExactWide, Decompile.ColorNudges, Decompile.OrphansUncovered, StripOrder.Solved, StripOrder.Already,
				StripOrder.Unsolved, StripOrder.FromVB, StripOrder.FUSolved, StripOrder.FULeft, Decompile.FlipsWritten, Decompile.FlipsLeft,
				StripOrder.WindingFixed, StripOrder.WindingLeft, Decompile.FacesKeptApart, Decompile.CopiesWritten, MeshOrders.Used, MeshOrders.NotUsed };
		}
		static void _AddCounts( int[] a ) {
			Decompile.ExactMisses += a[0]; Decompile.ExactWide += a[1]; Decompile.ColorNudges += a[2]; Decompile.OrphansUncovered += a[3];
			StripOrder.Solved += a[4]; StripOrder.Already += a[5]; StripOrder.Unsolved += a[6]; StripOrder.FromVB += a[7];
			StripOrder.FUSolved += a[8]; StripOrder.FULeft += a[9]; Decompile.FlipsWritten += a[10]; Decompile.FlipsLeft += a[11];
			StripOrder.WindingFixed += a[12]; StripOrder.WindingLeft += a[13]; Decompile.FacesKeptApart += a[14]; Decompile.CopiesWritten += a[15];
			MeshOrders.Used += a[16]; MeshOrders.NotUsed += a[17];
		}

		// A mesh taken by this child, when no other process has it yet...
		static bool _Claim( string sDir, string sName ) {
			try {
				using( new FileStream( Path.Combine( sDir, sName + ".claim" ), FileMode.CreateNew ) ) { }
				return true;
			} catch( IOException ) {
				return false;
			}
		}

		// An argument as the C runtime splits a command line back into them...
		static string _QuoteArg( string s ) {
			if( s.Length > 0 && s.IndexOfAny( new[] { ' ', '\t', '"' } ) < 0 ) return s;
			string t = s.Replace( "\"", "\\\"" );
			int nBs = 0;
			while( nBs < t.Length && t[t.Length - 1 - nBs] == '\\' ) nBs++;
			return "\"" + t + new string( '\\', nBs ) + "\"";
		}

		// n child processes share out the jobs; their reports printed in turn and their counts added to this process's;
		// returns how many failed (a mesh no process finished counts)...
		static int _RunChildren( string sMst, string sOut, List<KeyValuePair<string, MstEntry>> Jobs, int n, ref int nWritten, ref int nAids, ref int nStandIns ) {
			string sClaim = Path.Combine( Path.GetTempPath(), "unpasm_meshes_" + System.Diagnostics.Process.GetCurrentProcess().Id );
			if( Directory.Exists( sClaim ) ) Directory.Delete( sClaim, true );
			Directory.CreateDirectory( sClaim );
			string sExe = System.Reflection.Assembly.GetExecutingAssembly().Location;
			List<System.Diagnostics.Process> Kids = new List<System.Diagnostics.Process>();
			for( int k = 0; k < n; k++ ) {
				string[] asKid = { "--meshes-child", Path.GetFullPath( sMst ), Path.GetFullPath( sOut ), sClaim, k.ToString(), DataFiles.Root };
				System.Diagnostics.ProcessStartInfo Psi = new System.Diagnostics.ProcessStartInfo( sExe, string.Join( " ", asKid.Select( _QuoteArg ) ) );
				Psi.UseShellExecute = false;
				Psi.CreateNoWindow = true;
				Kids.Add( System.Diagnostics.Process.Start( Psi ) );
			}
			while( Kids.Any( p => !p.HasExited ) ) {
				int nClaimed = Directory.GetFiles( sClaim, "*.claim" ).Length;
				Program.Progress( Math.Max( 0, nClaimed - n ), Jobs.Count, "{0} of {1} meshes, {2} processes", nClaimed, Jobs.Count, n );
				System.Threading.Thread.Sleep( 500 );
			}
			int nFailed = 0;
			for( int k = 0; k < n; k++ ) {
				string sOutK = Path.Combine( sClaim, "out_" + k + ".txt" ), sErr = Path.Combine( sClaim, "err_" + k + ".txt" ), sStats = Path.Combine( sClaim, "stats_" + k + ".txt" );
				if( File.Exists( sOutK ) ) Console.Write( File.ReadAllText( sOutK ) );
				if( File.Exists( sErr ) ) Console.Error.Write( File.ReadAllText( sErr ) );
				if( !File.Exists( sStats ) ) {
					Console.Error.WriteLine( "unpasm: meshes process {0} stopped before it finished (exit {1})", k, Kids[k].ExitCode );
					continue;
				}
				string[] asStats = File.ReadAllLines( sStats );
				int[] a = asStats[0].Split( ' ' ).Select( int.Parse ).ToArray();
				nWritten += a[0]; nAids += a[1]; nFailed += a[2]; nStandIns += a[3];
				_AddCounts( asStats[1].Split( ' ' ).Select( int.Parse ).ToArray() );
			}
			foreach( KeyValuePair<string, MstEntry> j in Jobs ) {
				string sC = Path.Combine( sClaim, j.Key + ".claim" );
				if( !File.Exists( sC ) || File.ReadAllText( sC ) != "done" ) {
					Console.Error.WriteLine( "unpasm: {0}: no meshes process finished it", j.Key );
					nFailed++;
				}
			}
			Directory.Delete( sClaim, true );
			return nFailed;
		}
	}
}
