//////////////////////////////////////////////////////////////////////////////////////
// LightPack.cs - where pasm will put each triangle of a world in its lightmaps, worked out
//   from the built .wld before baking: lmpack.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// pasm lightmaps a world one vis volume at a time. Its steps, as the bakes show them:
//
//  - The triangles: segment volNN is volume NN; in each, the materials whose base layer
//    names a lightmap (the u1 slot), in material order, and in each its triangles in
//    index order. A two-sided material's triangles are followed by a back for each, in the
//    same order, with corners (v1, v0, v2) and the normal turned over. The volumes come one
//    after another, lowest number first.
//  - Each triangle's normal in floats: (v1 - v0) x (v2 - v0) scaled by 1 / sqrt of its
//    squared length.
//  - Neighbours, over the whole world in that order: triangle i looks at every later
//    triangle j with two corners within 0.01 of two of its own; the edge is named by which
//    two corners (0-1, 1-2 or 2-0) on each side, both remember the other on that edge, and
//    i stops looking once three edges have been found for it (later ones overwrite). Before
//    the corners, EdgeMatch drops a pair whose centres (the middle of each one's box) are
//    further apart on any axis than their two radii, a radius fmath_Sqrt's (rcpss of
//    rsqrtss, about 12 bits): two slivers meeting end to end can fail it (we06 vol 1).
//  - Charts: in order, each triangle no chart has taken starts one and takes every
//    neighbour (and theirs) in the same volume whose normal is within 0.9 (dot product) of
//    the first triangle's and leans to the same axis (largest |n|; ties to x, then y).
//  - Each chart's box: its corners' least and greatest x, y and z rounded to 0.001 (as pasm
//    rounds them, in floats), taken out to whole lumels, plus 5 lumels; projected along the
//    first triangle's axis. At least 6 by 6.
//  - Packing: the boxes in chart order into a page that starts 16 by 16; each goes to the
//    left-most place where it sits lowest (a skyline). When one doesn't fit the page doubles
//    (the narrower side first, height when it's wider) up to 1024 by 1024; past that the
//    lumel size doubles and the volume starts again.
//  - A corner's lightmap position, in texels: (its coordinate - the box's least) / lumel
//    + the box's place + 0.5.
//
// The lumel: pasm's 0.1 * ceil( 2A / (MB * 2^20) / 0.1 ) (LightMapSettings), A over these
// triangles, the backs too, MB the .aid's light_map_mbs.
//
// Checked against cloud pasm bakes of we01, we05, we07, we08, we11 and we15 (12/16/26):
// every lightmapped triangle, 8470, 6691, 12025, 7856, 5645 and 5809, at the bake's texels,
// from the .wld alone. The order of a data file's "#! order" lines is the triangle order here, so a
// candidate order can be tried against retail's lightmaps in a second instead of a bake.
//
// lmpack <built .wld> [-ss <lumel size>] [-vol n,...] [-check <mst> <world>] [-out <csv>]
//   -ss: the volumes' lumel size before any doubling (else from the .aid beside the .wld).
//   -check: a master's lightmaps of that world (retail's, or a bake's) against the layout:
//   per volume, the master's page for those triangles, its size, and how many triangles sit
//   at the same texels (each corner within 0.6).
//   -out: a line a triangle: volume, segment, material, triangle, back, chart, the corners'
//   texels, and with -check the master's texels for the same corners.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/16/26 Claude      Created, from the cloud light fitter's packing simulator.
// 12/16/26 Claude      The lumel as pasm has it in floats (0.1f times the whole number): we07's 0.9 is 0.90000004.
// 12/20/26 Claude      Neighbours: EdgeMatch's bounding-sphere test, with pasm's approximate fmath_Sqrt (we06 vol 1).
// 12/25/26 Claude      Apart: Neighbours' sphere test for two triangles.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class LightPack {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;
		const int PAGE_MAX = 1024;

		public class Tri {
			public int Vol, Seg, Mtl, Index;
			public bool Back, Unlit;				// (Unlit: in pasm's lighting without a lightmap: it takes neighbours' edges, no chart)
			public float[] P = new float[9];		// corners x, y, z
			public float[] N = new float[3];		// pasm's unit normal
		}

		public class Chart {
			public List<int> Tris = new List<int>();
			public int W, H, U, V;					// box in lumels (after the 6 minimum) and its place
			public float SU = 1, SV = 1;			// what pasm squeezes or stretches it by: a box wider than the page, or under 6 (LightingSolution.cpp 2480)
			public int AxU, AxV;					// world axes along the page's u and v
			public float[] Min = new float[3];
		}

		public class Volume {
			public int Vol, PageW, PageH, Doublings;
			public double Lumel;
			public List<Chart> Charts = new List<Chart>();
		}

		public static bool s_bLitOnly = false;		// (-litonly: the lightmapped triangles alone, in the source's order, as before 12/23)
		// The world's statically lit triangles in pasm's order...
		public static List<Tri> Triangles( ApeFile f ) {
			List<Tri> Out = new List<Tri>();
			var Segs = f.Segments.Select( ( s, k ) => new { s, k, n = _VolNumber( s.Name ) } ).Where( x => x.n >= 0 ).OrderBy( x => x.n ).ThenBy( x => x.k );
			var Kong = s_bLitOnly ? null : KindOrder.KongOrder( f );
			foreach( var x in Segs ) {
				ApeSegment Seg = x.s;
				foreach( ApeMaterial Mtl in Kong == null ? Seg.Materials : Kong[Seg] ) {
					int m = Seg.Materials.IndexOf( Mtl );
					// (LMG_StaticallyLightMaterial and AddVolumeKongMesh: vertex-lit materials and those that take no lightmap are in the
					// triangle list too, in the volume's material order, and linked)...
					uint nFlags = Mtl.Flags | Mtl.Commands.Flags;
					bool bUnlit = false;
					if( Kong == null ) { if( Mtl.Layers.Count == 0 || string.IsNullOrEmpty( Mtl.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] ) ) continue; }
					else {
						if( ((nFlags & 0x20) != 0 && (nFlags & 0x80) == 0) || (nFlags & 1) != 0 || Mtl.Commands.ShaderNum == 18 || Mtl.Commands.ShaderNum == 31 ) continue;
						bUnlit = (nFlags & 0x84) != 0;
					}
					List<Tri> Fronts = new List<Tri>();
					for( uint i = 0; i + 2 < Mtl.NumIndices; i += 3 ) {
						Tri t = new Tri { Vol = x.n, Seg = x.k, Mtl = m, Index = (int)(i / 3), Unlit = bUnlit };
						for( int c = 0; c < 3; c++ ) {
							Vec3 p = Seg.Verts[(int)Seg.Indices[(int)(Mtl.FirstIndex + i + c)]].Pos;
							t.P[3 * c] = p.X; t.P[3 * c + 1] = p.Y; t.P[3 * c + 2] = p.Z;
						}
						t.N = _Normal( t.P );
						Fronts.Add( t );
					}
					Out.AddRange( Fronts );
					if( Mtl.Layers[0].TwoSided == 0 ) continue;
					foreach( Tri a in Fronts ) {
						Tri b = new Tri { Vol = a.Vol, Seg = a.Seg, Mtl = a.Mtl, Index = a.Index, Back = true, Unlit = bUnlit };
						int[] Order = { 1, 0, 2 };
						for( int c = 0; c < 3; c++ ) for( int k = 0; k < 3; k++ ) b.P[3 * c + k] = a.P[3 * Order[c] + k];
						b.N = _Normal( b.P );
						Out.Add( b );
					}
				}
			}
			return Out;
		}

		static int _VolNumber( string s ) {
			int n;
			if( s == null || s.Length < 4 || !s.StartsWith( "vol", StringComparison.OrdinalIgnoreCase ) || !int.TryParse( s.Substring( 3 ), NumberStyles.None, IC, out n ) ) return -1;
			return n;
		}

		// (edges in floats; the cross product's terms in more precision, each kept as a float, as pasm's x87 code leaves them)...
		static float[] _Normal( float[] p ) {
			float e0x = p[3] - p[0], e0y = p[4] - p[1], e0z = p[5] - p[2];
			float e1x = p[6] - p[0], e1y = p[7] - p[1], e1z = p[8] - p[2];
			float cx = (float)((double)e0y * e1z - (double)e0z * e1y);
			float cy = (float)((double)e0z * e1x - (double)e0x * e1z);
			float cz = (float)((double)e0x * e1y - (double)e0y * e1x);
			float m2 = (float)((double)cx * cx + (double)cy * cy + (double)cz * cz);
			if( m2 == 0 ) return new[] { cx, cy, cz };
			float s = (float)(1.0 / Math.Sqrt( m2 ));
			return new[] { (float)((double)cx * s), (float)((double)cy * s), (float)((double)cz * s) };
		}

		// The axis a normal leans to most; ties to x, then y...
		public static int _Axis( float[] n ) {
			float ax = Math.Abs( n[0] ), ay = Math.Abs( n[1] ), az = Math.Abs( n[2] );
			return ax >= ay && ax >= az ? 0 : (ay >= ax && ay >= az ? 1 : 2);
		}

		// (EdgeMatch's sphere test for two triangles, as in Neighbours)
		public static bool Apart( Tri a, Tri b ) {
			float[] ca, cb; float fD = _Ball( a, out ca ) + _Ball( b, out cb ); for( int k = 0; k < 3; k++ ) if( Math.Abs( ca[k] - cb[k] ) > fD ) return true; return false;
		}
		static float _Ball( Tri t, out float[] Cen ) {
			Cen = new float[3]; float[] o = new float[3];
			for( int k = 0; k < 3; k++ ) { float lo = Math.Min( t.P[k], Math.Min( t.P[3 + k], t.P[6 + k] ) ), hi = Math.Max( t.P[k], Math.Max( t.P[3 + k], t.P[6 + k] ) ); Cen[k] = (float)(((double)lo + hi) * 0.5); o[k] = hi - Cen[k]; }
			return IntelSse.Rcp( IntelSse.Rsqrt( (float)((double)o[0] * o[0] + (double)o[1] * o[1] + (double)o[2] * o[2]) ) );
		}

		// Each triangle's neighbour on each of its three edges (-1: none)...
		public static int[][] Neighbours( List<Tri> T ) {
			const double EPS = 0.01;
			Func<float, long> Cell = x => (long)Math.Floor( x / EPS );
			var Grid = new Dictionary<Tuple<long, long, long>, List<int>>();
			for( int i = 0; i < T.Count; i++ ) for( int c = 0; c < 3; c++ ) {
				var k = Tuple.Create( Cell( T[i].P[3 * c] ), Cell( T[i].P[3 * c + 1] ), Cell( T[i].P[3 * c + 2] ) );
				List<int> L;
				if( !Grid.TryGetValue( k, out L ) ) Grid[k] = L = new List<int>();
				if( L.Count == 0 || L[L.Count - 1] != i ) L.Add( i );
			}
			Func<Tri, int, Tri, int, bool> Same = ( a, ca, b, cb ) =>
				Math.Abs( (double)a.P[3 * ca] - b.P[3 * cb] ) < EPS && Math.Abs( (double)a.P[3 * ca + 1] - b.P[3 * cb + 1] ) < EPS && Math.Abs( (double)a.P[3 * ca + 2] - b.P[3 * cb + 2] ) < EPS;
			Func<int, int, int> EdgeOf = ( c0, c1 ) => (c0 == 0 && c1 == 1) || (c0 == 1 && c1 == 0) ? 0 : (c0 + c1 == 3 ? 1 : 2);
			int[][] E = T.Select( t => new[] { -1, -1, -1 } ).ToArray();
			int[] nFound = new int[T.Count];
			// (EdgeMatch's sphere test: AssignLightsToTri's centre, (min + max) * 0.5 of the corners, and radius,
			// CFVec3::Mag() of max - centre with fmath_Sqrt = rcpss( rsqrtss ), as IntelSse has them)...
			float[] Cen = new float[T.Count * 3], Rad = new float[T.Count];
			for( int i = 0; i < T.Count; i++ ) {
				float[] o = new float[3];
				for( int k = 0; k < 3; k++ ) {
					float lo = Math.Min( T[i].P[k], Math.Min( T[i].P[3 + k], T[i].P[6 + k] ) ), hi = Math.Max( T[i].P[k], Math.Max( T[i].P[3 + k], T[i].P[6 + k] ) );
					Cen[3 * i + k] = (float)(((double)lo + hi) * 0.5);
					o[k] = hi - Cen[3 * i + k];
				}
				Rad[i] = IntelSse.Rcp( IntelSse.Rsqrt( (float)((double)o[0] * o[0] + (double)o[1] * o[1] + (double)o[2] * o[2]) ) );
			}
			Func<int, int, bool> Apart = ( a, b ) => {
				float fD = Rad[a] + Rad[b];
				for( int k = 0; k < 3; k++ ) if( Math.Abs( Cen[3 * a + k] - Cen[3 * b + k] ) > fD ) return true;
				return false;
			};
			SortedSet<int> Near = new SortedSet<int>();
			for( int i = 0; i < T.Count; i++ ) {
				if( nFound[i] >= 3 ) continue;
				Near.Clear();
				for( int c = 0; c < 3; c++ ) {
					long x = Cell( T[i].P[3 * c] ), y = Cell( T[i].P[3 * c + 1] ), z = Cell( T[i].P[3 * c + 2] );
					for( long dx = -1; dx <= 1; dx++ ) for( long dy = -1; dy <= 1; dy++ ) for( long dz = -1; dz <= 1; dz++ ) {
						List<int> L;
						if( Grid.TryGetValue( Tuple.Create( x + dx, y + dy, z + dz ), out L ) ) foreach( int j in L ) if( j > i ) Near.Add( j );
					}
				}
				foreach( int j in Near ) {
					if( nFound[i] >= 3 ) break;
					if( Apart( i, j ) ) continue;
					// (the first two of i's corners, in corner order, that match one of j's each)...
					int[] ci = new int[2], cj = new int[2];
					int n = 0;
					for( int a = 0; a < 3 && n < 2; a++ ) {
						for( int b = 0; b < 3; b++ ) {
							if( Same( T[i], a, T[j], b ) ) { ci[n] = a; cj[n] = b; n++; break; }
						}
					}
					if( n != 2 ) continue;
					E[i][EdgeOf( ci[0], ci[1] )] = j; nFound[i]++;
					E[j][EdgeOf( cj[0], cj[1] )] = i; nFound[j]++;
				}
			}
			return E;
		}

		// One volume's charts, boxes and page...
		public static Volume Layout( List<Tri> T, int[][] E, int nVol, double fLumel ) {
			Volume V = new Volume { Vol = nVol, Lumel = fLumel };
			bool[] Taken = new bool[T.Count];
			for( int i = 0; i < T.Count; i++ ) {
				if( T[i].Vol != nVol || Taken[i] || T[i].Unlit ) continue;
				Chart C = new Chart();
				float[] n0 = T[i].N;
				int nAxis = _Axis( n0 );
				Taken[i] = true; C.Tris.Add( i );
				Stack<int> Todo = new Stack<int>();
				Todo.Push( i );
				while( Todo.Count > 0 ) {
					int k = Todo.Pop();
					for( int e = 0; e < 3; e++ ) {
						int j = E[k][e];
						if( j < 0 || Taken[j] || T[j].Unlit || T[j].Vol != nVol ) continue;
						float[] n = T[j].N;
						float fDot = n0[0] * n[0] + n0[1] * n[1] + n0[2] * n[2];
						if( !(fDot > 0.9f) || _Axis( n ) != nAxis ) continue;
						Taken[j] = true; C.Tris.Add( j ); Todo.Push( j );
					}
				}
				V.Charts.Add( C );
			}
			if( V.Charts.Count == 0 ) return V;
			while( true ) {
				_Boxes( T, V.Charts, (float)V.Lumel );
				int W, H;
				if( _Pack( V.Charts, out W, out H ) ) { V.PageW = W; V.PageH = H; return V; }
				V.Lumel *= 2; V.Doublings++;
			}
		}

		// pasm's rounding to 0.001: x + 0.0005 times 1000, cut to a whole number, times 0.001, kept as a float...
		static float _Round( float x ) {
			return (float)((double)(float)(int)(((double)x + (double)0.0005f) * 1000.0) * (double)0.001f);
		}

		public static void _Boxes( List<Tri> T, List<Chart> Charts, float fLumel ) {
			float fInv = 1f / fLumel;
			foreach( Chart C in Charts ) {
				float[] Lo = { float.MaxValue, float.MaxValue, float.MaxValue }, Hi = { float.MinValue, float.MinValue, float.MinValue };
				foreach( int i in C.Tris ) for( int c = 0; c < 3; c++ ) for( int k = 0; k < 3; k++ ) {
					float x = T[i].P[3 * c + k];
					if( x < Lo[k] ) Lo[k] = x;
					if( x > Hi[k] ) Hi[k] = x;
				}
				int[] S = new int[3];
				for( int k = 0; k < 3; k++ ) {
					float lo = (float)(fLumel * Math.Floor( (double)_Round( Lo[k] ) * fInv ));
					float hi = (float)(fLumel * Math.Ceiling( (double)_Round( Hi[k] ) * fInv ));
					C.Min[k] = lo;
					S[k] = (int)(((double)hi - lo) * fInv) + 5;
				}
				int nAxis = _Axis( T[C.Tris[0]].N );
				C.AxU = nAxis == 0 ? 1 : 0;
				C.AxV = nAxis == 2 ? 1 : 2;
				C.W = S[C.AxU]; C.H = S[C.AxV];
			}
		}

		// The skyline packing; false when the volume needs a larger lumel...
		static bool _Pack( List<Chart> Charts, out int W, out int H ) {
			W = H = 16;
			int[] Top = new int[PAGE_MAX];
			while( true ) {
				Array.Clear( Top, 0, Top.Length );
				bool bFit = true;
				foreach( Chart C in Charts ) {
					int w = Math.Min( Math.Max( C.W, 6 ), W ), h = Math.Min( Math.Max( C.H, 6 ), H );
					int nBest = H, nAt = -1;
					for( int x = 0; x + w <= W; x++ ) {
						int nLow = 0;
						bool bOk = true;
						for( int k = 0; k < w; k++ ) {
							if( Top[x + k] >= nBest ) { bOk = false; break; }
							if( Top[x + k] > nLow ) nLow = Top[x + k];
						}
						if( bOk ) { nAt = x; nBest = nLow; }
					}
					if( nAt < 0 || nBest + h > H ) { bFit = false; break; }
					for( int k = 0; k < w; k++ ) Top[nAt + k] = nBest + h;
					C.U = nAt; C.V = nBest;
					C.SU = C.W > W ? (float)W / C.W : C.W < 6 ? 6f / C.W : 1; C.SV = C.H > H ? (float)H / C.H : C.H < 6 ? 6f / C.H : 1;
				}
				if( bFit ) return true;
				if( W >= PAGE_MAX && H >= PAGE_MAX ) return false;
				if( W > H && H < PAGE_MAX ) H <<= 1; else W <<= 1;
			}
		}

		// A triangle's corners on its page, in texels...
		public static double[] Texels( Tri t, Chart C, double fLumel ) {
			double[] r = new double[6];
			for( int c = 0; c < 3; c++ ) {
				r[2 * c] = ((double)t.P[3 * c + C.AxU] - C.Min[C.AxU]) * C.SU / fLumel + C.U + 0.5;
				r[2 * c + 1] = ((double)t.P[3 * c + C.AxV] - C.Min[C.AxV]) * C.SV / fLumel + C.V + 0.5;
			}
			return r;
		}

		// pasm's lumel from the budget: 0.1 * ceil( 2A / (MB * 2^20) / 0.1 ), A the sum of |v1 - v0| * |v2 - v0| over the
		// lightmapped triangles, the generated backs too (LightMapSettings has the formula)...
		// (0.1 times the whole number in floats: 0.9 is then 0.90000004, not the float nearest 0.9, and we07's boxes show it)...
		public static double SampleSize( List<Tri> T, double fMB ) { return (float)(0.1f * (float)Math.Ceiling( Math.Round( 2 * AreaMetric( T ) / (fMB * 1024 * 1024) / 0.1, 6 ) )); }

		public static double AreaMetric( List<Tri> T ) {
			double fArea = 0;
			foreach( Tri t in T ) {
				if( t.Unlit ) continue;
				double ax = t.P[3] - t.P[0], ay = t.P[4] - t.P[1], az = t.P[5] - t.P[2], bx = t.P[6] - t.P[0], by = t.P[7] - t.P[1], bz = t.P[8] - t.P[2];
				fArea += Math.Sqrt( ax * ax + ay * ay + az * az ) * Math.Sqrt( bx * bx + by * by + bz * bz );
			}
			return fArea;
		}

		public static bool _Budget( string sAid, out double fMB ) {
			fMB = 0;
			if( !File.Exists( sAid ) ) return false;
			foreach( string l in File.ReadAllLines( sAid ) ) {
				string s = l.Trim();
				if( s.StartsWith( "light_map_mbs=" ) && double.TryParse( s.Substring( 14 ), NumberStyles.Float, IC, out fMB ) && fMB > 0 ) return true;
			}
			return false;
		}

		// A master's lightmapped triangles by lmcompare's key (LightRefine.Lit), each copy of a repeated one kept...
		static Dictionary<string, List<Tuple<XbTex, double[]>>> _Lit( Mst M, XbWorld w ) {
			var D = new Dictionary<string, List<Tuple<XbTex, double[]>>>();
			var Cache = new Dictionary<string, XbTex>( StringComparer.OrdinalIgnoreCase );
			foreach( XbMesh Mesh in w.Meshes ) foreach( XbMaterial Mtl in Mesh.Materials ) {
				if( Mtl.LightMaps.Count == 0 || Mtl.LightMaps[0].Tex == null ) continue;
				string sTex = Mtl.LightMaps[0].Tex.Name;
				XbTex Tex;
				if( !Cache.TryGetValue( sTex, out Tex ) ) { MstEntry e = M.Find( sTex + ".tga" ); Cache[sTex] = Tex = e == null ? null : XbTex.Decode( M.Read( e ) ); }
				if( Tex == null ) continue;
				foreach( XbCluster Cl in Mtl.Clusters ) {
					XbVB VB = Mesh.VBs[Cl.VB];
					if( VB.LMTCCount == 0 ) continue;
					int nSet = Math.Max( 0, Math.Min( VB.LMTCCount - 1, (int)Mtl.LightMaps[0].STIndex - VB.TCCount ) );
					foreach( int[] t in Mesh.Triangles( Cl ) ) {
						XbMesh.Vertex[] v = t.Select( i => Mesh.GetVertex( Cl.VB, i ) ).ToArray();
						string[] k = v.Select( x => string.Format( IC, "{0:F2},{1:F2},{2:F2}", x.Pos.X, x.Pos.Y, x.Pos.Z ) ).ToArray();
						int[] o = Enumerable.Range( 0, 3 ).OrderBy( j => k[j], StringComparer.Ordinal ).ToArray();
						string sKey = k[o[0]] + "|" + k[o[1]] + "|" + k[o[2]] + LightRefine.Side( o );
						List<Tuple<XbTex, double[]>> L;
						if( !D.TryGetValue( sKey, out L ) ) D[sKey] = L = new List<Tuple<XbTex, double[]>>();
						_LitPos[sKey] = o.SelectMany( j => new double[] { v[j].Pos.X, v[j].Pos.Y, v[j].Pos.Z } ).ToArray();
						L.Add( Tuple.Create( Tex, o.SelectMany( j => new double[] { v[j].LMU[nSet], v[j].LMV[nSet] } ).ToArray() ) );
					}
				}
			}
			return D;
		}

		// (each of those keys' corners, in the key's order: for _Near)
		static Dictionary<string, double[]> _LitPos = new Dictionary<string, double[]>();

		// The master's triangle a triangle without its key is, when its corners are within 0.005 of that one's and it winds the
		// same way: a corner "#! apetris -step" moved a float or two has another second decimal (Trace's needles on the cell plane
		// x -9902.594, 12/23), and the check then counted the triangle as one the master doesn't light.  Among the master's
		// triangles this world has no key for; o as _Key gives it...
		static string _Near( Tri t, HashSet<string> Free, out int[] o ) {
			o = null;
			foreach( string sKey in Free ) {
				double[] m = _LitPos[sKey];
				int[] an = { -1, -1, -1 };
				bool bAll = true;
				for( int j = 0; j < 3 && bAll; j++ ) {
					for( int c = 0; c < 3; c++ ) {
						if( an[0] != c && an[1] != c && Math.Abs( t.P[3 * c] - m[3 * j] ) < 0.005 && Math.Abs( t.P[3 * c + 1] - m[3 * j + 1] ) < 0.005 && Math.Abs( t.P[3 * c + 2] - m[3 * j + 2] ) < 0.005 ) { an[j] = c; break; }
					}
					bAll = an[j] >= 0;
				}
				if( bAll && sKey.EndsWith( LightRefine.Side( an ) ) ) {
					o = an;
					return sKey;
				}
			}
			return null;
		}

		// lmcompare's key for a triangle: its corners to two places, sorted, and which way round...
		static string _Key( Tri t, out int[] o ) {
			string[] k = new string[3];
			for( int c = 0; c < 3; c++ ) k[c] = string.Format( IC, "{0:F2},{1:F2},{2:F2}", t.P[3 * c], t.P[3 * c + 1], t.P[3 * c + 2] );
			o = Enumerable.Range( 0, 3 ).OrderBy( j => k[j], StringComparer.Ordinal ).ToArray();
			return k[o[0]] + "|" + k[o[1]] + "|" + k[o[2]] + LightRefine.Side( o );
		}

		// How many of a volume's triangles the packer puts at retail's texels, for a source in memory (KindOrder.Search)...
		public static Func<int, int> Scorer( ApeFile f, string sAid, Mst M, XbWorld w ) {
			var Lit = _Lit( M, w ); double fMB; if( !_Budget( sAid, out fMB ) ) return null;
			double fLumel = SampleSize( Triangles( f ), fMB );
			return nVol => {
				List<Tri> T = Triangles( f ); Volume V = Layout( T, Neighbours( T ), nVol, fLumel ); int nSame = 0;
				foreach( Chart C in V.Charts ) foreach( int i in C.Tris ) {
					double[] uv = Texels( T[i], C, V.Lumel ); int[] o; List<Tuple<XbTex, double[]>> Ms;
					if( !Lit.TryGetValue( _Key( T[i], out o ), out Ms ) ) continue;
					if( Ms.Any( x => Enumerable.Range( 0, 3 ).All( k => Math.Abs( x.Item2[2 * k] * x.Item1.Width - uv[2 * o[k]] ) < 0.6 && Math.Abs( x.Item2[2 * k + 1] * x.Item1.Height - uv[2 * o[k] + 1] ) < 0.6 ) ) ) nSame++;
				}
				return nSame;
			};
		}

		// (a volume's charts and where the master has each: its box's left and top, null where its triangles are not all moved alike; PackSeq)
		public static int[][] Places( ApeFile f, List<Tri> T, string sAid, Mst M, XbWorld w, int nVol, out Volume V ) {
			var Lit = _Lit( M, w ); double fMB; if( !_Budget( sAid, out fMB ) ) throw new Exception( "no light_map_mbs in " + sAid );
			V = Layout( T, Neighbours( T ), nVol, SampleSize( T, fMB ) ); var Out = new int[V.Charts.Count][];
			for( int c = 0; c < V.Charts.Count; c++ ) {
				Chart C = V.Charts[c]; List<int[]> All = null;
				foreach( int i in C.Tris ) {
					double[] uv = Texels( T[i], C, V.Lumel ); int[] o; List<Tuple<XbTex, double[]>> Ms; var Here = new List<int[]>();
					if( Lit.TryGetValue( _Key( T[i], out o ), out Ms ) ) foreach( var x in Ms ) {
						double du = x.Item2[0] * x.Item1.Width - uv[2 * o[0]], dv = x.Item2[1] * x.Item1.Height - uv[2 * o[0] + 1];
						if( Enumerable.Range( 0, 3 ).All( k => Math.Abs( x.Item2[2 * k] * x.Item1.Width - uv[2 * o[k]] - Math.Round( du ) ) < 0.2 && Math.Abs( x.Item2[2 * k + 1] * x.Item1.Height - uv[2 * o[k] + 1] - Math.Round( dv ) ) < 0.2 ) ) Here.Add( new[] { C.U + (int)Math.Round( du ), C.V + (int)Math.Round( dv ) } );
					}
					All = All == null ? Here : All.Where( a => Here.Any( b => b[0] == a[0] && b[1] == a[1] ) ).ToList();
				}
				if( All != null && All.Count > 0 ) Out[c] = All[0];
			}
			return Out;
		}

		public static int Run( string[] asArgs ) {
			if( asArgs.Length < 2 ) {
				Console.Error.WriteLine( "usage: lmtools lmpack <built .wld> [-ss <lumel size>] [-vol n,...] [-check <mst> <world>] [-out <csv>]" );
				return 1;
			}
			Func<string, int> Opt = s => Array.IndexOf( asArgs, s );
			HashSet<int> Only = Opt( "-vol" ) > 0 ? new HashSet<int>( asArgs[Opt( "-vol" ) + 1].Split( ',' ).Select( s => int.Parse( s, IC ) ) ) : null;
			s_bLitOnly = Opt( "-litonly" ) > 0;
			List<Tri> T = Triangles( ApeFile.Read( File.ReadAllBytes( asArgs[1] ) ) );
			double fLumel;
			if( Opt( "-ss" ) > 0 ) {
				fLumel = double.Parse( asArgs[Opt( "-ss" ) + 1], IC );
			} else {
				double fMB;
				string sAid = Path.ChangeExtension( asArgs[1], ".aid" );
				if( !_Budget( sAid, out fMB ) ) { Console.Error.WriteLine( "lmpack: no light_map_mbs in {0}; give -ss", sAid ); return 1; }
				fLumel = SampleSize( T, fMB );
				Console.WriteLine( string.Format( IC, "lumel {0:0.###} from light_map_mbs={1:0.###} in {2} and the lit area metric {3:0.#}", fLumel, fMB, Path.GetFileName( sAid ), AreaMetric( T ) ) );
			}
			int[][] E = Neighbours( T );
			Dictionary<string, List<Tuple<XbTex, double[]>>> Lit = null;
			if( Opt( "-check" ) > 0 ) {
				using( Mst M = new Mst( asArgs[Opt( "-check" ) + 1] ) ) {
					MstEntry e = M.Find( asArgs[Opt( "-check" ) + 2] + ".wld" );
					if( e == null ) { Console.Error.WriteLine( "lmpack: no {0}.wld in {1}", asArgs[Opt( "-check" ) + 2], asArgs[Opt( "-check" ) + 1] ); return 1; }
					Lit = _Lit( M, XbWorld.Read( M, e ) );
				}
			}
			StreamWriter Out = Opt( "-out" ) > 0 ? new StreamWriter( asArgs[Opt( "-out" ) + 1] ) : null;
			if( Out != null ) Out.WriteLine( "vol,segment,material,triangle,back,chart,u0,v0,u1,v1,u2,v2,mu0,mv0,mu1,mv1,mu2,mv2" );
			int nAll = 0, nAllSame = 0, nNear = 0;
			// (the master's triangles no triangle here has the key of, for the triangles here without a key of the master's: _Near)
			HashSet<string> Ours = Lit == null ? null : new HashSet<string>( T.Where( t => !t.Unlit ).Select( t => { int[] o; return _Key( t, out o ); } ) );
			HashSet<string> Near = new HashSet<string>();
			HashSet<string> Free = Lit == null ? null : new HashSet<string>( Lit.Keys.Where( k => !Ours.Contains( k ) ) );
			foreach( int nVol in T.Select( t => t.Vol ).Distinct().OrderBy( v => v ) ) {
				if( Only != null && !Only.Contains( nVol ) ) continue;
				Volume V = Layout( T, E, nVol, fLumel );
				int nTris = V.Charts.Sum( c => c.Tris.Count );
				string sLine = string.Format( IC, "vol {0:00}: {1} triangles, {2} charts, page {3}x{4}, lumel {5:0.###}{6}", nVol, nTris, V.Charts.Count, V.PageW, V.PageH, V.Lumel,
					V.Doublings > 0 ? string.Format( IC, " (doubled {0}x from {1:0.###})", V.Doublings, fLumel ) : "" );
				var Pages = new Dictionary<string, int>();
				int nFound = 0, nSame = 0;
				for( int c = 0; c < V.Charts.Count; c++ ) foreach( int i in V.Charts[c].Tris ) {
					double[] uv = Texels( T[i], V.Charts[c], V.Lumel );
					double[] mt = null;
					int[] o = null;
					List<Tuple<XbTex, double[]>> Ms;
					string sKey = Lit == null ? null : _Key( T[i], out o );
					if( Lit != null && !Lit.ContainsKey( sKey ) && Free.Count > 0 ) {
						int[] oNear;
						string sNear = _Near( T[i], Free, out oNear );
						if( sNear != null ) { sKey = sNear; o = oNear; Free.Remove( sNear ); Near.Add( sNear ); nNear++; }
					}
					if( Lit != null && Lit.TryGetValue( sKey, out Ms ) ) {
						nFound++;
						// (a world can hold the same triangle twice: the master's copy that sits nearest)...
						double fBest = double.MaxValue;
						Tuple<XbTex, double[]> m = null;
						foreach( var x in Ms ) {
							double[] t = new double[6];
							for( int k = 0; k < 3; k++ ) { t[2 * o[k]] = x.Item2[2 * k] * x.Item1.Width; t[2 * o[k] + 1] = x.Item2[2 * k + 1] * x.Item1.Height; }
							double d = Enumerable.Range( 0, 6 ).Max( k => Math.Abs( t[k] - uv[k] ) );
							if( d < fBest ) { fBest = d; mt = t; m = x; }
						}
						string sPage = string.Format( IC, "{0} {1}x{2}", m.Item1.Name, m.Item1.Width, m.Item1.Height );
						int nCount; Pages.TryGetValue( sPage, out nCount ); Pages[sPage] = nCount + 1;
						if( fBest < 0.6 ) nSame++;
					}
					if( Out != null ) Out.WriteLine( string.Format( IC, "{0},{1},{2},{3},{4},{5},{6},{7}", nVol, T[i].Seg, T[i].Mtl, T[i].Index, T[i].Back ? 1 : 0, c,
						string.Join( ",", uv.Select( x => x.ToString( "0.###", IC ) ) ), mt == null ? ",,,,," : string.Join( ",", mt.Select( x => x.ToString( "0.###", IC ) ) ) ) );
				}
				if( Lit != null ) {
					string sPage = Pages.Count == 0 ? "none" : Pages.OrderByDescending( p => p.Value ).First().Key;
					sLine += string.Format( IC, "; master: {0} found, page {1}, {2} at the same texels", nFound, sPage, nSame );
					nAll += nTris; nAllSame += nSame;
				}
				Console.WriteLine( sLine );
			}
			if( Lit != null ) {
				Console.WriteLine( "all volumes: {0} of {1} triangles at the master's texels", nAllSame, nAll );
				// (lightmapped triangles of the master's that this world doesn't light: they count towards its lumel, and take room)...
				if( nNear > 0 ) Console.WriteLine( "{0} triangles found by corners within 0.005 of the master's (no key of theirs: stepped corners)", nNear );
				var Extra = Lit.Where( p => !Ours.Contains( p.Key ) && !Near.Contains( p.Key ) ).ToList();
				if( Extra.Count > 0 ) {
					Console.WriteLine( "the master lights {0} triangles this world doesn't, on pages {1}", Extra.Count,
						string.Join( ", ", Extra.GroupBy( p => p.Value[0].Item1.Name ).OrderBy( g => g.Key ).Select( g => g.Key + " " + g.Count() ) ) );
				}
			}
			if( Out != null ) Out.Close();
			return 0;
		}
	}
}
