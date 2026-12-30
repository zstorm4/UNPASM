//////////////////////////////////////////////////////////////////////////////////////
// StandIn.cs - a placed mesh the master lacks, built from the meshes the game draws in its place.
//
// A world can place a mesh with no entry in the master: the game builds something else there (a door from its mesh=
// game data, a RAT vehicle from fixed meshes in its code), but pasm's lightmapper baked the placement with the placed
// mesh's .ape, and skips it when the .ape isn't there.  standins.csv beside unpasm.exe gives each such mesh a recipe:
//
//   <placed mesh>,<mesh> [<mesh>@<bone>]... [-lights]
//
// The first mesh as it is; each <mesh>@<bone> attached as the game attaches it, its model space at that bone of the first
// mesh, in its rest pose, unit (CEntity::Relocate_RotXlatFromUnitMtx_WS with the bone's palette matrix, then glued:
// vehiclerat.cpp ClassHierarchyAddToWorld, the RAT's turret at AttachPoint_Turret); -lights leaves out the meshes' own
// lights (dynamic lights the game would switch on: the RAT's headlamp).  Research 1's grmrratnd00 = GRMRRata_00 with
// grmrturret1 at AttachPoint_Turret.  A placement whose mesh= game data names a mesh in the master needs no row.
//
//   <placed mesh>,<mesh>,-cut
//
// The placed mesh was another shape than the drawn one, and the world is cut along it: the shape is read from the world's
// own geometry at the placements (StandInCut below), the drawn mesh gives its bones, materials and vertex format.
// Repair 1's gosr_door2 (its four upper doorways) with gosr_door1.
//
//   <placed mesh>,<mesh>,-nohull
//
// The drawn mesh's undrawn triangles left out.  In pasm's lightmapper every material of a placed object blocks light, an
// undrawn one too: GRMRRata_00's collision box round its whole body darkened the floor under Research 1's parked RATs, where
// retail's has the light between the wheels.
//
//   <placed mesh>,<mesh>,-colours
//
// Vertices added until pasm makes as many as retail's worlds hold baked colours for in each vertex buffer of a placement (their
// colour streams): a corner that shares its vertex gets one of its own, the texture place moved a little; no triangle moves.
// What the missing mesh had there is not known, only how many.  gormpmain1 is in the master with 921 vertices, and Reactor 1's
// placements hold 947 colours: retail baked an older one.
//
//   <placed mesh>,<mesh>,-tris:<n>
//
// n triangles added, the biggest cut at their middles on their own planes.  A world's init block keeps three colours of room
// for every triangle of a placed mesh pasm lights (LightMapGen.cpp 787, KongToWorldInitFile.cpp 221), so the size of retail's
// block says how many the missing mesh had: n = the block's bytes short / 12 / placements.
//
//   <placed mesh>,<mesh>,-box:<half x>:<half y>:<half z>:<centre y>:<texture>
//
// A mesh known only by its shadow in retail's lightmaps (gp_plife01, gp_grenade1: pickups the game draws something else for):
// a closed box, its material see-through with that texture of the master's (pasm lets 1 - the alpha of its top left texel pass
// at each wall).  Written though no placement holds baked colours.
//
//   <placed mesh>,<mesh>,-cast
//
// Written though no placement holds baked colours: retail's bake had the mesh as a blocker only (the numbers in its worlds'
// lightmap names count it).
//
//   <placed mesh>,<mesh> [<mesh>@<bone>]...,-data		(in standinrecipes.csv, which an unpasm before 12/29 does not read)
//
// The placed mesh's own segments, materials and triangles, in its own order, from Meshes\standin_<placed mesh>.txt
// (StandInData.cs): a recipe over what the master holds, the drawn meshes' vertices and the world's own corners.
//
// A placed mesh the master does have, in a later version than retail's bake (Reactor 1's gormpmain1: its placements hold 947
// baked colours, the master's mesh makes 921): the row's mesh goes beside the output, never into it (WriteBakeOnly), since the
// master's own is the one to ship.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/19/26 Claude      Created.
// 12/23/26 Claude      -cut: a stand-in shaped by the world's cut at its placements (StandInCut).
// 12/24/26 Claude      -nohull, -colours, -box.
// 12/29/26 Claude      -data (StandInData.cs).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	class StandInRecipe {
		public string Placed, Base;
		public List<KeyValuePair<string, string>> Attach = new List<KeyValuePair<string, string>>();	// mesh, bone of the base
		public bool NoLights;
		public bool Cut;		// (the shape from the world's cut at the placements: StandInCut)
		public bool NoHull;		// (without the undrawn triangles)
		public bool Cast;		// (written though no placement holds baked colours)
		public int Tris;		// (triangles added)
		public bool Colours;	// (as many vertices as the placements' colour streams)
		public int[] ColoursOff = { 0, 0 };	// (-colours:n[:m]: pasm was seen to make n (m) more in the buffer than counted here)
		public double[] Box;	// (half x, half y, half z, centre y: a closed see-through box)
		public string BoxTexture;
		public bool Data;		// (its segments and triangles from Meshes\standin_<placed>.txt: StandInData)
		public double[] Solid;	// (sides, turn in sides, then radius and height from the foot up: a closed opaque turned body)

		public bool Plain {		// (the drawn mesh as it is)
			get { return Attach.Count == 0 && !NoLights && !Cut && !NoHull && !Colours && Tris == 0 && Box == null && Solid == null && !Data; }
		}

		public IEnumerable<string> Meshes {
			get { return new[] { Base }.Concat( Attach.Select( a => a.Key ) ); }
		}

		public override string ToString() {
			return Base + string.Concat( Attach.Select( a => " + " + a.Key + " at " + a.Value ) ) + (NoLights ? ", without its lights" : "") + (Data ? " (in the placed mesh's own triangles)" : "") + (Cut ? " (written in the shape the world is cut to at the placements)" : "")
				+ (NoHull ? ", without its undrawn triangles" : "") + (Box != null ? " (written as a see-through box, its shadow in retail's lightmaps)" : "") + (Solid != null ? " (written as a closed opaque turned body)" : "") + (Tris > 0 ? ", " + Tris + " triangles added" : "") + (Colours ? ", with as many vertices as retail's baked colours" : "");
		}

		// "<mesh> [<mesh>@<bone>]... [-lights]"...
		public static StandInRecipe Parse( string sPlaced, string s ) {
			StandInRecipe r = new StandInRecipe { Placed = sPlaced };
			foreach( string sTok in s.Split( new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries ) ) {
				if( sTok.Equals( "-lights", StringComparison.OrdinalIgnoreCase ) ) {
					r.NoLights = true;
				} else if( sTok.Equals( "-data", StringComparison.OrdinalIgnoreCase ) ) {
					r.Data = true;
				} else if( sTok.Equals( "-cut", StringComparison.OrdinalIgnoreCase ) ) {
					r.Cut = true;
				} else if( sTok.Equals( "-nohull", StringComparison.OrdinalIgnoreCase ) ) {
					r.NoHull = true;
				} else if( sTok.Equals( "-colours", StringComparison.OrdinalIgnoreCase ) ) {
					r.Colours = true;
				} else if( sTok.StartsWith( "-tris:", StringComparison.OrdinalIgnoreCase ) ) {
					r.Tris = int.Parse( sTok.Substring( 6 ) );
				} else if( sTok.StartsWith( "-colours:", StringComparison.OrdinalIgnoreCase ) ) {
					r.Colours = true;
					int[] an = sTok.Split( ':' ).Skip( 1 ).Select( int.Parse ).ToArray();
					r.ColoursOff = new[] { an[0], an.Length > 1 ? an[1] : 0 };
				} else if( sTok.StartsWith( "-box:", StringComparison.OrdinalIgnoreCase ) && sTok.Split( ':' ).Length == 6 ) {
					string[] b = sTok.Split( ':' );
					r.Box = b.Skip( 1 ).Take( 4 ).Select( x => double.Parse( x, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
					r.BoxTexture = b[5];
					r.Cast = true;
				} else if( sTok.StartsWith( "-solid:", StringComparison.OrdinalIgnoreCase ) && sTok.Split( ':' ).Length >= 7 && sTok.Split( ':' ).Length % 2 == 1 ) {
					r.Solid = sTok.Split( ':' ).Skip( 1 ).Select( x => double.Parse( x, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
					r.Cast = true;
				} else if( sTok.Equals( "-cast", StringComparison.OrdinalIgnoreCase ) ) {
					r.Cast = true;
				} else if( r.Base == null && !sTok.Contains( "@" ) ) {
					r.Base = sTok;
				} else if( sTok.Contains( "@" ) ) {
					int n = sTok.IndexOf( '@' );
					r.Attach.Add( new KeyValuePair<string, string>( sTok.Substring( 0, n ), sTok.Substring( n + 1 ) ) );
				} else if( sTok != "+" ) {
					throw new FormatException( "standins.csv, " + sPlaced + ": what is \"" + sTok + "\"? (<mesh> [<mesh>@<bone>]... [-lights] [-cut] [-nohull] [-tris:n] [-colours[:n[:m]]] [-cast] [-box:x:y:z:cy:texture] [-solid:sides:turn:radius:height:radius:height...])" );
				}
			}
			if( r.Base == null ) {
				throw new FormatException( "standins.csv, " + sPlaced + ": no mesh" );
			}
			return r;
		}
	}

	static class StandIn {
		public const string BAKE_ONLY_SUFFIX = "_bake_only";

		// The rows for meshes the master has itself: each written to <output folder>_bake_only, with how pasm takes it...
		public static void WriteBakeOnly( Mst Master, string sOut, Dictionary<string, StandInRecipe> StandIns, Dictionary<string, SortedSet<string>> PlacedBy, Func<string, ApeFile> Decompiled ) {
			string sDir = Path.GetFullPath( sOut ).TrimEnd( '\\', '/' ) + BAKE_ONLY_SUFFIX;
			foreach( StandInRecipe r in StandIns.Values.Where( r => r.Data && PlacedBy.ContainsKey( r.Placed ) && r.Meshes.Concat( new[] { r.Placed } ).All( m => Master.Find( m + ".ape" ) != null ) ) ) {
				ApeFile Ape = Build( r, Decompiled, () => PlacedBy[r.Placed].Select( s => XbWorld.Read( Master, Master.Find( s + ".wld" ) ) ), s => XbMesh.Read( Master, Master.Find( s + ".ape" ) ) );
				Ape.DropFlatMaterials();
				Directory.CreateDirectory( sDir );
				string sWorlds = string.Join( ", ", PlacedBy[r.Placed] );
				File.WriteAllBytes( Path.Combine( sDir, r.Placed + ".ape" ), Ape.Write() );
				string sApe = Path.Combine( OutLayout.Folder( r.Placed + ".ape", "APE" ), r.Placed + ".ape" );
				File.WriteAllLines( Path.Combine( sDir, r.Placed + ".txt" ), new[] {
					string.Format( "{0}.ape here is an older version of the mesh, the one retail's lightmaps and vertex colours of {1} were baked with. The master ships a later one, and that is the one in pasm's local folder.", r.Placed, sWorlds ),
					"",
					"The lines to paste are for PowerShell, in pasm's local folder.",
					"",
					"1. Compile everything as usual.",
					string.Format( "2. Keep pasm's local {0} somewhere outside that folder, and put this one in its place.", sApe ),
					string.Format( "3. Delete {0}. pasm uses a world's .vis again as long as its .wld has not changed, and then does not bake the world again:", string.Join( ", ", PlacedBy[r.Placed].Select( s => "VIS\\" + s + ".vis and the folder LightMaps\\" + s ) ) ),
					"",
					"Remove-Item -Recurse " + string.Join( ",", PlacedBy[r.Placed].Select( s => "'VIS\\" + s + ".vis','LightMaps\\" + s + "'" ) ),
					"",
					string.Format( "4. Give {0} and the .wld of {1} a new time, then Local Rescan & Compile: the world is baked again.", sApe, sWorlds ),
					"",
					SecondCompile.NewTimeLine( new[] { sApe }.Concat( PlacedBy[r.Placed].Select( SecondCompile.WldPath ) ) ),
					"",
					string.Format( "5. Put the kept {0}.ape back, with a new time, then Local Rescan & Compile: only the mesh is compiled.", r.Placed ),
					"",
					SecondCompile.NewTimeLine( new[] { sApe } )
				} );
				Console.WriteLine( "unpasm: {0}.ape as {1} was baked with it written to {2} (not for the local folder: {0}.txt there says how to use it)", r.Placed, sWorlds, sDir );
			}
		}

		// The stand-in: the base APE with each attachment merged in (its bones under the attach bone, its vertices moved
		// into the base's model space), the lights left out when asked...
		public static ApeFile Build( StandInRecipe r, Func<string, ApeFile> Decompiled, Func<IEnumerable<XbWorld>> Worlds = null, Func<string, XbMesh> Compiled = null ) {
			ApeFile Ape = Decompiled( r.Base );
			// (how many more vertices pasm made of each mesh than its source's distinct ones, as the master shows)
			int[] anMore = { 0, 0 };
			if( r.Colours && Compiled != null && !r.Cut && r.Box == null && r.Solid == null ) {
				foreach( string sMesh in r.Meshes ) {
					int[] an = _Counts( sMesh == r.Base ? Ape : Decompiled( sMesh ) );
					foreach( XbVB v in Compiled( sMesh ).VBs ) {
						anMore[v.BytesPerVertex > 36 ? 1 : 0] += v.VtxCount;
					}
					anMore[0] -= an[0]; anMore[1] -= an[1];
				}
			}
			if( r.Cut && Worlds != null ) {
				StandInCut.Shape( Ape, r, Worlds() );
			}
			foreach( KeyValuePair<string, string> a in r.Attach ) {
				_Attach( Ape, Decompiled( a.Key ), a.Value, a.Key );
			}
			if( r.NoLights ) {
				Ape.Lights.Clear();
			}
			if( r.NoHull ) {
				_DropUndrawn( Ape );
			}
			if( r.Box != null ) {
				_Box( Ape, r );
			}
			if( r.Solid != null ) {
				_Solid( Ape, r );
			}
			if( r.Data ) {
				StandInData.Apply( Ape, r, Worlds );
			}
			if( r.Tris > 0 ) {
				_AddTris( Ape, r.Placed, r.Tris );
			}
			if( r.Colours && Worlds != null ) {
				_ToColours( Ape, r, Worlds(), anMore );
			}
			Ape.Name = r.Placed;
			return Ape;
		}

		static bool _Undrawn( ApeMaterial m ) {
			return (m.Flags & 0x1) != 0 || (m.Commands.Flags & 0x1) != 0;		// APE_MAT_FLAGS_NO_DRAW
		}
		static bool _TwoSided( ApeMaterial m ) {
			return m.Layers.Count > 0 && m.Layers[0].TwoSided != 0;
		}

		static void _DropUndrawn( ApeFile Ape ) {
			foreach( ApeSegment s in Ape.Segments.Where( s => s.Materials.Any( m => !_Undrawn( m ) ) ) ) {
				List<uint> Kept = new List<uint>();
				foreach( ApeMaterial m in s.Materials.Where( m => !_Undrawn( m ) ) ) {
					uint nFirst = (uint)Kept.Count;
					Kept.AddRange( s.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ) );
					m.FirstIndex = nFirst;
				}
				s.Indices = Kept;
				s.Materials.RemoveAll( _Undrawn );
				_DropUnusedVerts( s );
			}
		}

		// The vertices no triangle uses taken out (pasm gives those of a segment a place in the vertex buffer)...
		static void _DropUnusedVerts( ApeSegment s ) {
			int[] anNew = Enumerable.Repeat( -1, s.Verts.Count ).ToArray();
			foreach( uint i in s.Indices ) {
				anNew[(int)i] = 0;
			}
			List<ApeVert> Kept = new List<ApeVert>();
			for( int i = 0; i < anNew.Length; i++ ) {
				if( anNew[i] == 0 ) {
					anNew[i] = Kept.Count;
					Kept.Add( s.Verts[i] );
				}
			}
			s.Verts = Kept;
			s.Indices = s.Indices.Select( i => (uint)anNew[(int)i] ).ToList();
		}

		// One closed box in place of the mesh: the first segment with its first drawn material, made see-through (shader
		// cBASE, the texture's alpha the mask) and one-sided...
		static void _Box( ApeFile Ape, StandInRecipe r ) {
			ApeSegment s = Ape.Segments.First( g => g.Verts.Count > 0 && g.Materials.Any( m => !_Undrawn( m ) ) );
			ApeMaterial Mtl = s.Materials.First( m => !_Undrawn( m ) );
			ApeVert Like = s.Verts[(int)s.Indices[(int)Mtl.FirstIndex]];
			List<ApeVert> Verts = new List<ApeVert>();
			List<uint> Idx = new List<uint>();
			double[] h = r.Box;
			for( int nAxis = 0; nAxis < 3; nAxis++ ) {
				for( int nSide = -1; nSide <= 1; nSide += 2 ) {
					int u = (nAxis + 1) % 3, w = (nAxis + 2) % 3;
					uint n = (uint)Verts.Count;
					foreach( int[] c in new[] { new[] { -1, -1 }, new[] { 1, -1 }, new[] { 1, 1 }, new[] { -1, 1 } } ) {
						double[] p = new double[3], d = new double[3];
						p[nAxis] = nSide * h[nAxis]; p[u] = c[0] * h[u]; p[w] = c[1] * h[w]; d[nAxis] = nSide;
						// (the texture's top left texel only: what pasm's lightmapper takes for the whole material)
						ApeVert v = StandInCut._Vert( Like, p[0], p[1] + h[3], p[2], d[0], d[1], d[2], 0, 0 );
						Verts.Add( v );
					}
					Idx.AddRange( nSide < 0 ? new[] { n, n + 1, n + 2, n, n + 2, n + 3 } : new[] { n, n + 2, n + 1, n, n + 3, n + 2 } );
				}
			}
			Mtl = new ApeMaterial();
			for( int i = 0; i < 4; i++ ) {
				Mtl.Layers.Add( new ApeLayer() );
			}
			Mtl.LayersUsed = 1;
			Mtl.Layers[0].Textured = 1;
			Mtl.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] = r.BoxTexture;
			Mtl.Commands.ShaderNum = Mtl.Layers[0].Commands.ShaderNum = 1;		// FSHADERS_cBASE
			Mtl.Commands.Tint = Mtl.Layers[0].Commands.Tint = new Vec3( 1, 1, 1 );
			Mtl.NumIndices = (uint)Idx.Count;
			s.Materials = new List<ApeMaterial> { Mtl };
			s.Verts = Verts;
			s.Indices = Idx;
			Ape.Segments = new List<ApeSegment> { s };
		}

		// One closed upright turned body in place of the mesh: the first segment with its first drawn material's texture on the opaque
		// shader, so that it stops all light in pasm's lightmapper (no mask is looked up on oBASE)...
		static void _Solid( ApeFile Ape, StandInRecipe r ) {
			ApeSegment s = Ape.Segments.First( g => g.Verts.Count > 0 && g.Materials.Any( m => !_Undrawn( m ) ) );
			ApeMaterial Old = s.Materials.First( m => !_Undrawn( m ) );
			ApeVert Like = s.Verts[(int)s.Indices[(int)Old.FirstIndex]];
			List<ApeVert> Verts = new List<ApeVert>();
			List<uint> Idx = new List<uint>();
			int nSides = (int)r.Solid[0], nRings = (r.Solid.Length - 2) / 2;
			Func<int, double> R = k => r.Solid[2 + 2 * k], Y = k => r.Solid[3 + 2 * k];
			Func<int, double> C = i => Math.Cos( 2 * Math.PI * (i % nSides + r.Solid[1]) / nSides ), S = i => Math.Sin( 2 * Math.PI * (i % nSides + r.Solid[1]) / nSides );
			for( int k = 0; k + 1 < nRings; k++ ) {
				// (each band's corners are its own: its normals lean by its slope)
				double l = Math.Sqrt( (Y( k + 1 ) - Y( k )) * (Y( k + 1 ) - Y( k )) + (R( k + 1 ) - R( k )) * (R( k + 1 ) - R( k )) ), nr = (Y( k + 1 ) - Y( k )) / l, ny = (R( k ) - R( k + 1 )) / l;
				uint n = (uint)Verts.Count;
				for( int i = 0; i <= nSides; i++ ) {
					for( int j = k; j <= k + 1; j++ ) {
						Verts.Add( StandInCut._Vert( Like, R( j ) * C( i ), Y( j ), R( j ) * S( i ), nr * C( i ), ny, nr * S( i ), (double)i / nSides, 1 - (double)j / (nRings - 1) ) );
					}
				}
				for( uint i = n; i < n + 2 * nSides; i += 2 ) {
					Idx.AddRange( new[] { i, i + 3, i + 1, i, i + 2, i + 3 } );
				}
			}
			for( int nEnd = 0; nEnd < 2; nEnd++ ) {
				uint n = (uint)Verts.Count;
				int k = nEnd == 0 ? 0 : nRings - 1;
				for( int i = 0; i < nSides; i++ ) {
					Verts.Add( StandInCut._Vert( Like, R( k ) * C( i ), Y( k ), R( k ) * S( i ), 0, nEnd == 0 ? -1 : 1, 0, .5 + .5 * C( i ), .5 + .5 * S( i ) ) );
				}
				for( uint i = 1; i + 1 < nSides; i++ ) {
					Idx.AddRange( nEnd == 0 ? new[] { n, n + i + 1, n + i } : new[] { n, n + i, n + i + 1 } );
				}
			}
			ApeMaterial Mtl = new ApeMaterial();
			for( int i = 0; i < 4; i++ ) {
				Mtl.Layers.Add( new ApeLayer() );
			}
			Mtl.LayersUsed = 1;
			Mtl.Layers[0].Textured = 1;
			Mtl.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] = Old.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE];
			Mtl.Commands.ShaderNum = Mtl.Layers[0].Commands.ShaderNum = 0;		// FSHADERS_oBASE
			Mtl.Commands.Tint = Mtl.Layers[0].Commands.Tint = new Vec3( 1, 1, 1 );
			Mtl.NumIndices = (uint)Idx.Count;
			s.Materials = new List<ApeMaterial> { Mtl };
			s.Verts = Verts;
			s.Indices = Idx;
			Ape.Segments = new List<ApeSegment> { s };
		}

		// The vertex buffer a material's vertices go to: those with a second texture place have their own (44 bytes a vertex, after
		// the 36 byte ones)...
		static int _Buffer( ApeMaterial m ) {
			// (the shaders that lay a second texture over the first by its own texture places: oBASE_LERP_tLAYER...)
			int n = m.Commands.ShaderNum;		// (Decompile's APE_ numbers)
			return (n >= 6 && n <= 12) || (n >= 26 && n <= 28) ? 1 : 0;
		}

		// How many vertices pasm makes of the mesh in each buffer: the materials' distinct ones (an undrawn one's too), a two-sided material's twice...
		static int[] _Counts( ApeFile Ape ) {
			int[] an = new int[2];
			foreach( ApeSegment s in Ape.Segments ) {
				HashSet<string>[] Seen = { new HashSet<string>(), new HashSet<string>() }, Back = { new HashSet<string>(), new HashSet<string>() };
				foreach( ApeMaterial m in s.Materials ) {
					int b = _Buffer( m );
					for( uint k = m.FirstIndex; k < m.FirstIndex + m.NumIndices; k++ ) {
						string sKey = _Key( s.Verts[(int)s.Indices[(int)k]], b );
						Seen[b].Add( sKey );
						if( _TwoSided( m ) ) Back[b].Add( sKey );
					}
				}
				for( int b = 0; b < 2; b++ ) an[b] += Seen[b].Count + Back[b].Count;
			}
			return an;
		}
		static string _Key( ApeVert v, int nBuffer ) {
			var IC = System.Globalization.CultureInfo.InvariantCulture;
			return string.Join( " ", new[] { v.Pos.X, v.Pos.Y, v.Pos.Z, v.Norm.X, v.Norm.Y, v.Norm.Z, v.R, v.G, v.B, v.A, v.U[0], v.V[0],
				nBuffer > 0 ? v.U[1] : 0, nBuffer > 0 ? v.V[1] : 0, v.BoneIndex[0], v.Weight[0] }.Select( f => f.ToString( "R", IC ) ) );
		}

		static void _ToColours( ApeFile Ape, StandInRecipe r, IEnumerable<XbWorld> Worlds, int[] anMore ) {
			List<int[]> Want = Worlds.SelectMany( w => w.Shapes ).Where( s => s.Type == XbWorld.SHAPE_MESH && s.ColorStreams.Count > 0 && r.Placed.Equals( s.MeshName, StringComparison.OrdinalIgnoreCase ) )
				.Select( s => Enumerable.Range( 0, 2 ).Select( b => s.ColorStreams.Where( c => c.Key == b ).Sum( c => c.Value.Length ) ).ToArray() ).ToList();
			if( Want.Count == 0 || Want.Any( a => a[0] != Want[0][0] || a[1] != Want[0][1] ) ) {
				Console.WriteLine( "unpasm: {0}: its placements hold no colours, or not the same count: no vertices added", r.Placed );
				return;
			}
			Func<int[]> Have = () => _Counts( Ape ).Select( ( n, b ) => n + anMore[b] + r.ColoursOff[b] ).ToArray();
			int[] anHave = Have();
			for( int b = 0; b < 2; b++ ) {
				int nAdd = Want[0][b] - anHave[b];
				if( nAdd < 0 ) {
					Console.WriteLine( "unpasm: {0}: {1} vertices in buffer {2}, retail's colours are {3}: none added", r.Placed, anHave[b], b, Want[0][b] );
					continue;
				}
				// (a simple shape has too few corners: each triangle in four, on its own plane)
				while( nAdd > _Split( Ape, b, nAdd, true ) ) {
					if( !_Quarter( Ape, b ) ) {
						throw new Exception( r.Placed + ": no triangles for vertex buffer " + b );
					}
					nAdd = Want[0][b] - Have()[b];
					if( nAdd < 0 ) {
						throw new Exception( r.Placed + ": too many vertices once its triangles are cut in four" );
					}
				}
				_Split( Ape, b, nAdd, false );
			}
			int[] anNow = Have();
			Console.WriteLine( "unpasm: {0}: {1} + {2} vertices, {3} + {4} once as many as retail's baked colours", r.Placed, anHave[0], anHave[1], anNow[0], anNow[1] );
		}

		// Corners given a vertex of their own, up to nAdd (bCount: only how many could be).  One vertex each, its texture place
		// moved by a step no other of the vertex has...
		static int _Split( ApeFile Ape, int nBuffer, int nAdd, bool bCount ) {
			int nDone = 0;
			foreach( ApeSegment s in Ape.Segments ) {
				Dictionary<string, int> Uses = new Dictionary<string, int>(), Steps = new Dictionary<string, int>();
				List<ApeMaterial> Mtls = s.Materials.Where( m => !_Undrawn( m ) && _Buffer( m ) == nBuffer ).ToList();
				foreach( ApeMaterial m in Mtls ) {
					for( uint k = m.FirstIndex; k < m.FirstIndex + m.NumIndices; k++ ) {
						string sKey = _Key( s.Verts[(int)s.Indices[(int)k]], nBuffer );
						int n;
						Uses.TryGetValue( sKey, out n );
						// (a two-sided material's stays: its back would be one more)
						Uses[sKey] = _TwoSided( m ) ? -1000000 : n + 1;
					}
				}
				foreach( ApeMaterial m in Mtls ) {
					for( uint k = m.FirstIndex; k < m.FirstIndex + m.NumIndices && nDone < nAdd; k++ ) {
						ApeVert v = s.Verts[(int)s.Indices[(int)k]];
						string sKey = _Key( v, nBuffer );
						if( !Uses.ContainsKey( sKey ) || Uses[sKey] < 2 ) {
							continue;
						}
						Uses[sKey]--;
						nDone++;
						if( bCount ) {
							continue;
						}
						int nStep;
						Steps.TryGetValue( sKey, out nStep );
						Steps[sKey] = ++nStep;
						ApeVert o = _Copy( v );
						o.U[0] += nStep / 256f;
						s.Indices[(int)k] = (uint)s.Verts.Count;
						s.Verts.Add( o );
					}
				}
			}
			return nDone;
		}

		// nAdd more triangles, the shape as it was: the biggest one-sided drawn ones of the first buffer cut in three at their
		// middle (two more each), the last in two at an edge for an odd number...
		static void _AddTris( ApeFile Ape, string sPlaced, int nAdd ) {
			var All = new List<Tuple<double, ApeSegment, uint>>();
			foreach( ApeSegment s in Ape.Segments ) {
				foreach( ApeMaterial m in s.Materials.Where( m => !_Undrawn( m ) && !_TwoSided( m ) && _Buffer( m ) == 0 ) ) {
					for( uint k = m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
						Vec3 a = s.Verts[(int)s.Indices[(int)k]].Pos;
						Vec3 x = _Cross( _Sub( s.Verts[(int)s.Indices[(int)k + 1]].Pos, a ), _Sub( s.Verts[(int)s.Indices[(int)k + 2]].Pos, a ) );
						All.Add( Tuple.Create( _Dot( x, x ), s, k ) );
					}
				}
			}
			int nCuts = (nAdd + 1) / 2;
			if( All.Count < nCuts ) {
				// (a simple shape: every one in four first)
				if( All.Count == 0 || All.Count * 3 > nAdd ) {
					throw new Exception( sPlaced + ": no way to add " + nAdd + " triangles to its " + All.Count );
				}
				_Quarter( Ape, 0 );
				_AddTris( Ape, sPlaced, nAdd - All.Count * 3 );
				return;
			}
			var Cut = new Dictionary<ApeSegment, Dictionary<uint, bool>>();		// (true: in two)
			int n = 0;
			foreach( var t in All.OrderByDescending( t => t.Item1 ).Take( nCuts ) ) {
				if( !Cut.ContainsKey( t.Item2 ) ) {
					Cut[t.Item2] = new Dictionary<uint, bool>();
				}
				Cut[t.Item2][t.Item3] = ++n == nCuts && nAdd % 2 == 1;
			}
			foreach( ApeSegment s in Cut.Keys ) {
				List<uint> Idx = new List<uint>();
				foreach( ApeMaterial m in s.Materials ) {
					uint nFirst = (uint)Idx.Count;
					for( uint k = m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
						uint a = s.Indices[(int)k], b = s.Indices[(int)k + 1], c = s.Indices[(int)k + 2], v = (uint)s.Verts.Count;
						bool bTwo;
						if( !Cut[s].TryGetValue( k, out bTwo ) ) {
							Idx.AddRange( new[] { a, b, c } );
							continue;
						}
						s.Verts.Add( _Mean( bTwo ? new[] { s.Verts[(int)a], s.Verts[(int)b] } : new[] { s.Verts[(int)a], s.Verts[(int)b], s.Verts[(int)c] } ) );
						Idx.AddRange( bTwo ? new[] { a, v, c, v, b, c } : new[] { a, b, v, b, c, v, c, a, v } );
					}
					m.FirstIndex = nFirst; m.NumIndices = (uint)Idx.Count - nFirst;
				}
				s.Indices = Idx;
			}
		}
		static ApeVert _Mean( ApeVert[] v ) {
			ApeVert o = _Copy( v[0] );
			o.Pos = new Vec3( v.Average( p => p.Pos.X ), v.Average( p => p.Pos.Y ), v.Average( p => p.Pos.Z ) );
			o.Norm = _Norm( new Vec3( v.Sum( p => p.Norm.X ), v.Sum( p => p.Norm.Y ), v.Sum( p => p.Norm.Z ) ) );
			for( int i = 0; i < 4; i++ ) {
				o.U[i] = v.Average( p => p.U[i] ); o.V[i] = v.Average( p => p.V[i] );
			}
			return o;
		}

		// Each drawn triangle of the buffer's materials cut in four at its edges' middles...
		static bool _Quarter( ApeFile Ape, int nBuffer ) {
			bool bAny = false;
			foreach( ApeSegment s in Ape.Segments ) {
				List<uint> Idx = new List<uint>();
				Dictionary<ulong, uint> Mid = new Dictionary<ulong, uint>();
				Func<uint, uint, uint> Middle = ( a, b ) => {
					ulong nKey = ((ulong)Math.Min( a, b ) << 32) | Math.Max( a, b );
					uint n;
					if( !Mid.TryGetValue( nKey, out n ) ) {
						ApeVert p = s.Verts[(int)a], q = s.Verts[(int)b], o = _Copy( p );
						o.Pos = new Vec3( (p.Pos.X + q.Pos.X) / 2, (p.Pos.Y + q.Pos.Y) / 2, (p.Pos.Z + q.Pos.Z) / 2 );
						o.Norm = _Norm( new Vec3( p.Norm.X + q.Norm.X, p.Norm.Y + q.Norm.Y, p.Norm.Z + q.Norm.Z ) );
						for( int i = 0; i < 4; i++ ) {
							o.U[i] = (p.U[i] + q.U[i]) / 2; o.V[i] = (p.V[i] + q.V[i]) / 2;
						}
						Mid[nKey] = n = (uint)s.Verts.Count;
						s.Verts.Add( o );
					}
					return n;
				};
				foreach( ApeMaterial m in s.Materials ) {
					uint nFirst = (uint)Idx.Count;
					bool bCut = !_Undrawn( m ) && _Buffer( m ) == nBuffer;
					for( uint k = m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
						uint a = s.Indices[(int)k], b = s.Indices[(int)k + 1], c = s.Indices[(int)k + 2];
						if( !bCut ) {
							Idx.AddRange( new[] { a, b, c } );
							continue;
						}
						uint ab = Middle( a, b ), bc = Middle( b, c ), ca = Middle( c, a );
						Idx.AddRange( new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca } );
						bAny = true;
					}
					m.FirstIndex = nFirst; m.NumIndices = (uint)Idx.Count - nFirst;
				}
				s.Indices = Idx;
			}
			return bAny;
		}

		static ApeVert _Copy( ApeVert v ) {
			ApeVert o = new ApeVert { Pos = v.Pos, Norm = v.Norm, R = v.R, G = v.G, B = v.B, A = v.A, NumWeights = v.NumWeights };
			Array.Copy( v.U, o.U, 4 ); Array.Copy( v.V, o.V, 4 ); Array.Copy( v.BoneIndex, o.BoneIndex, 4 ); Array.Copy( v.Weight, o.Weight, 4 );
			return o;
		}

		static void _Attach( ApeFile Ape, ApeFile Part, string sBone, string sPart ) {
			int nAt = Ape.Bones.FindIndex( b => b.Name.Equals( sBone, StringComparison.OrdinalIgnoreCase ) );
			if( nAt < 0 ) {
				throw new Exception( string.Format( "{0} has no bone {1} to attach {2} to", Ape.Name, sBone, sPart ) );
			}
			// The bone's rest matrix in the base's model space, unit as the game takes it: the part's model space there...
			Mtx43 T = _Unit( _Inverse( Ape.Bones[nAt].ModelToBone ) );
			Mtx43 TInv = _Inverse( T );
			// The part's bones: its root (the scene root, at its origin) becomes the attach bone itself, the rest follow
			// it, renamed where a name is the base's already...
			HashSet<string> Names = new HashSet<string>( Ape.Bones.Select( b => b.Name ), StringComparer.OrdinalIgnoreCase );
			int[] anMap = new int[Part.Bones.Count];
			int nNext = Ape.Bones.Count;
			for( int i = 0; i < Part.Bones.Count; i++ ) {
				bool bRoot = Part.Bones[i].Parent < 0 && _IsIdentity( Part.Bones[i].ModelToBone );
				anMap[i] = bRoot ? nAt : nNext++;
			}
			for( int i = 0; i < Part.Bones.Count; i++ ) {
				ApeBone p = Part.Bones[i];
				if( anMap[i] == nAt ) {
					Ape.Bones[nAt].Children.AddRange( p.Children.Select( c => anMap[c] ) );
					continue;
				}
				string sName = p.Name;
				for( int k = 1; Names.Contains( sName ); k++ ) {
					sName = (k == 1 ? "T_" : "T" + k + "_") + p.Name;
				}
				if( sName.Length > 31 ) {
					throw new Exception( "bone name too long after renaming: " + sName );
				}
				Names.Add( sName );
				Ape.Bones.Add( new ApeBone {
					Name = sName, Flags = p.Flags, Index = (uint)anMap[i], Parent = p.Parent < 0 ? nAt : anMap[p.Parent],
					ModelToBone = _Mul( TInv, p.ModelToBone ), Children = p.Children.Select( c => anMap[c] ).ToList(), Unused = p.Unused
				} );
			}
			// The part's segments, moved into the base's model space, their weights on the new bones...
			HashSet<string> Segs = new HashSet<string>( Ape.Segments.Select( s => s.Name ), StringComparer.OrdinalIgnoreCase );
			foreach( ApeSegment s in Part.Segments ) {
				string sName = s.Name;
				for( int k = 1; Segs.Contains( sName ); k++ ) {
					sName = (k == 1 ? "T_" : "T" + k + "_") + s.Name;
				}
				Segs.Add( sName );
				s.Name = sName;
				foreach( ApeVert v in s.Verts ) {
					v.Pos = _Xform( T, v.Pos );
					v.Norm = _Rotate( T, v.Norm );
					for( int w = 0; w < 4; w++ ) {
						if( w < (int)v.NumWeights ) {
							v.BoneIndex[w] = anMap[(int)v.BoneIndex[w]];
						}
					}
				}
				Ape.Segments.Add( s );
			}
			foreach( ApeLight l in Part.Lights ) {
				l.Sphere.Pos = _Xform( T, l.Sphere.Pos );
				l.Dir = _Rotate( T, l.Dir );
				Ape.Lights.Add( l );
			}
			if( Ape.Bones.Count > 255 ) {
				throw new Exception( Ape.Name + ": " + Ape.Bones.Count + " bones with " + sPart );
			}
		}

		// Row-vector 4x3 matrices (p' = p.x Right + p.y Up + p.z Front + Pos), as CFMtx43...
		internal static Vec3 _Xform( Mtx43 m, Vec3 p ) {
			return new Vec3( p.X * m.Right.X + p.Y * m.Up.X + p.Z * m.Front.X + m.Pos.X,
				p.X * m.Right.Y + p.Y * m.Up.Y + p.Z * m.Front.Y + m.Pos.Y,
				p.X * m.Right.Z + p.Y * m.Up.Z + p.Z * m.Front.Z + m.Pos.Z );
		}
		static Vec3 _Rotate( Mtx43 m, Vec3 p ) {
			Vec3 v = new Vec3( p.X * m.Right.X + p.Y * m.Up.X + p.Z * m.Front.X, p.X * m.Right.Y + p.Y * m.Up.Y + p.Z * m.Front.Y,
				p.X * m.Right.Z + p.Y * m.Up.Z + p.Z * m.Front.Z );
			double d = Math.Sqrt( (double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z );
			return d > 0 ? new Vec3( (float)(v.X / d), (float)(v.Y / d), (float)(v.Z / d) ) : v;
		}
		// a then b: p (a b)...
		static Mtx43 _Mul( Mtx43 a, Mtx43 b ) {
			Mtx43 m;
			m.Right = _Rotate3( b, a.Right );
			m.Up = _Rotate3( b, a.Up );
			m.Front = _Rotate3( b, a.Front );
			m.Pos = _Xform( b, a.Pos );
			return m;
		}
		static Vec3 _Rotate3( Mtx43 m, Vec3 p ) {
			return new Vec3( p.X * m.Right.X + p.Y * m.Up.X + p.Z * m.Front.X, p.X * m.Right.Y + p.Y * m.Up.Y + p.Z * m.Front.Y,
				p.X * m.Right.Z + p.Y * m.Up.Z + p.Z * m.Front.Z );
		}
		internal static Mtx43 _Inverse( Mtx43 m ) {
			double a = m.Right.X, b = m.Right.Y, c = m.Right.Z, d = m.Up.X, e = m.Up.Y, f = m.Up.Z, g = m.Front.X, h = m.Front.Y, k = m.Front.Z;
			double det = a * (e * k - f * h) - b * (d * k - f * g) + c * (d * h - e * g);
			if( Math.Abs( det ) < 1e-20 ) {
				throw new Exception( "a bone matrix that can't be inverted" );
			}
			double[] r = { (e * k - f * h) / det, (c * h - b * k) / det, (b * f - c * e) / det,
				(f * g - d * k) / det, (a * k - c * g) / det, (c * d - a * f) / det,
				(d * h - e * g) / det, (b * g - a * h) / det, (a * e - b * d) / det };
			Mtx43 o = new Mtx43();
			o.Right = new Vec3( (float)r[0], (float)r[1], (float)r[2] );
			o.Up = new Vec3( (float)r[3], (float)r[4], (float)r[5] );
			o.Front = new Vec3( (float)r[6], (float)r[7], (float)r[8] );
			Vec3 p = _Rotate3( o, m.Pos );
			o.Pos = new Vec3( -p.X, -p.Y, -p.Z );
			return o;
		}
		// The rows made unit length and square (Gram-Schmidt from the front, as a unit matrix the game builds)...
		static Mtx43 _Unit( Mtx43 m ) {
			Vec3 f = _Norm( m.Front );
			Vec3 u = _Norm( _Sub( m.Up, _Scale( f, _Dot( m.Up, f ) ) ) );
			Vec3 r = _Cross( u, f );
			if( _Dot( r, m.Right ) < 0 ) {
				r = new Vec3( -r.X, -r.Y, -r.Z );
			}
			m.Right = r; m.Up = u; m.Front = f;
			return m;
		}
		static bool _IsIdentity( Mtx43 m ) {
			return Math.Abs( m.Right.X - 1 ) < 1e-5 && Math.Abs( m.Up.Y - 1 ) < 1e-5 && Math.Abs( m.Front.Z - 1 ) < 1e-5
				&& Math.Abs( m.Pos.X ) + Math.Abs( m.Pos.Y ) + Math.Abs( m.Pos.Z ) < 1e-5;
		}
		static double _Dot( Vec3 a, Vec3 b ) { return (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z; }
		static Vec3 _Sub( Vec3 a, Vec3 b ) { return new Vec3( a.X - b.X, a.Y - b.Y, a.Z - b.Z ); }
		static Vec3 _Scale( Vec3 a, double s ) { return new Vec3( (float)(a.X * s), (float)(a.Y * s), (float)(a.Z * s) ); }
		static Vec3 _Cross( Vec3 a, Vec3 b ) { return new Vec3( (float)((double)a.Y * b.Z - (double)a.Z * b.Y), (float)((double)a.Z * b.X - (double)a.X * b.Z), (float)((double)a.X * b.Y - (double)a.Y * b.X) ); }
		static Vec3 _Norm( Vec3 a ) { double d = Math.Sqrt( _Dot( a, a ) ); return d > 0 ? _Scale( a, 1 / d ) : a; }
	}
}
