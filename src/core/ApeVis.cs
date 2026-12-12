// ApeVis.cs : an APE world's vis volumes, cells and portals as text (apevis), to compare a decompiled world with
// its designers' source where pasm's portal step fails...
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/11/26 unpasm      One source for unpasm and lmtools: unpasm keeps the volume / cell reader (Volumes, for
//                      LmData.SnapCells); the commands (apevis, visportals, maskuse, posters) behind LMTOOLS.
//////////////////////////////////////////////////////////////////////////////////////
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class ApeVis {
		const int CELL_BYTES = 4672, MAX_CELLS = 16, MAX_POINTS = 156, MAX_EDGES = 79, MAX_FACES = 26, MAX_DEGREE = 6;

		public class Face { public int[] Points, Edges; public Vec3 Normal, Centroid; }
		public class Cell { public string Name; public List<Vec3> Points = new List<Vec3>(); public List<int[]> Edges = new List<int[]>(); public List<Face> Faces = new List<Face>(); public float Radius; public Vec3 Center; public uint Flags; }
		public class Volume { public List<Cell> Cells = new List<Cell>(); public float Radius; public Vec3 Center; public uint Flags; }
#if LMTOOLS
		public class Portal { public string Name; public Vec3[] Verts = new Vec3[4]; public Vec3 Normal, Centroid; public uint Flags; }
#endif

		public static List<Volume> Volumes( ApeFile f ) {
			var List = new List<Volume>();
			foreach( ApeRaw Raw in f.VisVolumes ) {
				ApeReader R = new ApeReader( Raw.Bytes );
				Volume v = new Volume();
				int nCells = (int)R.U32();
				for( int c = 0; c < MAX_CELLS; c++ ) {
					int nStart = R.N;
					if( c < nCells ) {
						v.Cells.Add( _Cell( R ) );
					}
					R.N = nStart + CELL_BYTES;
				}
				v.Radius = R.F32(); v.Center = R.V3(); v.Flags = R.U32();
				List.Add( v );
			}
			return List;
		}

		static Cell _Cell( ApeReader R ) {
			Cell c = new Cell();
			c.Name = R.Str( 32 );
			int nPoints = (int)R.U32();
			for( int i = 0; i < MAX_POINTS; i++ ) {
				Vec3 p = R.V3();
				if( i < nPoints ) c.Points.Add( p );
			}
			int nEdges = (int)R.U32();
			for( int i = 0; i < MAX_EDGES; i++ ) {
				int a = R.U16(), b = R.U16(), nf = (int)R.U32(), f0 = R.U16(), f1 = R.U16();
				R.N += 4;
				if( i < nEdges ) c.Edges.Add( new int[] { a, b, nf, f0, f1 } );
			}
			int nFaces = (int)R.U32();
			for( int i = 0; i < MAX_FACES; i++ ) {
				int nStart = R.N;
				int nDegree = (int)R.U32();
				int[] an = new int[MAX_DEGREE], ae = new int[MAX_DEGREE];
				for( int d = 0; d < MAX_DEGREE; d++ ) an[d] = R.U16();
				for( int d = 0; d < MAX_DEGREE; d++ ) ae[d] = R.U16();
				Face fc = new Face();
				fc.Points = an.Take( Math.Min( nDegree, MAX_DEGREE ) ).ToArray();
				fc.Edges = ae.Take( Math.Min( nDegree, MAX_DEGREE ) ).ToArray();
				fc.Normal = R.V3(); fc.Centroid = R.V3();
				if( i < nFaces ) c.Faces.Add( fc );
				R.N = nStart + 56;
			}
			c.Radius = R.F32(); c.Center = R.V3(); c.Flags = R.U32();
			return c;
		}
#if LMTOOLS

		public static List<Portal> Portals( ApeFile f ) {
			var List = new List<Portal>();
			foreach( ApeRaw Raw in f.VisPortals ) {
				ApeReader R = new ApeReader( Raw.Bytes );
				Portal p = new Portal();
				p.Name = R.Str( 32 );
				for( int i = 0; i < 4; i++ ) p.Verts[i] = R.V3();
				p.Normal = R.V3(); p.Centroid = R.V3(); p.Flags = R.U32();
				List.Add( p );
			}
			return List;
		}

		static bool _bFull = Environment.GetEnvironmentVariable( "UNPASM_VISFULL" ) == "1";
		static string _V( Vec3 v ) { return string.Format( System.Globalization.CultureInfo.InvariantCulture, _bFull ? "({0:G9}, {1:G9}, {2:G9})" : "({0:0.###}, {1:0.###}, {2:0.###})", v.X, v.Y, v.Z ); }

		// visportals <mst a> <world a> <mst b> <world b>: the compiled portals of a not in b (by their volumes and centroid
		// within 0.05), and of b not in a, with where they lie...
		public static int Portals( string[] asArgs ) {
			if( asArgs.Length < 5 ) {
				Console.Error.WriteLine( "usage: lmtools visportals <mst a> <world a> <mst b> <world b>" );
				return 1;
			}
			Func<string, string, XbWorld> Load = ( m, n ) => { using( Mst M = new Mst( m ) ) return XbWorld.Read( M.Read( M.Find( n + ".wld" ) ) ); };
			XbWorld a = Load( asArgs[1], asArgs[2] ), b = Load( asArgs[3], asArgs[4] );
			Func<XbVisPortal, Vec3> Cen = p => { double x = 0, y = 0, z = 0; for( int i = 0; i < p.VertCount; i++ ) { x += p.Verts[i].X; y += p.Verts[i].Y; z += p.Verts[i].Z; } return new Vec3( (float)(x / p.VertCount), (float)(y / p.VertCount), (float)(z / p.VertCount) ); };
			Func<XbVisPortal, XbVisPortal, bool> Same = ( p, q ) => {
				Vec3 c = Cen( p ), d = Cen( q );
				bool bVols = (p.Volume[0] == q.Volume[0] && p.Volume[1] == q.Volume[1]) || (p.Volume[0] == q.Volume[1] && p.Volume[1] == q.Volume[0]);
				return bVols && Math.Abs( c.X - d.X ) < 0.05 && Math.Abs( c.Y - d.Y ) < 0.05 && Math.Abs( c.Z - d.Z ) < 0.05;
			};
			foreach( var Pair in new[] { Tuple.Create( a, b, "only in a" ), Tuple.Create( b, a, "only in b" ) } ) {
				var List = Pair.Item1.Portals.Where( p => !Pair.Item2.Portals.Any( q => Same( p, q ) ) ).ToList();
				Console.WriteLine( "{0}: {1} of {2}", Pair.Item3, List.Count, Pair.Item1.Portals.Count );
				foreach( XbVisPortal p in List ) {
					Console.WriteLine( "  portal {0}: volumes {1} / {2}, {3} corners, centroid {4}, normal {5}, flags 0x{6:x}", p.ID, p.Volume[0], p.Volume[1], p.VertCount, _V( Cen( p ) ), _V( p.Normal ), p.Flags );
				}
			}
			return 0;
		}

		// maskuse <mst> <texture> [<lightmap data folder>]: every compiled material of every world, and every placed mesh,
		// that uses the texture as its transparency mask (Z mask: pasm's lightmapper passes rays through it by its top-left
		// texel), with whether the world's lightmap data file takes it out of the bake ("#! clear volNN:MMM" / "objNNN")...
		public static int MaskUse( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				Console.Error.WriteLine( "usage: lmtools maskuse <mst> <texture> [<lightmap data folder>]" );
				return 1;
			}
			string sTex = asArgs[2];
			string sData = asArgs.Length > 3 ? asArgs[3] : null;
			Func<XbMaterial, bool> Uses = m => m.ZMask != null && string.Equals( m.ZMask.Name, sTex, StringComparison.OrdinalIgnoreCase );
			using( Mst M = new Mst( asArgs[1] ) ) {
				var MeshUses = new Dictionary<string, bool>( StringComparer.OrdinalIgnoreCase );
				foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" ) ) {
					XbWorld w = XbWorld.Read( M.Read( e ) );
					HashSet<string> Clear = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
					string sFile = sData != null ? Path.Combine( sData, e.Base.ToLowerInvariant() + ".txt" ) : null;
					if( sFile != null && File.Exists( sFile ) ) {
						foreach( string l in File.ReadAllLines( sFile ) ) {
							if( l.StartsWith( "#! clear " ) ) Clear.Add( l.Split( ' ' )[2] );
						}
					}
					var Lines = new List<string>();
					for( int v = 0; v < w.Meshes.Count; v++ ) {
						for( int m = 0; m < w.Meshes[v].Materials.Count; m++ ) {
							XbMaterial x = w.Meshes[v].Materials[m];
							if( !Uses( x ) ) continue;
							string sKey = string.Format( "vol{0:D2}:{1:D3}", v, m );
							Lines.Add( string.Format( "  {0} world material, {1} lightmaps, {2}", sKey, x.LMCount, Clear.Contains( sKey ) ? "NOT blocking (data file: the designers' *nolmblock)" : "BLOCKS light in the bake" ) );
						}
					}
					int n = 0;
					foreach( XbShapeInit s in w.Shapes ) {
						if( s.Type != XbWorld.SHAPE_MESH || string.IsNullOrEmpty( s.MeshName ) ) continue;
						int nObj = n++;
						bool bUses;
						if( !MeshUses.TryGetValue( s.MeshName, out bUses ) ) {
							MstEntry a = M.Find( s.MeshName + ".ape" );
							bUses = a != null && XbMesh.Read( M.Read( a ) ).Materials.Any( Uses );
							MeshUses[s.MeshName] = bUses;
						}
						if( !bUses ) continue;
						string sKey = string.Format( "obj{0:D3}", nObj );
						bool bStatic = (s.MeshInstFlags & 0x8) != 0;
						Lines.Add( string.Format( System.Globalization.CultureInfo.InvariantCulture, "  {0} {1} at ({2:0.#}, {3:0.#}, {4:0.#}), inst flags 0x{5:x}, {6}", sKey, s.MeshName, s.Mtx.Pos.X, s.Mtx.Pos.Y, s.Mtx.Pos.Z, s.MeshInstFlags,
							!bStatic ? "not static: not in the bake" : Clear.Contains( sKey ) ? "out of the bake (data file)" : "in the bake: BLOCKS light" ) );
					}
					if( Lines.Count > 0 ) {
						Console.WriteLine( "{0}: {1}", e.Base, Lines.Count( l => l.Contains( "BLOCKS" ) ) > 0 ? "uses it, " + Lines.Count( l => l.Contains( "BLOCKS" ) ) + " blocking" : "uses it, none blocking" );
						foreach( string l in Lines ) Console.WriteLine( l );
					}
				}
			}
			return 0;
		}

		// posters <mst> <world>: placements the game turns to face the camera (FMESHINST_FLAG_POSTER_Y 0x4, _X 0x8000,
		// _Z 0x10000: coronas, glows), their mesh, place and instance flags...
		public static int Posters( string[] asArgs ) {
			if( asArgs.Length < 3 ) {
				Console.Error.WriteLine( "usage: lmtools posters <mst> <world>" );
				return 1;
			}
			XbWorld w;
			using( Mst M = new Mst( asArgs[1] ) ) w = XbWorld.Read( M.Read( M.Find( asArgs[2] + ".wld" ) ) );
			var IC = System.Globalization.CultureInfo.InvariantCulture;
			var List = Enumerable.Range( 0, w.Shapes.Count ).Where( i => w.Shapes[i].Type == XbWorld.SHAPE_MESH && (w.Shapes[i].MeshInstFlags & 0x18004) != 0 ).ToList();
			Console.WriteLine( "{0}: {1} poster placements of {2}", asArgs[2], List.Count, w.Shapes.Count( s => s.Type == XbWorld.SHAPE_MESH ) );
			foreach( var g in List.GroupBy( i => w.Shapes[i].MeshName ) ) {
				Console.WriteLine( "  {0,-14} {1,3} placements, inst flags {2}", g.Key, g.Count(), string.Join( " ", g.Select( i => "0x" + w.Shapes[i].MeshInstFlags.ToString( "x" ) ).Distinct() ) );
				foreach( int i in g.Take( 6 ) ) {
					XbShapeInit s = w.Shapes[i];
					Console.WriteLine( string.Format( IC, "      shape {0} at ({1:0.#}, {2:0.#}, {3:0.#}){4}", i, s.Mtx.Pos.X, s.Mtx.Pos.Y, s.Mtx.Pos.Z, s.LightMaps[0] != null ? ", lightmap " + s.LightMaps[0] : "" ) );
				}
			}
			return 0;
		}

		// apevis <wld> [-faces] [<volume index>...]: each volume's cells (corners' box, faces) and the portals...
		public static int Run( string[] asArgs ) {
			if( asArgs.Length < 2 ) {
				Console.Error.WriteLine( "usage: lmtools apevis <wld> [-faces] [<volume index> ...]" );
				return 1;
			}
			ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
			bool bFaces = asArgs.Contains( "-faces" ), bJson = asArgs.Contains( "-json" );
			var Only = new HashSet<int>( asArgs.Skip( 2 ).Where( s => !s.StartsWith( "-" ) ).Select( int.Parse ) );
			List<Volume> Vols = Volumes( f );
			if( bJson ) {
				// (every volume's cells whole: points, edges [a, b, faces, f0, f1], faces [points, edges, normal, centroid])...
				var IC = System.Globalization.CultureInfo.InvariantCulture;
				Func<Vec3, string> J = p => string.Format( IC, "[{0:R},{1:R},{2:R}]", p.X, p.Y, p.Z );
				var Out = new List<string>();
				for( int v = 0; v < Vols.Count; v++ ) {
					if( Only.Count > 0 && !Only.Contains( v ) ) continue;
					Out.Add( "{\"volume\":" + v + ",\"cells\":[" + string.Join( ",", Vols[v].Cells.Select( c =>
						"{\"name\":\"" + c.Name.Replace( "\"", "'" ) + "\",\"points\":[" + string.Join( ",", c.Points.Select( J ) ) + "],\"edges\":[" +
						string.Join( ",", c.Edges.Select( e => "[" + string.Join( ",", e ) + "]" ) ) + "],\"faces\":[" +
						string.Join( ",", c.Faces.Select( fc => "{\"p\":[" + string.Join( ",", fc.Points ) + "],\"e\":[" + string.Join( ",", fc.Edges ) + "],\"n\":" + J( fc.Normal ) + ",\"c\":" + J( fc.Centroid ) + "}" ) ) + "]}" ) ) + "]}" );
				}
				Console.WriteLine( "[" + string.Join( ",\n", Out ) + "]" );
				return 0;
			}
			Console.WriteLine( "{0}: {1} vis volumes, {2} cells, {3} portals", Path.GetFileName( asArgs[1] ), Vols.Count, Vols.Sum( v => v.Cells.Count ), f.VisPortals.Count );
			for( int v = 0; v < Vols.Count; v++ ) {
				if( Only.Count > 0 && !Only.Contains( v ) ) continue;
				Volume Vol = Vols[v];
				Console.WriteLine( "volume {0} (pasm id {1}): {2} cells, sphere {3} r {4:0.###}, flags 0x{5:x}", v, v + 1, Vol.Cells.Count, _V( Vol.Center ), Vol.Radius, Vol.Flags );
				foreach( Cell c in Vol.Cells ) {
					Vec3 lo = new Vec3( c.Points.Min( p => p.X ), c.Points.Min( p => p.Y ), c.Points.Min( p => p.Z ) );
					Vec3 hi = new Vec3( c.Points.Max( p => p.X ), c.Points.Max( p => p.Y ), c.Points.Max( p => p.Z ) );
					Console.WriteLine( "  {0,-24} {1,3} points {2,2} faces, box {3} - {4}, sphere {5} r {6:0.###}", c.Name, c.Points.Count, c.Faces.Count, _V( lo ), _V( hi ), _V( c.Center ), c.Radius );
					if( bFaces ) {
						foreach( Face fc in c.Faces ) {
							Console.WriteLine( "    face n {0} at {1}: {2}", _V( fc.Normal ), _V( fc.Centroid ), string.Join( " ", fc.Points.Select( i => i < c.Points.Count ? _V( c.Points[i] ) : "?" ) ) );
						}
					}
				}
			}
			if( Only.Count == 0 ) {
				foreach( Portal p in Portals( f ) ) {
					Console.WriteLine( "portal {0,-24} centroid {1} normal {2} flags 0x{3:x}", p.Name, _V( p.Centroid ), _V( p.Normal ), p.Flags );
				}
			}
			return 0;
		}
#endif
	}
}
