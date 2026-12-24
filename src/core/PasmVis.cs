//////////////////////////////////////////////////////////////////////////////////////
// PasmVis.cs - pasm's vis cell arithmetic, bit for bit, and the cell corners that give
// the compiled spheres and cell tree boxes back.
//
// Author: unpasm
//////////////////////////////////////////////////////////////////////////////////////
// What pasm makes of a cell's corner points (App/pasm2 PortalData.cpp, KongToVisFile.cpp;
// pasm.exe by address):
//   CPortalData_Cell::RecomputeBoundingSphere (1026; 004334A0): the smaller of the box's
//     sphere (utils_GetBoundingSphereFromMinMax, 00404E20: half the diagonal, its length
//     by fmath_Sqrt = rcpss( rsqrtss ), times 1.001) and the sphere round the corners'
//     average (CalculateCentroid 004328D0: the corners added in their order, a float each
//     step, times float( 1 / n ); CalculateFurthestDistFromPt 00432940: the greatest
//     squared distance, compared on the x87 stack and kept as a float, its fsqrt), then
//     the radius times 1.001 (so the box's is padded twice).
//   CPortalData_Vol::RecomputeBoundingSphere (2084): the centre the cells' sphere centres
//     added and times float( 1 / cells ), the radius the furthest corner of any cell.
//   CKongToVisFile::ComputeCellBBoxAndVol (1857; 00426750) and CreateCellNode (2004): a
//     tree node's box is the box of its cells' corners; a node that holds one cell alone
//     has that cell's box.
// The master holds a cell's planes, not its corners: unpasm rebuilds them where three
// planes meet, a few float steps off, and pasm's spheres and boxes of them come out a
// few steps off too.  Fit moves each corner by float steps until pasm's arithmetic gives
// the compiled cell sphere, the box of the cell's tree node and the volume's sphere; the
// corners of the faces pasm made its portals of (DecompileWorld._PortalFaces) are held.
// The corners' order counts as well: the average is a float sum in the order the source
// lists them (3ds Max's vertex order, which the master does not hold), so Fit also
// changes the order of the list (a cell whose eight corners are all portal corners, exact
// to the bit, still gave a centre one float step off in unpasm's own order).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/23/26 unpasm      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	static class PasmVis {
		public const float FUDGE = 1.001f;

		// Three products added on the x87 stack (64-bit precision): the exact sum to the nearest double once...
		static double _Sum3( double a, double b, double c ) {
			double s1 = a + b, t = s1 - a, e1 = (a - (s1 - t)) + (b - t);
			double s2 = s1 + c, u = s2 - s1, e2 = (s1 - (s2 - u)) + (c - u);
			return s2 + (e1 + e2);
		}

		// CFVec3 operator - then Mag2() (0044D230, 00404AE0): the differences floats, the sum left on the x87 stack...
		public static double Dist2( Vec3 c, Vec3 p ) {
			float dx = (float)(c.X - p.X), dy = (float)(c.Y - p.Y), dz = (float)(c.Z - p.Z);
			return _Sum3( (double)dx * dx, (double)dy * dy, (double)dz * dz );
		}

		// CFVec3::Min / Max (004253B0, 00425410) keep their own value only where it is the lesser / greater: of two equal ones
		// the later corner's stays, which tells where one is 0 and the other -0 (the box's side then has the later one's sign)...
		public static void Box( List<Vec3> P, out Vec3 lo, out Vec3 hi ) {
			lo = P[0]; hi = P[0];
			for( int i = 1; i < P.Count; i++ ) {
				Vec3 p = P[i];
				if( !(lo.X < p.X) ) lo.X = p.X; if( !(lo.Y < p.Y) ) lo.Y = p.Y; if( !(lo.Z < p.Z) ) lo.Z = p.Z;
				if( !(hi.X > p.X) ) hi.X = p.X; if( !(hi.Y > p.Y) ) hi.Y = p.Y; if( !(hi.Z > p.Z) ) hi.Z = p.Z;
			}
		}

		// utils_GetBoundingSphereFromMinMax (the radius with its own 1.001)...
		public static void BoxSphere( Vec3 lo, Vec3 hi, out Vec3 c, out float r ) {
			float dx = (float)((float)(hi.X - lo.X) * 0.5f), dy = (float)((float)(hi.Y - lo.Y) * 0.5f), dz = (float)((float)(hi.Z - lo.Z) * 0.5f);
			c = new Vec3( (float)(lo.X + dx), (float)(lo.Y + dy), (float)(lo.Z + dz) );
			r = (float)((double)PasmSphere.FastSqrt( (float)_Sum3( (double)dx * dx, (double)dy * dy, (double)dz * dz ) ) * FUDGE);
		}

		public static Vec3 Centroid( List<Vec3> P ) {
			float x = 0, y = 0, z = 0;
			for( int i = 0; i < P.Count; i++ ) { x = (float)(x + P[i].X); y = (float)(y + P[i].Y); z = (float)(z + P[i].Z); }
			float k = (float)(1.0 / P.Count);
			return new Vec3( (float)(x * k), (float)(y * k), (float)(z * k) );
		}

		// The greatest squared distance from c as pasm keeps it (a float, each candidate compared before it is rounded)...
		public static float Furthest2( List<Vec3> P, Vec3 c, float fMag2 ) {
			for( int i = 0; i < P.Count; i++ ) {
				double d = Dist2( c, P[i] );
				if( d > fMag2 ) fMag2 = (float)d;
			}
			return fMag2;
		}
		public static float AcuSqrt( float f ) { return (float)Math.Sqrt( (double)f ); }

		public static Sphere CellSphere( List<Vec3> P, out bool bBox ) {
			Vec3 lo, hi, bc; float br;
			Box( P, out lo, out hi );
			BoxSphere( lo, hi, out bc, out br );
			Sphere s;
			s.Pos = Centroid( P );
			s.Radius = AcuSqrt( Furthest2( P, s.Pos, 0 ) );
			bBox = br < s.Radius;
			if( bBox ) { s.Pos = bc; s.Radius = br; }
			s.Radius = (float)((double)s.Radius * FUDGE);
			return s;
		}

		// A volume's centre from its cells' spheres...
		public static Vec3 VolCentre( IEnumerable<Sphere> Cells ) {
			float x = 0, y = 0, z = 0; int n = 0;
			foreach( Sphere s in Cells ) { x = (float)(x + s.Pos.X); y = (float)(y + s.Pos.Y); z = (float)(z + s.Pos.Z); n++; }
			float k = (float)(1.0 / n);
			return new Vec3( (float)(x * k), (float)(y * k), (float)(z * k) );
		}

		// What a cell's corners have to give.  Lo / Hi: the box's side where the cell tree tells it (Has), else the side it
		// may not pass (the box of the node that holds it)...
		public class Target {
			public Sphere Sphere;
			public float[] Lo = new float[3], Hi = new float[3];
			public bool[] HasLo = new bool[3], HasHi = new bool[3], BoundLo = new bool[3], BoundHi = new bool[3];
			public bool HasVol;				// (the volume's radius from this cell: the furthest corner from VolC, not under OtherMag2)
			public Vec3 VolC;
			public float VolR, OtherMag2;
		}

		// Floats in order, as integers: a step of one is the next float (-0 one under 0: the two are told apart)...
		static int _Ord( float f ) { int b = FBits.Of( f ); return b >= 0 ? b : -(b & int.MaxValue) - 1; }
		static float _Float( int n ) { return FBits.To( n >= 0 ? n : (-(n + 1)) | int.MinValue ); }
		static long _Off( float a, float b ) { long d = (long)_Ord( a ) - _Ord( b ); if( d < 0 ) d = -d; return d > CAP ? CAP : d; }
		const long CAP = 1 << 16;
		static float _Get( Vec3 v, int a ) { return a == 0 ? v.X : a == 1 ? v.Y : v.Z; }
		static Vec3 _With( Vec3 v, int a, float f ) { if( a == 0 ) v.X = f; else if( a == 1 ) v.Y = f; else v.Z = f; return v; }
		public static long Steps( float a, float b ) { return _Off( a, b ); }

		// How far the corners are from the target, in float steps of what pasm makes of them (0: all of it to the bit)...
		public static long Cost( List<Vec3> P, Target t ) {
			Vec3 lo, hi, bc; float br;
			Box( P, out lo, out hi );
			long n = 0;
			for( int a = 0; a < 3; a++ ) {
				float l = _Get( lo, a ), h = _Get( hi, a );
				// (a side the tree does not tell may not pass the node's; where both are zero it has the node's sign: Box)
				if( t.HasLo[a] ) n += 4 * _Off( l, t.Lo[a] ); else if( t.BoundLo[a] && (l < t.Lo[a] || (l == 0 && t.Lo[a] == 0)) ) n += 4 * _Off( l, t.Lo[a] );
				if( t.HasHi[a] ) n += 4 * _Off( h, t.Hi[a] ); else if( t.BoundHi[a] && (h > t.Hi[a] || (h == 0 && t.Hi[a] == 0)) ) n += 4 * _Off( h, t.Hi[a] );
			}
			BoxSphere( lo, hi, out bc, out br );
			Vec3 c = Centroid( P );
			float r = AcuSqrt( Furthest2( P, c, 0 ) );
			if( br < r ) { c = bc; r = br; }
			r = (float)((double)r * FUDGE);
			n += _Off( c.X, t.Sphere.Pos.X ) + _Off( c.Y, t.Sphere.Pos.Y ) + _Off( c.Z, t.Sphere.Pos.Z ) + _Off( r, t.Sphere.Radius );
			if( t.HasVol ) n += _Off( AcuSqrt( Furthest2( P, t.VolC, t.OtherMag2 ) ), t.VolR );
			return n;
		}

		public static int Reach = 32768;			// (float steps a coordinate may go from the rebuilt corner, at most)
		public static int Tries = 60000;		// (moves tried at each reach)

		public static bool Orders = true;		// (the corners' order in the list changed too)

		// Every order of up to eight corners, the first that costs nothing (anOrder: P[i] is the corner that was at anOrder[i])...
		static bool _FirstOrder( List<Vec3> P, int[] anOrder, Target t ) {
			int n = P.Count;
			int[] an = Enumerable.Range( 0, n ).ToArray();
			Vec3[] Was = P.ToArray();
			while( true ) {
				// (the next permutation in dictionary order)
				int i = n - 2;
				while( i >= 0 && an[i] > an[i + 1] ) i--;
				if( i < 0 ) break;
				int j = n - 1;
				while( an[j] < an[i] ) j--;
				int x = an[i]; an[i] = an[j]; an[j] = x;
				Array.Reverse( an, i + 1, n - i - 1 );
				for( int k = i; k < n; k++ ) P[k] = Was[an[k]];
				if( Cost( P, t ) == 0 ) {
					int[] anWas = (int[])anOrder.Clone();
					for( int k = 0; k < n; k++ ) anOrder[k] = anWas[an[k]];
					return true;
				}
			}
			for( int k = 0; k < n; k++ ) P[k] = Was[k];
			return false;
		}

		// The corners moved, each coordinate by float steps (the held ones not), and listed in another order (anOrder: the
		// corner now at i was at anOrder[i]; abHeld goes with it), until Cost is 0; false: left as they were.
		// The same answer for the same cell every time (its own random numbers)...
		public static bool Fit( List<Vec3> P, bool[] abHeld, Target t, int nSeed, int[] anOrder ) {
			for( int i = 0; i < P.Count; i++ ) anOrder[i] = i;
			long nCost = Cost( P, t );
			if( nCost == 0 ) return true;
			Vec3[] Was = P.ToArray();
			bool[] abWas = (bool[])abHeld.Clone();
			// (first the order alone, where every order can be gone through)
			if( Orders && P.Count <= 8 && _FirstOrder( P, anOrder, t ) ) {
				for( int i = 0; i < P.Count; i++ ) abHeld[i] = abWas[anOrder[i]];
				return true;
			}
			List<int> Free = Enumerable.Range( 0, P.Count ).Where( i => !abHeld[i] ).ToList();
			if( Free.Count == 0 && !Orders ) return false;
			// (a side of the box the tree tells: the free corners beyond it put on it, or the nearest one where none reaches
			// it; float steps cannot be counted across zero, where a side of a millionth is millions of steps from 0)
			Vec3 lo, hi;
			Box( P, out lo, out hi );
			for( int a = 0; a < 3; a++ ) for( int nSide = 0; nSide < 2; nSide++ ) {
				if( !(nSide == 0 ? t.HasLo[a] : t.HasHi[a]) ) continue;
				float fTo = nSide == 0 ? t.Lo[a] : t.Hi[a], fNow = _Get( nSide == 0 ? lo : hi, a );
				if( FBits.Of( fTo ) == FBits.Of( fNow ) ) continue;
				int nNear = -1;
				foreach( int i in Free ) {
					float f = _Get( P[i], a );
					if( nSide == 0 ? f < fTo : f > fTo ) { P[i] = _With( P[i], a, fTo ); nNear = -2; }
					else if( nNear != -2 && (nNear < 0 || Math.Abs( f - fTo ) < Math.Abs( _Get( P[nNear], a ) - fTo )) ) nNear = i;
				}
				if( nNear >= 0 && !Enumerable.Range( 0, P.Count ).Any( i => FBits.Of( _Get( P[i], a ) ) == FBits.Of( fTo ) ) ) P[nNear] = _With( P[nNear], a, fTo );
			}
			nCost = Cost( P, t );
			Vec3[] From = P.ToArray();
			bool[] abNow = (bool[])abHeld.Clone();		// (held, by place in the list as it is now)
			Func<Random, int> Pick = R => { int i = R.Next( P.Count ); while( abNow[i] ) i = R.Next( P.Count ); return i; };
			int[][] anBase = From.Select( p => new[] { _Ord( p.X ), _Ord( p.Y ), _Ord( p.Z ) } ).ToArray();
			int[][] anOff = Was.Select( p => new int[3] ).ToArray();
			Random Rnd = new Random( nSeed );
			Action<int, int, int> Set = ( i, a, nOff ) => {
				anOff[i][a] = nOff;
				Vec3 p = P[i]; float f = _Float( anBase[i][a] + nOff );
				if( a == 0 ) p.X = f; else if( a == 1 ) p.Y = f; else p.Z = f;
				P[i] = p;
			};
			for( int nReach = 2; nReach <= Reach && nCost != 0; nReach *= 4 ) {
				int nBits = 1; while( (1 << nBits) < nReach ) nBits++;
				for( int nTry = 0; nTry < Tries && nCost != 0; nTry++ ) {
					if( Orders && (Free.Count == 0 || Rnd.Next( 5 ) == 0) ) {
						// (two corners change places in the list: their steps and holds go with them)
						int x = Rnd.Next( P.Count ), y = Rnd.Next( P.Count );
						if( x == y ) continue;
						Action Swap = () => {
							Vec3 v = P[x]; P[x] = P[y]; P[y] = v;
							int[] q = anBase[x]; anBase[x] = anBase[y]; anBase[y] = q;
							q = anOff[x]; anOff[x] = anOff[y]; anOff[y] = q;
							int o = anOrder[x]; anOrder[x] = anOrder[y]; anOrder[y] = o;
							bool b = abNow[x]; abNow[x] = abNow[y]; abNow[y] = b;
						};
						Swap();
						long m = Cost( P, t );
						if( m < nCost || (m == nCost && Rnd.Next( 4 ) == 0) ) nCost = m; else Swap();
						continue;
					}
					if( Free.Count == 0 ) continue;
					int i = Pick( Rnd ), a = Rnd.Next( 3 ), s = (1 << Rnd.Next( nBits + 1 )) * (Rnd.Next( 2 ) == 0 ? 1 : -1);
					int j = Free.Count > 1 && Rnd.Next( 5 ) < 2 ? Pick( Rnd ) : -1;
					if( j == i ) j = -1;
					int nI = anOff[i][a], nJ = j >= 0 ? anOff[j][a] : 0;
					if( Math.Abs( nI + s ) > nReach || (j >= 0 && Math.Abs( nJ - s ) > nReach) ) continue;
					Set( i, a, nI + s );
					if( j >= 0 ) Set( j, a, nJ - s );
					long n = Cost( P, t );
					if( n < nCost || (n == nCost && Rnd.Next( 4 ) == 0) ) {
						nCost = n;
					} else {
						Set( i, a, nI );
						if( j >= 0 ) Set( j, a, nJ );
					}
				}
			}
			if( nCost != 0 ) {
				for( int i = 0; i < P.Count; i++ ) { P[i] = Was[i]; anOrder[i] = i; }
				return false;
			}
			for( int i = 0; i < P.Count; i++ ) abHeld[i] = abWas[anOrder[i]];
			Free = Enumerable.Range( 0, P.Count ).Where( i => !abHeld[i] ).ToList();
			// (and each coordinate as near the rebuilt corner as still gives it all)
			for( bool bAny = true; bAny; ) {
				bAny = false;
				foreach( int i in Free ) for( int a = 0; a < 3; a++ ) {
					int nOff = anOff[i][a];
					if( nOff == 0 ) continue;
					foreach( int nTo in nOff > 0 ? new[] { 0, nOff / 2, nOff - 1 } : new[] { 0, nOff / 2, nOff + 1 } ) {
						if( nTo == nOff ) continue;
						Set( i, a, nTo );
						if( Cost( P, t ) == 0 ) { bAny = true; break; }
						Set( i, a, nOff );
					}
				}
			}
			return true;
		}
	}
}
