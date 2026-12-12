// PasmCells.cs : pasm's test of two vis cells against each other (App\pasm2\PortalData.cpp
// CPortalData_Cell::DoCellsIntersect and what it calls), in float as pasm runs it, on a cell as unpasm writes it.
// pasm runs it on every pair of cells in a volume as it loads a world (ClipOverlappingCells) and stops with an
// "Intra-Volume Clipping Error" on a negative result...
using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	// A cell as written: corners, edges (a, b, face count, face 0, face 1), faces (corner indices, edge indices),
	// each face's outward normal and centroid (pasm's face plane)...
	class CellGeom {
		public List<Vec3> Pts = new List<Vec3>();
		public List<int[]> Edges = new List<int[]>();
		public List<int[]> Faces = new List<int[]>(), FaceEdges = new List<int[]>();
		public List<Vec3> Normals = new List<Vec3>(), Centroids = new List<Vec3>();
	}

	static class PasmCells {
		const float EPS = 0.01f, EPS2 = EPS * EPS;
		const int IN = 1, OUT = 2, ON = 3, INOUT = 4;

		class C {
			public Vec3[] P; public int[][] E; public Vec3[] FC, FN; public int[][] FE;
			public Vec3 SC; public float SR;
		}

		static float Dot( Vec3 a, Vec3 b ) { return (float)((float)((float)(a.X * b.X) + (float)(a.Y * b.Y)) + (float)(a.Z * b.Z)); }
		static Vec3 Sub( Vec3 a, Vec3 b ) { return new Vec3( a.X - b.X, a.Y - b.Y, a.Z - b.Z ); }
		static Vec3 Add( Vec3 a, Vec3 b ) { return new Vec3( a.X + b.X, a.Y + b.Y, a.Z + b.Z ); }
		static Vec3 Mul( Vec3 a, float f ) { return new Vec3( a.X * f, a.Y * f, a.Z * f ); }
		static Vec3 Cross( Vec3 a, Vec3 b ) { return new Vec3( a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X ); }

		static C _Of( CellGeom g ) {
			C c = new C();
			c.P = g.Pts.ToArray(); c.E = g.Edges.ToArray(); c.FC = g.Centroids.ToArray(); c.FN = g.Normals.ToArray(); c.FE = g.FaceEdges.ToArray();
			// (RecomputeBoundingSphere: the smaller of the box's sphere and the centroid's, padded 1.001)...
			Vec3 lo = new Vec3( c.P.Min( p => p.X ), c.P.Min( p => p.Y ), c.P.Min( p => p.Z ) ), hi = new Vec3( c.P.Max( p => p.X ), c.P.Max( p => p.Y ), c.P.Max( p => p.Z ) );
			Vec3 bc = Mul( Add( lo, hi ), 0.5f ), d = Sub( hi, lo );
			float br = (float)Math.Sqrt( Dot( d, d ) ) * 0.5f;
			Vec3 ce = new Vec3( 0, 0, 0 );
			foreach( Vec3 p in c.P ) ce = Add( ce, p );
			ce = Mul( ce, 1.0f / c.P.Length );
			float r = c.P.Max( p => (float)Math.Sqrt( Dot( Sub( ce, p ), Sub( ce, p ) ) ) );
			if( br < r ) { c.SC = bc; c.SR = br; } else { c.SC = ce; c.SR = r; }
			c.SR *= 1.001f;
			return c;
		}

		static int _Side( Vec3 pc, Vec3 pn, Vec3 p, out float t ) {
			Vec3 d = Sub( p, pc );
			t = 0;
			if( Dot( d, d ) <= EPS2 ) return ON;
			t = Dot( d, pn );
			if( t > EPS ) return OUT;
			if( t >= -EPS ) { t = 0; return ON; }
			t = -t;
			return IN;
		}

		static int _PointToCell( C c, Vec3 p ) {
			Vec3 d = Sub( p, c.SC );
			if( Dot( d, d ) > c.SR * c.SR ) return OUT;
			float fBest = float.MaxValue, t;
			for( int i = 0; i < c.FC.Length; i++ ) {
				if( _Side( c.FC[i], c.FN[i], p, out t ) == OUT ) return OUT;
				if( t < fBest ) fBest = t;
			}
			return fBest > 0 ? IN : ON;
		}

		static int _CellToPlane( C c, Vec3 pc, Vec3 pn ) {
			float t;
			int[] pl = c.P.Select( p => _Side( pc, pn, p, out t ) ).ToArray();
			int[] el = c.E.Select( e => pl[e[0]] == pl[e[1]] ? pl[e[0]] : pl[e[0]] == ON ? pl[e[1]] : pl[e[1]] == ON ? pl[e[0]] : INOUT ).ToArray();
			int nLoc = 0;
			for( int f = 0; f < c.FE.Length; f++ ) {
				int fl = 0;
				for( int j = 0; j < c.FE[f].Length; j++ ) {
					int l = el[c.FE[f][j]];
					if( j == 0 ) fl = l;
					else if( l == OUT ) fl = fl == IN ? INOUT : fl == ON ? OUT : fl;
					else if( l == IN ) fl = fl == OUT ? INOUT : fl == ON ? IN : fl;
					else if( l == INOUT ) fl = l;
					if( fl == INOUT ) break;
				}
				if( f == 0 ) { nLoc = fl; if( nLoc == INOUT ) return INOUT; continue; }
				if( fl == OUT ) { if( nLoc == IN ) return INOUT; if( nLoc == ON ) nLoc = OUT; }
				else if( fl == IN ) { if( nLoc == OUT ) return INOUT; if( nLoc == ON ) nLoc = IN; }
				else if( fl == INOUT ) return INOUT;
			}
			return nLoc;
		}

		static bool _Divides( C a, C b, Vec3 pc, Vec3 pn ) {
			int s1 = _CellToPlane( b, pc, pn );
			if( s1 == INOUT ) return false;
			int s2 = _CellToPlane( a, pc, pn );
			return (s2 == OUT && s1 == IN) || (s2 == IN && s1 == OUT);
		}

		static bool _PlaneBetween( C a, C b ) {
			for( int i = 0; i < a.FC.Length; i++ ) if( _Divides( a, b, a.FC[i], a.FN[i] ) ) return true;
			for( int i = 0; i < b.FC.Length; i++ ) if( _Divides( b, a, b.FC[i], b.FN[i] ) ) return true;
			foreach( int[] e1 in a.E ) {
				Vec3 d1 = Sub( a.P[e1[1]], a.P[e1[0]] );
				foreach( int[] e2 in b.E ) {
					Vec3 pt = b.P[e2[1]], d2 = Sub( pt, b.P[e2[0]] );
					pt = Sub( pt, Mul( d2, 0.5f ) );
					Vec3 n = Cross( d1, d2 );
					float m2 = Dot( n, n );
					if( m2 < EPS2 ) continue;
					n = Mul( n, (float)(1.0 / Math.Sqrt( m2 )) );
					if( _Divides( a, b, pt, n ) ) return true;
				}
			}
			return false;
		}

		static bool _SegInCell( C c, Vec3 s, Vec3 e ) {
			int ls = _PointToCell( c, s ), le = _PointToCell( c, e );
			if( ls == IN || le == IN ) return true;
			if( ls == ON && le == ON ) return _PointToCell( c, Mul( Add( s, e ), 0.5f ) ) != ON;
			if( ls == ON || le == ON ) return false;
			float fMin = 0, fMax = 1;
			for( int i = 0; i < c.FC.Length; i++ ) {
				float ds = Dot( Sub( s, c.FC[i] ), c.FN[i] ), de = Dot( Sub( e, c.FC[i] ), c.FN[i] );
				if( de > EPS && ds > EPS ) return false;
				if( de < -EPS && ds < -EPS ) continue;
				if( ds >= -EPS && ds <= EPS ) ds = 0;
				if( de >= -EPS && de <= EPS ) de = 0;
				if( de == ds ) continue;
				float t = ds / (ds - de);
				if( ds > 0 && t < fMax ) fMax = t;
				else if( t > fMin ) fMin = t;
				if( fMin > fMax ) return false;
			}
			return true;
		}

		static bool _AnyEdgeIn( C a, C b ) { return a.E.Any( e => _SegInCell( b, a.P[e[0]], a.P[e[1]] ) ); }

		static int _EdgeToCell( C c, Vec3 p0, Vec3 p1, out int l1, out int l2 ) {
			l1 = _PointToCell( c, p0 ); l2 = _PointToCell( c, p1 );
			if( l1 == ON && l2 == ON ) return _PointToCell( c, Mul( Add( p0, p1 ), 0.5f ) ) == ON ? ON : IN;
			if( l1 == l2 ) return l1;
			if( l1 == ON ) return l2;
			if( l2 == ON ) return l1;
			return INOUT;
		}

		static bool _InOut( C a, C b ) {
			int ie = -1, oe = -1;
			for( int i = 0; i < a.E.Length; i++ ) {
				int l1, l2, l = _EdgeToCell( b, a.P[a.E[i][0]], a.P[a.E[i][1]], out l1, out l2 );
				if( l == OUT && l1 == OUT && l2 == OUT ) oe = i;
				else if( l == IN ) ie = i;
				if( ie > -1 && oe > -1 ) break;
			}
			if( ie < 0 || oe < 0 ) return false;
			// (the midpoints' segment must hit a face of b: ClipEdgeToCell)...
			Vec3 s = Mul( Add( a.P[a.E[ie][0]], a.P[a.E[ie][1]] ), 0.5f ), e = Mul( Add( a.P[a.E[oe][0]], a.P[a.E[oe][1]] ), 0.5f );
			bool bHit = false;
			for( int i = 0; i < b.FC.Length; i++ ) {
				float ds = Dot( Sub( s, b.FC[i] ), b.FN[i] ), de = Dot( Sub( e, b.FC[i] ), b.FN[i] );
				if( de > EPS && ds > EPS ) return false;
				if( de < -EPS && ds < -EPS ) continue;
				if( de == ds ) continue;
				if( (de < 0 && ds > 0) || (de > 0 && ds < 0) ) bHit = true;
			}
			return bHit;
		}

		// DoCellsIntersect: 0 apart, 1 a cuts into b, 2 b into a, negative: pasm's errors (-1 both, -2/-3 no in and out
		// edge, -4 unclear)...
		public static int Intersect( CellGeom ga, CellGeom gb ) {
			C a = _Of( ga ), b = _Of( gb );
			Vec3 d = Sub( a.SC, b.SC );
			if( (float)Math.Sqrt( Dot( d, d ) ) > a.SR + b.SR ) return 0;
			if( _PlaneBetween( a, b ) ) return 0;
			if( _AnyEdgeIn( a, b ) ) {
				if( _AnyEdgeIn( b, a ) ) return -1;
				return _InOut( a, b ) ? 1 : -2;
			}
			if( _AnyEdgeIn( b, a ) ) return _InOut( b, a ) ? 2 : -3;
			if( a.P.Any( p => _PointToCell( b, p ) == IN ) || b.P.Any( p => _PointToCell( a, p ) == IN ) ) return -4;
			return 0;
		}
	}
}
