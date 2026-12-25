//////////////////////////////////////////////////////////////////////////////////////
// SphereFit.cs - rigid segments' model-space positions that give pasm's spheres.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// A rigid segment's compiled vertices are in its bone's space; its sphere (and its
// bone's, and the mesh header's) were made from the art's model-space positions, of
// which several floats give each bone-space position.  With pasm's arithmetic exact
// (PasmSphere.cs, Decompile._PasmToBone) the positions are chosen, each among the
// floats a few steps round the one found that still compile to its bone-space
// position, so that the segment's sphere comes out to the bit: the average of the
// corners in order and the greatest squared distance from it, or the box's sides.
// Runs last, on segments whose emulated sphere differs from the compiled one only.
// Moves model-space positions by float steps (a value-moving change); the compiled
// vertex buffers stay as they are.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/19/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	static class SphereFit {
		public static bool On = true;
		public static int Reach = 3;					// (float steps each way, each axis)
		public static int WideMax = 1024;		// (a segment left: each axis alone up to this many steps while the bone-space position holds; --nowidecands)
		public static int WideVerts = 256;		// (...for segments of up to this many vertices: the search's time)
		static bool s_bWide;
		public static int CellSteps = 256;		// (a segment still left: positions along each of the bone's axes through the vertex's bone-space float, this many a side; 0: --nocellcands)
		public static int CellVerts = 4096;		// (...for segments of up to this many vertices)
		public static long CellSidePairs = 4000000;	// (...a segment's box sides at the values those give, where the two sides' values are no more than this many pairs: a side near zero takes thousands of its own steps to move the centre one: grdkkrunk00 seg 3)
		static bool s_bCell;
		public static int BoxInward = 4096;		// (header box: model-space steps in from a side tried for a vertex beyond it; 0: off)
		public static long Exhaust = 3000000;			// (combinations tried one by one for a small segment)
		public static int Tries = 60000;				// (moves of the search for the average)
		public static bool PairMoves = true;			// (where single moves leave the sum, a second search moving two vertices at once every other try: --nopairmoves)
		public static int BoxSideMax = 1024;		// (wide round: a segment's box sides tried as far as the candidates allow, up to this many steps; 4 as o20: --noboxfar)
		public static int BoxSidePairs = 24;		// (...the nearest this many pairs of sides an axis)
		public static int Fitted, Left, MeshFitted, MeshLeft, CellFitted;
		// (a further test on a move: compiled segment, vertex, position; PasmLmUV.Allows keeps the lightmap UVs pasm makes from
		// segment 0's positions as the master has them)
		public static Func<int, int, float[], bool> Allow;
		// The segments left, by all that a fit goes by (_FitKey): ComboOrder asks for a fit after each order it writes, which goes over
		// every segment still off, and brings the same orders back round after round.  The draws are seeded by the segment, so the same
		// segment from the same positions is left again: grdislim_00, 123 of its 157 fits (--nofitmemo)...
		public static bool FitMemo = true;
		public static int FitsKnown;			// (left without being tried again)
		static HashSet<string> _LeftFits = new HashSet<string>();

		class _Seg {
			public int S;
			public ApeSegment Ape;
			public bool Rigid;
			public Mtx43 M2B;
			public int[] Seq, Used;
			public float[][] P;			// (positions being worked on, by vertex)
			public Vec3[] Bone;			// (each used vertex's compiled position)
			public bool[] Frozen;
			public List<float[]>[] Cand;
		}

		static bool _bDiag;
		static float[] _afBoxMin, _afBoxMax;
		static bool _bMeshBound;
		static Vec3 _cMesh;
		static float _fMeshR;

		static float _Step( float f, int n ) {
			if( n == 0 ) return f;
			int i = FBits.Of( f );
			if( f == 0 ) i = 0;
			long o = i >= 0 ? i : (long)int.MinValue - i;
			o += n;
			int r = (int)(o >= 0 ? o : (long)int.MinValue - o);
			return FBits.To( r );
		}
		static long _Steps( float a, float b ) {
			long ia = FBits.Of( a ), ib = FBits.Of( b );
			if( ia < 0 ) ia = int.MinValue - ia;
			if( ib < 0 ) ib = int.MinValue - ib;
			return ia - ib;
		}
		// (everything the fit of one segment reads, in one hash: corners, positions, what is held, the candidates _MeshBox and _MeshRadius
		// have listed already, its bone, its sphere, the mesh's box and bound)
		static string _FitKey( XbMesh Mesh, _Seg g ) {
			using( System.IO.MemoryStream Mem = new System.IO.MemoryStream() ) using( System.IO.BinaryWriter B = new System.IO.BinaryWriter( Mem ) ) {
				Action<Vec3> V = v => { B.Write( v.X ); B.Write( v.Y ); B.Write( v.Z ); };
				B.Write( Mesh.Name ); B.Write( g.S ); B.Write( g.Seq.Length );
				foreach( int i in g.Seq ) B.Write( i );
				foreach( int i in g.Used ) {
					foreach( float f in g.P[i] ) B.Write( f );
					V( g.Bone[i] );
					B.Write( g.Frozen[i] );
					B.Write( g.Cand[i] == null ? -1 : g.Cand[i].Count );
					if( g.Cand[i] != null ) foreach( float[] q in g.Cand[i] ) foreach( float f in q ) B.Write( f );
				}
				V( g.M2B.Right ); V( g.M2B.Up ); V( g.M2B.Front ); V( g.M2B.Pos );
				V( Mesh.Segs[g.S].Sphere.Pos ); B.Write( Mesh.Segs[g.S].Sphere.Radius );
				foreach( float f in _afBoxMin ) B.Write( f );
				foreach( float f in _afBoxMax ) B.Write( f );
				B.Write( _bMeshBound ); V( _cMesh ); B.Write( _fMeshR );
				B.Flush();
				using( System.Security.Cryptography.SHA256 Sha = System.Security.Cryptography.SHA256.Create() ) return Convert.ToBase64String( Sha.ComputeHash( Mem.ToArray() ) );
			}
		}
		static double _Ulp( float f ) { float a = Math.Abs( f ); return a < 1e-30f ? 1.4e-45 : (double)_Step( a, 1 ) - a; }
		// (the radius pasm makes of a greatest squared distance: fsqrt, times 1.001)
		static float _Rad( float fD2 ) { return (float)((double)(float)Math.Sqrt( (double)fD2 ) * PasmSphere.FUDGE); }

		static List<Vec3> _Corners( _Seg g ) {
			List<Vec3> L = new List<Vec3>( g.Seq.Length );
			foreach( int i in g.Seq ) L.Add( new Vec3( g.P[i][0], g.P[i][1], g.P[i][2] ) );
			return L;
		}

		// The floats round a vertex's position that still compile to its bone-space position, nearest first; inside the
		// mesh's box, a coordinate on one of its sides kept there, and no further from the mesh's centre than its radius...
		static List<float[]> _Cands( _Seg g, int i ) {
			if( g.Cand[i] != null ) return g.Cand[i];
			float[] p = g.P[i];
			List<float[]> L = new List<float[]>();
			List<int> Dist = new List<int>();
			for( int dx = -Reach; dx <= Reach; dx++ ) for( int dy = -Reach; dy <= Reach; dy++ ) for( int dz = -Reach; dz <= Reach; dz++ ) {
				float[] q = { _Step( p[0], dx ), _Step( p[1], dy ), _Step( p[2], dz ) };
				bool bSelf = dx == 0 && dy == 0 && dz == 0, bOK = true;
				if( !bSelf ) {
					for( int j = 0; j < 3 && bOK; j++ ) {
						if( q[j] < _afBoxMin[j] || q[j] > _afBoxMax[j] ) bOK = false;
						if( (p[j] == _afBoxMin[j] || p[j] == _afBoxMax[j]) && q[j] != p[j] ) bOK = false;
					}
					if( !bOK ) continue;
					Vec3 b = Decompile.PasmToBone( g.M2B, new Vec3( q[0], q[1], q[2] ) );
					if( b.X != g.Bone[i].X || b.Y != g.Bone[i].Y || b.Z != g.Bone[i].Z ) continue;
					if( _bMeshBound && _Rad( PasmSphere.Dist2( _cMesh, new Vec3( q[0], q[1], q[2] ) ) ) > _fMeshR ) continue;
					if( Allow != null && !Allow( g.S, i, q ) ) continue;
				}
				L.Add( q ); Dist.Add( Math.Abs( dx ) + Math.Abs( dy ) + Math.Abs( dz ) );
			}
			// (wide, after the near ones failed: along each axis alone, further than Reach while the bone-space position holds;
			// a coordinate small against the others' share of the bone's rotation spans many steps: gowrventcap)
			if( s_bWide ) {
				for( int j = 0; j < 3; j++ ) for( int nSign = -1; nSign <= 1; nSign += 2 ) {
					for( int d = Reach + 1; d <= WideMax; d++ ) {
						float[] q = (float[])p.Clone();
						q[j] = _Step( p[j], nSign * d );
						if( q[j] < _afBoxMin[j] || q[j] > _afBoxMax[j] || p[j] == _afBoxMin[j] || p[j] == _afBoxMax[j] ) break;
						Vec3 b = Decompile.PasmToBone( g.M2B, new Vec3( q[0], q[1], q[2] ) );
						if( b.X != g.Bone[i].X || b.Y != g.Bone[i].Y || b.Z != g.Bone[i].Z ) break;
						if( _bMeshBound && _Rad( PasmSphere.Dist2( _cMesh, new Vec3( q[0], q[1], q[2] ) ) ) > _fMeshR ) break;
						if( Allow != null && !Allow( g.S, i, q ) ) continue;
						L.Add( q ); Dist.Add( d );
					}
				}
			}
			if( s_bCell ) _CellCands( g, i, L, Dist );
			int[] anOrder = Enumerable.Range( 0, L.Count ).OrderBy( k => Dist[k] ).ToArray();
			return g.Cand[i] = anOrder.Select( k => L[k] ).ToList();
		}

		// (cell, after the near and wide ones failed: a bone-space float is a cell of model space, one float step of each of
		// the vertex's bone-space coordinates thick along the bone's axes.  Where the vertex is near the model's origin and far
		// from its bone's, the model floats are much finer than the cell, and it holds many of them along the bone's axes, on
		// a slant the single-axis moves miss wherever the bone is turned: gorrdrslat seg 3's furthest vertex, whose cell is
		// two steps of the radius long.  Along each bone axis both ways, CellSteps positions a side over one step of that
		// bone-space coordinate, each rounded to the model's floats (and its neighbours a step round where that misses the cell))
		static void _CellCands( _Seg g, int i, List<float[]> L, List<int> Dist ) {
			float[] p = g.P[i];
			Mtx43 m = g.M2B;
			// (the inverse of the rotation: column a is the model-space move that changes bone coordinate a alone)
			double[,] A = { { m.Right.X, m.Up.X, m.Front.X }, { m.Right.Y, m.Up.Y, m.Front.Y }, { m.Right.Z, m.Up.Z, m.Front.Z } };
			double fDet = A[0, 0] * (A[1, 1] * A[2, 2] - A[1, 2] * A[2, 1]) - A[0, 1] * (A[1, 0] * A[2, 2] - A[1, 2] * A[2, 0]) + A[0, 2] * (A[1, 0] * A[2, 1] - A[1, 1] * A[2, 0]);
			if( Math.Abs( fDet ) < 1e-12 ) return;
			double[,] Inv = new double[3, 3];
			for( int r = 0; r < 3; r++ ) for( int c = 0; c < 3; c++ ) {
				int r1 = (r + 1) % 3, r2 = (r + 2) % 3, c1 = (c + 1) % 3, c2 = (c + 2) % 3;
				Inv[c, r] = (A[r1, c1] * A[r2, c2] - A[r1, c2] * A[r2, c1]) / fDet;
			}
			HashSet<Tuple<float, float, float>> Seen = new HashSet<Tuple<float, float, float>>();
			foreach( float[] q in L ) Seen.Add( Tuple.Create( q[0], q[1], q[2] ) );
			float[] afBone = { g.Bone[i].X, g.Bone[i].Y, g.Bone[i].Z };
			Func<float[], bool> Holds = q => {
				Vec3 b = Decompile.PasmToBone( g.M2B, new Vec3( q[0], q[1], q[2] ) );
				return b.X == g.Bone[i].X && b.Y == g.Bone[i].Y && b.Z == g.Bone[i].Z;
			};
			for( int a = 0; a < 3; a++ ) {
				double fCell = _Ulp( afBone[a] );
				for( int nSign = -1; nSign <= 1; nSign += 2 ) {
					float[] Last = p;
					for( int k = 1; k <= CellSteps; k++ ) {
						double t = nSign * fCell * k / CellSteps;
						float[] q0 = { (float)(p[0] + t * Inv[0, a]), (float)(p[1] + t * Inv[1, a]), (float)(p[2] + t * Inv[2, a]) };
						if( q0[0] == Last[0] && q0[1] == Last[1] && q0[2] == Last[2] ) continue;
						Last = q0;
						float[] q = null;
						if( Holds( q0 ) ) q = q0;
						else {
							for( int n = 0; n < 27 && q == null; n++ ) {
								if( n == 13 ) continue;
								float[] q1 = { _Step( q0[0], n % 3 - 1 ), _Step( q0[1], n / 3 % 3 - 1 ), _Step( q0[2], n / 9 - 1 ) };
								if( Holds( q1 ) ) q = q1;
							}
						}
						if( q == null ) continue;
						bool bOK = true;
						for( int j = 0; j < 3 && bOK; j++ ) {
							if( q[j] < _afBoxMin[j] || q[j] > _afBoxMax[j] ) bOK = false;
							if( (p[j] == _afBoxMin[j] || p[j] == _afBoxMax[j]) && q[j] != p[j] ) bOK = false;
						}
						if( !bOK ) continue;
						if( !Seen.Add( Tuple.Create( q[0], q[1], q[2] ) ) ) continue;
						if( _bMeshBound && _Rad( PasmSphere.Dist2( _cMesh, new Vec3( q[0], q[1], q[2] ) ) ) > _fMeshR ) continue;
						if( Allow != null && !Allow( g.S, i, q ) ) continue;
						L.Add( q ); Dist.Add( WideMax + Reach + k );
					}
				}
			}
		}

		// How many of the spheres pasm makes from the positions as they stand come out as compiled: each written segment's, and
		// the mesh header's box and sphere as one (a fit is kept against another by this)...
		public static int RightSpheres( XbMesh Mesh, List<KeyValuePair<int, ApeSegment>> Written ) {
			int n = 0;
			List<Vec3> All = new List<Vec3>();
			foreach( KeyValuePair<int, ApeSegment> kv in Written ) {
				ApeSegment Ape = kv.Value;
				List<Vec3> L = new List<Vec3>(), LA = new List<Vec3>();
				// (the segment's sum in pasm's AddMatToSeg order, KongSegOrder; the header's as before)...
				foreach( ApeMaterial m in Decompile.KongMtls( Ape ) ) Decompile.MtlCorners( Ape, m, L );
				foreach( ApeMaterial m in Ape.Materials ) Decompile.MtlCorners( Ape, m, LA );
				All.AddRange( LA );
				if( L.Count == 0 ) continue;
				Vec3 c; float fR; bool bBox;
				PasmSphere.Segment( L, out c, out fR, out bBox );
				Sphere W = Mesh.Segs[kv.Key].Sphere;
				if( c.X == W.Pos.X && c.Y == W.Pos.Y && c.Z == W.Pos.Z && fR == W.Radius ) n++;
			}
			if( All.Count > 0 ) {
				Vec3 Min, Max, c; float fR;
				PasmSphere.Mesh( All, out Min, out Max, out c, out fR );
				Sphere W = Mesh.BoundSphere;
				if( Min.X == Mesh.BoxMin.X && Min.Y == Mesh.BoxMin.Y && Min.Z == Mesh.BoxMin.Z && Max.X == Mesh.BoxMax.X && Max.Y == Mesh.BoxMax.Y && Max.Z == Mesh.BoxMax.Z
					&& c.X == W.Pos.X && c.Y == W.Pos.Y && c.Z == W.Pos.Z && fR == W.Radius ) n++;
			}
			return n;
		}

		// (the header radius's wide round: every float within DeepReach steps on all three axes at once that still compiles
		// to the vertex's bone-space position, nearest first, inside the mesh's box as _Cands; where the bone's rotation
		// mixes the axes the preimage lies on a slant that single-axis moves miss: gocff_lckr's furthest corner)...
		public static int DeepReach = 24;
		static List<float[]> _DeepCands( _Seg g, int i ) {
			float[] p = g.P[i];
			List<float[]> L = new List<float[]>();
			List<int> Dist = new List<int>();
			for( int dx = -DeepReach; dx <= DeepReach; dx++ ) for( int dy = -DeepReach; dy <= DeepReach; dy++ ) for( int dz = -DeepReach; dz <= DeepReach; dz++ ) {
				float[] q = { _Step( p[0], dx ), _Step( p[1], dy ), _Step( p[2], dz ) };
				bool bOK = true;
				if( dx != 0 || dy != 0 || dz != 0 ) {
					// (a coordinate on a side of the mesh's box may leave it: the pass checks the box after; gocff_lckr's furthest
					// corner is on the min x side, and retail had it two steps in, another corner on the side)
					for( int j = 0; j < 3 && bOK; j++ ) if( q[j] < _afBoxMin[j] || q[j] > _afBoxMax[j] ) bOK = false;
					if( !bOK ) continue;
					Vec3 b = Decompile.PasmToBone( g.M2B, new Vec3( q[0], q[1], q[2] ) );
					if( b.X != g.Bone[i].X || b.Y != g.Bone[i].Y || b.Z != g.Bone[i].Z ) continue;
				}
				L.Add( q ); Dist.Add( Math.Abs( dx ) + Math.Abs( dy ) + Math.Abs( dz ) );
			}
			int[] anOrder = Enumerable.Range( 0, L.Count ).OrderBy( k => Dist[k] ).ThenBy( k => k ).ToArray();
			return anOrder.Select( k => L[k] ).ToList();
		}

		// Every segment of a mesh as it will be written, in the compiled segments' order (Key: the compiled segment)...
		public static void Fit( XbMesh Mesh, List<KeyValuePair<int, ApeSegment>> Written ) {
			if( !On || Mesh.GameCube || Mesh.Bones.Count == 0 || Written.Count == 0 ) return;
#if LMTOOLS
			_bDiag = Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null;
#endif
			List<_Seg> Segs = new List<_Seg>();
			foreach( KeyValuePair<int, ApeSegment> kv in Written ) {
				ApeSegment Ape = kv.Value;
				XbSeg X = Mesh.Segs[kv.Key];
				_Seg g = new _Seg { S = kv.Key, Ape = Ape };
				List<int> Seq = new List<int>();
				// (the materials in pasm's sum order: KongSegOrder)...
				foreach( ApeMaterial m in Decompile.KongMtls( Ape ) ) {
					int nFirst = (int)m.FirstIndex, nNum = (int)m.NumIndices;
					for( int k = 0; k < nNum; k++ ) Seq.Add( (int)Ape.Indices[nFirst + k] );
					if( !Decompile.TwoSidedSegSum || m.Layers.Count == 0 || m.Layers[0].TwoSided == 0 ) continue;
					for( int k = 0; k + 2 < nNum; k += 3 ) { Seq.Add( (int)Ape.Indices[nFirst + k + 1] ); Seq.Add( (int)Ape.Indices[nFirst + k] ); Seq.Add( (int)Ape.Indices[nFirst + k + 2] ); }
				}
				g.Seq = Seq.ToArray();
				g.Used = Seq.Distinct().ToArray();
				g.Rigid = X.BoneMtxCount == 1 && X.BoneMtxIndex[0] < Mesh.Bones.Count;
				if( g.Rigid ) g.M2B = Mesh.Bones[X.BoneMtxIndex[0]].ModelToBone;
				g.P = new float[Ape.Verts.Count][];
				g.Bone = new Vec3[Ape.Verts.Count];
				g.Frozen = new bool[Ape.Verts.Count];
				g.Cand = new List<float[]>[Ape.Verts.Count];
				foreach( int i in g.Used ) {
					Vec3 p = Ape.Verts[i].Pos;
					g.P[i] = new[] { p.X, p.Y, p.Z };
					if( g.Rigid ) g.Bone[i] = Decompile.PasmToBone( g.M2B, p );
				}
				if( g.Seq.Length > 0 ) Segs.Add( g );
			}
			if( !Segs.Any( g => g.Rigid ) ) return;
			_afBoxMin = new[] { Mesh.BoxMin.X, Mesh.BoxMin.Y, Mesh.BoxMin.Z };
			_afBoxMax = new[] { Mesh.BoxMax.X, Mesh.BoxMax.Y, Mesh.BoxMax.Z };
			_bMeshBound = false;
			_MeshBox( Mesh, Segs );
			_MeshRadius( Mesh, Segs );
			foreach( _Seg g in Segs ) {
				if( !g.Rigid ) {
#if LMTOOLS
					if( _bDiag ) {
						Sphere W0 = Mesh.Segs[g.S].Sphere; Vec3 c0; float fR0; bool bBox0;
						PasmSphere.Segment( _Corners( g ), out c0, out fR0, out bBox0 );
						if( c0.X != W0.Pos.X || c0.Y != W0.Pos.Y || c0.Z != W0.Pos.Z || fR0 != W0.Radius ) Console.WriteLine( "  spherefit: {0} seg {1}: not rigid ({2} bones), {3} off: centre steps {4} {5} {6} radius {7}", Mesh.Name, g.S, Mesh.Segs[g.S].BoneMtxCount, bBox0 ? "box" : "average", _Steps( c0.X, W0.Pos.X ), _Steps( c0.Y, W0.Pos.Y ), _Steps( c0.Z, W0.Pos.Z ), _Steps( fR0, W0.Radius ) );
					}
#endif
					continue;
				}
				Sphere W = Mesh.Segs[g.S].Sphere;
				Vec3 c; float fR; bool bBox;
				PasmSphere.Segment( _Corners( g ), out c, out fR, out bBox );
				if( c.X == W.Pos.X && c.Y == W.Pos.Y && c.Z == W.Pos.Z && fR == W.Radius ) continue;
				float[][] Was = g.P.Select( p => p == null ? null : (float[])p.Clone() ).ToArray();
#if LMTOOLS
				if( _bDiag ) Console.WriteLine( "  spherefit: {0} seg {1}: {2} off by centre steps {3} {4} {5} radius {6}", Mesh.Name, g.S, bBox ? "box" : "average", _Steps( c.X, W.Pos.X ), _Steps( c.Y, W.Pos.Y ), _Steps( c.Z, W.Pos.Z ), _Steps( fR, W.Radius ) );
#endif
				// (not with Allow: what it lets through hangs on more than the segment)
				string sKey = FitMemo && Allow == null ? _FitKey( Mesh, g ) : null;
				if( sKey != null && _LeftFits.Contains( sKey ) ) {
					FitsKnown++; Left++;
#if LMTOOLS
					if( _bDiag ) Console.WriteLine( "  spherefit: {0} seg {1}: left before from the same positions ({2} so far)", Mesh.Name, g.S, FitsKnown );
#endif
					continue;
				}
				string sHow = null;
				if( _Average( g, W ) ) sHow = "average";
				else { g.P = Was.Select( p => p == null ? null : (float[])p.Clone() ).ToArray(); g.Cand = new List<float[]>[g.P.Length]; if( _Box( g, W, false ) ) sHow = "box"; }
				bool bDone = false;
				if( sHow != null ) {
					PasmSphere.Segment( _Corners( g ), out c, out fR, out bBox );
					bDone = c.X == W.Pos.X && c.Y == W.Pos.Y && c.Z == W.Pos.Z && fR == W.Radius;
				}
#if LMTOOLS
				if( _bDiag ) Console.WriteLine( "  spherefit: {0} seg {1}: {2} corners, {3} vertices: {4}", Mesh.Name, g.S, g.Seq.Length, g.Used.Length, bDone ? "put right (" + sHow + ")" : "left" );
#endif
				if( !bDone && WideMax > Reach && g.Used.Length <= WideVerts ) {
					// (again with the wide candidates)
					g.P = Was.Select( p => p == null ? null : (float[])p.Clone() ).ToArray(); g.Cand = new List<float[]>[g.P.Length];
					s_bWide = true;
					sHow = null;
					if( _Average( g, W ) ) sHow = "average, wide";
					else { g.P = Was.Select( p => p == null ? null : (float[])p.Clone() ).ToArray(); g.Cand = new List<float[]>[g.P.Length]; if( _Box( g, W, false ) ) sHow = "box, wide"; }
					// (the box's sides anywhere the wide candidates let them go, not only 4 steps: a side small against the other
					// takes many of its own steps to move the centre one: gocc_dtow02, grmwswarm00, godt_mcart...)
					if( sHow == null && BoxSideMax > 4 ) { g.P = Was.Select( p => p == null ? null : (float[])p.Clone() ).ToArray(); if( _Box( g, W, true ) ) sHow = "box, wide sides"; }
					s_bWide = false;
					g.Cand = new List<float[]>[g.P.Length];
					if( sHow != null ) {
						PasmSphere.Segment( _Corners( g ), out c, out fR, out bBox );
						bDone = c.X == W.Pos.X && c.Y == W.Pos.Y && c.Z == W.Pos.Z && fR == W.Radius;
					}
#if LMTOOLS
					if( _bDiag ) Console.WriteLine( "  spherefit: {0} seg {1}: wide candidates: {2}", Mesh.Name, g.S, bDone ? "put right (" + sHow + ")" : "left" );
#endif
				}
				if( !bDone && WideMax > Reach && g.Used.Length > WideVerts && BoxSideMax > 4 && BigBoxFar && bBox ) {
					// (a segment too big for the wide round whose sphere is its box's: only the box's sides, with the wide candidates;
					// the side vertices alone decide it, so the time is the candidates': gocff_lckr seg 0, its lo held by the mesh's box)
					g.P = Was.Select( p => p == null ? null : (float[])p.Clone() ).ToArray(); g.Cand = new List<float[]>[g.P.Length];
					s_bWide = true;
					bool bFar = _Box( g, W, true );
					s_bWide = false;
					g.Cand = new List<float[]>[g.P.Length];
					if( bFar ) {
						PasmSphere.Segment( _Corners( g ), out c, out fR, out bBox );
						bDone = c.X == W.Pos.X && c.Y == W.Pos.Y && c.Z == W.Pos.Z && fR == W.Radius;
					}
#if LMTOOLS
					if( _bDiag ) Console.WriteLine( "  spherefit: {0} seg {1}: big, box sides with the wide candidates: {2}", Mesh.Name, g.S, bDone ? "put right" : "left" );
#endif
				}
				if( !bDone && CellSteps > 0 && g.Used.Length <= CellVerts ) {
					// (again with the cell candidates: _CellCands)
					g.P = Was.Select( p => p == null ? null : (float[])p.Clone() ).ToArray(); g.Cand = new List<float[]>[g.P.Length];
					s_bWide = WideMax > Reach && g.Used.Length <= WideVerts;
					s_bCell = true;
					sHow = null;
					if( _Average( g, W ) ) sHow = "average, cell";
					else { g.P = Was.Select( p => p == null ? null : (float[])p.Clone() ).ToArray(); if( _Box( g, W, false ) ) sHow = "box, cell"; }
					if( sHow == null && BoxSideMax > 4 ) { g.P = Was.Select( p => p == null ? null : (float[])p.Clone() ).ToArray(); if( _Box( g, W, true ) ) sHow = "box, cell sides"; }
					s_bWide = false; s_bCell = false;
					g.Cand = new List<float[]>[g.P.Length];
					bDone = false;
					if( sHow != null ) {
						PasmSphere.Segment( _Corners( g ), out c, out fR, out bBox );
						bDone = c.X == W.Pos.X && c.Y == W.Pos.Y && c.Z == W.Pos.Z && fR == W.Radius;
					}
					if( bDone ) CellFitted++;
#if LMTOOLS
					if( _bDiag ) Console.WriteLine( "  spherefit: {0} seg {1}: cell candidates: {2}", Mesh.Name, g.S, bDone ? "put right (" + sHow + ")" : "left" );
#endif
				}
#if LMTOOLS
				if( !bDone && _bDiag && !bBox ) { g.P = Was.Select( p => p == null ? null : (float[])p.Clone() ).ToArray(); _RadiusDiag( Mesh, g, W ); }
				if( !bDone && _bDiag && !bBox ) { g.P = Was.Select( p => p == null ? null : (float[])p.Clone() ).ToArray(); _Feasible( Mesh, g, W ); }
#endif
				if( !bDone ) { g.P = Was; Left++; if( sKey != null ) _LeftFits.Add( sKey ); continue; }
				Fitted++;
				foreach( int i in g.Used ) g.Ape.Verts[i].Pos = new Vec3( g.P[i][0], g.P[i][1], g.P[i][2] );
			}
		}

