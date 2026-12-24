//////////////////////////////////////////////////////////////////////////////////////
// LightModel.cs - pasm's lightmap bake, direct light only, as a forward model: what a
//   set of lights, sky and ambient give each lightmap texel of a compiled world.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// From App/pasm2/LightMapping (Radiosity.cpp, LightingSolution.cpp, LightMapGen.cpp):
//   - a source light becomes colour x intensity, attenuation intensity 2.85 (m_fPointLightMult)
//     x radius (x 20 for a spot: PartitionWorld);
//   - omni/spot at a texel: E = att x colour x cos / (pi r^2), cut off outside a box of
//     half-size 2 x att around the light (per axis); spots x clamp((cos a - cos(outer/2)) /
//     (cos(inner/2) - cos(outer/2)), 0, 1); directional: colour x (L . n), unattenuated;
//   - cos uses the texel's interpolated vertex normal (TriNrml: -vDelta, then -V . N);
//   - shadows: a ray to the light (directional: far along it) blocked by any triangle not
//     coplanar with the texel's (within 0.001) whose plane is more than 0.1 from the start;
//   - sky: 26 directions (Hemisphere_afIco1, y and z swapped) each x intens / 26 x clamp(horiz
//     + (zenith - horiz) x dir.y) x cos, ray traced 10000 units;
//   - the texel: if |rgb| > 2 scaled to 2, clamped to 0-1, x 255 truncated; then floored at
//     the ambient light's colour x 0.5 x intensity x 255 (CLightMapTex::SetMinValue).
//   Not modelled: indirect light (DispenseLight's shooting), transparency masks in shadows,
//   area lights, edge blending.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/13/26 3DS port    Created.
// 12/03/26 3DS port    The 2003 pasm's rules (worker 1's simulator, 12/02): masks pass (1 - alpha) grey; placed
//                      objects cast with their .ape's NO_DRAW materials; duplicate lights dropped (FindLight);
//                      the 0.01 start (BaseTexel); the ambient minimum from lightmap lights only (AmbientFloor).
// 12/20/26 lmtools     PASMRASTER=1: samples at pasm's own texels (every texel a triangle touches, centre on its plane, first triangle owns it).
// 12/24/26 lmtools     With lmbake -source (PASMRASTER=1): the first triangle in the SOURCE's order owns a shared texel, and edge links
//                      follow that order too (LmSourceOrder), so "#! order" swaps can be forecast.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Unpasm {

	// A triangle soup with a bounding volume tree, for shadow rays...
	class LmBvh {
		public float[] T;				// 9 floats a triangle
		public float[] P;				// plane: nx, ny, nz, d (unit normal)
		public int[] Grp;				// each triangle's group (a world material or a placed object)
		public HashSet<int> Off;		// groups that don't block (null: all block)
		public int Count;
		// Transparency masks (pasm's ZMask): each triangle's mask (-1: none, it blocks) and its base UVs (6 a
		// triangle); per mask, what a ray through it keeps (MaskThrough). pasm means to read the mask's alpha where the
		// ray crosses, but CLightMapTex::GetColor truncates the 0-1 UV FindUVIntersect gives it without scaling it to
		// the texture (the scaling is commented out), so it always reads texel (0, 0) of the image as its TGA loader
		// leaves it: CTgaFileLoader flips a bottom-up file top-down (FlipImage), so that is the image's TOP-left texel
		// (until 11/18 this took the bottom-left: we07's wall art, clear there and faintly coloured at the top, let
		// all light through here and none in pasm). A mask whose corner is opaque blocks like any surface; any other
		// keeps 1 - the corner's alpha in every channel, grey: the 2003 pasm.exe multiplies by (1 - alpha) only, with no
		// corner colour and no material tint (worker 1's simulator against pasm's own TGAs, 12/02: we07's lmfit002 through
		// the two-sided tecr_wall03 is 0.6 x 0.6 of it in pasm, where the corner colour would leave 0.003). The source's
		// rule (Radiosity.cpp 3293-3297: x the corner's colour, TGA bytes as they lie (B, G, R), x m_vMulClr), which this
		// used until 12/03, is MaskTint (MaskRGB, 3 a mask; MaskThrough is their mean, for callers after one number).
		// Which materials have a mask at all is the compiled ZMask: pasm's compiler writes it from the same
		// nTransparencyMask its lightmapper uses (KongDef.cpp SetShaderTypes: APE shaders 1, 2, 5, 7, 8, 10, 12, 16, 29,
		// 30 only; MLMaterial.cpp 838), so a mask texture on any other shader already blocks here...
		public int[] MaskOf;
		public float[] MaskUV;
		public List<XbTex> Masks = new List<XbTex>();
		public List<double> MaskThrough = new List<double>();
		public List<double> MaskRGB = new List<double>();
		public List<bool> MaskLocal = new List<bool>();		// (the texel came from the local TGA, not the master's texture)
		public static bool MaskBottomLeft;			// (test: the corner read before 11/18)
		public static bool MaskTint;				// (test: the corner colour x tint rule used until 12/03, pasm3's source)
		public static bool NoMasks, NoEdgeRule;		// (tests: masks block as solid; edge neighbours block)
		float[] _B;						// node bounds, 6 a node
		int[] _L, _R, _S, _C;			// children (-1 = leaf), leaf start and count
		int[] _Order;
		int _nNodes;

		public LmBvh( List<float> Tris, List<int> Groups = null, List<int> TriMasks = null, List<float> TriMaskUVs = null ) {
			T = Tris.ToArray();
			Count = T.Length / 9;
			Grp = Groups != null ? Groups.ToArray() : new int[Count];
			MaskOf = TriMasks != null && TriMasks.Count == Count ? TriMasks.ToArray() : Enumerable.Repeat( -1, Count ).ToArray();
			MaskUV = TriMaskUVs != null && TriMaskUVs.Count == Count * 6 ? TriMaskUVs.ToArray() : new float[Count * 6];
			P = new float[Count * 4];
			for( int i = 0; i < Count; i++ ) {
				int n = i * 9;
				double ax = T[n + 3] - T[n], ay = T[n + 4] - T[n + 1], az = T[n + 5] - T[n + 2];
				double bx = T[n + 6] - T[n], by = T[n + 7] - T[n + 1], bz = T[n + 8] - T[n + 2];
				double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, l = Math.Sqrt( nx * nx + ny * ny + nz * nz );
				if( l > 0 ) { nx /= l; ny /= l; nz /= l; } else { ny = 1; }
				P[i * 4] = (float)nx; P[i * 4 + 1] = (float)ny; P[i * 4 + 2] = (float)nz;
				P[i * 4 + 3] = (float)-(nx * T[n] + ny * T[n + 1] + nz * T[n + 2]);
			}
			_Order = Enumerable.Range( 0, Count ).ToArray();
			int nMax = Math.Max( 1, Count * 2 );
			_B = new float[nMax * 6]; _L = new int[nMax]; _R = new int[nMax]; _S = new int[nMax]; _C = new int[nMax];
			float[] aC = new float[Count * 3];
			for( int i = 0; i < Count; i++ ) for( int k = 0; k < 3; k++ ) aC[i * 3 + k] = (T[i * 9 + k] + T[i * 9 + 3 + k] + T[i * 9 + 6 + k]) / 3;
			_nNodes = 0;
			if( Count > 0 ) _Build( 0, Count, aC );
		}

		int _Build( int nStart, int nCount, float[] aC ) {
			int nNode = _nNodes++;
			float[] b = { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue };
			for( int i = nStart; i < nStart + nCount; i++ ) {
				int t = _Order[i] * 9;
				for( int v = 0; v < 3; v++ ) for( int k = 0; k < 3; k++ ) {
					float f = T[t + v * 3 + k];
					if( f < b[k] ) b[k] = f;
					if( f > b[3 + k] ) b[3 + k] = f;
				}
			}
			Array.Copy( b, 0, _B, nNode * 6, 6 );
			if( nCount <= 4 ) { _L[nNode] = -1; _S[nNode] = nStart; _C[nNode] = nCount; return nNode; }
			// (split at the median centroid on the longest axis)
			float[] cb = { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue };
			for( int i = nStart; i < nStart + nCount; i++ ) for( int k = 0; k < 3; k++ ) {
				float f = aC[_Order[i] * 3 + k];
				if( f < cb[k] ) cb[k] = f;
				if( f > cb[3 + k] ) cb[3 + k] = f;
			}
			int nAxis = 0;
			for( int k = 1; k < 3; k++ ) if( cb[3 + k] - cb[k] > cb[3 + nAxis] - cb[nAxis] ) nAxis = k;
			Array.Sort( _Order, nStart, nCount, Comparer<int>.Create( ( x, y ) => aC[x * 3 + nAxis].CompareTo( aC[y * 3 + nAxis] ) ) );
			int nHalf = nCount / 2;
			int l = _Build( nStart, nHalf, aC );
			int r = _Build( nStart + nHalf, nCount - nHalf, aC );
			_L[nNode] = l; _R[nNode] = r;
			return nNode;
		}

		// Is the segment from o to o + d x [tmin, tmax] blocked, as pasm's RayTrace decides it?  op = the origin
		// triangle's plane (coplanar triangles don't block)...
		public bool Blocked( double ox, double oy, double oz, double dx, double dy, double dz, double tMin, double tMax, float[] op ) {
			return Transmit( ox, oy, oz, dx, dy, dz, tMin, tMax, op, null ) <= 0;
		}

		// How much of a ray gets through the segment, as pasm's RayTrace has it (Radiosity.cpp): a triangle that shares
		// an edge with the origin triangle oTri (its corners, 9 doubles; null: no such rule) never blocks (pasm's test
		// of their normals compares the origin with itself, so it always passes); a triangle with a transparency mask
		// keeps 1 - the mask's alpha where the ray crosses it and the ray goes on; any other hit stops it (0)...
		public double Transmit( double ox, double oy, double oz, double dx, double dy, double dz, double tMin, double tMax, float[] op, double[] oTri ) {
			double fR, fG, fB;
			return Transmit( ox, oy, oz, dx, dy, dz, tMin, tMax, op, oTri, out fR, out fG, out fB );
		}

		// The same, with what is left of each colour of the light (the masks' tints; all 0 when blocked)...
		public double Transmit( double ox, double oy, double oz, double dx, double dy, double dz, double tMin, double tMax, float[] op, double[] oTri, out double fR, out double fG, out double fB ) {
			fR = fG = fB = 1;
			if( Count == 0 ) return 1;
			double fThrough = 1;
			double ix = 1 / (dx == 0 ? 1e-30 : dx), iy = 1 / (dy == 0 ? 1e-30 : dy), iz = 1 / (dz == 0 ? 1e-30 : dz);
			int[] Stack = new int[128];
			int nSp = 0;
			Stack[nSp++] = 0;
			while( nSp > 0 ) {
				int n = Stack[--nSp];
				int b = n * 6;
				double t0 = tMin, t1 = tMax, a, c;
				a = (_B[b] - ox) * ix; c = (_B[b + 3] - ox) * ix; if( a > c ) { double s = a; a = c; c = s; } if( a > t0 ) t0 = a; if( c < t1 ) t1 = c; if( t0 > t1 ) continue;
				a = (_B[b + 1] - oy) * iy; c = (_B[b + 4] - oy) * iy; if( a > c ) { double s = a; a = c; c = s; } if( a > t0 ) t0 = a; if( c < t1 ) t1 = c; if( t0 > t1 ) continue;
				a = (_B[b + 2] - oz) * iz; c = (_B[b + 5] - oz) * iz; if( a > c ) { double s = a; a = c; c = s; } if( a > t0 ) t0 = a; if( c < t1 ) t1 = c; if( t0 > t1 ) continue;
				if( _L[n] >= 0 ) {
					if( nSp + 2 > Stack.Length ) Array.Resize( ref Stack, Stack.Length * 2 );
					Stack[nSp++] = _L[n]; Stack[nSp++] = _R[n];
					continue;
				}
				for( int i = _S[n]; i < _S[n] + _C[n]; i++ ) {
					int t = _Order[i];
					if( Off != null && Off.Contains( Grp[t] ) ) continue;
					double u;
					if( !_HitAt( t, ox, oy, oz, dx, dy, dz, tMin, tMax, op, out u ) ) continue;
					if( oTri != null && !NoEdgeRule && _EdgeNeighbour( t, oTri ) ) continue;
					if( MaskOf[t] < 0 || NoMasks ) { fR = fG = fB = 0; return 0; }
					int nM = MaskOf[t];
					fThrough *= MaskThrough[nM];
					fR *= MaskRGB[nM * 3]; fG *= MaskRGB[nM * 3 + 1]; fB *= MaskRGB[nM * 3 + 2];
					if( fThrough <= 0 ) { fR = fG = fB = 0; return 0; }
				}
			}
			return fThrough;
		}

		// pasm's edge links (LightingSolution.cpp BuildConnectivityData, the !LMCONNECTIVITY_FAST loop, and EdgeMatch in
		// LightingSolution.h): one link an edge (pEdgeTri[0..2]), the triangles taken in list order, each later triangle
		// that shares two corners (within LS_VE_EPS 0.01 on each axis) overwriting the edge's link on both, and a triangle
		// collecting no more once it has three matches. RayTrace skips a triangle only when one of ITS links is the origin
		// triangle, so where three or more triangles meet on an edge (a glass panel on a floor rib's top edge, we02's
		// tunnel) most of them still block: the any-shared-edge rule (_SharesEdge) let we02's tecf_glas01 pass whole to
		// the ribs' end faces (twice pasm's light there). The list order here is the master's (volumes, materials,
		// clusters), pasm's is its Kong meshes' (the source's), so on such an edge the link that survives can differ...
		public int[] Slot;										// 3 a triangle: its edges' linked triangle, -1 none
		public Dictionary<double[], int> OrigIdx;				// a sample's triangle (LmScene.TriData) -> its index here
		public static bool SimpleEdges;							// (test: any triangle sharing an edge, as before 12/23)
		public void PasmEdges( long[] Order = null ) {
			// (Order: each triangle's place in pasm's list, ties by index; null: the index alone. Pos is its rank, At the inverse)
			int[] At = Enumerable.Range( 0, Count ).ToArray();
			if( Order != null ) At = At.OrderBy( t => Order[t] ).ThenBy( t => t ).ToArray();
			int[] Pos = new int[Count];
			for( int r = 0; r < Count; r++ ) Pos[At[r]] = r;
			Slot = Enumerable.Repeat( -1, Count * 3 ).ToArray();
			int[] nM = new int[Count];
			const double EPS = 0.01;
			var Cells = new Dictionary<long, List<int>>();
			Func<double, long> Q = f => (long)Math.Floor( f / EPS );
			Func<long, long, long, long> Key = ( x, y, z ) => ((x & 0x1fffff) << 42) | ((y & 0x1fffff) << 21) | (z & 0x1fffff);
			for( int t = 0; t < Count; t++ ) for( int v = 0; v < 3; v++ ) {
				long k = Key( Q( T[t * 9 + v * 3] ), Q( T[t * 9 + v * 3 + 1] ), Q( T[t * 9 + v * 3 + 2] ) );
				List<int> L; if( !Cells.TryGetValue( k, out L ) ) Cells[k] = L = new List<int>();
				if( L.Count == 0 || L[L.Count - 1] != t ) L.Add( t );
			}
			Func<int, int, int, int, bool> Eq = ( a, va, b, vb ) => Math.Abs( T[a * 9 + va * 3] - T[b * 9 + vb * 3] ) < EPS &&
				Math.Abs( T[a * 9 + va * 3 + 1] - T[b * 9 + vb * 3 + 1] ) < EPS && Math.Abs( T[a * 9 + va * 3 + 2] - T[b * 9 + vb * 3 + 2] ) < EPS;
			Func<int, int, int> Edge = ( a, b ) => (a == 0 && b == 1) || (a == 1 && b == 0) ? 0 : (a == 1 && b == 2) || (a == 2 && b == 1) ? 1 : 2;
			var Cand = new SortedSet<int>();
			for( int r = 0; r < Count; r++ ) {
				int i = At[r];
				Cand.Clear();
				for( int v = 0; v < 3; v++ ) {
					long x = Q( T[i * 9 + v * 3] ), y = Q( T[i * 9 + v * 3 + 1] ), z = Q( T[i * 9 + v * 3 + 2] );
					for( long dx = -1; dx <= 1; dx++ ) for( long dy = -1; dy <= 1; dy++ ) for( long dz = -1; dz <= 1; dz++ ) {
						List<int> L; if( !Cells.TryGetValue( Key( x + dx, y + dy, z + dz ), out L ) ) continue;
						foreach( int j in L ) if( Pos[j] > r ) Cand.Add( Pos[j] );
					}
				}
				foreach( int rj in Cand ) {
					int j = At[rj];
					if( nM[i] >= 3 ) break;
					// (EdgeMatch: the first two of i's corners that equal some corner of j)
					int nNum = 0; int[] mA = new int[2], mB = new int[2];
					for( int a = 0; a < 3 && nNum < 2; a++ ) for( int b = 0; b < 3; b++ ) { if( Eq( i, a, j, b ) ) { mA[nNum] = a; mB[nNum] = b; nNum++; break; } }
					if( nNum != 2 ) continue;
					Slot[i * 3 + Edge( mA[0], mA[1] )] = j; nM[i]++;
					Slot[j * 3 + Edge( mB[0], mB[1] )] = i; nM[j]++;
				}
			}
		}
		bool _EdgeNeighbour( int t, double[] o ) {
			int k;
			if( SimpleEdges || Slot == null || OrigIdx == null || !OrigIdx.TryGetValue( o, out k ) ) return _SharesEdge( t, o );
			return Slot[t * 3] == k || Slot[t * 3 + 1] == k || Slot[t * 3 + 2] == k;
		}

		bool _SharesEdge( int t, double[] o ) {
			int n = t * 9, nShared = 0;
			for( int v = 0; v < 3; v++ ) {
				for( int w = 0; w < 3; w++ ) {
					if( Math.Abs( T[n + v * 3] - o[w * 3] ) < 0.001 && Math.Abs( T[n + v * 3 + 1] - o[w * 3 + 1] ) < 0.001 && Math.Abs( T[n + v * 3 + 2] - o[w * 3 + 2] ) < 0.001 ) { nShared++; break; }
				}
			}
			return nShared >= 2;
		}

		bool _HitAt( int t, double ox, double oy, double oz, double dx, double dy, double dz, double tMin, double tMax, float[] op, out double u ) {
			u = 0;
			int p = t * 4;
			double fDenom = P[p] * dx + P[p + 1] * dy + P[p + 2] * dz;
			if( fDenom == 0 ) return false;
			double fDist = P[p + 3] + P[p] * ox + P[p + 1] * oy + P[p + 2] * oz;
			if( Math.Abs( fDist ) <= 0.1 ) return false;
			u = -fDist / fDenom;
			if( u < tMin || u >= tMax ) return false;
			return _Hit( t, ox, oy, oz, dx, dy, dz, tMin, tMax, op );
		}

		// The group of a triangle blocking the segment outright (any one), ignoring group nIgnore and the Off groups and,
		// as Transmit, the origin triangle's edge neighbours (oTri) and masks that let light through; -1 if none...
		public int Blocker( double ox, double oy, double oz, double dx, double dy, double dz, double tMin, double tMax, float[] op, int nIgnore, double[] oTri = null ) {
			if( Count == 0 ) return -1;
			double ix = 1 / (dx == 0 ? 1e-30 : dx), iy = 1 / (dy == 0 ? 1e-30 : dy), iz = 1 / (dz == 0 ? 1e-30 : dz);
			int[] Stack = new int[128];
			int nSp = 0;
			Stack[nSp++] = 0;
			while( nSp > 0 ) {
				int n = Stack[--nSp];
				int b = n * 6;
				double t0 = tMin, t1 = tMax, a, c;
				a = (_B[b] - ox) * ix; c = (_B[b + 3] - ox) * ix; if( a > c ) { double s = a; a = c; c = s; } if( a > t0 ) t0 = a; if( c < t1 ) t1 = c; if( t0 > t1 ) continue;
				a = (_B[b + 1] - oy) * iy; c = (_B[b + 4] - oy) * iy; if( a > c ) { double s = a; a = c; c = s; } if( a > t0 ) t0 = a; if( c < t1 ) t1 = c; if( t0 > t1 ) continue;
				a = (_B[b + 2] - oz) * iz; c = (_B[b + 5] - oz) * iz; if( a > c ) { double s = a; a = c; c = s; } if( a > t0 ) t0 = a; if( c < t1 ) t1 = c; if( t0 > t1 ) continue;
				if( _L[n] >= 0 ) {
					if( nSp + 2 > Stack.Length ) Array.Resize( ref Stack, Stack.Length * 2 );
					Stack[nSp++] = _L[n]; Stack[nSp++] = _R[n];
					continue;
				}
				for( int i = _S[n]; i < _S[n] + _C[n]; i++ ) {
					int t = _Order[i];
					int g = Grp[t];
					if( g == nIgnore || (Off != null && Off.Contains( g )) ) continue;
					if( !_Hit( t, ox, oy, oz, dx, dy, dz, tMin, tMax, op ) ) continue;
					if( oTri != null && !NoEdgeRule && _EdgeNeighbour( t, oTri ) ) continue;
					if( MaskOf[t] >= 0 && !NoMasks && MaskThrough[MaskOf[t]] > 0 ) continue;
					return g;
				}
			}
			return -1;
		}

		// Every triangle the segment crosses that Transmit would count (not Off, not an edge neighbour of oTri), as
		// { group, mask or -1 }: what lmbake -why lists when light gets through only in part...
		public List<int[]> Hits( double ox, double oy, double oz, double dx, double dy, double dz, double tMin, double tMax, float[] op, double[] oTri ) {
			List<int[]> L = new List<int[]>();
			for( int t = 0; t < Count; t++ ) {
				if( Off != null && Off.Contains( Grp[t] ) ) continue;
				if( !_Hit( t, ox, oy, oz, dx, dy, dz, tMin, tMax, op ) ) continue;
				if( oTri != null && !NoEdgeRule && _EdgeNeighbour( t, oTri ) ) continue;
				L.Add( new[] { Grp[t], NoMasks ? -1 : MaskOf[t] } );
			}
			return L;
		}

		bool _Hit( int t, double ox, double oy, double oz, double dx, double dy, double dz, double tMin, double tMax, float[] op ) {
			int p = t * 4;
			double fDenom = P[p] * dx + P[p + 1] * dy + P[p + 2] * dz;
			if( fDenom == 0 ) return false;
			double fDist = P[p + 3] + P[p] * ox + P[p + 1] * oy + P[p + 2] * oz;
			if( Math.Abs( fDist ) <= 0.1 ) return false;
			double u = -fDist / fDenom;
			if( u < tMin || u >= tMax ) return false;
			int n = t * 9;
			double px = ox + dx * u, py = oy + dy * u, pz = oz + dz * u;
			// (inside: the point on the same side of all three edges)
			double s0 = _Edge( n, 0, 3, px, py, pz, p ), s1 = _Edge( n, 3, 6, px, py, pz, p ), s2 = _Edge( n, 6, 0, px, py, pz, p );
			if( !((s0 >= 0 && s1 >= 0 && s2 >= 0) || (s0 <= 0 && s1 <= 0 && s2 <= 0)) ) return false;
			if( op != null ) {
				bool bCoplanar = true;
				for( int v = 0; v < 3 && bCoplanar; v++ ) {
					if( Math.Abs( op[0] * T[n + v * 3] + op[1] * T[n + v * 3 + 1] + op[2] * T[n + v * 3 + 2] + op[3] ) > 0.001 ) bCoplanar = false;
				}
				if( bCoplanar ) return false;
			}
			return true;
		}

		double _Edge( int n, int a, int b, double px, double py, double pz, int p ) {
			double ex = T[n + b] - T[n + a], ey = T[n + b + 1] - T[n + a + 1], ez = T[n + b + 2] - T[n + a + 2];
			double qx = px - T[n + a], qy = py - T[n + a + 1], qz = pz - T[n + a + 2];
			double cx = ey * qz - ez * qy, cy = ez * qx - ex * qz, cz = ex * qy - ey * qx;
			return cx * P[p] + cy * P[p + 1] + cz * P[p + 2];
		}
	}

	// pasm's triangle order, from the source .wld (lmbake -source with PASMRASTER=1): CLightMapGen::AddVolumeKongMesh feeds
	// m_TriangleList volume by volume, each volume's Kong mesh by segment, material and triangle, so where triangles share
	// texels the first in that order owns them (Radiosity.cpp Rasterize: TriNrml and the lights act where *pMask == 0, then
	// set it), and BuildConnectivityData links edges in the same order. The master's compiled order (materials, clusters,
	// strips) can differ inside a material: the data file's "#! order" lines set the source's. Each compiled triangle is
	// found in the source by its corners (0.01 grid; among equal corner sets the same texture, then the nearest vertex
	// normals, each source triangle used once), else as the source triangle its centre lies in (a piece pasm clipped at a
	// volume boundary), else it keeps the place after the compiled triangle before it...
	class LmSourceOrder {
		readonly List<Vec3[]> _P = new List<Vec3[]>(), _N = new List<Vec3[]>();
		readonly List<string> _Tex = new List<string>();
		readonly List<double[]> _Plane = new List<double[]>();
		readonly Dictionary<string, List<int>> _ByKey = new Dictionary<string, List<int>>();
		readonly Dictionary<string, List<int>> _Grid = new Dictionary<string, List<int>>();
		HashSet<int> _Used = new HashSet<int>();
		const double CELL = 10;
		public int Matched, Contained, Missed;
		public int Count { get { return _P.Count; } }

		public static string TexKey( string s ) {
			if( string.IsNullOrEmpty( s ) ) return "";
			s = s.ToLowerInvariant();
			int n = s.LastIndexOf( '.' );
			return n > 0 ? s.Substring( 0, n ) : s;
		}
		static string _Key( Vec3[] p ) {
			return string.Join( "|", p.Select( q => string.Format( CultureInfo.InvariantCulture, "{0},{1},{2}", Math.Round( q.X * 100 ), Math.Round( q.Y * 100 ), Math.Round( q.Z * 100 ) ) ).OrderBy( x => x, StringComparer.Ordinal ) );
		}

		public LmSourceOrder( ApeFile f ) {
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string sTex = TexKey( m.Layers.Count > 0 ? m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] : null );
				for( long i = m.FirstIndex; i + 2 < (long)m.FirstIndex + m.NumIndices; i += 3 ) {
					Vec3[] P = new Vec3[3], N = new Vec3[3];
					for( int c = 0; c < 3; c++ ) { ApeVert v = sg.Verts[(int)sg.Indices[(int)(i + c)]]; P[c] = v.Pos; N[c] = v.Norm; }
					int k = _P.Count;
					_P.Add( P ); _N.Add( N ); _Tex.Add( sTex );
					double e1x = P[1].X - P[0].X, e1y = P[1].Y - P[0].Y, e1z = P[1].Z - P[0].Z, e2x = P[2].X - P[0].X, e2y = P[2].Y - P[0].Y, e2z = P[2].Z - P[0].Z;
					double nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x, l = Math.Sqrt( nx * nx + ny * ny + nz * nz );
					_Plane.Add( l > 1e-12 ? new[] { nx / l, ny / l, nz / l } : null );
					string sKey = _Key( P );
					List<int> L; if( !_ByKey.TryGetValue( sKey, out L ) ) _ByKey[sKey] = L = new List<int>();
					L.Add( k );
					if( _Plane[k] == null ) continue;
					int x0 = (int)Math.Floor( P.Min( p => p.X ) / CELL ), x1 = (int)Math.Floor( P.Max( p => p.X ) / CELL );
					int y0 = (int)Math.Floor( P.Min( p => p.Y ) / CELL ), y1 = (int)Math.Floor( P.Max( p => p.Y ) / CELL );
					int z0 = (int)Math.Floor( P.Min( p => p.Z ) / CELL ), z1 = (int)Math.Floor( P.Max( p => p.Z ) / CELL );
					for( int gx = x0; gx <= x1; gx++ ) for( int gy = y0; gy <= y1; gy++ ) for( int gz = z0; gz <= z1; gz++ ) {
						string sCell = gx + "," + gy + "," + gz;
						if( !_Grid.TryGetValue( sCell, out L ) ) _Grid[sCell] = L = new List<int>();
						L.Add( k );
					}
				}
			}
		}

		// (a new pass: every source triangle unused again)
		public void Reset() { _Used = new HashSet<int>(); Matched = Contained = Missed = 0; }

		bool _Inside( int k, double cx, double cy, double cz ) {
			Vec3[] P = _P[k]; double[] n = _Plane[k];
			if( n == null || Math.Abs( n[0] * (cx - P[0].X) + n[1] * (cy - P[0].Y) + n[2] * (cz - P[0].Z) ) > 0.02 ) return false;
			for( int j = 0; j < 3; j++ ) {
				Vec3 a = P[j], b = P[(j + 1) % 3];
				double ex = b.X - a.X, ey = b.Y - a.Y, ez = b.Z - a.Z, wx = cx - a.X, wy = cy - a.Y, wz = cz - a.Z;
				double fLen = Math.Sqrt( ex * ex + ey * ey + ez * ez ) + 1e-12;
				if( ((ey * wz - ez * wy) * n[0] + (ez * wx - ex * wz) * n[1] + (ex * wy - ey * wx) * n[2]) / fLen < -0.01 ) return false;
			}
			return true;
		}

		// The source index of a compiled triangle (corners, their normals or null, its texture), -1 if none...
		public int Find( Vec3[] p, Vec3[] n, string sTex ) {
			sTex = TexKey( sTex );
			List<int> L;
			if( _ByKey.TryGetValue( _Key( p ), out L ) ) {
				int nBest = -1; double fBest = double.MaxValue;
				foreach( int k in L ) {
					double f = (_Used.Contains( k ) ? 1000 : 0) + (_Tex[k] == sTex ? 0 : 100);
					if( n != null ) {
						for( int c = 0; c < 3; c++ ) {
							// (the source corner at this corner's place)
							int j = 0; double fD = double.MaxValue;
							for( int q = 0; q < 3; q++ ) { double d = Math.Abs( _P[k][q].X - p[c].X ) + Math.Abs( _P[k][q].Y - p[c].Y ) + Math.Abs( _P[k][q].Z - p[c].Z ); if( d < fD ) { fD = d; j = q; } }
							f += Math.Abs( _N[k][j].X - n[c].X ) + Math.Abs( _N[k][j].Y - n[c].Y ) + Math.Abs( _N[k][j].Z - n[c].Z );
						}
					}
					if( f < fBest ) { fBest = f; nBest = k; }
				}
				if( nBest >= 0 ) { _Used.Add( nBest ); Matched++; return nBest; }
			}
			double cx = (p[0].X + p[1].X + p[2].X) / 3.0, cy = (p[0].Y + p[1].Y + p[2].Y) / 3.0, cz = (p[0].Z + p[1].Z + p[2].Z) / 3.0;
			string sCell = (int)Math.Floor( cx / CELL ) + "," + (int)Math.Floor( cy / CELL ) + "," + (int)Math.Floor( cz / CELL );
			if( _Grid.TryGetValue( sCell, out L ) ) {
				int nAny = -1;
				foreach( int k in L ) {
					if( !_Inside( k, cx, cy, cz ) ) continue;
					if( _Tex[k] == sTex ) { Contained++; return k; }
					if( nAny < 0 ) nAny = k;
				}
				if( nAny >= 0 ) { Contained++; return nAny; }
			}
			Missed++;
			return -1;
		}
	}

	// One lightmap texel of the world, where it is...
	class LmSample {
		public double X, Y, Z, NX, NY, NZ;	// position, unit normal (interpolated vertex normal)
		public float[] Plane;				// its triangle's plane (pasm's coplanar test)
		public int R, G, B;					// the shipped texel
		public int Tex, U, V, Tri;
		public string TriKey;				// its triangle's corners (F2, sorted), as lmcompare keys them
		public double[] Bary;				// where in it, by those corners
		public int TriIdx = -1;				// its triangle in LmScene.TriData
		public double[] W;					// where in it, by the triangle's own corner order
	}

	// A light as the bake uses it...
	class LmLight {
		public int Type;					// APE: 0 spot, 1 omni, 2 dir
		public double X, Y, Z, DX, DY, DZ;	// position; direction (spot, dir)
		public double CR, CG, CB;			// colour x intensity
		public double Att;					// 2.85 x radius (x 20 spot); 1 for dir
		public double CosOuter, InvSpread;	// spot ramp
		public string Name;
		public string PasmKey;				// what pasm's FindLight compares (see Dedup); null: never a duplicate

		// The lights pasm's bake takes from a list: CLightingSolution::AddLight (LightingSolution.cpp 763) calls FindLight
		// (951) and drops a light whose type, vDir, vPos and fOOR2 equal an earlier one's (f32 compares; the earlier one's
		// colour stays). An omni's vDir is 0 (LightMapGen.cpp 632); a directional light's vPos is -dir x 1e6 and its
		// fOOR2 1e7, so it compares by direction alone; fOOR2 = 1/r^2 in f32, the same for the same radius. we10's lmFW24
		// and lmFW24s (same place, direction and radius, another name) bake as one spot in pasm (12/02)...
		public static bool KeepDuplicates;	// (test: every light, as before 12/03)
		public static List<LmLight> Dedup( List<LmLight> Lights ) {
			if( KeepDuplicates || Lights == null ) return Lights;
			HashSet<string> Seen = new HashSet<string>();
			List<LmLight> L = new List<LmLight>( Lights.Count );
			foreach( LmLight x in Lights ) {
				if( x.PasmKey != null && !Seen.Add( x.PasmKey ) ) continue;
				L.Add( x );
			}
			return L;
		}

		// pasm's ambient minimum from a world's lights: CLightMapGen::AddApeLight (LightMapGen.cpp 660-667) sets it to colour
		// x 0.5 x intensity for each ambient light it is given, the last one winning, and it is given only lights with the
		// lightmap flag (0x20) and not light-self (0x2) (LightMapGen.cpp 888): a dynamic ambient (we01's, flags 0x0) sets
		// nothing, and the minimum stays 0...
		public static int[] AmbientFloor( IEnumerable<ApeLight> Lights ) {
			int[] Floor = { 0, 0, 0 };
			foreach( ApeLight l in Lights.Where( l => l.Type == 3 && (l.Flags & 0x20) != 0 && (l.Flags & 0x2) == 0 ) ) {
				Floor = new[] { (int)(l.Color.X * 0.5 * l.Intensity * 255), (int)(l.Color.Y * 0.5 * l.Intensity * 255), (int)(l.Color.Z * 0.5 * l.Intensity * 255) };
			}
			return Floor;
		}

		public static LmLight FromApe( ApeLight l ) {
			LmLight L = new LmLight();
			L.Type = (int)l.Type; L.Name = l.Name;
			{
				// (the f32 values pasm compares; r^2 stands for fOOR2 = 1/r^2)
				float fR2 = l.Sphere.Radius * l.Sphere.Radius;
				Func<float, string> H = v => BitConverter.ToInt32( BitConverter.GetBytes( v == 0 ? 0f : v ), 0 ).ToString( "x8" );
				if( L.Type == 2 ) L.PasmKey = "2|" + H( l.Dir.X ) + H( l.Dir.Y ) + H( l.Dir.Z );
				else if( L.Type == 1 ) L.PasmKey = "1|" + H( l.Sphere.Pos.X ) + H( l.Sphere.Pos.Y ) + H( l.Sphere.Pos.Z ) + "|" + H( fR2 );
				else if( L.Type == 0 ) L.PasmKey = "0|" + H( l.Sphere.Pos.X ) + H( l.Sphere.Pos.Y ) + H( l.Sphere.Pos.Z ) + "|" + H( l.Dir.X ) + H( l.Dir.Y ) + H( l.Dir.Z ) + "|" + H( fR2 );
			}
			L.X = l.Sphere.Pos.X; L.Y = l.Sphere.Pos.Y; L.Z = l.Sphere.Pos.Z;
			L.DX = l.Dir.X; L.DY = l.Dir.Y; L.DZ = l.Dir.Z;
			L.CR = l.Color.X * l.Intensity; L.CG = l.Color.Y * l.Intensity; L.CB = l.Color.Z * l.Intensity;
			// (pasm takes a radius over 316.2 as 500: CLightingSolution::AddLight() keeps fRadius = 1/sqrt(fOOR2) only while
			// fOOR2 = 1/r^2 is over 0.00001, else 500. Research 4's spots of radius 5000 are ten times weaker than their
			// radius says; found on we05, 11/16...)
			double fPasmRadius = 1.0 / ((double)l.Sphere.Radius * l.Sphere.Radius) > 0.00001 ? l.Sphere.Radius : 500.0;
			L.Att = L.Type == 2 ? 1.0 : 2.85 * fPasmRadius * (L.Type == 0 ? 20.0 : 1.0);
			if( L.Type == 0 ) {
				// (pasm: the angles are full cone angles in radians)
				double co = Math.Cos( l.SpotOuter * 0.5 ), ci = Math.Cos( l.SpotInner * 0.5 );
				L.CosOuter = co; L.InvSpread = ci - co != 0 ? 1.0 / (ci - co) : 1e30;
			}
			return L;
		}
	}

	class LmScene {
		public List<LmSample> Samples = new List<LmSample>();
		public LmBvh Bvh;
		public List<string> TexNames = new List<string>();
		public int Casters, CasterObjects;
		// (lm* -vertsamples k: the master's baked vertex colours as samples too, each counted k times: every vertex of an unlit
		// world material whose colours vary over it (pasm's vertex radiosity bake; vrcolors' "baked"). A surface lit only
		// by vertex colours otherwise tells the fit nothing: we02's green tunnel (x -124..-170) is vertex-lit through and
		// through, retail's rings 155/195/150 there, the fitted lights' 20 (11/22)...)
		public static int VertSamples = 0;
		public static int SmallSamples = 1;
		public int VertCount;
		public List<string> GroupNames = new List<string>();
		public List<Tuple<int, int>> GroupWorld = new List<Tuple<int, int>>();	// (volume mesh, material) or (-1, object index)
		// Per lightmapped triangle: corners (9), vertex normals (9), and how its barycentrics change a texel along the
		// lightmap's u and along v (3 + 3), for the 3x3 texel filter pasm ends its bake with (LmBake)...
		public List<double[]> TriData = new List<double[]>();
		// (and, for drawing it as the game does (LightMapView): its retail lightmap, its lightmap UVs (0-1, by its own
		// corner order), its key as lmcompare has it, and which of its corners each of the key's is)
		public List<XbTex> TriTex = new List<XbTex>();
		public List<double[]> TriUV = new List<double[]>();
		public List<string> TriKeys = new List<string>();
		public List<int[]> TriOrder = new List<int[]>();
		public Dictionary<int, int> TriRank = new Dictionary<int, int>();	// (a TriData index -> its source index, with the source's order)
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		static readonly float[,] _aIco1 = {
			{ 0.0000f, 0.0000f, 1.0000f }, { 0.5257f, 0.0000f, 0.8507f }, { 0.1625f, 0.5000f, 0.8507f }, { -0.4253f, 0.3090f, 0.8507f },
			{ -0.4253f, -0.3090f, 0.8507f }, { 0.1625f, -0.5000f, 0.8507f }, { 0.8944f, 0.0000f, 0.4472f }, { 0.2764f, 0.8507f, 0.4472f },
			{ -0.7236f, 0.5257f, 0.4472f }, { -0.7236f, -0.5257f, 0.4472f }, { 0.2764f, -0.8507f, 0.4472f }, { 0.6882f, 0.5000f, 0.5257f },
			{ -0.2629f, 0.8090f, 0.5257f }, { -0.8507f, -0.0000f, 0.5257f }, { -0.2629f, -0.8090f, 0.5257f }, { 0.6882f, -0.5000f, 0.5257f },
			{ 0.9511f, 0.3090f, 0.0000f }, { 0.5878f, 0.8090f, 0.0000f }, { -0.0000f, 1.0000f, 0.0000f }, { -0.5878f, 0.8090f, 0.0000f },
			{ -0.9511f, 0.3090f, 0.0000f }, { -0.9511f, -0.3090f, 0.0000f }, { -0.5878f, -0.8090f, 0.0000f }, { 0.0000f, -1.0000f, 0.0000f },
			{ 0.5878f, -0.8090f, 0.0000f }, { 0.9511f, -0.3090f, 0.0000f }, { 0.0000f, 0.0000f, 0.0000f },
		};

		// The sky's finer set of directions (light_map_skylight_detail=2: Hemisphere_afIco2, 91 directions and the
		// closing zero row pasm also walks)...
		static readonly float[,] _aIco2 = {
			{ 0.0000f, 0.0000f, 1.0000f }, { 0.5257f, 0.0000f, 0.8507f }, { 0.1625f, 0.5000f, 0.8507f }, { -0.4253f, 0.3090f, 0.8507f },
			{ -0.4253f, -0.3090f, 0.8507f }, { 0.1625f, -0.5000f, 0.8507f }, { 0.8944f, 0.0000f, 0.4472f }, { 0.2764f, 0.8507f, 0.4472f },
			{ -0.7236f, 0.5257f, 0.4472f }, { -0.7236f, -0.5257f, 0.4472f }, { 0.2764f, -0.8507f, 0.4472f }, { 0.6882f, 0.5000f, 0.5257f },
			{ -0.2629f, 0.8090f, 0.5257f }, { -0.8507f, -0.0000f, 0.5257f }, { -0.2629f, -0.8090f, 0.5257f }, { 0.6882f, -0.5000f, 0.5257f },
			{ 0.9511f, 0.3090f, 0.0000f }, { 0.5878f, 0.8090f, 0.0000f }, { -0.0000f, 1.0000f, 0.0000f }, { -0.5878f, 0.8090f, 0.0000f },
			{ -0.9511f, 0.3090f, 0.0000f }, { -0.9511f, -0.3090f, 0.0000f }, { -0.5878f, -0.8090f, 0.0000f }, { 0.0000f, -1.0000f, 0.0000f },
			{ 0.5878f, -0.8090f, 0.0000f }, { 0.9511f, -0.3090f, 0.0000f }, { 0.2733f, 0.0000f, 0.9619f }, { 0.0844f, 0.2599f, 0.9619f },
			{ -0.2211f, 0.1606f, 0.9619f }, { -0.2211f, -0.1606f, 0.9619f }, { 0.0844f, -0.2599f, 0.9619f }, { 0.3618f, 0.2629f, 0.8944f },
			{ -0.1382f, 0.4253f, 0.8944f }, { -0.4472f, -0.0000f, 0.8944f }, { -0.1382f, -0.4253f, 0.8944f }, { 0.3618f, -0.2629f, 0.8944f },
			{ 0.7382f, 0.0000f, 0.6746f }, { 0.2281f, 0.7020f, 0.6746f }, { -0.5972f, 0.4339f, 0.6746f }, { -0.5972f, -0.4339f, 0.6746f },
			{ 0.2281f, -0.7020f, 0.6746f }, { 0.6382f, 0.2629f, 0.7236f }, { -0.0528f, 0.6882f, 0.7236f }, { -0.6708f, 0.1625f, 0.7236f },
			{ -0.3618f, -0.5878f, 0.7236f }, { 0.4472f, -0.5257f, 0.7236f }, { 0.6382f, -0.2629f, 0.7236f }, { 0.4472f, 0.5257f, 0.7236f },
			{ -0.3618f, 0.5878f, 0.7236f }, { -0.6708f, -0.1625f, 0.7236f }, { -0.0528f, -0.6882f, 0.7236f }, { 0.8226f, 0.2599f, 0.5057f },
			{ 0.0070f, 0.8627f, 0.5057f }, { -0.8183f, 0.2733f, 0.5057f }, { -0.5128f, -0.6938f, 0.5057f }, { 0.5014f, -0.7020f, 0.5057f },
			{ 0.8226f, -0.2599f, 0.5057f }, { 0.5014f, 0.7020f, 0.5057f }, { -0.5128f, 0.6938f, 0.5057f }, { -0.8183f, -0.2733f, 0.5057f },
			{ 0.0070f, -0.8627f, 0.5057f }, { 0.9593f, 0.1606f, 0.2325f }, { 0.8618f, 0.4253f, 0.2764f }, { 0.6708f, 0.6882f, 0.2764f },
			{ 0.4492f, 0.8627f, 0.2325f }, { 0.1437f, 0.9619f, 0.2325f }, { -0.1382f, 0.9511f, 0.2764f }, { -0.4472f, 0.8507f, 0.2764f },
			{ -0.6816f, 0.6938f, 0.2325f }, { -0.8705f, 0.4339f, 0.2325f }, { -0.9472f, 0.1625f, 0.2764f }, { -0.9472f, -0.1625f, 0.2764f },
			{ -0.8705f, -0.4339f, 0.2325f }, { -0.6816f, -0.6938f, 0.2325f }, { -0.4472f, -0.8507f, 0.2764f }, { -0.1382f, -0.9511f, 0.2764f },
			{ 0.1437f, -0.9619f, 0.2325f }, { 0.4492f, -0.8627f, 0.2325f }, { 0.6708f, -0.6882f, 0.2764f }, { 0.8618f, -0.4253f, 0.2764f },
			{ 0.9593f, -0.1606f, 0.2325f }, { 0.8090f, 0.5878f, 0.0000f }, { 0.3090f, 0.9511f, 0.0000f }, { -0.3090f, 0.9511f, 0.0000f },
			{ -0.8090f, 0.5878f, 0.0000f }, { -1.0000f, -0.0000f, 0.0000f }, { -0.8090f, -0.5878f, 0.0000f }, { -0.3090f, -0.9511f, 0.0000f },
			{ 0.3090f, -0.9511f, 0.0000f }, { 0.8090f, -0.5878f, 0.0000f }, { 1.0000f, 0.0000f, 0.0000f }, { 0.0000f, 0.0000f, 0.0000f },
		};

		// Which set the sky uses: 1 = 26 directions, 2 = 91 (-skydetail n, any lm* command; written to the .aid)...
		public static int SkyDetail = 1;

		static Vec3 _Xf( Mtx43 m, Vec3 p ) {
			return new Vec3( m.Right.X * p.X + m.Up.X * p.Y + m.Front.X * p.Z + m.Pos.X,
				m.Right.Y * p.X + m.Up.Y * p.Y + m.Front.Y * p.Z + m.Pos.Y,
				m.Right.Z * p.X + m.Up.Z * p.Y + m.Front.Z * p.Z + m.Pos.Z );
		}

		// A mesh's triangles (LOD 0), in model space, into the caster list; each with its group (by material index
		// when a function is given) and its transparency mask (MaskOf: an index into the scene's masks, -1 none) with
		// its base UVs. World geometry (bWorld) leaves out what pasm keeps out of its bake (LightMapGen.cpp
		// LMG_StaticallyLightMaterial): the additive shaders ADD_BASE and ADD_vBASE; placed objects keep them...
		public static bool KeepAddCasters;		// (test: world ADD_BASE / ADD_vBASE materials cast too)
		public static void AddMeshTris( XbMesh Mesh, Mtx43? Place, List<float> Out, List<int> Groups = null, Func<int, int> Group = null,
			List<int> TriMasks = null, List<float> TriMaskUVs = null, Func<XbMaterial, int> MaskOf = null, bool bWorld = false ) {
			for( int m = 0; m < Mesh.Materials.Count; m++ ) {
				XbMaterial Mtl = Mesh.Materials[m];
				int nGroup = Group != null ? Group( m ) : 0;
				if( (Mtl.LODMask & 1) == 0 && Mtl.LODMask != 0 ) continue;
				if( bWorld && !KeepAddCasters && Mtl.SurfaceShader >= 0 && Mtl.SurfaceShader < Shaders.Surface.Length ) {
					string sShader = Shaders.Surface[Mtl.SurfaceShader].Name;
					if( sShader.EndsWith( "_DETAIL" ) ) sShader = sShader.Substring( 0, sShader.Length - 7 );
					if( sShader == "ADD_BASE" || sShader == "ADD_vBASE" ) continue;
				}
				int nMask = MaskOf != null ? MaskOf( Mtl ) : -1;
				int nSet = Mtl.TC[0] >= 0 ? Mtl.TC[0] : 0;
				foreach( XbCluster Cl in Mtl.Clusters ) {
					if( Cl.LOD != 0 ) continue;
					XbSeg Seg = Cl.Seg < Mesh.Segs.Count ? Mesh.Segs[Cl.Seg] : null;
					bool bRigid = Seg != null && Seg.BoneMtxCount == 1 && Seg.BoneMtxIndex[0] < Mesh.Bones.Count && Mesh.Bones.Count > 0;
					foreach( int[] t in Mesh.Triangles( Cl ) ) {
						foreach( int i in t ) {
							XbMesh.Vertex V = Mesh.GetVertex( Cl.VB, i );
							Vec3 p = V.Pos;
							if( bRigid ) p = _Xf( Mesh.Bones[Seg.BoneMtxIndex[0]].BoneToModel, p );
							if( Place.HasValue ) p = _Xf( Place.Value, p );
							Out.Add( p.X ); Out.Add( p.Y ); Out.Add( p.Z );
							if( TriMaskUVs != null ) {
								int k = Math.Min( nSet, V.U.Length - 1 );
								TriMaskUVs.Add( k >= 0 ? V.U[k] : 0 ); TriMaskUVs.Add( k >= 0 ? V.V[k] : 0 );
							}
						}
						if( Groups != null ) Groups.Add( nGroup );
						if( TriMasks != null ) TriMasks.Add( nMask );
					}
				}
			}
		}

		// A placed object also casts with its NO_DRAW (0x1) materials: pasm's lightmapper takes every material of an object's
		// mesh as it was compiled from the .ape in its local folder (LightMapGen.cpp 333: with pMtx set there is no
		// LMG_StaticallyLightMaterial test), but the master's compiled mesh keeps NO_DRAW triangles only as collision, so
		// they are read from <local>\...\<mesh>.ape here (Research 2's crates gomrescrt* carry a NO_DRAW black box that
		// shades the floor at their feet; worker 1's simulator: Night Sneak 1 98.61 -> 99.85% of texels exact, 12/02).
		// Every LOD's NO_DRAW materials, the material flags with the star commands' (KongDef.cpp 1172), triangles with an
		// edge under 1e-4 long left out (pasm's zero-area test), no mask. Without a local folder, or a mesh with no .ape
		// there, nothing is added...
		public static bool CompiledCastersOnly;	// (test: only the master's compiled meshes cast, as before 12/03)
		public int NoDrawCasters;
		static Dictionary<string, string> _LocalApes;
		static readonly Dictionary<string, ApeFile> _ApeCache = new Dictionary<string, ApeFile>( StringComparer.OrdinalIgnoreCase );
		public static int AddNoDrawTris( string sMesh, Mtx43 Place, List<float> Out, List<int> Groups, int nGroup, List<int> TriMasks, List<float> TriMaskUVs ) {
			if( CompiledCastersOnly || string.IsNullOrEmpty( sMesh ) || LocalFolder == null ) return 0;
			ApeFile Ape;
			lock( _ApeCache ) {
				if( _LocalApes == null ) {
					_LocalApes = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
					foreach( string f in Directory.GetFiles( LocalFolder, "*.ape", SearchOption.AllDirectories ) ) {
						string k = Path.GetFileNameWithoutExtension( f );
						if( !_LocalApes.ContainsKey( k ) ) _LocalApes[k] = f;
					}
				}
				if( !_ApeCache.TryGetValue( sMesh, out Ape ) ) {
					string sFile;
					try { Ape = _LocalApes.TryGetValue( sMesh, out sFile ) ? ApeFile.Read( File.ReadAllBytes( sFile ) ) : null; } catch { Ape = null; }
					_ApeCache[sMesh] = Ape;
				}
			}
			if( Ape == null ) return 0;
			int nAdded = 0;
			foreach( ApeSegment sg in Ape.Segments ) {
				foreach( ApeMaterial Mtl in sg.Materials ) {
					if( ((Mtl.Flags | Mtl.Commands.Flags) & 0x1) == 0 ) continue;
					for( long k = Mtl.FirstIndex; k + 2 < (long)Mtl.FirstIndex + Mtl.NumIndices; k += 3 ) {
						Vec3[] p = new Vec3[3];
						bool bBad = false;
						for( int c = 0; c < 3; c++ ) {
							int nIdx = k + c < sg.Indices.Count ? (int)sg.Indices[(int)(k + c)] : -1;
							if( nIdx < 0 || nIdx >= sg.Verts.Count ) { bBad = true; break; }
							p[c] = sg.Verts[nIdx].Pos;
						}
						if( bBad ) continue;
						for( int c = 0; c < 3 && !bBad; c++ ) {
							float dx = p[c].X - p[(c + 1) % 3].X, dy = p[c].Y - p[(c + 1) % 3].Y, dz = p[c].Z - p[(c + 1) % 3].Z;
							if( dx * dx + dy * dy + dz * dz < 0.00000001f ) bBad = true;
						}
						if( bBad ) continue;
						for( int c = 0; c < 3; c++ ) {
							Vec3 q = _Xf( Place, p[c] );
							Out.Add( q.X ); Out.Add( q.Y ); Out.Add( q.Z );
							if( TriMaskUVs != null ) { TriMaskUVs.Add( 0 ); TriMaskUVs.Add( 0 ); }
						}
						if( Groups != null ) Groups.Add( nGroup );
						if( TriMasks != null ) TriMasks.Add( -1 );
						nAdded++;
					}
				}
			}
			return nAdded;
		}

		// The mesh a placed object casts shadows with in pasm's bake, or null when pasm leaves it out: its list of static
		// objects (ApeToWorldFile.cpp, the loop over the init shapes) skips an instance with FMESHINST_FLAG_DONT_DRAW
		// (0x2, the art's *nodraw: bot dispensers, hill markers) before it looks at anything else.  Callers keep such a
		// placement in their lists, so the objNNN numbers of stored answers stay what they were...
		public static bool CastNoDraw;			// (test: objects that aren't drawn cast too, as before 11/18)
		public static string CasterName( XbShapeInit s ) {
			return (s.MeshInstFlags & 0x2) != 0 && !CastNoDraw ? null : s.MeshName;
		}

		// pasm's local folder (its TGA\ tree is where its lightmapper reads transparency masks from): UNPASM_LOCAL when
		// set ("-" for none: the master's textures, as before 11/18), else the unpasm_out beside or above this program
		// (<folder>\unpasm_out, <folder>\3dsAttempt\unpasm_out or, in the unpasm-source tree since 11/19,
		// <folder>\Original_Sources\PASM\PasmFolders\Local, walking up from where the exe is).  The local TGAs are
		// not always the master's decoded textures: six had their corner texel put back from the art on 11/18...
		static string _sLocal;
		static bool _bLocalDone;
		public static bool PasmRaster = Environment.GetEnvironmentVariable( "PASMRASTER" ) == "1";
		// (lmbake -source <wld> with PASMRASTER=1: the source, whose triangle order decides who owns a shared texel and which
		// edge links survive, as in pasm (LmSourceOrder); null: the master's compiled order. SourceOrderStats: how its
		// triangles were found, for the log)
		public static ApeFile OrderSource;
		public static bool MasterEdges;		// (test: edge links in the master's order even with OrderSource)
		public string SourceOrderStats;
		public static string LocalFolder {
			get {
				if( !_bLocalDone ) {
					_bLocalDone = true;
					string s = Environment.GetEnvironmentVariable( "UNPASM_LOCAL" );
					if( s == "-" ) {
						_sLocal = null;
					} else if( !string.IsNullOrEmpty( s ) ) {
						_sLocal = Directory.Exists( Path.Combine( s, "TGA" ) ) ? s : null;
					} else {
						for( DirectoryInfo d = new DirectoryInfo( AppDomain.CurrentDomain.BaseDirectory ); d != null && _sLocal == null; d = d.Parent ) {
							foreach( string sTry in new[] { Path.Combine( d.FullName, "unpasm_out" ), Path.Combine( d.FullName, "3dsAttempt", "unpasm_out" ),
								Path.Combine( d.FullName, "Original_Sources", "PASM", "PasmFolders", "Local" ) } ) {
								if( Directory.Exists( Path.Combine( sTry, "TGA" ) ) ) { _sLocal = sTry; break; }
							}
						}
					}
				}
				return _sLocal;
			}
		}

		// Where pasm's lightmapper finds a mask's TGA under <local>\TGA, or null: LightMapTex.cpp LoadFile's own order,
		// the first that opens (TGA\, Effects, Layouts, Levels, Levels\<its 37 level names>, Props, Props\MIL, Robots,
		// texture anims, Weapons); a file anywhere else is not found...
		static readonly string[] _asPasmLevels = { "Access The Ruins", "Breakout", "Career Decision", "Clean Up", "Coliseum 1", "Coliseum 2", "Coliseum 3",
			"Coliseum 4", "Colonel Alloy", "Destroy Mil Base", "Destroy The Comm Array", "Escape Mil City", "Factory Demo", "Final Battle", "General Corrosive",
			"Hold Your Ground", "Mil City Hub", "Morbot Gateway", "Morbot Region", "Night Sneak", "Race To The Rocket", "RAT Race", "Reactor", "Research Facility",
			"Ruins", "Seal the Mines", "Secret Rendezvous", "Sniper", "Space Dock", "Space Station", "Spy Vs. Spy", "Swarmer Boss", "Warpath", "Wasteland Chase",
			"Wasteland Journey", "Window Washer", "Zombiebot Boss" };
		public static string PasmMaskFile( string sLocal, string sName ) {
			string sTga = Path.Combine( sLocal, "TGA" );
			List<string> Dirs = new List<string> { sTga, Path.Combine( sTga, "Effects" ), Path.Combine( sTga, "Layouts" ), Path.Combine( sTga, "Levels" ) };
			Dirs.AddRange( _asPasmLevels.Select( l => Path.Combine( sTga, "Levels", l ) ) );
			Dirs.AddRange( new[] { Path.Combine( sTga, "Props" ), Path.Combine( sTga, "Props", "MIL" ), Path.Combine( sTga, "Robots" ), Path.Combine( sTga, "texture anims" ), Path.Combine( sTga, "Weapons" ) } );
			foreach( string d in Dirs ) {
				string f = Path.Combine( d, sName + ".tga" );
				if( File.Exists( f ) ) return f;
			}
			return null;
		}

		// The world's lightmap texels (centres inside their triangle by half a texel) and its casters: every volume
		// triangle, plus the given placed objects...
		public static LmScene Build( Mst Master, XbWorld w, IEnumerable<Tuple<string, Mtx43>> Objects, int nMaxSamples ) {
			LmScene S = new LmScene();
			List<float> Tris = new List<float>();
			List<int> Groups = new List<int>();
			Dictionary<string, XbTex> Cache = new Dictionary<string, XbTex>( StringComparer.OrdinalIgnoreCase );
			HashSet<long> Done = new HashSet<long>();
			// (transparency masks: a material's ZMask texture, kept when the texel pasm reads, its top-left, isn't
			// opaque; one entry a texture and tint; see LmBvh.MaskThrough)
			List<int> TriMasks = new List<int>();
			List<float> TriMaskUVs = new List<float>();
			List<XbTex> Masks = new List<XbTex>();
			List<double> MaskThrough = new List<double>();
			List<double> MaskRGB = new List<double>();
			List<bool> MaskLocal = new List<bool>();
			Dictionary<string, int> MaskIdx = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
			LmSourceOrder Ord = PasmRaster && OrderSource != null ? new LmSourceOrder( OrderSource ) : null;
			Func<XbMaterial, int> MaskOf = Mtl => {
				if( Mtl.ZMask == null || string.IsNullOrEmpty( Mtl.ZMask.Name ) ) return -1;
				int k;
				string sKey = string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0}|{1:R}|{2:R}|{3:R}", Mtl.ZMask.Name, Mtl.Tint.X, Mtl.Tint.Y, Mtl.Tint.Z );
				if( MaskIdx.TryGetValue( sKey, out k ) ) return k;
				k = -1;
				MstEntry e = Master.Find( Mtl.ZMask.Name + ".tga" );
				XbTex M = null;
				try { M = e == null ? null : XbTex.Decode( Master.Read( e ) ); } catch { M = null; }
				// (a master without the texture, as pasm's own bake masters (the world and its lightmaps only): pasm reads the
				// mask from its local TGA alone (LightMapTex.cpp LoadFile), so that file decides; without this every mask
				// material blocked as solid: we02's tecf_glas01 over the tunnel's floor channels, corner alpha 142, lets 44% through)
				if( M == null && LocalFolder != null && !LmBvh.MaskBottomLeft ) {
					string sOnly = PasmMaskFile( LocalFolder, Mtl.ZMask.Name );
					if( sOnly != null ) {
						try {
							int nLW, nLH;
							uint[] anOnly = Tga.Read( sOnly, out nLW, out nLH );
							if( anOnly.Length > 0 ) M = new XbTex { Name = Mtl.ZMask.Name, Format = XbTex.Fmt.A8R8G8B8, Width = nLW, Height = nLH, ARGB = anOnly };
						} catch( Exception ) { }
					}
				}
				if( M != null && M.Width > 0 && M.Height > 0 ) {
					uint c = M.ARGB[LmBvh.MaskBottomLeft ? (M.Height - 1) * M.Width : 0];
					// (the texel of the local TGA pasm will read, when there is a local folder and it finds the file there:
					// an 8-bit one it takes as opaque; one it can't find leaves its colour unset, and the master's stands in)
					bool bLocal = false;
					string sFile = LocalFolder != null && !LmBvh.MaskBottomLeft ? PasmMaskFile( LocalFolder, Mtl.ZMask.Name ) : null;
					if( sFile != null ) {
						try {
							int nLW, nLH;
							uint[] anLocal = Tga.Read( sFile, out nLW, out nLH );
							if( anLocal.Length > 0 ) { c = anLocal[0]; bLocal = true; }
						} catch( Exception ) {
							try { if( File.ReadAllBytes( sFile )[16] == 8 ) { c = 0xffffffff; bLocal = true; } } catch( Exception ) { }
						}
					}
					double a = ((c >> 24) & 0xff) / 255.0, r = ((c >> 16) & 0xff) / 255.0, g = ((c >> 8) & 0xff) / 255.0, b = (c & 0xff) / 255.0;
					if( a < 1 ) {
						k = Masks.Count;
						Masks.Add( M );
						MaskLocal.Add( bLocal );
						// (pasm's fClr[0..2] are the TGA's B, G, R; its material colour is the tint; only with MaskTint)
						bool bTint = LmBvh.MaskTint && (r > 0 || g > 0 || b > 0);
						double fTR = (1 - a) * (bTint ? b * Mtl.Tint.X : 1), fTG = (1 - a) * (bTint ? g * Mtl.Tint.Y : 1), fTB = (1 - a) * (bTint ? r * Mtl.Tint.Z : 1);
						if( LmBvh.MaskBottomLeft ) fTR = fTG = fTB = (1 - a) * (bTint ? (r + g + b) / 3 : 1);
						MaskRGB.Add( fTR ); MaskRGB.Add( fTG ); MaskRGB.Add( fTB );
						MaskThrough.Add( (fTR + fTG + fTB) / 3 );
					}
				}
				MaskIdx[sKey] = k;
				return k;
			};
			for( int nVol = 0; nVol < w.Meshes.Count; nVol++ ) {
				XbMesh Mesh = w.Meshes[nVol];
				int nFirst = S.GroupNames.Count;
				for( int m = 0; m < Mesh.Materials.Count; m++ ) {
					XbMaterial x = Mesh.Materials[m];
					S.GroupNames.Add( string.Format( "vol{0:00}:{1:000} {2}", nVol, m, x.Layers[0] != null ? x.Layers[0].Name : "-" ) );
					S.GroupWorld.Add( Tuple.Create( nVol, m ) );
				}
				AddMeshTris( Mesh, null, Tris, Groups, m => nFirst + m, TriMasks, TriMaskUVs, MaskOf, true );
				// (with the source's order: this volume's lightmapped triangles, each with its source index, rasterized in
				// that order; one the source doesn't have keeps the index of the one before it)
				var Pend = new List<Tuple<int, int, XbTex, int, XbMesh.Vertex[], int>>();
				int nLastRank = -1;
				foreach( XbMaterial Mtl in Mesh.Materials ) {
					if( Mtl.LightMaps.Count == 0 || Mtl.LightMaps[0].Tex == null ) continue;
					string sTex = Mtl.LightMaps[0].Tex.Name;
					XbTex T;
					if( !Cache.TryGetValue( sTex, out T ) ) {
						MstEntry e = Master.Find( sTex + ".tga" );
						Cache[sTex] = T = e == null ? null : XbTex.Decode( Master.Read( e ) );
						if( T != null ) S.TexNames.Add( sTex );
					}
					if( T == null ) continue;
					int nTex = S.TexNames.IndexOf( sTex );
					foreach( XbCluster Cl in Mtl.Clusters ) {
						XbVB VB = Mesh.VBs[Cl.VB];
						if( VB.LMTCCount == 0 ) continue;
						int nSet = Math.Max( 0, Math.Min( VB.LMTCCount - 1, (int)Mtl.LightMaps[0].STIndex - VB.TCCount ) );
						foreach( int[] t in Mesh.Triangles( Cl ) ) {
							XbMesh.Vertex[] v = t.Select( i => Mesh.GetVertex( Cl.VB, i ) ).ToArray();
							if( Ord == null ) { _AddTexels( S, T, nTex, v, nSet, Done ); continue; }
							int nRank = Ord.Find( v.Select( q => q.Pos ).ToArray(), v.Select( q => q.Norm ).ToArray(), Mtl.Layers[0] != null ? Mtl.Layers[0].Name : null );
							if( nRank < 0 ) nRank = nLastRank; else nLastRank = nRank;
							Pend.Add( Tuple.Create( nRank, Pend.Count, T, nTex, v, nSet ) );
						}
					}
				}
				foreach( var q in Pend.OrderBy( x => x.Item1 ).ThenBy( x => x.Item2 ) ) {
					int nHad = S.TriData.Count;
					_AddTexels( S, q.Item3, q.Item4, q.Item5, q.Item6, Done );
					if( S.TriData.Count > nHad ) S.TriRank[nHad] = q.Item1;
				}
				if( VertSamples > 0 ) _AddVertices( S, Mesh, nVol );
			}
			int nObj = -1;
			foreach( var o in Objects ) {
				nObj++;
				if( string.IsNullOrEmpty( o.Item1 ) ) continue;
				MstEntry e = Master.Find( o.Item1 + ".ape" );
				if( e == null ) continue;
				XbMesh m;
				try { m = XbMesh.Read( Master, e ); } catch { continue; }
				int nGroup = S.GroupNames.Count;
				S.GroupNames.Add( string.Format( "obj{0:000} {1}", nObj, o.Item1 ) );
				S.GroupWorld.Add( Tuple.Create( -1, nObj ) );
				AddMeshTris( m, o.Item2, Tris, Groups, x => nGroup, TriMasks, TriMaskUVs, MaskOf, false );
				S.NoDrawCasters += AddNoDrawTris( o.Item1, o.Item2, Tris, Groups, nGroup, TriMasks, TriMaskUVs );
				S.CasterObjects++;
			}
			S.Bvh = new LmBvh( Tris, Groups, TriMasks, TriMaskUVs );
			S.Bvh.Masks = Masks;
			S.Bvh.MaskThrough = MaskThrough;
			S.Bvh.MaskRGB = MaskRGB;
			S.Bvh.MaskLocal = MaskLocal;
			S.Casters = S.Bvh.Count;
			if( Ord != null ) S.SourceOrderStats = string.Format( "texels in the source's triangle order: {0} of the lightmapped triangles found by corners, {1} inside a source triangle, {2} not found", Ord.Matched, Ord.Contained, Ord.Missed );
			if( !LmBvh.SimpleEdges ) {
				// (with the source's order: the casters in pasm's list order, volumes by source index, then the objects)
				long[] EdgeOrder = null;
				if( Ord != null && !MasterEdges ) {
					Ord.Reset();
					EdgeOrder = new long[S.Bvh.Count];
					int nVolWas = -1, nLast = 0;
					for( int t = 0; t < S.Bvh.Count; t++ ) {
						var gw = S.GroupWorld[S.Bvh.Grp[t]];
						if( gw.Item1 < 0 ) { EdgeOrder[t] = long.MaxValue; continue; }
						if( gw.Item1 != nVolWas ) { nVolWas = gw.Item1; nLast = 0; }
						XbTexRef L0 = w.Meshes[gw.Item1].Materials[gw.Item2].Layers[0];
						Vec3[] p = { new Vec3( S.Bvh.T[t * 9], S.Bvh.T[t * 9 + 1], S.Bvh.T[t * 9 + 2] ), new Vec3( S.Bvh.T[t * 9 + 3], S.Bvh.T[t * 9 + 4], S.Bvh.T[t * 9 + 5] ),
							new Vec3( S.Bvh.T[t * 9 + 6], S.Bvh.T[t * 9 + 7], S.Bvh.T[t * 9 + 8] ) };
						int nRank = Ord.Find( p, null, L0 != null ? L0.Name : null );
						if( nRank >= 0 ) nLast = nRank;
						EdgeOrder[t] = ((long)gw.Item1 << 32) | (uint)nLast;
					}
					S.SourceOrderStats += string.Format( "; edge links: {0} casters by corners, {1} inside, {2} not found", Ord.Matched, Ord.Contained, Ord.Missed );
				}
				S.Bvh.PasmEdges( EdgeOrder );
				// (each lightmapped triangle's index among the casters, by its corners)
				Func<IEnumerable<double>, string> K = c => { var a = c.ToArray(); return string.Join( "|", Enumerable.Range( 0, 3 ).Select( v => string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:F3},{1:F3},{2:F3}", a[v * 3], a[v * 3 + 1], a[v * 3 + 2] ) ).OrderBy( x => x, StringComparer.Ordinal ) ); };
				var ByKey = new Dictionary<string, int>();
				for( int t = 0; t < S.Bvh.Count; t++ ) { string k = K( Enumerable.Range( 0, 9 ).Select( q => (double)S.Bvh.T[t * 9 + q] ) ); if( !ByKey.ContainsKey( k ) ) ByKey[k] = t; }
				S.Bvh.OrigIdx = new Dictionary<double[], int>( ReferenceEqualityComparer.Instance as IEqualityComparer<double[]> ?? EqualityComparer<double[]>.Default );
				foreach( double[] d in S.TriData ) { int t; if( ByKey.TryGetValue( K( d.Take( 9 ).Select( q => (double)(float)q ) ), out t ) ) S.Bvh.OrigIdx[d] = t; }
			}
			if( nMaxSamples > 0 && S.Samples.Count > nMaxSamples ) {
				Random Rnd = new Random( 1 );
				S.Samples = S.Samples.OrderBy( x => Rnd.Next() ).Take( nMaxSamples ).ToList();
			}
			return S;
		}

		// (-vertsamples: a vertex sample sits a hundredth off its surface along its normal, its plane its first triangle's,
		// no triangle data (so no 3x3 filter, as pasm's vertex colours have none), texture "(vertex)", U and V -1, a
		// TriKey no lightmap has)...
		static void _AddVertices( LmScene S, XbMesh Mesh, int nVol ) {
			int nTex = S.TexNames.IndexOf( "(vertex)" );
			if( nTex < 0 ) { nTex = S.TexNames.Count; S.TexNames.Add( "(vertex)" ); }
			for( int m = 0; m < Mesh.Materials.Count; m++ ) {
				XbMaterial Mtl = Mesh.Materials[m];
				if( Mtl.LightMaps.Count > 0 || Shaders.Surface[Mtl.SurfaceShader].Name.StartsWith( "ADD_" ) ) continue;
				var Seen = new Dictionary<long, float[]>();
				var Verts = new List<Tuple<XbMesh.Vertex, float[]>>();
				foreach( XbCluster Cl in Mtl.Clusters ) foreach( int[] t in Mesh.Triangles( Cl ) ) {
					XbMesh.Vertex[] v = t.Select( i => Mesh.GetVertex( Cl.VB, i ) ).ToArray();
					double ax = v[1].Pos.X - v[0].Pos.X, ay = v[1].Pos.Y - v[0].Pos.Y, az = v[1].Pos.Z - v[0].Pos.Z, bx = v[2].Pos.X - v[0].Pos.X, by = v[2].Pos.Y - v[0].Pos.Y, bz = v[2].Pos.Z - v[0].Pos.Z;
					double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, nl = Math.Sqrt( nx * nx + ny * ny + nz * nz );
					if( nl == 0 ) continue;
					nx /= nl; ny /= nl; nz /= nl;
					float[] Plane = { (float)nx, (float)ny, (float)nz, (float)-(nx * v[0].Pos.X + ny * v[0].Pos.Y + nz * v[0].Pos.Z) };
					for( int k = 0; k < 3; k++ ) {
						long nKey = ((long)Cl.VB << 32) | (uint)t[k];
						if( Seen.ContainsKey( nKey ) ) continue;
						Seen[nKey] = Plane;
						Verts.Add( Tuple.Create( v[k], Plane ) );
					}
				}
				if( Verts.Select( x => x.Item1.ARGB & 0xffffff ).Distinct().Count() <= 4 ) continue;
				foreach( var p in Verts ) {
					XbMesh.Vertex v = p.Item1;
					double mx = v.Norm.X, my = v.Norm.Y, mz = v.Norm.Z, ml = Math.Sqrt( mx * mx + my * my + mz * mz );
					LmSample s = new LmSample();
					if( ml > 0.0001 ) { s.NX = mx / ml; s.NY = my / ml; s.NZ = mz / ml; } else { s.NX = p.Item2[0]; s.NY = p.Item2[1]; s.NZ = p.Item2[2]; }
					s.X = v.Pos.X + 0.01 * s.NX; s.Y = v.Pos.Y + 0.01 * s.NY; s.Z = v.Pos.Z + 0.01 * s.NZ;
					s.Plane = p.Item2;
					uint c = v.ARGB;
					s.R = (int)((c >> 16) & 255); s.G = (int)((c >> 8) & 255); s.B = (int)(c & 255);
					s.Tex = nTex; s.U = -1; s.V = -1;
					s.TriKey = string.Format( IC, "vertex|vol{0:00}:{1:000}|{2:F2},{3:F2},{4:F2}", nVol, m, v.Pos.X, v.Pos.Y, v.Pos.Z );
					s.Bary = new double[] { 1, 0, 0 };
					s.W = new double[] { 1, 0, 0 };
					for( int r = 0; r < VertSamples; r++ ) S.Samples.Add( s );
					S.VertCount++;
				}
			}
		}

		static void _AddTexels( LmScene S, XbTex T, int nTex, XbMesh.Vertex[] v, int nSet, HashSet<long> Done ) {
			double[] u = new double[3], vv = new double[3];
			for( int k = 0; k < 3; k++ ) { u[k] = v[k].LMU[nSet] * T.Width; vv[k] = v[k].LMV[nSet] * T.Height; }
			double fArea2 = (u[1] - u[0]) * (vv[2] - vv[0]) - (u[2] - u[0]) * (vv[1] - vv[0]);
			if( Math.Abs( fArea2 ) < 1e-9 ) return;
			// (the triangle's plane, from its winding)
			double ax = v[1].Pos.X - v[0].Pos.X, ay = v[1].Pos.Y - v[0].Pos.Y, az = v[1].Pos.Z - v[0].Pos.Z, bx = v[2].Pos.X - v[0].Pos.X, by = v[2].Pos.Y - v[0].Pos.Y, bz = v[2].Pos.Z - v[0].Pos.Z;
			double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, nl = Math.Sqrt( nx * nx + ny * ny + nz * nz );
			if( nl == 0 ) return;
			nx /= nl; ny /= nl; nz /= nl;
			float[] Plane = { (float)nx, (float)ny, (float)nz, (float)-(nx * v[0].Pos.X + ny * v[0].Pos.Y + nz * v[0].Pos.Z) };
			double[] fEdge = new double[3];
			for( int k = 0; k < 3; k++ ) {
				double ex = u[(k + 2) % 3] - u[(k + 1) % 3], ey = vv[(k + 2) % 3] - vv[(k + 1) % 3];
				fEdge[k] = Math.Sqrt( ex * ex + ey * ey );
			}
			string[] asK = v.Select( x => string.Format( IC, "{0:F2},{1:F2},{2:F2}", x.Pos.X, x.Pos.Y, x.Pos.Z ) ).ToArray();
			int[] o = Enumerable.Range( 0, 3 ).OrderBy( j => asK[j], StringComparer.Ordinal ).ToArray();
			string sTriKey = asK[o[0]] + "|" + asK[o[1]] + "|" + asK[o[2]] + LightRefine.Side( o );
			// (a texel step along u changes (w1, w2) by (dv2, -dv1) / det, along v by (-du2, du1) / det; w0 the rest)
			{
				double du1 = u[1] - u[0], du2 = u[2] - u[0], dv1 = vv[1] - vv[0], dv2 = vv[2] - vv[0];
				double a1 = dv2 / fArea2, a2 = -dv1 / fArea2, b1 = -du2 / fArea2, b2 = du1 / fArea2;
				S.TriData.Add( new[] {
					v[0].Pos.X, v[0].Pos.Y, v[0].Pos.Z, v[1].Pos.X, v[1].Pos.Y, v[1].Pos.Z, v[2].Pos.X, v[2].Pos.Y, v[2].Pos.Z,
					v[0].Norm.X, v[0].Norm.Y, v[0].Norm.Z, v[1].Norm.X, v[1].Norm.Y, v[1].Norm.Z, v[2].Norm.X, v[2].Norm.Y, v[2].Norm.Z,
					-a1 - a2, a1, a2, -b1 - b2, b1, b2 } );
				S.TriTex.Add( T );
				S.TriUV.Add( new double[] { v[0].LMU[nSet], v[0].LMV[nSet], v[1].LMU[nSet], v[1].LMV[nSet], v[2].LMU[nSet], v[2].LMV[nSet] } );
				S.TriKeys.Add( sTriKey );
				S.TriOrder.Add( o );
			}
			int nTriIdx = S.TriData.Count - 1;
			Func<double, double, double, int, int, int, int, int, LmSample> Make = ( w0, w1, w2, r, g, b, x, y ) => {
				LmSample s = new LmSample();
				s.X = w0 * v[0].Pos.X + w1 * v[1].Pos.X + w2 * v[2].Pos.X;
				s.Y = w0 * v[0].Pos.Y + w1 * v[1].Pos.Y + w2 * v[2].Pos.Y;
				s.Z = w0 * v[0].Pos.Z + w1 * v[1].Pos.Z + w2 * v[2].Pos.Z;
				double mx = w0 * v[0].Norm.X + w1 * v[1].Norm.X + w2 * v[2].Norm.X, my = w0 * v[0].Norm.Y + w1 * v[1].Norm.Y + w2 * v[2].Norm.Y, mz = w0 * v[0].Norm.Z + w1 * v[1].Norm.Z + w2 * v[2].Norm.Z;
				double ml = Math.Sqrt( mx * mx + my * my + mz * mz );
				if( ml > 0.0001 ) { s.NX = mx / ml; s.NY = my / ml; s.NZ = mz / ml; } else { s.NX = -nx; s.NY = -ny; s.NZ = -nz; }
				s.Plane = Plane;
				s.R = r; s.G = g; s.B = b;
				s.Tex = nTex; s.U = x; s.V = y;
				double[] w = { w0, w1, w2 };
				s.TriKey = sTriKey; s.Bary = new[] { w[o[0]], w[o[1]], w[o[2]] };
				s.TriIdx = nTriIdx; s.W = w;
				return s;
			};
			int nAdded = 0;
			// (env PASMRASTER=1: pasm's own texels, Radiosity.cpp Rasterize: every texel a triangle's edges or
			// rows touch, sampled at the texel centre on the triangle's plane (barycentrics unclamped, the normal's clamped);
			// the first triangle to reach a texel owns it, as the element mask does)...
			if( PasmRaster ) {
				double fA = fArea2;
				int ry0 = Math.Max( 0, (int)Math.Floor( vv.Min() ) ), ry1 = Math.Min( T.Height - 1, (int)Math.Floor( vv.Max() ) );
				for( int y = ry0; y <= ry1; y++ ) {
					// (the triangle clipped to the row strip [y, y + 1]: its x range)
					double xmin = double.MaxValue, xmax = double.MinValue;
					for( int k = 0; k < 3; k++ ) {
						double ax2 = u[k], ay2 = vv[k], bx2 = u[(k + 1) % 3], by2 = vv[(k + 1) % 3];
						if( ay2 >= y && ay2 <= y + 1 ) { xmin = Math.Min( xmin, ax2 ); xmax = Math.Max( xmax, ax2 ); }
						foreach( double yc in new double[] { y, y + 1 } ) {
							if( (ay2 - yc) * (by2 - yc) < 0 ) { double xc = ax2 + (bx2 - ax2) * (yc - ay2) / (by2 - ay2); xmin = Math.Min( xmin, xc ); xmax = Math.Max( xmax, xc ); }
						}
					}
					if( xmin > xmax ) continue;
					for( int x = Math.Max( 0, (int)Math.Floor( xmin ) ); x <= Math.Min( T.Width - 1, (int)Math.Floor( xmax ) ); x++ ) {
						double px = x + 0.5, py = y + 0.5;
						double w0 = ((u[1] - px) * (vv[2] - py) - (u[2] - px) * (vv[1] - py)) / fA;
						double w1 = ((u[2] - px) * (vv[0] - py) - (u[0] - px) * (vv[2] - py)) / fA;
						double w2 = 1 - w0 - w1;
						long nKey = ((long)nTex << 32) | ((long)y << 16) | (long)x;
						if( !Done.Add( nKey ) ) continue;
						nAdded++;
						uint c = T.ARGB[y * T.Width + x];
						LmSample s = Make( w0, w1, w2, (int)((c >> 16) & 0xff), (int)((c >> 8) & 0xff), (int)(c & 0xff), x, y );
						// (normal from clamped barycentrics)
						double c0 = Math.Max( 0, Math.Min( 1, w0 ) ), c1 = Math.Max( 0, Math.Min( 1, w1 ) ), c2 = Math.Max( 0, Math.Min( 1, 1 - c0 - c1 ) );
						double mx = c0 * v[0].Norm.X + c1 * v[1].Norm.X + c2 * v[2].Norm.X, my = c0 * v[0].Norm.Y + c1 * v[1].Norm.Y + c2 * v[2].Norm.Y, mz = c0 * v[0].Norm.Z + c1 * v[1].Norm.Z + c2 * v[2].Norm.Z;
						double ml = Math.Sqrt( mx * mx + my * my + mz * mz );
						if( ml > 0.0001 ) { s.NX = mx / ml; s.NY = my / ml; s.NZ = mz / ml; }
						S.Samples.Add( s );
					}
				}
				return;
			}
			int x0 = (int)Math.Floor( u.Min() ), x1 = (int)Math.Ceiling( u.Max() ), y0 = (int)Math.Floor( vv.Min() ), y1 = (int)Math.Ceiling( vv.Max() );
			for( int y = Math.Max( 0, y0 ); y <= Math.Min( T.Height - 1, y1 ); y++ ) {
				for( int x = Math.Max( 0, x0 ); x <= Math.Min( T.Width - 1, x1 ); x++ ) {
					double px = x + 0.5, py = y + 0.5;
					double w0 = ((u[1] - px) * (vv[2] - py) - (u[2] - px) * (vv[1] - py)) / fArea2;
					double w1 = ((u[2] - px) * (vv[0] - py) - (u[0] - px) * (vv[2] - py)) / fArea2;
					double w2 = 1 - w0 - w1;
					// (half a texel inside every edge: distance = w x 2A / edge)
					double fA = Math.Abs( fArea2 );
					if( w0 * fA / fEdge[0] < 0.5 || w1 * fA / fEdge[1] < 0.5 || w2 * fA / fEdge[2] < 0.5 ) continue;
					nAdded++;
					long nKey = ((long)nTex << 32) | ((long)y << 16) | (long)x;
					if( !Done.Add( nKey ) ) continue;
					uint c = T.ARGB[y * T.Width + x];
					S.Samples.Add( Make( w0, w1, w2, (int)((c >> 16) & 0xff), (int)((c >> 8) & 0xff), (int)(c & 0xff), x, y ) );
				}
			}
			// A triangle too small for a texel centre inside it: lmcompare's four points of it, the lightmap read
			// bilinearly there (edge texels, which pasm's edge fill writes), so the fit sees what it's judged on...
			if( nAdded == 0 ) {
				double[][] Bary = { new[] { 1 / 3.0, 1 / 3.0, 1 / 3.0 }, new[] { 2 / 3.0, 1 / 6.0, 1 / 6.0 }, new[] { 1 / 6.0, 2 / 3.0, 1 / 6.0 }, new[] { 1 / 6.0, 1 / 6.0, 2 / 3.0 } };
				foreach( double[] w in Bary ) {
					double fx = w[0] * u[0] + w[1] * u[1] + w[2] * u[2] - 0.5, fy = w[0] * vv[0] + w[1] * vv[1] + w[2] * vv[2] - 0.5;
					int ix = (int)Math.Floor( fx ), iy = (int)Math.Floor( fy );
					double tx = fx - ix, ty = fy - iy;
					double[] rgb = new double[3];
					for( int dy = 0; dy < 2; dy++ ) for( int dx = 0; dx < 2; dx++ ) {
						int qx = Math.Max( 0, Math.Min( T.Width - 1, ix + dx ) ), qy = Math.Max( 0, Math.Min( T.Height - 1, iy + dy ) );
						uint c = T.ARGB[qy * T.Width + qx];
						double f = (dx == 0 ? 1 - tx : tx) * (dy == 0 ? 1 - ty : ty);
						rgb[0] += f * ((c >> 16) & 0xff); rgb[1] += f * ((c >> 8) & 0xff); rgb[2] += f * (c & 0xff);
					}
					// (lm* -smallsamples k: each counted k times; the by-triangle score weighs such a triangle like any other, the fit by
					// texel area next to nothing: we10's core-wall strips stayed 255 against retail's 8, 11/22)...
					LmSample ss = Make( w[0], w[1], w[2], (int)Math.Round( rgb[0] ), (int)Math.Round( rgb[1] ), (int)Math.Round( rgb[2] ), -1, -1 );
					for( int rr = 0; rr < Math.Max( 1, SmallSamples ); rr++ ) S.Samples.Add( ss );
				}
			}
		}

		// A sample's own triangle (its corners), for the ray test's edge-neighbour rule; null when unknown...
		public double[] TriOf( LmSample s ) { return s.TriIdx >= 0 && s.TriIdx < TriData.Count ? TriData[s.TriIdx] : null; }

		// How much of the ray from a sample gets through (LmBvh.Transmit with its plane and its triangle)...
		public double Through( LmSample s, double dx, double dy, double dz, double tMin, double tMax ) {
			return Bvh.Transmit( s.X, s.Y, s.Z, dx, dy, dz, tMin, tMax, s.Plane, TriOf( s ) );
		}

		// One light's direct contribution at a sample (rgb, 0-1 scale before clamping)...
		public bool Direct( LmSample s, LmLight L, double[] rgb, bool bShadows ) {
			double f, fR = 1, fG = 1, fB = 1;
			if( L.Type == 2 ) {
				double c = -(L.DX * s.NX + L.DY * s.NY + L.DZ * s.NZ);
				if( c <= 0 ) return false;
				f = c;
				if( bShadows ) {
					if( Bvh.Transmit( s.X, s.Y, s.Z, -L.DX * 1e8, -L.DY * 1e8, -L.DZ * 1e8, 0.5 / 1e8, 1.0, s.Plane, TriOf( s ), out fR, out fG, out fB ) <= 0 ) return false;
				}
			} else {
				double vx = L.X - s.X, vy = L.Y - s.Y, vz = L.Z - s.Z, e = L.Att * 2;
				if( !(Math.Abs( vx ) < e && Math.Abs( vy ) < e && Math.Abs( vz ) < e) ) return false;
				double r = Math.Sqrt( vx * vx + vy * vy + vz * vz );
				if( r == 0 ) return false;
				double c = (vx * s.NX + vy * s.NY + vz * s.NZ) / r;
				if( c <= 0 ) return false;
				f = c / (Math.PI * r * r);
				if( L.Type == 0 ) {
					double fAS = -(vx * L.DX + vy * L.DY + vz * L.DZ) / r;
					if( fAS <= 0 ) return false;
					double S = (fAS - L.CosOuter) * L.InvSpread;
					if( S <= 0 ) return false;
					if( S < 1 ) f *= S;
				}
				f *= L.Att;
				if( bShadows ) {
					if( Bvh.Transmit( s.X, s.Y, s.Z, vx, vy, vz, 0.001, 1.0, s.Plane, TriOf( s ), out fR, out fG, out fB ) <= 0 ) return false;
				}
			}
			rgb[0] += f * fR * L.CR; rgb[1] += f * fG * L.CG; rgb[2] += f * fB * L.CB;
			return true;
		}

		// The sky's geometry at a sample: for each of the 26 directions, cos x visible / 26, and the direction's
		// elevation (horizon -> zenith blend); sky colour per direction = clamp(h + (z - h) x y)...
		public void Sky( LmSample s, double[] Horiz, double[] Zenith, double fIntens, double[] rgb, bool bShadows ) {
			// (colours past 1: pasm clamps the colour and multiplies by light_map_skylight_intens, so the excess is
			// intensity, as SkySplit writes it to the .aid. we01's open plaza needs about 1.3/1.0/0.8)...
			double fOver = Math.Max( 1, Math.Max( Horiz.Max(), Zenith.Max() ) );
			if( fOver > 1 ) { Horiz = Horiz.Select( x => x / fOver ).ToArray(); Zenith = Zenith.Select( x => x / fOver ).ToArray(); fIntens *= fOver; }
			float[,] aDirs = SkyDetail == 2 ? _aIco2 : _aIco1;
			int nDirs = aDirs.GetLength( 0 );
			for( int k = 0; k < nDirs; k++ ) {
				double dx = aDirs[k, 0], dy = aDirs[k, 2], dz = aDirs[k, 1];
				double c = dx * s.NX + dy * s.NY + dz * s.NZ;
				if( c <= 0 ) continue;
				double tr = bShadows ? Through( s, dx * 10000, dy * 10000, dz * 10000, 0.0001, 1.0 ) : 1;
				if( tr <= 0 ) continue;
				double E = fIntens / (nDirs - 1) * c * tr;
				for( int ch = 0; ch < 3; ch++ ) {
					double sc = Horiz[ch] + (Zenith[ch] - Horiz[ch]) * dy;
					rgb[ch] += E * Math.Max( 0, Math.Min( 1, sc ) );
				}
			}
		}

		// pasm starts every element's illumination at 0.01 a channel (ElementMap.cpp 170 and 325, lightmap and vertex map):
		// a texel no light reaches is (u8)(0.01 x 255) = 2, never 0, and every lit one carries it too. Texel takes the
		// light without it; BaseTexel adds it...
		public const double BASE = 0.01;
		public static int[] BaseTexel( double[] rgb, int[] Floor ) {
			return Texel( new[] { rgb[0] + BASE, rgb[1] + BASE, rgb[2] + BASE }, Floor );
		}

		// pasm's texel from the summed light (ApplyGamma, SetColor, the ambient floor)...
		public static int[] Texel( double[] rgb, int[] Floor ) {
			double r = rgb[0], g = rgb[1], b = rgb[2], m = Math.Sqrt( r * r + g * g + b * b );
			if( m > 2 ) { double k = 2 / m; r *= k; g *= k; b *= k; }
			int[] t = { (int)(Math.Max( 0, Math.Min( 1, r ) ) * 255), (int)(Math.Max( 0, Math.Min( 1, g ) ) * 255), (int)(Math.Max( 0, Math.Min( 1, b ) ) * 255) };
			if( Floor != null ) for( int ch = 0; ch < 3; ch++ ) t[ch] = Math.Max( t[ch], Floor[ch] );
			return t;
		}
	}

	static class LightModelCmd {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		// Sky settings from an .aid (light_map_skylight_*); null without detail...
		public static Tuple<double[], double[], double> ReadSky( string sAid ) {
			if( sAid == null || !File.Exists( sAid ) ) return null;
			var D = new Dictionary<string, double>( StringComparer.OrdinalIgnoreCase );
			foreach( string sLine in File.ReadAllLines( sAid ) ) {
				if( sLine.Contains( "#" ) ) continue;
				int n = sLine.IndexOf( '=' );
				if( n < 0 ) continue;
				double f;
				if( double.TryParse( sLine.Substring( n + 1 ).Trim(), NumberStyles.Float, IC, out f ) ) D[sLine.Substring( 0, n ).Trim()] = f;
			}
			double d;
			if( !D.TryGetValue( "light_map_skylight_detail", out d ) || d < 1 ) return null;
			Func<string, double, double> Get = ( k, def ) => { double v; return D.TryGetValue( k, out v ) ? v : def; };
			// (pasm's defaults: horizon 0.5/0.25/0, zenith 0.1/0.1/0.5, intensity 1; the colours are 0-255 in the .aid)
			double[] h = { Get( "light_map_skylight_horiz_red", 127.5 ) / 255, Get( "light_map_skylight_horiz_green", 63.75 ) / 255, Get( "light_map_skylight_horiz_blue", 0 ) / 255 };
			double[] z = { Get( "light_map_skylight_zenith_red", 25.5 ) / 255, Get( "light_map_skylight_zenith_green", 25.5 ) / 255, Get( "light_map_skylight_zenith_blue", 127.5 ) / 255 };
			return Tuple.Create( h, z, Get( "light_map_skylight_intens", 1.0 ) );
		}

		// lmmodel <mst> <source .wld> [-samples n] [-noshadow] [-dump <csv>]: the source's bake lights, sky (its .aid) and
		// ambient through the model, against the master file's lightmaps...
		public static int Run( string[] asArgs ) {
			string sWld = asArgs[2];
			int nMax = 200000;
			int i = Array.IndexOf( asArgs, "-samples" ); if( i > 0 ) nMax = int.Parse( asArgs[i + 1] );
			bool bShadows = !asArgs.Contains( "-noshadow" );
			int nDump = Array.IndexOf( asArgs, "-dump" );
			string sBase = Path.GetFileNameWithoutExtension( sWld );
			ApeFile f = ApeFile.Read( File.ReadAllBytes( sWld ) );
			using( Mst Master = new Mst( asArgs[1] ) ) {
				MstEntry e = Master.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, sBase, StringComparison.OrdinalIgnoreCase ) );
				XbWorld w = XbWorld.Read( Master, e );
				var Objects = f.Objects.Where( o => (o.Flags & 0x1) != 0 && (o.Flags & 0x8100) == 0 ).Select( o => Tuple.Create( o.Name, o.Orientation ) ).ToList();
				DateTime t0 = DateTime.Now;
				LmScene S = LmScene.Build( Master, w, Objects, nMax );
				Console.WriteLine( "{0}: {1} samples, {2} casters ({3} objects of {4} static; {5} NO_DRAW object triangles), {6:0.0} s", sBase, S.Samples.Count, S.Casters, S.CasterObjects, Objects.Count, S.NoDrawCasters, (DateTime.Now - t0).TotalSeconds );
				List<LmLight> Lights = LmLight.Dedup( f.Lights.Where( l => (l.Flags & 0x20) != 0 && (l.Flags & 0x2) == 0 && l.Type != 3 ).Select( LmLight.FromApe ).ToList() );
				int[] Floor = LmLight.AmbientFloor( f.Lights );
				var Sky = ReadSky( Path.ChangeExtension( sWld, ".aid" ) );
				Console.WriteLine( "  {0} bake lights ({1} spot, {2} omni, {3} dir), ambient floor {4}/{5}/{6}, sky {7}", Lights.Count, Lights.Count( l => l.Type == 0 ), Lights.Count( l => l.Type == 1 ), Lights.Count( l => l.Type == 2 ),
					Floor[0], Floor[1], Floor[2], Sky == null ? "none" : string.Format( IC, "h {0:0.##}/{1:0.##}/{2:0.##} z {3:0.##}/{4:0.##}/{5:0.##} x{6}", Sky.Item1[0], Sky.Item1[1], Sky.Item1[2], Sky.Item2[0], Sky.Item2[1], Sky.Item2[2], Sky.Item3 ) );
				t0 = DateTime.Now;
				int[][] Pred = new int[S.Samples.Count][];
				double[][] Raw = new double[S.Samples.Count][];
				Parallel.For( 0, S.Samples.Count, k => {
					double[] rgb = new double[3];
					foreach( LmLight L in Lights ) S.Direct( S.Samples[k], L, rgb, bShadows );
					if( Sky != null ) S.Sky( S.Samples[k], Sky.Item1, Sky.Item2, Sky.Item3, rgb, bShadows );
					Raw[k] = rgb;
					Pred[k] = LmScene.BaseTexel( rgb, Floor );
				} );
				Console.WriteLine( "  modelled in {0:0.0} s", (DateTime.Now - t0).TotalSeconds );
				// Error: all samples; then by retail brightness...
				double[] Sq = new double[3], Sg = new double[3];
				int n = S.Samples.Count;
				int[] anTop = { 8, 32, 64, 128, 256 };
				long[] anN = new long[5]; double[] afD = new double[5], afA = new double[5], afSq = new double[5];
				double fXY = 0, fXX = 0;
				for( int k = 0; k < n; k++ ) {
					LmSample s = S.Samples[k];
					int[] o = { s.R, s.G, s.B };
					for( int ch = 0; ch < 3; ch++ ) { double d = Pred[k][ch] - o[ch]; Sq[ch] += d * d; Sg[ch] += d; }
					int nB = 0; int fBright = Math.Max( s.R, Math.Max( s.G, s.B ) );
					while( nB < 4 && fBright >= anTop[nB] ) nB++;
					double fd = (Pred[k][0] + Pred[k][1] + Pred[k][2] - s.R - s.G - s.B) / 3.0;
					anN[nB]++; afD[nB] += fd; afA[nB] += (s.R + s.G + s.B) / 3.0; afSq[nB] += fd * fd;
					// (scale fit on unsaturated, above-floor samples)
					for( int ch = 0; ch < 3; ch++ ) {
						if( o[ch] >= 250 || o[ch] <= Floor[ch] + 1 ) continue;
						double x = Raw[k][ch] * 255;
						if( x <= 0 || x >= 250 ) continue;
						fXY += x * o[ch]; fXX += x * x;
					}
				}
				Console.WriteLine( string.Format( IC, "  RMS R {0:0.0} G {1:0.0} B {2:0.0}; mean model - retail {3:+0.0;-0.0}/{4:+0.0;-0.0}/{5:+0.0;-0.0}; best scale {6:0.000}",
					Math.Sqrt( Sq[0] / n ), Math.Sqrt( Sq[1] / n ), Math.Sqrt( Sq[2] / n ), Sg[0] / n, Sg[1] / n, Sg[2] / n, fXX > 0 ? fXY / fXX : 0 ) );
				string[] asBin = { "0-7", "8-31", "32-63", "64-127", "128+" };
				for( int k = 0; k < 5; k++ ) if( anN[k] > 0 )
					Console.WriteLine( string.Format( IC, "  retail {0,-6}: {1,5:0.0}% of samples, retail {2,5:0.0}, model - retail {3:+0.0;-0.0} (RMS {4:0.0})", asBin[k], 100.0 * anN[k] / n, afA[k] / anN[k], afD[k] / anN[k], Math.Sqrt( afSq[k] / anN[k] ) ) );
				if( nDump > 0 ) {
					using( StreamWriter W = new StreamWriter( asArgs[nDump + 1] ) ) {
						W.WriteLine( "px,py,pz,nx,ny,nz,R,G,B,mR,mG,mB,tex,u,v" );
						for( int k = 0; k < n; k++ ) {
							LmSample s = S.Samples[k];
							W.WriteLine( string.Format( IC, "{0:0.##},{1:0.##},{2:0.##},{3:0.###},{4:0.###},{5:0.###},{6},{7},{8},{9},{10},{11},{12},{13},{14}", s.X, s.Y, s.Z, s.NX, s.NY, s.NZ, s.R, s.G, s.B, Pred[k][0], Pred[k][1], Pred[k][2], S.TexNames[s.Tex], s.U, s.V ) );
						}
					}
				}
			}
			return 0;
		}
	}
}
