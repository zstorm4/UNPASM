//////////////////////////////////////////////////////////////////////////////////////
// GeoMatch.cs - world geometry one world shares with others, and whether their lightmaps agree there.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Some campaign levels share geometry with the multiplayer worlds (a room or a whole area copied in
// Max, moved and perhaps turned). Where retail lit both copies the same way, the campaign level's
// real lights (its source .wld) are the multiplayer world's lost ones, moved by the same transform.
//
// For a world A and each other world B of the master file:
//   1. Every volume triangle gets a signature: its three edge lengths, sorted (0.05 units).
//   2. Triangles of a rare shape (few of that signature in either world, clearly scalene) are
//      paired, and each pair's rigid transform A -> B (rotation + translation, from the corners in
//      edge-length order and the winding) votes.
//   3. The transforms with most votes are checked on every triangle of A: moved, is there a triangle
//      of B on its three corners (within -tol) facing the same way?
//   4. On the triangles found, both worlds' retail lightmaps are read at the same four points
//      (as lmcompare does) and compared.
// Printed per transform: triangles and area shared (and their share of A), the transform (A -> B),
// the shared region's box in A, and the lightmaps' RMS difference and means there.
//
// geomatch <mst> <world> [<other world> ...] [-min n] [-tol f] [-anymtl] [-top n]
//   [-lights <B's source .wld> <out lights file> [-margin f]]
//   -min n      transforms sharing fewer triangles than this are not printed (default 40)
//   -anymtl     pair triangles whatever their base texture (default: the same texture name)
//   -lights     with one other world: its source's baked lights (flags 0x20) inside the best
//               transform's shared region (grown by -margin, default 40), moved into A, as a lights file
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/15/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class GeoMatch {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;
		const double SIG_STEP = 0.05;

		class Tri {
			public double[] P = new double[9];		// corners, in the mesh's winding
			public double[] N = new double[3];		// unit normal from the winding
			public double[] C = new double[3];		// centroid
			public string Mtl, LmName;
			public double[] LmUV;					// lightmap UVs by corner (null: not lightmapped)
			public double Area;
			public int[] Ord = new int[3];			// corners by the length of the edge opposite, shortest first
			public int[] Q = new int[3];			// those lengths in SIG_STEPs
			public bool Rare;						// clearly scalene and big enough to give a transform
		}

		class World {
			public string Name;
			public List<Tri> Tris = new List<Tri>();
			public Dictionary<long, List<int>> BySig = new Dictionary<long, List<int>>();
			public Dictionary<long, List<int>> ByCell = new Dictionary<long, List<int>>();	// centroid grid
			public double Area;
			public int Lit;
		}

		class Xf {
			public double[] R = new double[9], T = new double[3];
			public int Votes;
			public double[] Apply( double[] p, int o ) {
				return new[] {
					R[0] * p[o] + R[1] * p[o + 1] + R[2] * p[o + 2] + T[0],
					R[3] * p[o] + R[4] * p[o + 1] + R[5] * p[o + 2] + T[1],
					R[6] * p[o] + R[7] * p[o + 1] + R[8] * p[o + 2] + T[2] };
			}
			public double[] Turn( double[] v ) {
				return new[] { R[0] * v[0] + R[1] * v[1] + R[2] * v[2], R[3] * v[0] + R[4] * v[1] + R[5] * v[2], R[6] * v[0] + R[7] * v[1] + R[8] * v[2] };
			}
			// (B -> A: the transposed rotation)
			public double[] Back( double x, double y, double z ) {
				double dx = x - T[0], dy = y - T[1], dz = z - T[2];
				return new[] { R[0] * dx + R[3] * dy + R[6] * dz, R[1] * dx + R[4] * dy + R[7] * dz, R[2] * dx + R[5] * dy + R[8] * dz };
			}
			public double[] TurnBack( double x, double y, double z ) {
				return new[] { R[0] * x + R[3] * y + R[6] * z, R[1] * x + R[4] * y + R[7] * z, R[2] * x + R[5] * y + R[8] * z };
			}
			public string Describe() {
				string sRot;
				if( Math.Abs( R[4] - 1 ) < 1e-3 ) {
					double fYaw = Math.Atan2( R[2], R[0] ) * 180 / Math.PI;
					sRot = Math.Abs( fYaw ) < 0.01 ? "no turn" : string.Format( IC, "turned {0:0.##} deg about Y", fYaw );
				} else {
					sRot = string.Format( IC, "rotation [{0:0.###} {1:0.###} {2:0.###} | {3:0.###} {4:0.###} {5:0.###} | {6:0.###} {7:0.###} {8:0.###}]", R[0], R[1], R[2], R[3], R[4], R[5], R[6], R[7], R[8] );
				}
				return string.Format( IC, "{0}, moved ({1:0.##}, {2:0.##}, {3:0.##})", sRot, T[0], T[1], T[2] );
			}
		}

		static long _Sig( int a, int b, int c ) { return ((long)a << 42) | ((long)b << 21) | (long)c; }
		static long _Cell( double x, double y, double z, double fCell ) {
			long ix = (long)Math.Floor( x / fCell ) + 0x80000, iy = (long)Math.Floor( y / fCell ) + 0x80000, iz = (long)Math.Floor( z / fCell ) + 0x80000;
			return (ix << 42) | (iy << 21) | iz;
		}

		static World _Load( Mst M, MstEntry e, double fCell ) {
			World W = new World();
			W.Name = e.Base;
			XbWorld w = XbWorld.Read( M.Read( e ) );
			foreach( XbMesh Mesh in w.Meshes ) {
				foreach( XbMaterial Mtl in Mesh.Materials ) {
					if( (Mtl.LODMask & 1) == 0 && Mtl.LODMask != 0 ) continue;
					string sMtl = Mtl.Layers[0] != null ? Mtl.Layers[0].Name : "-";
					string sLm = Mtl.LightMaps.Count > 0 && Mtl.LightMaps[0].Tex != null ? Mtl.LightMaps[0].Tex.Name : null;
					foreach( XbCluster Cl in Mtl.Clusters ) {
						if( Cl.LOD != 0 ) continue;
						XbVB VB = Mesh.VBs[Cl.VB];
						bool bLit = sLm != null && VB.LMTCCount > 0;
						int nSet = bLit ? Math.Max( 0, Math.Min( VB.LMTCCount - 1, (int)Mtl.LightMaps[0].STIndex - VB.TCCount ) ) : 0;
						foreach( int[] t in Mesh.Triangles( Cl ) ) {
							XbMesh.Vertex[] v = t.Select( i => Mesh.GetVertex( Cl.VB, i ) ).ToArray();
							Tri T = new Tri();
							for( int k = 0; k < 3; k++ ) { T.P[k * 3] = v[k].Pos.X; T.P[k * 3 + 1] = v[k].Pos.Y; T.P[k * 3 + 2] = v[k].Pos.Z; }
							double ax = T.P[3] - T.P[0], ay = T.P[4] - T.P[1], az = T.P[5] - T.P[2], bx = T.P[6] - T.P[0], by = T.P[7] - T.P[1], bz = T.P[8] - T.P[2];
							double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, nl = Math.Sqrt( nx * nx + ny * ny + nz * nz );
							if( nl < 1e-6 ) continue;
							T.N[0] = nx / nl; T.N[1] = ny / nl; T.N[2] = nz / nl;
							T.Area = nl / 2;
							for( int k = 0; k < 3; k++ ) T.C[k] = (T.P[k] + T.P[3 + k] + T.P[6 + k]) / 3;
							double[] fE = new double[3];
							for( int k = 0; k < 3; k++ ) {
								int i = ((k + 1) % 3) * 3, j = ((k + 2) % 3) * 3;
								fE[k] = Math.Sqrt( (T.P[i] - T.P[j]) * (T.P[i] - T.P[j]) + (T.P[i + 1] - T.P[j + 1]) * (T.P[i + 1] - T.P[j + 1]) + (T.P[i + 2] - T.P[j + 2]) * (T.P[i + 2] - T.P[j + 2]) );
							}
							T.Ord = Enumerable.Range( 0, 3 ).OrderBy( k => fE[k] ).ToArray();
							for( int k = 0; k < 3; k++ ) T.Q[k] = (int)Math.Round( fE[T.Ord[k]] / SIG_STEP );
							T.Rare = fE[T.Ord[0]] > 0.5 && fE[T.Ord[1]] - fE[T.Ord[0]] > 0.15 && fE[T.Ord[2]] - fE[T.Ord[1]] > 0.15 && T.Area > 0.5;
							T.Mtl = sMtl;
							if( bLit ) {
								T.LmName = sLm;
								T.LmUV = new double[] { v[0].LMU[nSet], v[0].LMV[nSet], v[1].LMU[nSet], v[1].LMV[nSet], v[2].LMU[nSet], v[2].LMV[nSet] };
								W.Lit++;
							}
							int n = W.Tris.Count;
							W.Tris.Add( T );
							W.Area += T.Area;
							long nSig = _Sig( T.Q[0], T.Q[1], T.Q[2] );
							List<int> L;
							if( !W.BySig.TryGetValue( nSig, out L ) ) W.BySig[nSig] = L = new List<int>();
							L.Add( n );
							long nCell = _Cell( T.C[0], T.C[1], T.C[2], fCell );
							if( !W.ByCell.TryGetValue( nCell, out L ) ) W.ByCell[nCell] = L = new List<int>();
							L.Add( n );
						}
					}
				}
			}
			return W;
		}

		// The rigid transform taking a's corners (in edge-length order) onto b's, or null when they don't fit...
		static Xf _PairXf( Tri a, Tri b, double fTol ) {
			double[][] Fa = _Frame( a ), Fb = _Frame( b );
			if( Fa == null || Fb == null ) return null;
			Xf X = new Xf();
			for( int r = 0; r < 3; r++ ) for( int c = 0; c < 3; c++ ) X.R[r * 3 + c] = Fb[0][r] * Fa[0][c] + Fb[1][r] * Fa[1][c] + Fb[2][r] * Fa[2][c];
			int a0 = a.Ord[0] * 3, b0 = b.Ord[0] * 3;
			for( int r = 0; r < 3; r++ ) X.T[r] = b.P[b0 + r] - (X.R[r * 3] * a.P[a0] + X.R[r * 3 + 1] * a.P[a0 + 1] + X.R[r * 3 + 2] * a.P[a0 + 2]);
			for( int k = 1; k < 3; k++ ) {
				double[] p = X.Apply( a.P, a.Ord[k] * 3 );
				int j = b.Ord[k] * 3;
				if( Math.Abs( p[0] - b.P[j] ) > fTol || Math.Abs( p[1] - b.P[j + 1] ) > fTol || Math.Abs( p[2] - b.P[j + 2] ) > fTol ) return null;
			}
			return X;
		}

		// (a triangle's own axes: along its first two corners in edge-length order, in its plane, and its normal)
		static double[][] _Frame( Tri t ) {
			int i0 = t.Ord[0] * 3, i1 = t.Ord[1] * 3;
			double ex = t.P[i1] - t.P[i0], ey = t.P[i1 + 1] - t.P[i0 + 1], ez = t.P[i1 + 2] - t.P[i0 + 2], el = Math.Sqrt( ex * ex + ey * ey + ez * ez );
			if( el < 1e-6 ) return null;
			double[] e1 = { ex / el, ey / el, ez / el }, n = t.N;
			double[] e2 = { n[1] * e1[2] - n[2] * e1[1], n[2] * e1[0] - n[0] * e1[2], n[0] * e1[1] - n[1] * e1[0] };
			return new[] { e1, e2, n };
		}

		// A's triangle moved by X: the triangle of B on its corners facing the same way (-1 none), and which of B's
		// corners each of A's lands on...
		static int _Find( World B, Tri a, Xf X, double fTol, double fCell, int[] anPerm ) {
			double[][] p = { X.Apply( a.P, 0 ), X.Apply( a.P, 3 ), X.Apply( a.P, 6 ) };
			double[] c = { (p[0][0] + p[1][0] + p[2][0]) / 3, (p[0][1] + p[1][1] + p[2][1]) / 3, (p[0][2] + p[1][2] + p[2][2]) / 3 };
			double[] n = X.Turn( a.N );
			for( int dx = -1; dx <= 1; dx++ ) for( int dy = -1; dy <= 1; dy++ ) for( int dz = -1; dz <= 1; dz++ ) {
				List<int> L;
				if( !B.ByCell.TryGetValue( _Cell( c[0] + dx * fCell, c[1] + dy * fCell, c[2] + dz * fCell, fCell ), out L ) ) continue;
				foreach( int j in L ) {
					Tri b = B.Tris[j];
					if( Math.Abs( b.C[0] - c[0] ) > fTol || Math.Abs( b.C[1] - c[1] ) > fTol || Math.Abs( b.C[2] - c[2] ) > fTol ) continue;
					if( b.N[0] * n[0] + b.N[1] * n[1] + b.N[2] * n[2] < 0.5 ) continue;
					int nUsed = 0;
					bool bOK = true;
					for( int k = 0; k < 3 && bOK; k++ ) {
						anPerm[k] = -1;
						for( int m = 0; m < 3; m++ ) {
							if( (nUsed & (1 << m)) != 0 ) continue;
							if( Math.Abs( b.P[m * 3] - p[k][0] ) <= fTol && Math.Abs( b.P[m * 3 + 1] - p[k][1] ) <= fTol && Math.Abs( b.P[m * 3 + 2] - p[k][2] ) <= fTol ) { anPerm[k] = m; nUsed |= 1 << m; break; }
						}
						if( anPerm[k] < 0 ) bOK = false;
					}
					if( bOK ) return j;
				}
			}
			return -1;
		}

		static double[] _Sample( XbTex T, double u, double v ) {
			double x = u * T.Width - 0.5, y = v * T.Height - 0.5;
			int x0 = (int)Math.Floor( x ), y0 = (int)Math.Floor( y );
			double fx = x - x0, fy = y - y0;
			double[] r = new double[3];
			for( int dy = 0; dy < 2; dy++ ) for( int dx = 0; dx < 2; dx++ ) {
				int px = Math.Max( 0, Math.Min( T.Width - 1, x0 + dx ) ), py = Math.Max( 0, Math.Min( T.Height - 1, y0 + dy ) );
				uint n = T.ARGB[py * T.Width + px];
				double w = (dx == 0 ? 1 - fx : fx) * (dy == 0 ? 1 - fy : fy);
				r[0] += w * ((n >> 16) & 0xff); r[1] += w * ((n >> 8) & 0xff); r[2] += w * (n & 0xff);
			}
			return r;
		}

		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			int nMin = Opt( "-min" ) != null ? int.Parse( Opt( "-min" ) ) : 40;
			int nTop = Opt( "-top" ) != null ? int.Parse( Opt( "-top" ) ) : 4;
			double fTol = Opt( "-tol" ) != null ? double.Parse( Opt( "-tol" ), IC ) : 0.05;
			double fMargin = Opt( "-margin" ) != null ? double.Parse( Opt( "-margin" ), IC ) : 40;
			bool bAnyMtl = asArgs.Contains( "-anymtl" );
			int nLights = Array.IndexOf( asArgs, "-lights" );
			string sLightsSrc = nLights > 0 && nLights + 2 < asArgs.Length ? asArgs[nLights + 1] : null, sLightsOut = sLightsSrc != null ? asArgs[nLights + 2] : null;
			HashSet<string> ValueOpts = new HashSet<string> { "-min", "-top", "-tol", "-margin" };
			List<string> Names = new List<string>();
			for( int i = 2; i < asArgs.Length; i++ ) {
				if( asArgs[i] == "-lights" ) { i += 2; continue; }
				if( ValueOpts.Contains( asArgs[i] ) ) { i++; continue; }
				if( asArgs[i].StartsWith( "-" ) ) continue;
				Names.Add( asArgs[i] );
			}
			if( Names.Count == 0 ) { Console.Error.WriteLine( "geomatch <mst> <world> [<other world> ...] [-min n] [-tol f] [-anymtl] [-top n] [-lights <source .wld> <out file>]" ); return 1; }
			const double fCell = 1.0;
			using( Mst M = new Mst( asArgs[1] ) ) {
				List<MstEntry> Worlds = M.Entries.Where( e => e.Ext == "wld" ).ToList();
				MstEntry eA = Worlds.FirstOrDefault( e => string.Equals( e.Base, Names[0], StringComparison.OrdinalIgnoreCase ) );
				if( eA == null ) { Console.Error.WriteLine( "no world " + Names[0] ); return 1; }
				World A = _Load( M, eA, fCell );
				Console.WriteLine( "{0}: {1} triangles ({2} lightmapped), area {3:0}", A.Name, A.Tris.Count, A.Lit, A.Area );
				Dictionary<string, XbTex> Tex = new Dictionary<string, XbTex>( StringComparer.OrdinalIgnoreCase );
				Func<string, XbTex> Lm = s => {
					XbTex t;
					if( Tex.TryGetValue( s, out t ) ) return t;
					MstEntry e = M.Find( s + ".tga" );
					try { t = e == null ? null : XbTex.Decode( M.Read( e ) ); } catch { t = null; }
					Tex[s] = t;
					return t;
				};
				List<MstEntry> Others = Names.Count > 1
					? Names.Skip( 1 ).Select( s => Worlds.FirstOrDefault( e => string.Equals( e.Base, s, StringComparison.OrdinalIgnoreCase ) ) ).Where( e => e != null ).ToList()
					: Worlds.Where( e => e != eA ).ToList();
				double[][] Bary = { new[] { 1 / 3.0, 1 / 3.0, 1 / 3.0 }, new[] { 2 / 3.0, 1 / 6.0, 1 / 6.0 }, new[] { 1 / 6.0, 2 / 3.0, 1 / 6.0 }, new[] { 1 / 6.0, 1 / 6.0, 2 / 3.0 } };
				foreach( MstEntry eB in Others ) {
					World B = _Load( M, eB, fCell );
					// (votes: rare-shaped triangles of A against B's of the same shape, each fitting pair's transform)
					Dictionary<string, Xf> Votes = new Dictionary<string, Xf>();
					for( int i = 0; i < A.Tris.Count; i++ ) {
						Tri a = A.Tris[i];
						if( !a.Rare ) continue;
						List<int> LA;
						if( A.BySig.TryGetValue( _Sig( a.Q[0], a.Q[1], a.Q[2] ), out LA ) && LA.Count > 12 ) continue;
						for( int d0 = -1; d0 <= 1; d0++ ) for( int d1 = -1; d1 <= 1; d1++ ) for( int d2 = -1; d2 <= 1; d2++ ) {
							List<int> LB;
							if( !B.BySig.TryGetValue( _Sig( a.Q[0] + d0, a.Q[1] + d1, a.Q[2] + d2 ), out LB ) || LB.Count > 12 ) continue;
							foreach( int j in LB ) {
								Tri b = B.Tris[j];
								if( !b.Rare || (!bAnyMtl && !string.Equals( a.Mtl, b.Mtl, StringComparison.OrdinalIgnoreCase )) ) continue;
								Xf X = _PairXf( a, b, fTol );
								if( X == null ) continue;
								string sKey = string.Join( ",", X.R.Select( x => ((int)Math.Round( x * 50 )).ToString() ) ) + ";" + string.Join( ",", X.T.Select( x => ((int)Math.Round( x * 2 )).ToString() ) );
								Xf V;
								if( Votes.TryGetValue( sKey, out V ) ) V.Votes++;
								else { X.Votes = 1; Votes[sKey] = X; }
							}
						}
					}
					bool[] abTaken = new bool[A.Tris.Count];
					bool bHead = false;
					int nShown = 0;
					foreach( Xf X in Votes.Values.Where( v => v.Votes >= 3 ).OrderByDescending( v => v.Votes ).Take( 24 ) ) {
						if( nShown >= nTop ) break;
						int nNew = 0, nBoth = 0;
						double fArea = 0;
						double[] Lo = { 1e30, 1e30, 1e30 }, Hi = { -1e30, -1e30, -1e30 };
						double[] Sq = new double[3], SumA = new double[3], SumB = new double[3];
						long nSamples = 0;
						int[] anPerm = new int[3];
						List<int> Mine = new List<int>();
						for( int i = 0; i < A.Tris.Count; i++ ) {
							if( abTaken[i] ) continue;
							Tri a = A.Tris[i];
							int j = _Find( B, a, X, fTol, fCell, anPerm );
							if( j < 0 ) continue;
							Tri b = B.Tris[j];
							nNew++;
							Mine.Add( i );
							fArea += a.Area;
							for( int k = 0; k < 9; k++ ) { Lo[k % 3] = Math.Min( Lo[k % 3], a.P[k] ); Hi[k % 3] = Math.Max( Hi[k % 3], a.P[k] ); }
							if( a.LmUV == null || b.LmUV == null ) continue;
							XbTex ta = Lm( a.LmName ), tb = Lm( b.LmName );
							if( ta == null || tb == null ) continue;
							nBoth++;
							foreach( double[] w in Bary ) {
								double ua = 0, va = 0, ub = 0, vb = 0;
								for( int k = 0; k < 3; k++ ) {
									ua += w[k] * a.LmUV[k * 2]; va += w[k] * a.LmUV[k * 2 + 1];
									ub += w[k] * b.LmUV[anPerm[k] * 2]; vb += w[k] * b.LmUV[anPerm[k] * 2 + 1];
								}
								double[] ca = _Sample( ta, ua, va ), cb = _Sample( tb, ub, vb );
								for( int ch = 0; ch < 3; ch++ ) { double d = cb[ch] - ca[ch]; Sq[ch] += d * d; SumA[ch] += ca[ch]; SumB[ch] += cb[ch]; }
								nSamples++;
							}
						}
						if( nNew < nMin ) continue;
						foreach( int i in Mine ) abTaken[i] = true;
						if( !bHead ) { Console.WriteLine( "{0} -> {1} ({2} triangles):", A.Name, B.Name, B.Tris.Count ); bHead = true; }
						nShown++;
						Console.WriteLine( string.Format( IC, "  {0} triangles shared ({1:0.0}% of {2}'s), area {3:0} ({4:0.0}%); {5}; {6} votes", nNew, 100.0 * nNew / A.Tris.Count, A.Name, fArea, 100 * fArea / A.Area, X.Describe(), X.Votes ) );
						Console.WriteLine( string.Format( IC, "    in {0}: x {1:0}..{2:0}, y {3:0}..{4:0}, z {5:0}..{6:0}", A.Name, Lo[0], Hi[0], Lo[1], Hi[1], Lo[2], Hi[2] ) );
						if( nSamples > 0 ) {
							Console.WriteLine( string.Format( IC, "    lightmaps on {0} triangles lit in both: RMS {1:0.0} / {2:0.0} / {3:0.0} (mean {4:0.0}); means {5:0.0}/{6:0.0}/{7:0.0} here, {8:0.0}/{9:0.0}/{10:0.0} there", nBoth,
								Math.Sqrt( Sq[0] / nSamples ), Math.Sqrt( Sq[1] / nSamples ), Math.Sqrt( Sq[2] / nSamples ), (Math.Sqrt( Sq[0] / nSamples ) + Math.Sqrt( Sq[1] / nSamples ) + Math.Sqrt( Sq[2] / nSamples )) / 3,
								SumA[0] / nSamples, SumA[1] / nSamples, SumA[2] / nSamples, SumB[0] / nSamples, SumB[1] / nSamples, SumB[2] / nSamples ) );
						} else Console.WriteLine( "    no triangle there is lightmapped in both" );
						// The other world's real lights in that region, brought into A...
						if( sLightsSrc != null && nShown == 1 && Others.Count == 1 ) {
							ApeFile Src = ApeFile.Read( File.ReadAllBytes( sLightsSrc ) );
							List<string> Out = new List<string>();
							Out.Add( string.Format( IC, "# {0}: lights of {1} ({2}) where the two share geometry, moved into {0}; {3}", A.Name, B.Name, Path.GetFileName( sLightsSrc ), X.Describe() ) );
							int nIn = 0, nAll = 0;
							foreach( ApeLight l in Src.Lights ) {
								if( (l.Flags & 0x20) == 0 || l.Type == 3 ) continue;
								nAll++;
								double[] p = X.Back( l.Sphere.Pos.X, l.Sphere.Pos.Y, l.Sphere.Pos.Z ), d = X.TurnBack( l.Dir.X, l.Dir.Y, l.Dir.Z );
								if( l.Type != 2 && (p[0] < Lo[0] - fMargin || p[0] > Hi[0] + fMargin || p[1] < Lo[1] - fMargin || p[1] > Hi[1] + fMargin || p[2] < Lo[2] - fMargin || p[2] > Hi[2] + fMargin) ) continue;
								nIn++;
								string s = string.Format( IC, "cmp{0:000} {1} {2:0.###} {3:0.###} {4:0.###} {5:0.####} {6:0.####} {7:0.####} {8:0.###} {9:0.####} {10:0.####} {11:0.####} {12:0.####}", nIn, l.Type,
									l.Type == 2 ? 0 : p[0], l.Type == 2 ? 0 : p[1], l.Type == 2 ? 0 : p[2], d[0], d[1], d[2], l.Sphere.Radius, l.Color.X, l.Color.Y, l.Color.Z, l.Intensity );
								if( l.Type == 0 ) s += string.Format( IC, " {0:0.####} {1:0.####}", l.SpotInner, l.SpotOuter );
								Out.Add( s );
							}
							File.WriteAllLines( sLightsOut, Out );
							Console.WriteLine( "    {0} of {1}'s {2} baked lights are in that region: {3}", nIn, B.Name, nAll, sLightsOut );
						}
					}
				}
			}
			return 0;
		}
	}
}