#if LMTOOLS
		// (diagnostic, an average segment left: the vertices furthest from the wanted centre, the radius each gives in steps
		// from the wanted one, and the least and greatest its candidates give: near, wide, deep)
		static void _RadiusDiag( XbMesh Mesh, _Seg g, Sphere W ) {
			Func<float[], long> R = q => _Steps( _Rad( PasmSphere.Dist2( W.Pos, new Vec3( q[0], q[1], q[2] ) ) ), W.Radius );
			int n = 0;
			foreach( int i in g.Used.OrderByDescending( i => PasmSphere.Dist2( W.Pos, new Vec3( g.P[i][0], g.P[i][1], g.P[i][2] ) ) ).Take( 8 ) ) {
				g.Cand = new List<float[]>[g.P.Length];
				s_bWide = false; List<float[]> A = _Cands( g, i );
				g.Cand = new List<float[]>[g.P.Length];
				s_bWide = true; List<float[]> B = _Cands( g, i ); s_bWide = false;
				g.Cand = new List<float[]>[g.P.Length];
				List<float[]> D = _DeepCands( g, i );
				s_bCell = true; List<float[]> E = _Cands( g, i ); s_bCell = false;
				g.Cand = new List<float[]>[g.P.Length];
				Console.WriteLine( "    spherefit radius: {0} seg {1} vertex {2} ({3:R} {4:R} {5:R}) bone ({6:R} {7:R} {8:R}){9}: radius {10} steps; near {11} candidates {12}..{13}, wide {14} {15}..{16}, deep {17} {18}..{19}; cell {21} {22}..{23}; corners {20}",
					Mesh.Name, g.S, i, g.P[i][0], g.P[i][1], g.P[i][2], g.Bone[i].X, g.Bone[i].Y, g.Bone[i].Z, g.Frozen[i] ? " frozen" : "", R( g.P[i] ),
					A.Count, A.Min( R ), A.Max( R ), B.Count, B.Min( R ), B.Max( R ), D.Count, D.Min( R ), D.Max( R ), g.Seq.Count( x => x == i ), E.Count, E.Min( R ), E.Max( R ) );
				n++;
			}
			Mtx43 m = g.M2B;
			Console.WriteLine( "    spherefit radius: {0} seg {1} model to bone: right {2:R} {3:R} {4:R} up {5:R} {6:R} {7:R} front {8:R} {9:R} {10:R} pos {11:R} {12:R} {13:R}; mesh box {14:R} {15:R} {16:R} .. {17:R} {18:R} {19:R}", Mesh.Name, g.S,
				m.Right.X, m.Right.Y, m.Right.Z, m.Up.X, m.Up.Y, m.Up.Z, m.Front.X, m.Front.Y, m.Front.Z, m.Pos.X, m.Pos.Y, m.Pos.Z, _afBoxMin[0], _afBoxMin[1], _afBoxMin[2], _afBoxMax[0], _afBoxMax[1], _afBoxMax[2] );
		}
		// (diagnostic, a big average segment left: per axis, the sums that give the centre, the sum now, and the least and
		// greatest sums the vertices' candidates (near and wide) can reach, every corner moved with its vertex, summed exactly)
		static void _Feasible( XbMesh Mesh, _Seg g, Sphere W ) {
			s_bWide = true; s_bCell = CellSteps > 0;
			g.Cand = new List<float[]>[g.P.Length];
			float fRcp = IntelSse.Rcp( (float)g.Seq.Length );
			float[] afW = { W.Pos.X, W.Pos.Y, W.Pos.Z };
			Dictionary<int, int> Uses = new Dictionary<int, int>();
			foreach( int i in g.Seq ) { int n; Uses.TryGetValue( i, out n ); Uses[i] = n + 1; }
			for( int j = 0; j < 3; j++ ) {
				float fNow = 0;
				foreach( int i in g.Seq ) fNow = (float)(fNow + g.P[i][j]);
				// (the float sums S with fl(S * rcp) the centre: stepped out from the one the centre's value implies)
				float fS0 = (float)((double)afW[j] / fRcp);
				int nLo = 0, nHi = 0;
				bool bAny = false;
				for( int d = -4096; d <= 4096; d++ ) {
					float fS = _Step( fS0, d );
					if( (float)(fS * fRcp) != afW[j] ) continue;
					if( !bAny ) { nLo = d; bAny = true; }
					nHi = d;
				}
				double fMin = 0, fMax = 0, fExact = 0;
				int nFree = 0;
				foreach( KeyValuePair<int, int> kv in Uses ) {
					float[] p = g.P[kv.Key];
					double a = p[j], b = p[j];
					if( !g.Frozen[kv.Key] ) foreach( float[] q in _Cands( g, kv.Key ) ) { a = Math.Min( a, q[j] ); b = Math.Max( b, q[j] ); }
					if( a != b ) nFree++;
					fMin += a * kv.Value; fMax += b * kv.Value; fExact += (double)p[j] * kv.Value;
				}
				float fWantLo = _Step( fS0, nLo ), fWantHi = _Step( fS0, nHi );
				double fUlpS = _Ulp( fNow );
				Console.WriteLine( "    spherefit bound: {0} seg {1} axis {2}: centre {3:R} (now {4:R}, {5} steps); sums giving it {6:R}..{7:R}{8}; sum now {9:R} (exact {10:R}); reachable {11:R}..{12:R} (in steps of the sum from now: {13:F1}..{14:F1}, wanted {15:F1}..{16:F1}); {17} of {18} vertices free",
					Mesh.Name, g.S, j, afW[j], (float)(fNow * fRcp), _Steps( (float)(fNow * fRcp), afW[j] ), fWantLo, fWantHi, bAny ? "" : " (none found)", fNow, fExact, fMin, fMax,
					(fMin - fExact) / fUlpS, (fMax - fExact) / fUlpS, ((double)fWantLo - fNow) / fUlpS, ((double)fWantHi - fNow) / fUlpS, nFree, Uses.Count );
			}
			s_bWide = false; s_bCell = false;
			g.Cand = new List<float[]>[g.P.Length];
		}
