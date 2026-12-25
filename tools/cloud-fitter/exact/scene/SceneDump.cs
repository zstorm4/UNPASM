// SceneDump.cs - lmscene <mst> <world> <cut .wld> <source .wld> <out>: what pasm's lightmapper is given for a world, for an exact bake model:
// the triangles in its order (volumes, then placed objects) with their links, charts and masks, as text-free binary, and the lights as text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
namespace Unpasm {
	static class SceneDump {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;
		static string Key( float[] p, int o ) {
			string[] k = new string[3];
			for( int c = 0; c < 3; c++ ) k[c] = string.Format( IC, "{0:F2},{1:F2},{2:F2}", p[o + 3 * c] + 0f, p[o + 3 * c + 1] + 0f, p[o + 3 * c + 2] + 0f ).Replace( "-0.00", "0.00" );
			Array.Sort( k, StringComparer.Ordinal );
			return k[0] + "|" + k[1] + "|" + k[2];
		}
		public static void Lights( string sWld, string sOut ) {
			ApeFile f = ApeFile.Read( File.ReadAllBytes( sWld ) );
			using( StreamWriter W = new StreamWriter( sOut ) ) {
				foreach( ApeLight l in f.Lights ) {
					if( (l.Flags & 0x20) == 0 || (l.Flags & 0x2) != 0 ) continue;
					W.WriteLine( string.Format( IC, "{0} {1} {2:R} {3:R} {4:R} {5:R} {6:R} {7:R} {8:R} {9:R} {10:R} {11:R} {12:R} {13:R} {14:R} 0x{15:x} {16}", (l.Name ?? "").Trim() == "" ? "-" : l.Name.Replace( ' ', '_' ), l.Type, l.Sphere.Pos.X, l.Sphere.Pos.Y, l.Sphere.Pos.Z,
						l.Dir.X, l.Dir.Y, l.Dir.Z, l.Sphere.Radius, l.Color.X, l.Color.Y, l.Color.Z, l.Intensity, l.SpotInner, l.SpotOuter, l.Flags, l.MotifID ) );
				}
			}
		}
		// lmshapes <mst> <world>: placed meshes and their matrices...
		public static int ShapeDump( string[] a ) {
			using( Mst M = new Mst( a[1] ) ) { XbWorld w = XbWorld.Read( M, M.Find( a[2] + ".wld" ) ); foreach( var s in w.Shapes.Where( q => q.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( q.MeshName ) ) ) { Console.Write( s.MeshName ); var m = s.Mtx; foreach( var f in m.GetType().GetFields() ) { object v = f.GetValue( m ); if( v is Vec3 ) { Vec3 q = (Vec3)v; Console.Write( string.Format( IC, " {0}=({1:R},{2:R},{3:R})", f.Name, q.X, q.Y, q.Z ) ); } else if( v is float[] ) Console.Write( " " + f.Name + "=" + string.Join( ",", ((float[])v).Select( z => z.ToString( "R", IC ) ) ) ); } Console.WriteLine(); } }
			return 0;
		}
		// lmobj <mst> <world> <out csv>: every vertex of every placed mesh with baked colours, its place and normal in the world...
		public static int ObjDump( string[] a ) {
			using( Mst M = new Mst( a[1] ) ) using( StreamWriter W = new StreamWriter( a[3] ) ) { XbWorld w = XbWorld.Read( M, M.Find( a[2] + ".wld" ) ); int n = 0, k = 0;
				foreach( var s in w.Shapes.Where( q => q.Type == XbWorld.SHAPE_MESH && q.ColorStreams.Count > 0 ) ) { XbMesh m = XbMesh.Read( M, M.Find( s.MeshName + ".ape" ) ); var X = s.Mtx; k++;
					foreach( var cs in s.ColorStreams ) for( int i = 0; i < cs.Value.Length && i < m.VBs[cs.Key].VtxCount; i++ ) { var v = m.GetVertex( cs.Key, i ); uint c = cs.Value[i]; n++;
						Func<Vec3, float[]> R = p => new[] { p.X * X.Right.X + p.Y * X.Up.X + p.Z * X.Front.X, p.X * X.Right.Y + p.Y * X.Up.Y + p.Z * X.Front.Y, p.X * X.Right.Z + p.Y * X.Up.Z + p.Z * X.Front.Z }; var P = R( v.Pos ); var N = R( v.Norm );
						W.WriteLine( string.Format( IC, "{0}#{1},{2:R},{3:R},{4:R},{5:R},{6:R},{7:R},{8},{9},{10}", s.MeshName, k, P[0] + X.Pos.X, P[1] + X.Pos.Y, P[2] + X.Pos.Z, N[0], N[1], N[2], (c >> 16) & 255, (c >> 8) & 255, c & 255 ) ); } }
				Console.WriteLine( "{0} placements, {1} vertices", k, n ); }
			return 0;
		}
		// lmverts <mst> <world> <out csv>: every vertex-lit vertex, its place, normal and colour...
		public static int VertDump( string[] a ) {
			using( Mst M = new Mst( a[1] ) ) using( StreamWriter W = new StreamWriter( a[3] ) ) {
				XbWorld w = XbWorld.Read( M, M.Find( a[2] + ".wld" ) ); int n = 0;
				foreach( XbMesh m in w.Meshes ) foreach( XbMaterial x in m.Materials ) {
					if( x.LightMaps.Count > 0 || Shaders.Surface[x.SurfaceShader].Name.StartsWith( "ADD_" ) ) continue;
					string t = x.Layers[0] != null ? x.Layers[0].Name.ToLowerInvariant() : "-"; var Done = new HashSet<long>();
					foreach( XbCluster c in x.Clusters ) foreach( int[] q in m.Triangles( c ) ) foreach( int i in q ) { if( !Done.Add( ((long)c.VB << 32) | (uint)i ) ) continue; XbMesh.Vertex v = m.GetVertex( c.VB, i ); n++;
						W.WriteLine( string.Format( IC, "{0},{1:R},{2:R},{3:R},{4:R},{5:R},{6:R},{7},{8},{9}", t, v.Pos.X, v.Pos.Y, v.Pos.Z, v.Norm.X, v.Norm.Y, v.Norm.Z, (v.ARGB >> 16) & 255, (v.ARGB >> 8) & 255, v.ARGB & 255 ) ); }
				}
				Console.WriteLine( "{0} vertices", n );
			}
			return 0;
		}
		public static int Run( string[] a ) {
			if( a.Length == 3 ) { Lights( a[1], a[2] ); return 0; }		// lmscene <source .wld> <lights out>
			ApeFile Cut = ApeFile.Read( File.ReadAllBytes( a[3] ) ), Src = ApeFile.Read( File.ReadAllBytes( a[4] ) );
			Lights( a[4], a[5] + ".lights" );
			using( Mst M = new Mst( a[1] ) ) {
				XbWorld w = XbWorld.Read( M, M.Find( a[2] + ".wld" ) );
				var Objects = w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) && (s.MeshInstFlags & 0x8) != 0 ).Select( s => Tuple.Create( LmScene.CasterName( s ), s.Mtx ) ).ToList();
				LmScene S = LmScene.Build( M, w, Objects, 1 );
				HashSet<int> Off = LightBlock.SourceOff( S, w, Src );
				var Of = new Dictionary<string, List<int>>();
				int nWorld = 0;
				for( int i = 0; i < S.Bvh.Count; i++ ) {
					if( S.GroupWorld[S.Bvh.Grp[i]].Item1 < 0 ) continue;
					nWorld++;
					string k = Key( S.Bvh.T, i * 9 ); List<int> L; if( !Of.TryGetValue( k, out L ) ) Of[k] = L = new List<int>(); L.Add( i );
				}
				List<LightPack.Tri> T = LightPack.Triangles( Cut );
				int nCut = T.Count;
				float[] Nrm = new float[nCut * 9]; int[] Mask = new int[nCut]; int[] Blk = new int[nCut];
				int nMiss = 0, nZero = 0;
				for( int i = 0; i < nCut; i++ ) {
					LightPack.Tri t = T[i]; ApeSegment sg = Cut.Segments[t.Seg]; ApeMaterial m = sg.Materials[t.Mtl];
					for( int c = 0; c < 3; c++ ) { Vec3 n = sg.Verts[(int)sg.Indices[(int)m.FirstIndex + t.Index * 3 + c]].Norm; Nrm[i * 9 + c * 3] = n.X; Nrm[i * 9 + c * 3 + 1] = n.Y; Nrm[i * 9 + c * 3 + 2] = n.Z; }
					Blk[i] = LightBlock.NoBlockFlags( m.Flags | m.Commands.Flags ) ? 0 : 1; Mask[i] = -1;
					if( t.N[0] == 0 && t.N[1] == 0 && t.N[2] == 0 ) nZero++;
					List<int> L; if( Of.TryGetValue( Key( t.P, 0 ), out L ) ) Mask[i] = S.Bvh.MaskOf[L[0]]; else { nMiss++; if( nMiss < 20 ) Console.WriteLine( "no compiled triangle: vol {0} mat {1} {2} flags {3:x} shader {4} {5}", t.Vol, t.Mtl, m.Layers[0].Texnames[0], m.Flags | m.Commands.Flags, m.Commands.ShaderNum, Key( t.P, 0 ) ); }
				}
				int nObjTris = 0;
				var ObjOf = new List<int>();
				for( int i = 0; i < S.Bvh.Count; i++ ) {
					var g = S.GroupWorld[S.Bvh.Grp[i]]; if( g.Item1 >= 0 ) continue;
					float[] p = new float[9]; Array.Copy( S.Bvh.T, i * 9, p, 0, 9 );
					T.Add( new LightPack.Tri { Vol = 1000 + g.Item2, Unlit = true, P = p, N = new[] { S.Bvh.P[i * 4], S.Bvh.P[i * 4 + 1], S.Bvh.P[i * 4 + 2] } } ); ObjOf.Add( i ); nObjTris++;
				}
				int[][] E = LightPack.Neighbours( T );
				double fMB; LightPack._Budget( Path.ChangeExtension( a[3], ".aid" ), out fMB );
				double fLumel = LightPack.SampleSize( T, fMB );
				var Vols = T.Take( nCut ).Select( t => t.Vol ).Distinct().OrderBy( v => v ).ToList();
				int[] ChartOf = Enumerable.Repeat( -1, T.Count ).ToArray();
				using( BinaryWriter W = new BinaryWriter( File.Create( a[5] ) ) ) {
					var Charts = new List<Tuple<int, LightPack.Chart, LightPack.Volume>>();
					foreach( int v in Vols ) { LightPack.Volume V = LightPack.Layout( T, E, v, fLumel ); foreach( var C in V.Charts ) { foreach( int i in C.Tris ) ChartOf[i] = Charts.Count; Charts.Add( Tuple.Create( v, C, V ) ); } if( V.Charts.Count > 0 ) Console.WriteLine( "page {0}: {1}x{2} lumel {3}", v, V.PageW, V.PageH, V.Lumel ); }
					W.Write( T.Count ); W.Write( nCut ); W.Write( Charts.Count );
					foreach( var x in Charts ) {
						W.Write( x.Item1 ); W.Write( x.Item3.PageW ); W.Write( x.Item3.PageH ); W.Write( (float)x.Item3.Lumel );
						W.Write( x.Item2.U ); W.Write( x.Item2.V ); W.Write( x.Item2.W ); W.Write( x.Item2.H ); W.Write( x.Item2.SU ); W.Write( x.Item2.SV ); W.Write( x.Item2.AxU ); W.Write( x.Item2.AxV );
						foreach( float q in x.Item2.Min ) W.Write( q );
					}
					for( int i = 0; i < T.Count; i++ ) {
						LightPack.Tri t = T[i];
						foreach( float q in t.P ) W.Write( q );
						if( i < nCut ) for( int k = 0; k < 9; k++ ) W.Write( Nrm[i * 9 + k] ); else for( int k = 0; k < 9; k++ ) W.Write( 0f );
						foreach( int e in E[i] ) W.Write( e );
						W.Write( t.Vol ); W.Write( ChartOf[i] );
						int nM = i < nCut ? Mask[i] : S.Bvh.MaskOf[ObjOf[i - nCut]];
						W.Write( i < nCut ? Blk[i] : Off.Contains( S.Bvh.Grp[ObjOf[i - nCut]] ) ? 0 : 1 );
						W.Write( nM < 0 ? 0f : (float)S.Bvh.MaskThrough[nM] );
						W.Write( t.Unlit ? 1 : 0 );
					}
				}
				Console.WriteLine( "{0} cut triangles ({1} zero-area, {2} not in the compiled world, which has {3}), {4} object triangles; {5} groups off: {6}; masks {7}", nCut, nZero, nMiss, nWorld, nObjTris, Off.Count, string.Join( ", ", Off.Select( g => S.GroupNames[g] ) ), string.Join( " ", S.Bvh.Masks.Select( ( m, k ) => m.Name + ":" + S.Bvh.MaskThrough[k].ToString( "0.###", IC ) + (S.Bvh.MaskLocal[k] ? "L" : "M") ) ) );
			}
			return 0;
		}
	}
}
