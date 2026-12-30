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
		// lmstat <mst> <world>: placed meshes in pasm's static list, in order: flags, baked colour streams, lightmap page, place
		public static int StatList( string[] a ) { using( Mst M = new Mst( a[1] ) ) { XbWorld w = XbWorld.Read( M, M.Find( a[2] + ".wld" ) ); int k = 0; foreach( var s in w.Shapes ) { if( s.Type != XbWorld.SHAPE_MESH || string.IsNullOrEmpty( s.MeshName ) ) continue; bool b = (s.MeshInstFlags & 0x8) != 0; Console.WriteLine( "{0} {1} {2:x} c{3} {4} {5:F1} {6:F1} {7:F1}", b ? k.ToString() : "-", s.MeshName, s.MeshInstFlags, s.ColorStreams.Count, string.IsNullOrEmpty( s.LightMaps[0] ) ? "-" : s.LightMaps[0], s.Mtx.Pos.X, s.Mtx.Pos.Y, s.Mtx.Pos.Z ); if( b ) k++; } } return 0; }
		// lmperm <mst> <mesh> <orig.ape> <mtl> <lo> <hi> <places that must come in this order, a,b> <seconds> <seed>: orders of a material's triangles that put the places given in that order, keep the triangles of
		// every collision leaf in retail's order, and still compile to retail's index lists; few moves first
		public static int PermFind( string[] a ) { using( Mst M = new Mst( a[1] ) ) {
			XbMesh Mesh = XbMesh.Read( M, M.Find( a[2] + ".ape" ) ); string sAid; Decompile.PlainMesh( Mesh, out sAid ); ApeFile f = ApeFile.Read( File.ReadAllBytes( a[3] ) ); int mt = int.Parse( a[4] ), lo = int.Parse( a[5] ), hi = int.Parse( a[6] ); int[] must = a[7].Split( ',' ).Select( int.Parse ).ToArray();
			var g = f.Segments[0]; var m = g.Materials[mt]; var T0 = MeshOrders.TrisOf( g, m ); int[] b0 = Decompile.PlainRight( Mesh, f ); Console.WriteLine( "as it is: right {0}", string.Join( " ", b0 ) );
			Func<Vec3[], string> K = p => string.Join( ";", p.Select( v => string.Format( IC, "{0:R},{1:R},{2:R}", v.X, v.Y, v.Z ) ).OrderBy( x => x, StringComparer.Ordinal ) );
			var At = new Dictionary<string, List<int>>(); for( int i = 0; i < T0.Count; i++ ) { string s = K( T0[i].Select( n => g.Verts[(int)n].Pos ).ToArray() ); if( !At.ContainsKey( s ) ) At[s] = new List<int>(); At[s].Add( i ); }
			var Pairs = new List<int[]>(); foreach( var L in Mesh.CollTris.GroupBy( c => Tuple.Create( c.Tree, c.Node, c.Packet ) ) ) { var S = new List<int>(); foreach( var c in L.OrderBy( c => c.Order ) ) { List<int> q; if( At.TryGetValue( K( c.Idx.Select( n => Mesh.GetVertex( c.VB, n ).Pos ).ToArray() ), out q ) && q.Count == 1 ) S.Add( q[0] ); } for( int i = 1; i < S.Count; i++ ) Pairs.Add( new[] { S[i - 1], S[i] } ); if( S.Any( x => x >= lo && x <= hi ) ) Console.WriteLine( "leaf {0}: {1}", L.Key, string.Join( " ", S ) ); }
			Console.WriteLine( "{0} triangles, {1} leaf pairs, {2} not in order as it is", T0.Count, Pairs.Count, Pairs.Count( p => p[0] > p[1] ) ); var Bad0 = new HashSet<string>( Pairs.Where( p => p[0] > p[1] ).Select( p => p[0] + "," + p[1] ) );
			var R = new Random( int.Parse( a[9] ) ); var Seen = new HashSet<string>(); var W = System.Diagnostics.Stopwatch.StartNew(); int nTry = 0, nRight = 0; var pos = new int[T0.Count];
			while( W.Elapsed.TotalSeconds < double.Parse( a[8] ) ) { var o = Enumerable.Range( 0, T0.Count ).ToList(); int nMove = 1 + (int)(W.Elapsed.TotalSeconds / double.Parse( a[8] ) * 5); var sm = "";
				for( int q = 0; q < nMove; q++ ) { int i = R.Next( lo, hi + 1 ), j = R.Next( lo, hi + 1 ); if( q == 0 && must.Length > 0 ) i = o.IndexOf( must[R.Next( must.Length )] ); int len = R.Next( 4 ) == 0 ? 2 : 1; if( i + len > hi + 1 || j + len > hi + 1 ) continue; var x = o.GetRange( i, len ); o.RemoveRange( i, len ); if( R.Next( 4 ) == 0 ) x.Reverse(); o.InsertRange( j, x ); }
				sm = string.Join( " ", o.Skip( lo ).Take( hi - lo + 1 ) ); if( !Seen.Add( sm ) ) continue; for( int i = 0; i < o.Count; i++ ) pos[o[i]] = i; bool ok = true; for( int i = 1; i < must.Length; i++ ) if( pos[must[i - 1]] > pos[must[i]] ) ok = false; if( !ok || Pairs.Any( p => pos[p[0]] > pos[p[1]] && !Bad0.Contains( p[0] + "," + p[1] ) ) ) continue;
				nTry++; int n0 = (int)m.FirstIndex; for( int i = 0; i < o.Count; i++ ) for( int c = 0; c < 3; c++ ) g.Indices[n0 + i * 3 + c] = T0[o[i]][c]; int[] r = Decompile.PlainRight( Mesh, f ); if( r[0] >= b0[0] && r[1] >= b0[1] && r[2] >= b0[2] ) { if( nRight++ < 12 ) Console.WriteLine( "RIGHT {0}: {1}", nMove, sm ); } }
			Console.WriteLine( "{0} tried, {1} right", nTry, nRight ); } return 0; }
		// lmobjtri <mst> <world> <out csv>: every lightmapped triangle of the placed meshes that have a lightmap page of their own: page, mesh, shape number, texture, then place, normal, lightmap uv a corner
		public static int ObjTri( string[] a ) {
			using( Mst M = new Mst( a[1] ) ) using( StreamWriter W = new StreamWriter( a[3] ) ) { XbWorld w = XbWorld.Read( M, M.Find( a[2] + ".wld" ) ); int k = 0;
				foreach( var s in w.Shapes ) { k++; if( s.Type != XbWorld.SHAPE_MESH || string.IsNullOrEmpty( s.LightMaps[0] ) ) continue; XbMesh m = XbMesh.Read( M, M.Find( s.MeshName + ".ape" ) ); var X = s.Mtx;
					Func<Vec3, float[]> R = p => new[] { p.X * X.Right.X + p.Y * X.Up.X + p.Z * X.Front.X, p.X * X.Right.Y + p.Y * X.Up.Y + p.Z * X.Front.Y, p.X * X.Right.Z + p.Y * X.Up.Z + p.Z * X.Front.Z };
					foreach( XbMaterial x in m.Materials ) foreach( XbCluster c in x.Clusters ) foreach( int[] q in m.Triangles( c ) ) {
						W.Write( "{0},{1},{2},{3}", s.LightMaps[0], s.MeshName, k, x.Layers[0] != null ? x.Layers[0].Name : "-" );
						foreach( int i in q ) { var v = m.GetVertex( c.VB, i ); var P = R( v.Pos ); var N = R( v.Norm ); W.Write( string.Format( IC, ",{0:R},{1:R},{2:R},{3:R},{4:R},{5:R},{6:R},{7:R}", P[0] + X.Pos.X, P[1] + X.Pos.Y, P[2] + X.Pos.Z, N[0], N[1], N[2], v.LMU != null ? v.LMU[0] : -1f, v.LMV != null ? v.LMV[0] : -1f ) ); }
						W.WriteLine(); } } }
			return 0;
		}
		// lmobjpages <mst> <world> <local APE folder> <out.bin> [scene file, with its .objs]: the placed objects' own lightmap pages (page numbers after the volumes' ones), laid out as pasm does: each placement by itself, moved back, 2 units a
		// lumel; checked against the lightmap uvs of the master's mesh
		public static int ObjPages( string[] a ) {
			var FileOf = Directory.GetFiles( a[3] ).ToDictionary( f => Path.GetFileName( f ).ToLowerInvariant() ); var Cache = new Dictionary<string, Tuple<LightPack.Volume, List<LightPack.Tri>, List<float[]>, int[]>>();
			using( Mst M = new Mst( a[1] ) ) using( BinaryWriter W = new BinaryWriter( File.Create( a[4] ) ) ) { XbWorld w = XbWorld.Read( M, M.Find( a[2] + ".wld" ) ); var Sh = w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.LightMaps[0] ) ).ToList(); W.Write( Sh.Count );
				
				// pasm links edges over the whole world, so another object or the world itself touching a mesh's corners can take one of its links: with the scene file (after the output) the links come from every triangle, in pasm's order...
				int[][] EG = null; var Start = new Dictionary<string, int>(); int nG = 0;
				if( a.Length > 5 ) { var G = new List<LightPack.Tri>(); using( var Rd = new BinaryReader( File.OpenRead( a[5] ) ) ) { Rd.ReadInt32(); int nCut = Rd.ReadInt32(), nCh = Rd.ReadInt32(); Rd.BaseStream.Seek( nCh * 60, SeekOrigin.Current ); for( int i = 0; i < nCut; i++ ) { var t = new LightPack.Tri(); for( int c = 0; c < 9; c++ ) t.P[c] = Rd.ReadSingle(); Rd.BaseStream.Seek( 36 + 12, SeekOrigin.Current ); t.Vol = Rd.ReadInt32(); Rd.BaseStream.Seek( 4 * 4, SeekOrigin.Current ); G.Add( t ); } }
					var Lists = new Dictionary<string, List<LightPack.Tri>>(); foreach( string sLine in File.ReadLines( a[5] + ".objs" ) ) { var F = sLine.Split( ' ' ); int n1 = sLine.IndexOf( ' ' ), n2 = sLine.LastIndexOf( ' ' ); string sName = sLine.Substring( n1 + 1, n2 - n1 - 1 ); var z = sLine.Substring( n2 + 1 ).Split( ',' ).Select( q => float.Parse( q, IC ) ).ToArray(); var MF = new[] { z[3], z[4], z[5], z[6], z[7], z[8], z[9], z[10], z[11], z[0], z[1], z[2] };
						List<LightPack.Tri> L; if( !Lists.TryGetValue( sName, out L ) ) Lists[sName] = L = KongTris( ApeFile.Read( File.ReadAllBytes( FileOf[sName + ".ape"] ) ), new List<float[]>() ); Start[sName + string.Join( ",", MF.Skip( 9 ).Select( q => q.ToString( "R", IC ) ) )] = G.Count; int nVol = int.Parse( F[0], IC );
						foreach( var t in L ) { var o = new LightPack.Tri { Vol = nVol }; for( int c = 0; c < 3; c++ ) Array.Copy( MulP( MF, t.P, 3 * c, true ), 0, o.P, 3 * c, 3 ); G.Add( o ); } }
					EG = LightPack.Neighbours( G ); nG = G.Count; Console.WriteLine( "{0} triangles linked", nG ); }
				foreach( var s in Sh ) {
					string sMesh = s.MeshName.ToLowerInvariant(); string sFile = sMesh; sMesh += "#" + s.LightMaps[0]; var MF = new[] { s.Mtx.Right.X, s.Mtx.Right.Y, s.Mtx.Right.Z, s.Mtx.Up.X, s.Mtx.Up.Y, s.Mtx.Up.Z, s.Mtx.Front.X, s.Mtx.Front.Y, s.Mtx.Front.Z, s.Mtx.Pos.X, s.Mtx.Pos.Y, s.Mtx.Pos.Z }; Tuple<LightPack.Volume, List<LightPack.Tri>, List<float[]>, int[]> q;
					if( !Cache.TryGetValue( sMesh, out q ) ) {
						ApeFile f = ApeFile.Read( File.ReadAllBytes( FileOf[sFile + ".ape"] ) ); var Ns = new List<float[]>(); var T = KongTris( f, Ns );
						// (pasm moves the mesh into the world and back again with the inverse, in floats: LightingSolution.cpp 2081-2390, so each placement is laid out for itself)...
						var Tw = T.Select( t => { var o = new LightPack.Tri { Vol = 0, Seg = t.Seg, Mtl = 0, Index = t.Index, Back = t.Back, Unlit = t.Unlit }; for( int c = 0; c < 3; c++ ) Array.Copy( MulP( MF, t.P, 3 * c, true ), 0, o.P, 3 * c, 3 ); o.N = Nrm2( o.P ); return o; } ).ToList();
						float[] MR = Inv( MF ), MU = Unit( MF ); var E2 = LightPack.Neighbours( Tw ); if( EG != null ) { int n0 = Start[sFile + string.Join( ",", MF.Skip( 9 ).Select( q => q.ToString( "R", IC ) ) )], nLost = 0; for( int i = 0; i < T.Count; i++ ) for( int e = 0; e < 3; e++ ) { int g = EG[n0 + i][e] - n0; if( EG[n0 + i][e] < 0 || g < 0 || g >= T.Count ) g = -1; if( g != E2[i][e] ) nLost++; E2[i][e] = g; } if( nLost > 0 ) Console.Write( "({0} links differ) ", nLost ); }
						for( int i = 0; i < T.Count; i++ ) { for( int c = 0; c < 3; c++ ) Array.Copy( MulP( MR, Tw[i].P, 3 * c, true ), 0, T[i].P, 3 * c, 3 ); T[i].N = MulP( MU, Tw[i].N, 0, false ); }
						var V = LightPack.Layout( T, E2, 0, 2.0 ); int[] Co = Enumerable.Repeat( -1, T.Count ).ToArray(); for( int c = 0; c < V.Charts.Count; c++ ) foreach( int i in V.Charts[c].Tris ) Co[i] = c;
						// (check: each of the master's lightmapped triangles, by its corners, at the same texels)
						XbMesh m = XbMesh.Read( M, M.Find( s.MeshName + ".ape" ) ); var Uv = new Dictionary<string, List<double[]>>(); int nM = 0, nHit = 0, nSame = 0;
						for( int i = 0; i < T.Count; i++ ) { if( Co[i] < 0 ) continue; double[] uv = LightPack.Texels( T[i], V.Charts[Co[i]], V.Lumel ); for( int r = 0; r < 3; r++ ) { string k = string.Join( ",", Enumerable.Range( 0, 9 ).Select( z => Math.Round( T[i].P[(z + 3 * r) % 9], 2 ).ToString( IC ) ) ).Replace( "-0,", "0," ); List<double[]> L; if( !Uv.TryGetValue( k, out L ) ) Uv[k] = L = new List<double[]>(); L.Add( Enumerable.Range( 0, 6 ).Select( z => uv[(z + 2 * r) % 6] ).ToArray() ); } }
						foreach( XbMaterial x in m.Materials ) foreach( XbCluster c in x.Clusters ) { if( m.VBs[c.VB].LMTCCount == 0 ) continue; foreach( int[] ti in m.Triangles( c ) ) { nM++; var v = ti.Select( i => m.GetVertex( c.VB, i ) ).ToArray(); string k = string.Join( ",", v.SelectMany( z => new[] { z.Pos.X, z.Pos.Y, z.Pos.Z } ).Select( z => Math.Round( z, 2 ).ToString( IC ) ) ).Replace( "-0,", "0," ); List<double[]> L; if( !Uv.TryGetValue( k, out L ) ) continue; nHit++; if( L.Any( u => Enumerable.Range( 0, 3 ).All( z => Math.Abs( u[2 * z] - v[z].LMU[0] * V.PageW ) < .02 && Math.Abs( u[2 * z + 1] - v[z].LMV[0] * V.PageH ) < .02 ) ) ) nSame++; } }
						Console.WriteLine( "{0}: {1} triangles, {2} charts, page {3}x{4} lumel {5}; the master's {6}: {7} found, {8} at the same texels", sMesh, T.Count, V.Charts.Count, V.PageW, V.PageH, V.Lumel, nM, nHit, nSame );
						Cache[sMesh] = q = Tuple.Create( V, T, Ns, Co );
					}
					var X = s.Mtx; W.Write( int.Parse( s.LightMaps[0].Substring( 0, 3 ), IC ) ); W.Write( q.Item1.PageW ); W.Write( q.Item1.PageH ); W.Write( (float)q.Item1.Lumel ); W.Write( q.Item1.Charts.Count ); W.Write( q.Item2.Count );
					foreach( var v in new[] { X.Right, X.Up, X.Front, X.Pos } ) { W.Write( v.X ); W.Write( v.Y ); W.Write( v.Z ); }
					foreach( var c in q.Item1.Charts ) { W.Write( c.U ); W.Write( c.V ); W.Write( c.W ); W.Write( c.H ); W.Write( c.SU ); W.Write( c.SV ); W.Write( c.AxU ); W.Write( c.AxV ); foreach( float z in c.Min ) W.Write( z ); }
					for( int i = 0; i < q.Item2.Count; i++ ) { W.Write( q.Item4[i] ); foreach( float z in q.Item2[i].P ) W.Write( z ); foreach( float z in q.Item3[i] ) W.Write( z ); }
				} }
			return 0;
		}
		static float[] Nrm2( float[] p ) { float e0x = p[3] - p[0], e0y = p[4] - p[1], e0z = p[5] - p[2], e1x = p[6] - p[0], e1y = p[7] - p[1], e1z = p[8] - p[2]; float cx = (float)((double)e0y * e1z - (double)e0z * e1y), cy = (float)((double)e0z * e1x - (double)e0x * e1z), cz = (float)((double)e0x * e1y - (double)e0y * e1x); float m2 = (float)((double)cx * cx + (double)cy * cy + (double)cz * cz); if( m2 == 0 ) return new[] { cx, cy, cz }; float s = (float)(1.0 / Math.Sqrt( m2 )); return new[] { (float)((double)cx * s), (float)((double)cy * s), (float)((double)cz * s) }; }
		// a mesh's triangles in the order pasm's lighting takes them, backs of two-sided materials after their fronts...
		static List<LightPack.Tri> KongTris( ApeFile f, List<float[]> Ns ) {
			foreach( var g in f.Segments ) g.Name = "vol00"; var Kong = KindOrder.KongOrder( f ); var T = new List<LightPack.Tri>(); int nSeg = 0;
						foreach( ApeSegment Seg in f.Segments ) { foreach( ApeMaterial Mtl in Kong[Seg] ) { uint nFlags = Mtl.Flags | Mtl.Commands.Flags; bool bUnlit = (nFlags & 0x84) != 0; int nAt = T.Count;
							for( uint i = 0; i + 2 < Mtl.NumIndices; i += 3 ) { var t = new LightPack.Tri { Vol = 0, Seg = nSeg, Mtl = 0, Index = (int)(i / 3), Unlit = bUnlit }; var n = new float[9];
								for( int c = 0; c < 3; c++ ) { var v = Seg.Verts[(int)Seg.Indices[(int)(Mtl.FirstIndex + i + c)]]; t.P[3 * c] = v.Pos.X; t.P[3 * c + 1] = v.Pos.Y; t.P[3 * c + 2] = v.Pos.Z; n[3 * c] = v.Norm.X; n[3 * c + 1] = v.Norm.Y; n[3 * c + 2] = v.Norm.Z; }
								t.N = Nrm( t.P ); T.Add( t ); Ns.Add( n ); }
							int nTo = T.Count; if( Mtl.Layers.Count > 0 && Mtl.Layers[0].TwoSided != 0 ) for( int i = nAt; i < nTo; i++ ) { var o = T[i]; var b = new LightPack.Tri { Vol = 0, Seg = nSeg, Mtl = 0, Index = o.Index, Back = true, Unlit = bUnlit }; var n = new float[9]; int[] Or = { 1, 0, 2 }; for( int c = 0; c < 3; c++ ) for( int k = 0; k < 3; k++ ) { b.P[3 * c + k] = o.P[3 * Or[c] + k]; n[3 * c + k] = -Ns[i][3 * Or[c] + k]; } b.N = Nrm( b.P ); T.Add( b ); Ns.Add( n ); } } nSeg++; }
			return T; }
		static float[] MulP( float[] m, float[] p, int o, bool bPos ) { double x = p[o], y = p[o + 1], z = p[o + 2], a = bPos ? m[9] : 0, b = bPos ? m[10] : 0, c = bPos ? m[11] : 0; return new[] { (float)(m[6] * z + m[3] * y + m[0] * x + a), (float)(m[7] * z + m[1] * x + m[4] * y + b), (float)(m[8] * z + m[2] * x + m[5] * y + c) }; }
		static float[] Unit( float[] m ) { float q = (float)((double)m[6] * m[6] + (double)m[7] * m[7] + (double)m[8] * m[8]), s = (float)(1.0 / (float)Math.Sqrt( q )); var u = (float[])m.Clone(); for( int k = 0; k < 9; k++ ) u[k] = (float)((double)m[k] * s); return Inv( u ); }
		// CFMtx43::Invert as pasm works it out: which products it keeps as floats and which it doesn't, term by term...
		static float[] Inv( float[] f ) { double[] m = f.Select( z => (double)z ).ToArray(); var r = new float[12];
			double A = m[4] * m[8], B = m[7] * m[5]; float t4 = (float)(m[3] * m[8]), t8 = (float)(m[5] * m[6]), tc = (float)(m[7] * m[3]), t10 = (float)(m[4] * m[6]);
			double q = (float)(1.0 / (A * m[0] - B * m[0] - t4 * m[1] + t8 * m[1] + tc * m[2] - t10 * m[2]));
			r[0] = (float)((A - B) * q); r[1] = (float)((-(m[1] * m[8]) + m[7] * m[2]) * q); r[2] = (float)((m[5] * m[1] - m[4] * m[2]) * q);
			r[3] = (float)((-(double)t4 + t8) * q); r[4] = (float)((m[0] * m[8] - m[2] * m[6]) * q); r[5] = (float)((-(m[5] * m[0]) + m[3] * m[2]) * q);
			r[6] = (float)(((double)tc - t10) * q); r[7] = (float)((-(m[7] * m[0]) + m[1] * m[6]) * q); r[8] = (float)((m[4] * m[0] - m[3] * m[1]) * q);
			double P = m[7] * m[11], Q = m[6] * m[11], R = m[10] * m[8]; tc = (float)(m[9] * m[8]); t10 = (float)(m[10] * m[6]); t8 = (float)(m[7] * m[9]);
			r[9] = (float)((-(P * m[3]) + R * m[3] + Q * m[4] - tc * m[4] - t10 * m[5] + t8 * m[5]) * q);
			r[10] = (float)((P * m[0] - R * m[0] - Q * m[1] + t10 * m[2] + tc * m[1] - t8 * m[2]) * q);
			r[11] = (float)((-(m[4] * m[0] * m[11]) + m[3] * m[1] * m[11] + m[10] * m[5] * m[0] - m[9] * m[5] * m[1] - m[10] * m[3] * m[2] + m[4] * m[9] * m[2]) * q); return r; }
		static float[] Nrm( float[] p ) { double ax = (double)p[3] - p[0], ay = (double)p[4] - p[1], az = (double)p[5] - p[2], bx = (double)p[6] - p[0], by = (double)p[7] - p[1], bz = (double)p[8] - p[2]; double x = ay * bz - az * by, y = az * bx - ax * bz, z = ax * by - ay * bx, l = Math.Sqrt( x * x + y * y + z * z ); return l > 0 ? new[] { (float)(x / l), (float)(y / l), (float)(z / l) } : new float[3]; }
		// apetris <ape>: every triangle in the order pasm's lighting takes them: number, segment, material, number in the material, flags, texture, corners
		public static int ApeTris( string[] a ) { ApeFile f = ApeFile.Read( File.ReadAllBytes( a[1] ) ); var Kong = KindOrder.KongOrder( f ); int n = 0; foreach( ApeSegment Seg in f.Segments ) foreach( ApeMaterial M in Kong[Seg] ) for( uint i = 0; i + 2 < M.NumIndices; i += 3 ) { var p = Enumerable.Range( 0, 3 ).Select( c => Seg.Verts[(int)Seg.Indices[(int)(M.FirstIndex + i + c)]].Pos ).ToArray(); Console.WriteLine( string.Format( IC, "{0} s{1} m{2} t{3} {4:x} {5} {6}", n++, f.Segments.IndexOf( Seg ), Seg.Materials.IndexOf( M ), i / 3, M.Flags | M.Commands.Flags, M.Layers.Count > 0 ? M.Layers[0].Texnames[0] : "-", string.Join( " ", p.Select( q => string.Format( IC, "{0:0.##},{1:0.##},{2:0.##}", q.X, q.Y, q.Z ) ) ) ) ); } return 0; }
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
				// each cut triangle's material colour (*tint, white without one): pasm's bounce is the hottest texel's light times it
				using( BinaryWriter W = new BinaryWriter( File.Create( a[5] + ".tint" ) ) ) { int nTinted = 0; foreach( var t in T ) { Vec3 c = Cut.Segments[t.Seg].Materials[t.Mtl].Commands.Tint; if( c.X != 1 || c.Y != 1 || c.Z != 1 ) nTinted++; W.Write( c.X ); W.Write( c.Y ); W.Write( c.Z ); } Console.WriteLine( "{0} of {1} triangles have a tint", nTinted, nCut ); }
				float[] Nrm = new float[nCut * 9]; int[] Mask = new int[nCut]; int[] Blk = new int[nCut]; StreamWriter Tx = Environment.GetEnvironmentVariable( "LMTEX" ) == null ? null : new StreamWriter( Environment.GetEnvironmentVariable( "LMTEX" ) );
				int nMiss = 0, nZero = 0;
				for( int i = 0; i < nCut; i++ ) {
					LightPack.Tri t = T[i]; ApeSegment sg = Cut.Segments[t.Seg]; ApeMaterial m = sg.Materials[t.Mtl];
					for( int c = 0; c < 3; c++ ) { Vec3 n = sg.Verts[(int)sg.Indices[(int)m.FirstIndex + t.Index * 3 + c]].Norm; Nrm[i * 9 + c * 3] = n.X; Nrm[i * 9 + c * 3 + 1] = n.Y; Nrm[i * 9 + c * 3 + 2] = n.Z; }
					Blk[i] = LightBlock.NoBlockFlags( m.Flags | m.Commands.Flags ) ? 0 : 1; Mask[i] = -1; if( Tx != null ) Tx.WriteLine( "{0} {1} {2} {3} {4} {5:x} sh{6} {7}", i, t.Vol, t.Mtl, t.Index, t.Back ? "back" : "front", m.Flags | m.Commands.Flags, m.Commands.ShaderNum, m.Layers.Count > 0 ? m.Layers[0].Texnames[0] : "-" );
					if( t.N[0] == 0 && t.N[1] == 0 && t.N[2] == 0 ) nZero++;
					List<int> L; if( Of.TryGetValue( Key( t.P, 0 ), out L ) ) Mask[i] = S.Bvh.MaskOf[L[0]]; else { nMiss++; if( nMiss < 20 ) Console.WriteLine( "no compiled triangle: vol {0} mat {1} {2} flags {3:x} shader {4} {5}", t.Vol, t.Mtl, m.Layers[0].Texnames[0], m.Flags | m.Commands.Flags, m.Commands.ShaderNum, Key( t.P, 0 ) ); }
				}
				if( Tx != null ) Tx.Close();
				int nObjTris = 0, nInst = 0, nBad = 0;
				// the placed objects as pasm takes them (LightMapGen.cpp InitWithWorldData): from the .ape in its local folder, every material of
				// every segment, every LOD and NO_DRAW ones too; only *nolmblock materials don't cast. Objects by first appearance, then instance.
				var ObjOf = new List<int>(); var ObjBlk = new List<int>(); var ObjThru = new List<float>(); var ObjNrm = new List<float>();
				if( LmScene.LocalFolder == null ) throw new Exception( "set UNPASM_LOCAL to pasm's local folder" );
				var Apes = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase ); foreach( string q in Directory.GetFiles( Path.Combine( LmScene.LocalFolder, "APE" ), "*.ape", SearchOption.AllDirectories ) ) Apes[Path.GetFileNameWithoutExtension( q )] = q;
				var OffObj = new HashSet<int>( Off.Where( g => S.GroupWorld[g].Item1 < 0 ).Select( g => S.GroupWorld[g].Item2 ) );
				var Thru = new Dictionary<string, float>( StringComparer.OrdinalIgnoreCase ); var Masking = new HashSet<int> { 1, 2, 5, 7, 8, 10, 12, 16, 29, 30 };
				Func<string, float> ThruOf = n => { float v; if( Thru.TryGetValue( n, out v ) ) return v; v = 0; string tf = LmScene.PasmMaskFile( LmScene.LocalFolder, n ); if( tf == null ) v = 2; else try { int tw, th; uint[] px = Tga.Read( tf, out tw, out th ); if( px.Length > 0 ) v = (float)(1 - (px[0] >> 24) / 255.0); } catch { } return Thru[n] = v; };
				var ByMesh = new List<Tuple<string, List<int>>>(); for( int k = 0; k < Objects.Count; k++ ) { string n = Objects[k].Item1; if( string.IsNullOrEmpty( n ) || OffObj.Contains( k ) ) continue; var h = ByMesh.FirstOrDefault( q => string.Equals( q.Item1, n, StringComparison.OrdinalIgnoreCase ) ); if( h == null ) ByMesh.Add( h = Tuple.Create( n, new List<int>() ) ); h.Item2.Add( k ); }
				ByMesh.Reverse(); foreach( var h in ByMesh ) h.Item2.Reverse();		// (pasm lists them backwards: an object's own lightmap page is numbered by its place in that list; all 83 of Comm 2's fit)
				using( var W2 = new StreamWriter( a[5] + ".objs" ) ) foreach( var h in ByMesh ) foreach( int k in h.Item2 ) { Mtx43 X = Objects[k].Item2; W2.WriteLine( string.Format( IC, "{0} {1} {2:R},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R},{9:R},{10:R},{11:R},{12:R},{13:R}", 1000 + k, h.Item1.ToLowerInvariant(), X.Pos.X, X.Pos.Y, X.Pos.Z, X.Right.X, X.Right.Y, X.Right.Z, X.Up.X, X.Up.Y, X.Up.Z, X.Front.X, X.Front.Y, X.Front.Z ) ); }
				foreach( var h in ByMesh ) {
					string af; if( !Apes.TryGetValue( h.Item1, out af ) ) { Console.WriteLine( "no .ape for {0}", h.Item1 ); continue; } ApeFile Ape = ApeFile.Read( File.ReadAllBytes( af ) );
					foreach( int k in h.Item2 ) { nInst++; Mtx43 X = Objects[k].Item2;
						foreach( ApeSegment sg in Ape.Segments ) foreach( ApeMaterial m in sg.Materials ) {
							int nBlk = ((m.Flags | m.Commands.Flags) & 0x40) != 0 ? 0 : 1; float fT = 0;
							int nSh = m.Layers.Count > 0 ? (m.Commands.ShaderNum >= 0 ? m.Commands.ShaderNum : m.Layers[0].Commands.ShaderNum) : -1;
							if( m.Layers.Count > 0 && Masking.Contains( nSh ) ) { string z = m.Layers[0].Texnames[ApeLayer.TEXTURE_ALPHA_MASK]; if( string.IsNullOrEmpty( z ) ) z = m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE]; if( !string.IsNullOrEmpty( z ) ) fT = ThruOf( z ); }
							for( int nSide = 0; nSide < (m.Layers.Count > 0 && m.Layers[0].TwoSided != 0 ? 2 : 1); nSide++ ) for( long t = m.FirstIndex; t + 2 < (long)m.FirstIndex + m.NumIndices; t += 3 ) {
								Vec3[] v = new Vec3[3]; for( int c = 0; c < 3; c++ ) v[c] = sg.Verts[(int)sg.Indices[(int)t + (nSide == 1 && c < 2 ? 1 - c : c)]].Pos;
								bool bBad = false; for( int c = 0; c < 3; c++ ) { float dx = v[c].X - v[(c + 1) % 3].X, dy = v[c].Y - v[(c + 1) % 3].Y, dz = v[c].Z - v[(c + 1) % 3].Z; if( dx * dx + dy * dy + dz * dz < 0.00000001f ) bBad = true; } if( bBad ) { nBad++; continue; }
								float[] p = new float[9]; for( int c = 0; c < 3; c++ ) { p[c * 3] = (float)((double)X.Right.X * v[c].X + (double)X.Up.X * v[c].Y + (double)X.Front.X * v[c].Z + X.Pos.X); p[c * 3 + 1] = (float)((double)X.Right.Y * v[c].X + (double)X.Up.Y * v[c].Y + (double)X.Front.Y * v[c].Z + X.Pos.Y); p[c * 3 + 2] = (float)((double)X.Right.Z * v[c].X + (double)X.Up.Z * v[c].Y + (double)X.Front.Z * v[c].Z + X.Pos.Z); }
								double ax = p[3] - p[0], ay = p[4] - p[1], az = p[5] - p[2], bx = p[6] - p[0], by = p[7] - p[1], bz = p[8] - p[2]; double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, nl = Math.Sqrt( nx * nx + ny * ny + nz * nz ); if( nl > 0 ) { nx /= nl; ny /= nl; nz /= nl; }
								T.Add( new LightPack.Tri { Vol = 1000 + k, Unlit = true, P = p, N = new[] { (float)nx, (float)ny, (float)nz } } ); double fS = Math.Sqrt( (double)X.Right.X * X.Right.X + (double)X.Right.Y * X.Right.Y + (double)X.Right.Z * X.Right.Z ); if( fS == 0 ) fS = 1; for( int c = 0; c < 3; c++ ) { Vec3 n = sg.Verts[(int)sg.Indices[(int)t + (nSide == 1 && c < 2 ? 1 - c : c)]].Norm; double g = nSide == 1 ? -1 : 1; ObjNrm.Add( (float)(((double)X.Right.X * n.X + (double)X.Up.X * n.Y + (double)X.Front.X * n.Z) / fS * g) ); ObjNrm.Add( (float)(((double)X.Right.Y * n.X + (double)X.Up.Y * n.Y + (double)X.Front.Y * n.Z) / fS * g) ); ObjNrm.Add( (float)(((double)X.Right.Z * n.X + (double)X.Up.Z * n.Y + (double)X.Front.Z * n.Z) / fS * g) ); } ObjOf.Add( k ); ObjBlk.Add( nBlk ); ObjThru.Add( fT ); nObjTris++;
							}
						} }
				}
				Console.WriteLine( "{0} object instances, {1} triangles, {2} zero-area ones left out; pasm's own count would be {3}; masks {4}", nInst, nObjTris, nBad, nCut + nObjTris + nBad, string.Join( " ", Thru.Where( q => q.Value > 0 ).Select( q => q.Key + ":" + q.Value.ToString( "0.###", IC ) ) ) );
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
						if( i < nCut ) for( int k = 0; k < 9; k++ ) W.Write( Nrm[i * 9 + k] ); else for( int k = 0; k < 9; k++ ) W.Write( ObjNrm[(i - nCut) * 9 + k] );
						foreach( int e in E[i] ) W.Write( e );
						W.Write( t.Vol ); W.Write( ChartOf[i] );
						W.Write( i < nCut ? Blk[i] : ObjBlk[i - nCut] );
						W.Write( i >= nCut ? ObjThru[i - nCut] : Mask[i] < 0 ? 0f : LmScene.LocalFolder != null && LmScene.PasmMaskFile( LmScene.LocalFolder, S.Bvh.Masks[Mask[i]].Name ) == null ? 2f : (float)S.Bvh.MaskThrough[Mask[i]] );		// (2: pasm finds no file for the mask, bake.h Ray)
						W.Write( t.Unlit ? 1 : 0 );
					}
				}
				Console.WriteLine( "{0} cut triangles ({1} zero-area, {2} not in the compiled world, which has {3}), {4} object triangles; {5} groups off: {6}; masks {7}", nCut, nZero, nMiss, nWorld, nObjTris, Off.Count, string.Join( ", ", Off.Select( g => S.GroupNames[g] ) ), string.Join( " ", S.Bvh.Masks.Select( ( m, k ) => m.Name + ":" + S.Bvh.MaskThrough[k].ToString( "0.###", IC ) + (S.Bvh.MaskLocal[k] ? "L" : "M") ) ) );
			}
			return 0;
		}
	}
}