#endif

		// The mesh header's box: a side that the positions found miss by a little has a rigid vertex whose art position was
		// on it.  The vertex nearest the side that can be there (its other two coordinates a few steps round, its bone-space
		// position kept) is put on it, and any rigid vertex beyond the side brought inside...
		public static int BoxFitted, BoxLeft;
		static void _MeshBox( XbMesh Mesh, List<_Seg> Segs ) {
			float fSize = 0;
			for( int j = 0; j < 3; j++ ) fSize = Math.Max( fSize, Math.Max( Math.Abs( _afBoxMin[j] ), Math.Abs( _afBoxMax[j] ) ) );
			double fNear = 8 * _Ulp( fSize );
			for( int k = 0; k < 6; k++ ) {
				int j = k % 3;
				bool bMin = k < 3;
				float fWant = bMin ? _afBoxMin[j] : _afBoxMax[j];
				float fCur = bMin ? float.MaxValue : float.MinValue;
				foreach( _Seg g in Segs ) foreach( int i in g.Used ) fCur = bMin ? Math.Min( fCur, g.P[i][j] ) : Math.Max( fCur, g.P[i][j] );
				if( fCur == fWant ) continue;
				if( Math.Abs( (double)fCur - fWant ) > fNear ) { BoxLeft++; continue; }
				List<KeyValuePair<_Seg, int>> Moved = new List<KeyValuePair<_Seg, int>>();
				List<float[]> Old = new List<float[]>();
				// (q: the vertex with coordinate j at fAt, or anywhere not beyond the side when bInside; the nearest such)
				Func<_Seg, int, bool, bool> Put = ( g, i, bInside ) => {
					float[] p = g.P[i];
					float[] Best = null; int nBest = int.MaxValue;
					int j1 = (j + 1) % 3, j2 = (j + 2) % 3;
					// (inside: a few steps round where it is; else, BoxInward, from the side inward: where the coordinate is near
					// zero against the bone's translation, one bone-space float spans many model-space steps: gocff_crte's min y)
					List<float> Vals = new List<float>();
					if( !bInside ) Vals.Add( fWant );
					else {
						for( int d0 = -Reach; d0 <= Reach; d0++ ) Vals.Add( _Step( p[j], d0 ) );
						if( BoxInward > 0 ) for( int e = 0; e <= BoxInward; e++ ) Vals.Add( _Step( fWant, bMin ? e : -e ) );
					}
					for( int nV = 0; nV < Vals.Count; nV++ ) for( int d1 = -Reach; d1 <= Reach; d1++ ) for( int d2 = -Reach; d2 <= Reach; d2++ ) {
						int nD = (bInside ? (nV <= 2 * Reach ? Math.Abs( nV - Reach ) : Reach + 1 + nV) : 0) + Math.Abs( d1 ) + Math.Abs( d2 );
						if( nD >= nBest ) continue;
						float[] q = new float[3];
						q[j] = Vals[nV]; q[j1] = _Step( p[j1], d1 ); q[j2] = _Step( p[j2], d2 );
						if( bInside && (bMin ? q[j] < fWant : q[j] > fWant) ) continue;
						if( q[j1] < _afBoxMin[j1] || q[j1] > _afBoxMax[j1] || q[j2] < _afBoxMin[j2] || q[j2] > _afBoxMax[j2] ) continue;
						if( (p[j1] == _afBoxMin[j1] || p[j1] == _afBoxMax[j1]) && q[j1] != p[j1] ) continue;
						if( (p[j2] == _afBoxMin[j2] || p[j2] == _afBoxMax[j2]) && q[j2] != p[j2] ) continue;
						Vec3 b = Decompile.PasmToBone( g.M2B, new Vec3( q[0], q[1], q[2] ) );
						if( b.X != g.Bone[i].X || b.Y != g.Bone[i].Y || b.Z != g.Bone[i].Z ) continue;
						if( Allow != null && !Allow( g.S, i, q ) ) continue;
						Best = q; nBest = nD;
					}
					if( Best == null ) return false;
					Moved.Add( new KeyValuePair<_Seg, int>( g, i ) ); Old.Add( p );
					g.P[i] = Best;
					return true;
				};
				bool bOK = true;
				foreach( _Seg g in Segs ) {
					foreach( int i in g.Used ) {
						if( !(bMin ? g.P[i][j] < fWant : g.P[i][j] > fWant) ) continue;
						if( !g.Rigid || !Put( g, i, true ) ) { bOK = false; break; }
					}
					if( !bOK ) break;
				}
				if( bOK && !Segs.Any( g => g.Used.Any( i => g.P[i][j] == fWant ) ) ) {
					bOK = false;
					List<KeyValuePair<_Seg, int>> Near = new List<KeyValuePair<_Seg, int>>();
					foreach( _Seg g in Segs ) if( g.Rigid ) foreach( int i in g.Used ) if( Math.Abs( (double)g.P[i][j] - fWant ) <= fNear ) Near.Add( new KeyValuePair<_Seg, int>( g, i ) );
					foreach( KeyValuePair<_Seg, int> kv in Near.OrderBy( kv => Math.Abs( (double)kv.Key.P[kv.Value][j] - fWant ) ).Take( 64 ) ) {
						if( Put( kv.Key, kv.Value, false ) ) { bOK = true; break; }
					}
				}
#if LMTOOLS
				if( _bDiag ) Console.WriteLine( "  spherefit: {0} header box side {1}: {2:R} for {3:R}: {4} ({5} vertices moved)", Mesh.Name, k, fCur, fWant, bOK ? "put right" : "left", Moved.Count );
#endif
				if( !bOK ) {
					for( int n = Moved.Count - 1; n >= 0; n-- ) Moved[n].Key.P[Moved[n].Value] = Old[n];
					BoxLeft++;
					continue;
				}
				BoxFitted++;
				foreach( KeyValuePair<_Seg, int> kv in Moved ) kv.Key.Ape.Verts[kv.Value].Pos = new Vec3( kv.Key.P[kv.Value][0], kv.Key.P[kv.Value][1], kv.Key.P[kv.Value][2] );
			}
		}

		// The mesh header's sphere: the box's centre (the sides are BoxSnap's), the radius from the vertex furthest from it.
		// Where the box is right and the radius a step off, the furthest rigid vertex is put where it gives the radius...
		static void _MeshRadius( XbMesh Mesh, List<_Seg> Segs ) {
			List<Vec3> All = new List<Vec3>();
			foreach( _Seg g in Segs ) All.AddRange( _Corners( g ) );
			Vec3 Min, Max, c; float fR;
			PasmSphere.Mesh( All, out Min, out Max, out c, out fR );
			if( Min.X != Mesh.BoxMin.X || Min.Y != Mesh.BoxMin.Y || Min.Z != Mesh.BoxMin.Z || Max.X != Mesh.BoxMax.X || Max.Y != Mesh.BoxMax.Y || Max.Z != Mesh.BoxMax.Z ) return;
			Sphere W = Mesh.BoundSphere;
			if( c.X != W.Pos.X || c.Y != W.Pos.Y || c.Z != W.Pos.Z ) return;
			_cMesh = c; _fMeshR = W.Radius;
			if( fR != W.Radius ) {
				if( Math.Abs( _Steps( fR, W.Radius ) ) > 64 ) return;
				// (first with the near candidates; then, where they cannot, with the wide ones: gocff_lckr...)
				if( _MeshRadiusPass( Mesh, Segs, c, W, false ) ) return;
				if( WideMax > Reach && MeshRadiusWide ) {
					s_bWide = true;
					foreach( _Seg g in Segs ) g.Cand = new List<float[]>[g.P.Length];
					bool bWideOK = _MeshRadiusPass( Mesh, Segs, c, W, true );
					s_bWide = false;
					foreach( _Seg g in Segs ) g.Cand = new List<float[]>[g.P.Length];
					if( bWideOK ) { MeshFitted++; _bMeshBound = true; return; }
				}
				MeshLeft++;
				return;
			}
			// (right as it is: the first rigid vertex on the radius stays, the others stay within it)
			_bMeshBound = true;
			foreach( _Seg g in Segs ) {
				if( !g.Rigid ) continue;
				foreach( int i in g.Used ) if( _Rad( PasmSphere.Dist2( c, new Vec3( g.P[i][0], g.P[i][1], g.P[i][2] ) ) ) == W.Radius ) g.Frozen[i] = true;
			}
		}
		public static bool BigBoxFar = true;		// (a box segment over WideVerts: its sides with the wide candidates: --nobigboxfar)
		public static bool MeshRadiusWide = true;		// (the header radius tried with the wide candidates where the near ones cannot give it: --nomeshradwide)
		// (one try at the header radius: every vertex within it, one on it; true and written if it comes out right, else all put back)
		static bool _MeshRadiusPass( XbMesh Mesh, List<_Seg> Segs, Vec3 c, Sphere W, bool bWide ) {
				List<Vec3> All = new List<Vec3>();
				Vec3 Min, Max; float fR;
				// (every vertex within the radius, one on it)
				_bMeshBound = false;
				List<KeyValuePair<_Seg, int>> Over = new List<KeyValuePair<_Seg, int>>();
				_Seg gBest = null; int nBest = -1; float fBest = -1;
				foreach( _Seg g in Segs ) {
					foreach( int i in g.Used ) {
						float fD = PasmSphere.Dist2( c, new Vec3( g.P[i][0], g.P[i][1], g.P[i][2] ) );
						float fRad = _Rad( fD );
						if( fRad > W.Radius ) { if( !g.Rigid ) return false; Over.Add( new KeyValuePair<_Seg, int>( g, i ) ); }
						if( g.Rigid && Math.Abs( _Steps( fRad, W.Radius ) ) <= 64 && fD > fBest ) { fBest = fD; gBest = g; nBest = i; }
					}
				}
				List<KeyValuePair<_Seg, int>> Moved = new List<KeyValuePair<_Seg, int>>();
				List<float[]> Old = new List<float[]>();
				bool bOK = true, bOn = false;
				Func<_Seg, int, bool, bool> Put = ( g, i, bMust ) => {
					// (nearest candidate within the radius; bMust: on it)
					foreach( float[] q in bWide ? _DeepCands( g, i ) : _Cands( g, i ) ) {
						float fRad = _Rad( PasmSphere.Dist2( c, new Vec3( q[0], q[1], q[2] ) ) );
						if( bMust ? fRad != W.Radius : fRad > W.Radius ) continue;
						Moved.Add( new KeyValuePair<_Seg, int>( g, i ) ); Old.Add( g.P[i] );
						g.P[i] = (float[])q.Clone();
						if( fRad == W.Radius ) { bOn = true; g.Frozen[i] = true; }
						return true;
					}
					return false;
				};
				foreach( KeyValuePair<_Seg, int> kv in Over ) if( !Put( kv.Key, kv.Value, false ) ) { bOK = false; break; }
				if( bOK && !bOn ) {
					// (the furthest first, then any rigid vertex that near)
					List<KeyValuePair<_Seg, int>> Near = new List<KeyValuePair<_Seg, int>>();
					foreach( _Seg g in Segs ) if( g.Rigid ) foreach( int i in g.Used ) if( Math.Abs( _Steps( _Rad( PasmSphere.Dist2( c, new Vec3( g.P[i][0], g.P[i][1], g.P[i][2] ) ) ), W.Radius ) ) <= 64 ) Near.Add( new KeyValuePair<_Seg, int>( g, i ) );
					foreach( KeyValuePair<_Seg, int> kv in Near.OrderByDescending( kv => PasmSphere.Dist2( c, new Vec3( kv.Key.P[kv.Value][0], kv.Key.P[kv.Value][1], kv.Key.P[kv.Value][2] ) ) ).Take( 64 ) ) {
						if( Put( kv.Key, kv.Value, true ) ) break;
					}
				}
				if( bOK && bOn ) {
					All.Clear();
					foreach( _Seg g in Segs ) All.AddRange( _Corners( g ) );
					Vec3 c2;
					PasmSphere.Mesh( All, out Min, out Max, out c2, out fR );
					bOK = fR == W.Radius && Min.X == Mesh.BoxMin.X && Min.Y == Mesh.BoxMin.Y && Min.Z == Mesh.BoxMin.Z && Max.X == Mesh.BoxMax.X && Max.Y == Mesh.BoxMax.Y && Max.Z == Mesh.BoxMax.Z;
				} else bOK = false;
#if LMTOOLS
				if( _bDiag ) {
					Console.WriteLine( "  spherefit: {0} header radius{1}: {2} ({3} vertices moved; {4} over it, the furthest {5} steps, rigid {6})", Mesh.Name, bWide ? ", wide candidates" : "", bOK ? "put right" : "left", Moved.Count, Over.Count, gBest == null ? 0 : _Steps( _Rad( fBest ), W.Radius ), gBest != null );
					foreach( KeyValuePair<_Seg, int> kv in Over.Take( 8 ) ) {
						List<float[]> Cs = _Cands( kv.Key, kv.Value );
						long nMin = Cs.Min( q => _Steps( _Rad( PasmSphere.Dist2( c, new Vec3( q[0], q[1], q[2] ) ) ), W.Radius ) );
						Console.WriteLine( "    header radius: seg {0} vertex {1} ({2:R} {3:R} {4:R}): {5} candidates, nearest the radius {6} steps", kv.Key.S, kv.Value, kv.Key.P[kv.Value][0], kv.Key.P[kv.Value][1], kv.Key.P[kv.Value][2], Cs.Count, nMin );
						// (the bone-space position's whole preimage near it: every combination within 24 steps)
						_Seg g0 = kv.Key; int i0 = kv.Value; float[] p0 = g0.P[i0]; int nPre = 0; long nPreMin = long.MaxValue;
						for( int d0 = -24; d0 <= 24; d0++ ) for( int d1 = -24; d1 <= 24; d1++ ) for( int d2 = -24; d2 <= 24; d2++ ) {
							Vec3 q = new Vec3( _Step( p0[0], d0 ), _Step( p0[1], d1 ), _Step( p0[2], d2 ) );
							Vec3 b = Decompile.PasmToBone( g0.M2B, q );
							if( b.X != g0.Bone[i0].X || b.Y != g0.Bone[i0].Y || b.Z != g0.Bone[i0].Z ) continue;
							nPre++;
							long n = _Steps( _Rad( PasmSphere.Dist2( c, q ) ), W.Radius );
							if( n < nPreMin ) nPreMin = n;
							if( n <= 0 ) Console.WriteLine( "    header radius:     ({0:R} {1:R} {2:R}) steps {3} {4} {5}: radius {6}; box {7:R}..{8:R} {9:R}..{10:R} {11:R}..{12:R}", q.X, q.Y, q.Z, d0, d1, d2, n, _afBoxMin[0], _afBoxMax[0], _afBoxMin[1], _afBoxMax[1], _afBoxMin[2], _afBoxMax[2] );
						}
						Console.WriteLine( "    header radius:   within 24 steps: {0} model positions keep the bone position, nearest the radius {1} steps; bone ({2:R} {3:R} {4:R})", nPre, nPreMin, g0.Bone[i0].X, g0.Bone[i0].Y, g0.Bone[i0].Z );
					}
				}
#endif
				if( !bOK ) {
					for( int k = Moved.Count - 1; k >= 0; k-- ) { Moved[k].Key.P[Moved[k].Value] = Old[k]; Moved[k].Key.Frozen[Moved[k].Value] = false; }
					foreach( _Seg g in Segs ) g.Cand = new List<float[]>[g.P.Length];
					return false;
				}
				if( !bWide ) MeshFitted++;
				foreach( KeyValuePair<_Seg, int> kv in Moved ) kv.Key.Ape.Verts[kv.Value].Pos = new Vec3( kv.Key.P[kv.Value][0], kv.Key.P[kv.Value][1], kv.Key.P[kv.Value][2] );
				foreach( _Seg g in Segs ) g.Cand = new List<float[]>[g.P.Length];
				_bMeshBound = true;
				return true;
		}

		static float _Centre( _Seg g, int j, float fRcp ) {
			float f = 0;
			int[] S = g.Seq; float[][] P = g.P;
			for( int k = 0; k < S.Length; k++ ) f = (float)(f + P[S[k]][j]);
			return (float)(f * fRcp);
		}

		// The sphere round the corners' average: every vertex no further from the wanted centre than the radius allows, one
		// of them at it, and the sum in order the centre's...
		static bool _Average( _Seg g, Sphere W ) {
			float fRcp = IntelSse.Rcp( (float)g.Seq.Length );
			float[] afW = { W.Pos.X, W.Pos.Y, W.Pos.Z };
			float[] afC = { _Centre( g, 0, fRcp ), _Centre( g, 1, fRcp ), _Centre( g, 2, fRcp ) };
			float fSize = 0;
			foreach( int i in g.Used ) for( int j = 0; j < 3; j++ ) fSize = Math.Max( fSize, Math.Abs( g.P[i][j] ) );
			for( int j = 0; j < 3; j++ ) if( Math.Abs( (double)afC[j] - afW[j] ) > 64 * _Ulp( fSize ) ) {
#if LMTOOLS
				if( _bDiag ) Console.WriteLine( "    spherefit average: seg {0}: axis {1} {2} steps off, beyond 64 of the size's", g.S, j, _Steps( afC[j], afW[j] ) );
#endif
				return false;
			}
			// (the candidates the radius allows)
			List<float[]>[] C = new List<float[]>[g.P.Length];
			List<float[]>[] On = new List<float[]>[g.P.Length];
			double fProduct = 1;
			foreach( int i in g.Used ) {
				C[i] = new List<float[]>(); On[i] = new List<float[]>();
				foreach( float[] q in (g.Frozen[i] ? new List<float[]> { g.P[i] } : _Cands( g, i )) ) {
					float fRad = _Rad( PasmSphere.Dist2( W.Pos, new Vec3( q[0], q[1], q[2] ) ) );
					if( fRad > W.Radius ) continue;
					C[i].Add( q );
					if( fRad == W.Radius ) On[i].Add( q );
				}
				if( C[i].Count == 0 ) {
#if LMTOOLS
					if( _bDiag ) Console.WriteLine( "    spherefit average: seg {0}: vertex {1} has no candidate within the radius", g.S, i );
#endif
					return false;
				}
				fProduct *= C[i].Count;
			}
			Func<bool> Right = () => {
				Vec3 c; float fR; bool bBox;
				PasmSphere.Segment( _Corners( g ), out c, out fR, out bBox );
				return c.X == W.Pos.X && c.Y == W.Pos.Y && c.Z == W.Pos.Z && fR == W.Radius;
			};
			if( fProduct <= Exhaust ) {
				// (few enough: each combination, the nearest candidates first)
				int[] U = g.Used, anAt = new int[U.Length];
				foreach( int i in U ) g.P[i] = C[i][0];
				while( true ) {
					if( afW[0] == _Centre( g, 0, fRcp ) && afW[1] == _Centre( g, 1, fRcp ) && afW[2] == _Centre( g, 2, fRcp ) && Right() ) {
						foreach( int i in U ) g.P[i] = (float[])g.P[i].Clone();
						return true;
					}
					int k = 0;
					while( k < U.Length ) {
						if( ++anAt[k] < C[U[k]].Count ) { g.P[U[k]] = C[U[k]][anAt[k]]; break; }
						anAt[k] = 0; g.P[U[k]] = C[U[k]][0];
						k++;
					}
					if( k == U.Length ) return false;
				}
			}
			// (many: one vertex put on the radius, then the others moved until the sum fits)
			List<KeyValuePair<int, float[]>> Hit = new List<KeyValuePair<int, float[]>>();
			foreach( int i in g.Used.OrderByDescending( i => PasmSphere.Dist2( W.Pos, new Vec3( g.P[i][0], g.P[i][1], g.P[i][2] ) ) ) ) {
				foreach( float[] q in On[i].Take( 6 ) ) Hit.Add( new KeyValuePair<int, float[]>( i, q ) );
				if( Hit.Count >= 24 ) break;
			}
			float[][] Start = g.P.Select( p => p == null ? null : (float[])p.Clone() ).ToArray();
			// (single moves first; then, where those leave it, the same with pairs of moves: PairMoves)
			for( int nPass = 0; nPass < (PairMoves ? 2 : 1); nPass++ ) {
				int nHit = 0;
				foreach( KeyValuePair<int, float[]> h in Hit ) {
					g.P = Start.Select( p => p == null ? null : (float[])p.Clone() ).ToArray();
					// (a vertex now beyond the radius: to its nearest candidate within)
					foreach( int i in g.Used ) if( !C[i].Any( q => q[0] == g.P[i][0] && q[1] == g.P[i][1] && q[2] == g.P[i][2] ) ) g.P[i] = (float[])C[i][0].Clone();
					g.P[h.Key] = (float[])h.Value.Clone();
					if( _Sum( g, C, h.Key, afW, fRcp, 9000 + g.S * 31 + nHit, nPass == 1 ) && Right() ) return true;
					nHit++;
				}
			}
			return false;
		}

		// The sum of a segment's corners as its vertices are moved about: the corners' positions side by side and the sum before each, so a move is added
		// from its vertex's first corner on, and no further than where the sum past its last is the one before the move again...
		class _Runs {
			readonly int _n;
			readonly int[][] _At;			// (a vertex's corners)
			readonly float[] _X, _Pre;		// (by axis: _n and _n + 1 each)
			readonly float _fRcp;
			public _Runs( _Seg g, float fRcp ) {
				_n = g.Seq.Length; _fRcp = fRcp;
				_X = new float[_n * 3]; _Pre = new float[(_n + 1) * 3];
				List<int>[] A = new List<int>[g.P.Length];
				for( int k = 0; k < _n; k++ ) { int v = g.Seq[k]; if( A[v] == null ) A[v] = new List<int>(); A[v].Add( k ); }
				_At = A.Select( L => L == null ? null : L.ToArray() ).ToArray();
				Read( g );
			}
			public void Read( _Seg g ) {
				for( int k = 0; k < _n; k++ ) { float[] q = g.P[g.Seq[k]]; _X[k] = q[0]; _X[_n + k] = q[1]; _X[_n * 2 + k] = q[2]; }
				Keep( 0 );
			}
			public void Put( int v, float[] q ) { foreach( int k in _At[v] ) { _X[k] = q[0]; _X[_n + k] = q[1]; _X[_n * 2 + k] = q[2]; } }
			public int First( int v ) { return _At[v][0]; }
			public int Last( int v ) { return _At[v][_At[v].Length - 1]; }
			// (the centre with the corners as put, those before nLo and after nHi as kept)
			public unsafe float Centre( int j, int nLo, int nHi ) {
				fixed( float* pX = &_X[_n * j], pP = &_Pre[(_n + 1) * j] ) {
					float f = pP[nLo];
					int k = nLo;
					for( ; k <= nHi; k++ ) f = (float)(f + pX[k]);
					while( k < _n ) {
						if( f == pP[k] && f != 0 ) return (float)(pP[_n] * _fRcp);
						for( int nTo = Math.Min( _n, k + 8 ); k < nTo; k++ ) f = (float)(f + pX[k]);
					}
					return (float)(f * _fRcp);
				}
			}
			// (the corners as put are the ones to go on from, from nLo on)
			public void Keep( int nLo ) {
				for( int j = 0; j < 3; j++ ) {
					int x = _n * j, p = (_n + 1) * j;
					float f = nLo == 0 ? 0 : _Pre[p + nLo];
					for( int k = nLo; k < _n; k++ ) { _Pre[p + k] = f; f = (float)(f + _X[x + k]); }
					_Pre[p + _n] = f;
				}
			}
		}

		// The others moved among their candidates until the three sums give the centre...
		static bool _Sum( _Seg g, List<float[]>[] C, int nKeep, float[] afW, float fRcp, int nSeed, bool bPairs ) {
			float[] afC = { _Centre( g, 0, fRcp ), _Centre( g, 1, fRcp ), _Centre( g, 2, fRcp ) };
			Func<float[], long> Err = c => Math.Abs( _Steps( c[0], afW[0] ) ) + Math.Abs( _Steps( c[1], afW[1] ) ) + Math.Abs( _Steps( c[2], afW[2] ) );
			long nE = Err( afC );
			if( nE == 0 ) return true;
			int[] anFree = g.Used.Where( i => i != nKeep && !g.Frozen[i] && C[i].Count > 1 ).ToArray();
			if( anFree.Length == 0 ) return false;
			Random Rng = new Random( nSeed );
			// (a move that leaves the sums no further off is kept; now and then one that sets them back a little, so the search
			// does not stop a step short; the best positions met are those returned)
			float[][] Best = g.P.Select( p => p == null ? null : (float[])p.Clone() ).ToArray();
			long nBestE = nE;
			_Runs Sums = new _Runs( g, fRcp );
			for( int nTry = 0; nTry < Tries && nBestE != 0; nTry++ ) {
				int i = anFree[Rng.Next( anFree.Length )];
				float[] Old = g.P[i], New = C[i][Rng.Next( C[i].Count )];
				if( New[0] == Old[0] && New[1] == Old[1] && New[2] == Old[2] ) continue;
				// (every other try a second vertex moved with it: where a centre is near zero, one vertex's step is many of the
				// centre's, and only two moves that nearly cancel come near it...)
				int i2 = -1; float[] Old2 = null;
				if( bPairs && anFree.Length > 1 && (nTry & 1) != 0 ) {
					i2 = anFree[Rng.Next( anFree.Length )];
					if( i2 == i ) i2 = -1;
					else {
						Old2 = g.P[i2];
						float[] New2 = C[i2][Rng.Next( C[i2].Count )];
						if( New2[0] == Old2[0] && New2[1] == Old2[1] && New2[2] == Old2[2] ) i2 = -1;
						else g.P[i2] = New2;
					}
				}
				float[] afN = (float[])afC.Clone();
				g.P[i] = New;
				int nLo = Sums.First( i ), nHi = Sums.Last( i );
				Sums.Put( i, New );
				if( i2 >= 0 ) { Sums.Put( i2, g.P[i2] ); nLo = Math.Min( nLo, Sums.First( i2 ) ); nHi = Math.Max( nHi, Sums.Last( i2 ) ); }
				for( int j = 0; j < 3; j++ ) if( New[j] != Old[j] || (i2 >= 0 && g.P[i2][j] != Old2[j]) ) afN[j] = Sums.Centre( j, nLo, nHi );
				long nN = Err( afN );
				if( (nN == nE && afN[0] == afC[0] && afN[1] == afC[1] && afN[2] == afC[2]) || (nN > nE && !(nN <= nE + 2 + nE / 4 && Rng.Next( 16 ) == 0)) ) {
					g.P[i] = Old; Sums.Put( i, Old );
					if( i2 >= 0 ) { g.P[i2] = Old2; Sums.Put( i2, Old2 ); }
					continue;
				}
				Sums.Keep( nLo );
				nE = nN; afC = afN;
				if( nE < nBestE ) { nBestE = nE; foreach( int k in g.Used ) Best[k] = g.P[k]; }
			}
			foreach( int k in g.Used ) g.P[k] = Best[k];
			nE = nBestE;
			afC = new[] { _Centre( g, 0, fRcp ), _Centre( g, 1, fRcp ), _Centre( g, 2, fRcp ) };
			// (the pair pass: what is left, axis by axis with moves that change that coordinate only, so an axis put right stays
			// right; one or two such moves a try...)
			if( bPairs && nE != 0 ) {
				Sums.Read( g );
				for( int j = 0; j < 3; j++ ) {
					long nJ = Math.Abs( _Steps( afC[j], afW[j] ) );
					if( nJ == 0 ) continue;
					for( int nTry = 0; nTry < Tries && nJ != 0; nTry++ ) {
						int nMoves = 1 + (nTry & 1);
						int[] ai = new int[nMoves]; float[][] aOld = new float[nMoves][];
						int nDone = 0;
						for( int m = 0; m < nMoves; m++ ) {
							int i = anFree[Rng.Next( anFree.Length )];
							if( nDone > 0 && ai[0] == i ) continue;
							float[] Old = g.P[i];
							int j1 = (j + 1) % 3, j2 = (j + 2) % 3, nAxis = 0;
							List<float[]> Ci = C[i];
							float o0 = Old[j], o1 = Old[j1], o2 = Old[j2];
							for( int k = 0; k < Ci.Count; k++ ) { float[] q = Ci[k]; if( q[j] != o0 && q[j1] == o1 && q[j2] == o2 ) nAxis++; }
							if( nAxis == 0 ) continue;
							ai[nDone] = i; aOld[nDone] = Old; nDone++;
							int nPick = Rng.Next( nAxis );
							for( int k = 0; k < Ci.Count; k++ ) { float[] q = Ci[k]; if( q[j] != o0 && q[j1] == o1 && q[j2] == o2 && nPick-- == 0 ) { g.P[i] = q; break; } }
							Sums.Put( i, g.P[i] );
						}
						if( nDone == 0 ) continue;
						int nLo = Sums.First( ai[0] ), nHi = Sums.Last( ai[0] );
						if( nDone > 1 ) { nLo = Math.Min( nLo, Sums.First( ai[1] ) ); nHi = Math.Max( nHi, Sums.Last( ai[1] ) ); }
						float fN = Sums.Centre( j, nLo, nHi );
						long nN = Math.Abs( _Steps( fN, afW[j] ) );
						if( nN > nJ && !(nN <= nJ + 2 + nJ / 4 && Rng.Next( 16 ) == 0) ) { for( int m = nDone - 1; m >= 0; m-- ) { g.P[ai[m]] = aOld[m]; Sums.Put( ai[m], aOld[m] ); } continue; }
						Sums.Keep( nLo );
						nJ = nN; afC[j] = fN;
						if( nJ == 0 ) break;
					}
					if( nJ != 0 ) break;
				}
				nE = Err( afC );
				if( nE != 0 ) foreach( int k in g.Used ) g.P[k] = Best[k];
				afC = new[] { _Centre( g, 0, fRcp ), _Centre( g, 1, fRcp ), _Centre( g, 2, fRcp ) };
				nE = Err( afC );
			}
#if LMTOOLS
			if( _bDiag ) Console.WriteLine( "    spherefit sum: seg {0}: {1} free vertices of {2}, {3} candidates in all; steps left {4} {5} {6}", g.S, anFree.Length, g.Used.Length, anFree.Sum( i => C[i].Count ), _Steps( afC[0], afW[0] ), _Steps( afC[1], afW[1] ), _Steps( afC[2], afW[2] ) );
#endif
			foreach( int i in g.Used ) g.P[i] = (float[])g.P[i].Clone();
			return nE == 0;
		}

		// The box's sphere: sides a few steps from those found that give the centre and the radius, and that the vertices
		// can be put on and within...
		static bool _Box( _Seg g, Sphere W, bool bFar ) {
			float[] afLo = { float.MaxValue, float.MaxValue, float.MaxValue }, afHi = { float.MinValue, float.MinValue, float.MinValue };
			foreach( int i in g.Used ) for( int j = 0; j < 3; j++ ) { afLo[j] = Math.Min( afLo[j], g.P[i][j] ); afHi[j] = Math.Max( afHi[j], g.P[i][j] ); }
			float[] afW = { W.Pos.X, W.Pos.Y, W.Pos.Z };
			List<float[]>[] Pairs = new List<float[]>[3];
			for( int j = 0; j < 3; j++ ) {
				float fC = (float)(afLo[j] + (float)((float)(afHi[j] - afLo[j]) * 0.5f));
				if( Math.Abs( (double)fC - afW[j] ) > 6 * _Ulp( Math.Max( Math.Abs( afLo[j] ), Math.Abs( afHi[j] ) ) ) ) {
#if LMTOOLS
					if( _bDiag ) Console.WriteLine( "    spherefit box: seg {0}: axis {1} centre too far ({2} steps)", g.S, j, _Steps( fC, afW[j] ) );
#endif
					return false;
				}
				Pairs[j] = new List<float[]>();
				if( bFar ) {
					// (each side over the steps the vertices' candidates allow it, up to BoxSideMax: lo no lower than the lowest
					// candidate and no higher than the lowest vertex can go, hi alike; the pairs that give the centre, nearest first)
					float fLoMin = float.MaxValue, fLoMax = float.MaxValue, fHiMin = float.MinValue, fHiMax = float.MinValue;
					foreach( int i in g.Used ) {
						List<float[]> Cs = g.Frozen[i] ? new List<float[]> { g.P[i] } : _Cands( g, i );
						float fMin = g.P[i][j], fMax = g.P[i][j];
						foreach( float[] q in Cs ) { fMin = Math.Min( fMin, q[j] ); fMax = Math.Max( fMax, q[j] ); }
						fLoMin = Math.Min( fLoMin, fMin ); fLoMax = Math.Min( fLoMax, fMax );
						fHiMin = Math.Max( fHiMin, fMin ); fHiMax = Math.Max( fHiMax, fMax );
					}
					long nLo0 = Math.Max( _Steps( fLoMin, afLo[j] ), -BoxSideMax ), nLo1 = Math.Min( _Steps( fLoMax, afLo[j] ), BoxSideMax );
					long nHi0 = Math.Max( _Steps( fHiMin, afHi[j] ), -BoxSideMax ), nHi1 = Math.Min( _Steps( fHiMax, afHi[j] ), BoxSideMax );
					List<float[]> Far = new List<float[]>();
					// (cell: the sides at the values the candidates have, however many steps away: a vertex must be on each)
					bool bVals = false;
					if( s_bCell ) {
						SortedSet<float> LoV = new SortedSet<float> { afLo[j] }, HiV = new SortedSet<float> { afHi[j] };
						foreach( int i in g.Used ) {
							if( g.Frozen[i] ) continue;
							foreach( float[] q in _Cands( g, i ) ) { if( q[j] <= fLoMax ) LoV.Add( q[j] ); if( q[j] >= fHiMin ) HiV.Add( q[j] ); }
						}
						if( (long)LoV.Count * HiV.Count <= CellSidePairs ) {
							bVals = true;
							foreach( float fLo in LoV ) foreach( float fHi in HiV ) {
								long dLo = _Steps( fLo, afLo[j] ), dHi = _Steps( fHi, afHi[j] );
								if( fLo < _afBoxMin[j] || fHi > _afBoxMax[j] || fLo > fHi ) continue;
								if( (afLo[j] == _afBoxMin[j] && dLo != 0) || (afHi[j] == _afBoxMax[j] && dHi != 0) ) continue;
								if( (float)(fLo + (float)((float)(fHi - fLo) * 0.5f)) == afW[j] ) Far.Add( new[] { fLo, fHi, (float)(Math.Abs( dLo ) + Math.Abs( dHi )), (float)dLo, (float)dHi } );
							}
						}
					}
					if( !bVals ) for( long dLo = nLo0; dLo <= nLo1; dLo++ ) for( long dHi = nHi0; dHi <= nHi1; dHi++ ) {
						float fLo = _Step( afLo[j], (int)dLo ), fHi = _Step( afHi[j], (int)dHi );
						if( fLo < _afBoxMin[j] || fHi > _afBoxMax[j] || fLo > fHi ) continue;
						if( (afLo[j] == _afBoxMin[j] && dLo != 0) || (afHi[j] == _afBoxMax[j] && dHi != 0) ) continue;
						if( (float)(fLo + (float)((float)(fHi - fLo) * 0.5f)) == afW[j] ) Far.Add( new[] { fLo, fHi, (float)(Math.Abs( dLo ) + Math.Abs( dHi )), (float)dLo, (float)dHi } );
					}
					Pairs[j] = Far.OrderBy( x => x[2] ).ThenBy( x => x[3] ).ThenBy( x => x[4] ).Take( BoxSidePairs ).Select( x => new[] { x[0], x[1], x[2] } ).ToList();
				}
				else for( int nSum = 0; nSum <= 8; nSum++ ) for( int dLo = -4; dLo <= 4; dLo++ ) for( int dHi = -4; dHi <= 4; dHi++ ) {
					if( Math.Abs( dLo ) + Math.Abs( dHi ) != nSum ) continue;
					float fLo = _Step( afLo[j], dLo ), fHi = _Step( afHi[j], dHi );
					if( fLo < _afBoxMin[j] || fHi > _afBoxMax[j] ) continue;
					if( (afLo[j] == _afBoxMin[j] && dLo != 0) || (afHi[j] == _afBoxMax[j] && dHi != 0) ) continue;
					if( (float)(fLo + (float)((float)(fHi - fLo) * 0.5f)) == afW[j] ) Pairs[j].Add( new[] { fLo, fHi, nSum } );
				}
				if( Pairs[j].Count == 0 ) {
#if LMTOOLS
					if( _bDiag ) Console.WriteLine( "    spherefit box: seg {0}: axis {1}: no sides within 4 steps give the centre (lo {2:R}{3} hi {4:R}{5}, centre {6} steps)", g.S, j, afLo[j], afLo[j] == _afBoxMin[j] ? " =mesh" : "", afHi[j], afHi[j] == _afBoxMax[j] ? " =mesh" : "", _Steps( fC, afW[j] ) );
#endif
					return false;
				}
			}
			List<float[][]> Combos = new List<float[][]>();
			foreach( float[] x in Pairs[0] ) foreach( float[] y in Pairs[1] ) foreach( float[] z in Pairs[2] ) {
				float dx = (float)((float)(x[1] - x[0]) * 0.5f), dy = (float)((float)(y[1] - y[0]) * 0.5f), dz = (float)((float)(z[1] - z[0]) * 0.5f);
				if( (float)((double)PasmSphere.FastSqrt( (float)((double)dx * dx + (double)dy * dy + (double)dz * dz) ) * PasmSphere.FUDGE) != W.Radius ) continue;
				Combos.Add( new[] { x, y, z } );
			}
#if LMTOOLS
			if( _bDiag ) {
				Console.WriteLine( "    spherefit box: seg {0}: side pairs {1} {2} {3}, {4} give the radius", g.S, Pairs[0].Count, Pairs[1].Count, Pairs[2].Count, Combos.Count );
				// (each axis: how far the sides can go, by the vertices' candidates; the pairs that give the centre, as steps)
				for( int j = 0; j < 3; j++ ) {
					float fLoMin = float.MaxValue, fLoMax = float.MaxValue, fHiMin = float.MinValue, fHiMax = float.MinValue;
					foreach( int i in g.Used ) {
						List<float[]> Cs = g.Frozen[i] ? new List<float[]> { g.P[i] } : _Cands( g, i );
						float fMin = Cs.Min( q => q[j] ), fMax = Cs.Max( q => q[j] );
						fLoMin = Math.Min( fLoMin, fMin ); fLoMax = Math.Min( fLoMax, fMax );
						fHiMin = Math.Max( fHiMin, fMin ); fHiMax = Math.Max( fHiMax, fMax );
					}
					// (the vertices on the two sides: a step along j, the other two axes within Reach, that keeps the bone-space
					// position, ignoring the mesh's box; and whether the vertex is on a mesh box side)
					foreach( int nSide in new[] { 0, 1 } ) {
						float fS = nSide == 0 ? afLo[j] : afHi[j];
						foreach( int i in g.Used.Where( x => g.P[x][j] == fS ) ) {
							float[] p0 = g.P[i];
							string sFree = "";
							for( int d = -2; d <= 2; d++ ) {
								if( d == 0 ) continue;
								bool bAny = false;
								for( int d1 = -Reach; d1 <= Reach && !bAny; d1++ ) for( int d2 = -Reach; d2 <= Reach && !bAny; d2++ ) {
									float[] q = (float[])p0.Clone();
									q[j] = _Step( p0[j], d ); q[(j + 1) % 3] = _Step( p0[(j + 1) % 3], d1 ); q[(j + 2) % 3] = _Step( p0[(j + 2) % 3], d2 );
									Vec3 b = Decompile.PasmToBone( g.M2B, new Vec3( q[0], q[1], q[2] ) );
									if( b.X == g.Bone[i].X && b.Y == g.Bone[i].Y && b.Z == g.Bone[i].Z ) bAny = true;
								}
								if( bAny ) sFree += " " + d;
							}
							Console.WriteLine( "      seg {0} axis {1} {2} vertex {3} ({4:R} {5:R} {6:R}) bone ({7:R} {8:R} {9:R}): steps that keep the bone position:{10}{11}{12}", g.S, j, nSide == 0 ? "lo" : "hi", i, p0[0], p0[1], p0[2], g.Bone[i].X, g.Bone[i].Y, g.Bone[i].Z, sFree == "" ? " none" : sFree,
								p0[j] == _afBoxMin[j] ? "; on the mesh's min side" : "", p0[j] == _afBoxMax[j] ? "; on the mesh's max side" : "" );
						}
					}
					Console.WriteLine( "    spherefit box: seg {0} axis {1}: lo {2:R} can be {3}..{4} steps, hi {5:R} {6}..{7}; pairs {8}", g.S, j, afLo[j], _Steps( fLoMin, afLo[j] ), _Steps( fLoMax, afLo[j] ), afHi[j], _Steps( fHiMin, afHi[j] ), _Steps( fHiMax, afHi[j] ),
						string.Join( " ", Pairs[j].Select( x => _Steps( x[0], afLo[j] ) + "/" + _Steps( x[1], afHi[j] ) ) ) );
				}
			}
#endif
			float[][] Start = g.P.Select( p => p == null ? null : (float[])p.Clone() ).ToArray();
			int nTried = 0;
			foreach( float[][] B in Combos.OrderBy( b => b[0][2] + b[1][2] + b[2][2] ) ) {
				if( nTried++ >= 200 ) break;
				g.P = Start.Select( p => p == null ? null : (float[])p.Clone() ).ToArray();
				// (each vertex inside, as near where it was as can be)
				bool bOK = true;
				List<float[]>[] In = new List<float[]>[g.P.Length];
				foreach( int i in g.Used ) {
					In[i] = (g.Frozen[i] ? new List<float[]> { g.P[i] } : _Cands( g, i )).Where( q => q[0] >= B[0][0] && q[0] <= B[0][1] && q[1] >= B[1][0] && q[1] <= B[1][1] && q[2] >= B[2][0] && q[2] <= B[2][1] ).ToList();
					if( In[i].Count == 0 ) {
#if LMTOOLS
						if( _bDiag && nTried <= 3 ) Console.WriteLine( "    spherefit box: seg {0} try {1}: vertex {2} ({3:R} {4:R} {5:R}) cannot be inside", g.S, nTried, i, g.P[i][0], g.P[i][1], g.P[i][2] );
#endif
						bOK = false; break;
					}
					g.P[i] = (float[])In[i][0].Clone();
				}
				if( !bOK ) continue;
				// (each side with a vertex on it)
				for( int nPass = 0; nPass < 3 && bOK; nPass++ ) {
					for( int k = 0; k < 6 && bOK; k++ ) {
						int j = k % 3; float fSide = B[j][k / 3];
						if( g.Used.Any( i => g.P[i][j] == fSide ) ) continue;
						bool bPut = false;
						foreach( int i in g.Used.OrderBy( i => Math.Abs( (double)g.P[i][j] - fSide ) ) ) {
							// (one that leaves the other sides their vertices)
							foreach( float[] q in In[i] ) {
								if( q[j] != fSide ) continue;
								float[] Old = g.P[i];
								g.P[i] = (float[])q.Clone();
								bool bKept = true;
								for( int k2 = 0; k2 < 6 && bKept; k2++ ) {
									int j2 = k2 % 3; float f2 = B[j2][k2 / 3];
									if( Old[j2] == f2 && !g.Used.Any( x => g.P[x][j2] == f2 ) ) bKept = false;
								}
								if( bKept ) { bPut = true; break; }
								g.P[i] = Old;
							}
							if( bPut ) break;
						}
						if( !bPut ) {
#if LMTOOLS
							if( _bDiag && nTried <= 3 ) Console.WriteLine( "    spherefit box: seg {0} try {1}: no vertex can be on side {2} ({3:R})", g.S, nTried, k, fSide );
#endif
							bOK = false;
						}
					}
				}
				if( !bOK ) continue;
				Vec3 c; float fR; bool bBox;
				PasmSphere.Segment( _Corners( g ), out c, out fR, out bBox );
				if( c.X == W.Pos.X && c.Y == W.Pos.Y && c.Z == W.Pos.Z && fR == W.Radius ) return true;
			}
			return false;
		}
	}
}
