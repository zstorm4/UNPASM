// pasm's lightmapper kDOP tree (LightingSolution.cpp 2948-3222, FkDOP.cpp): 14 sides, split at the float mean of the triangle centres, leaves under 12; a triangle can stop a ray
// only if every box above it is met by fkdop_IntersectkDOPAndRay, whose 1/span is rcpss (12 bits); and the hit point must lie in the triangle's sphere (radius by fmath_Sqrt).
using System; using System.Collections.Generic;
class KTree {
	const float K = 0.577350269f; static readonly float[,] NN = { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 }, { K, K, K }, { K, K, -K }, { K, -K, -K }, { K, -K, K } };
	public class Node { public float[] lo = new float[7], hi = new float[7]; public Node up; public int n, depth; public double[] mean = new double[3]; public int cut = -1; public double near = 1e9; }
	public Node[] Leaf; public float[] Cen, R2; public int Count; public Node Root; float[,,] VI;
	public KTree( float[][] P ) {	// P: 9 floats a triangle, pasm's list order
		int n = P.Length; Leaf = new Node[n]; Cen = new float[n * 3]; R2 = new float[n]; VI = new float[n, 3, 7]; var all = new int[n];
		for( int t = 0; t < n; t++ ) { all[t] = t; float[] o = new float[3];
			for( int k = 0; k < 3; k++ ) { float lo = Math.Min( P[t][k], Math.Min( P[t][3 + k], P[t][6 + k] ) ), hi = Math.Max( P[t][k], Math.Max( P[t][3 + k], P[t][6 + k] ) ); Cen[t * 3 + k] = (float)(((double)lo + hi) * 0.5); o[k] = (float)((double)hi - Cen[t * 3 + k]); }
			float r = Unpasm.IntelSse.Rcp( Unpasm.IntelSse.Rsqrt( (float)((double)o[0] * o[0] + (double)o[1] * o[1] + (double)o[2] * o[2]) ) ); R2[t] = (float)((double)r * r);
			for( int v = 0; v < 3; v++ ) for( int a = 0; a < 7; a++ ) VI[t, v, a] = (float)((double)NN[a, 0] * P[t][v * 3] + (double)NN[a, 1] * P[t][v * 3 + 1] + (double)NN[a, 2] * P[t][v * 3 + 2]); }
		Root = Gen( all, null ); VI = null;
	}
	Node Gen( int[] T, Node up ) {
		Count++; var N = new Node { up = up, n = T.Length, depth = up == null ? 0 : up.depth + 1 }; var av = new float[7]; var mn = new float[3]; var mx = new float[3];
		for( int a = 0; a < 7; a++ ) { float lo = float.MaxValue, hi = -float.MaxValue; if( a < 3 ) { mn[a] = float.MaxValue; mx[a] = -float.MaxValue; }
			foreach( int t in T ) { if( a < 3 ) { float c = Cen[t * 3 + a]; av[a] = (float)((double)av[a] + c); if( c < mn[a] ) mn[a] = c; if( c > mx[a] ) mx[a] = c; } for( int v = 0; v < 3; v++ ) { float x = VI[t, v, a]; if( x < lo ) lo = x; if( x > hi ) hi = x; } }
			if( lo == hi ) { lo = (float)((double)lo - 0.005f); hi = (float)((double)hi + 0.005f); } if( a < 3 ) av[a] = (float)((double)av[a] / T.Length); N.lo[a] = lo; N.hi[a] = hi; }
		if( T.Length < 12 ) { foreach( int t in T ) Leaf[t] = N; return N; }
		double vx = (float)((double)mx[0] - mn[0]), vy = (float)((double)mx[1] - mn[1]), vz = (float)((double)mx[2] - mn[2]); int cut = vx > vy && vx > vz ? 0 : vy > vx && vy > vz ? 1 : 2;
		var A = new List<int>(); var B = new List<int>(); double nr = 1e9; foreach( int t in T ) { float c = Cen[t * 3 + cut]; nr = Math.Min( nr, Math.Abs( (double)c - av[cut] ) ); if( c < av[cut] ) A.Add( t ); else B.Add( t ); }
		if( A.Count == 0 || B.Count == 0 ) { foreach( int t in T ) Leaf[t] = N; return N; }
		N.cut = cut; N.near = nr; Gen( A.ToArray(), N ); Gen( B.ToArray(), N ); return N;
	}
	public static float[] Iv( float x, float y, float z ) { var r = new float[7]; for( int a = 0; a < 7; a++ ) r[a] = a == 0 ? x : a == 1 ? y : a == 2 ? z : (float)((double)NN[a, 0] * x + (double)NN[a, 1] * y + (double)NN[a, 2] * z); return r; }
	static bool Meets( Node N, float[] S, float[] E ) {
		float mx = 1f, mn = 0f;
		for( int i = 0; i < 7; i++ ) { float s = S[i], e = E[i], lo = N.lo[i], hi = N.hi[i];
			if( e < s ) { if( e > hi || s < lo ) return false; float d = (float)((double)s - e); if( Math.Abs( d ) < 0.0001f ) continue; float v = Unpasm.IntelSse.Rcp( d );
				if( e < lo ) { float w = (float)(((double)s - lo) * v); if( w < mx ) mx = w; } if( s > hi ) { float w = (float)(((double)s - hi) * v); if( w > mn ) mn = w; } }
			else { if( e < lo || s > hi ) return false; float d = (float)((double)e - s); if( Math.Abs( d ) < 0.0001f ) continue; float v = Unpasm.IntelSse.Rcp( d );
				if( e > hi ) { float w = (float)(((double)hi - s) * v); if( w < mx ) mx = w; } if( s < lo ) { float w = (float)(((double)lo - s) * v); if( w > mn ) mn = w; } }
			if( mn > mx ) return false; }
		return true;
	}
	// (the node that hides triangle t from the ray, or null when all its boxes are met)
	public Node Hides( int t, float[] S, float[] E ) { for( Node N = Leaf[t]; N != null; N = N.up ) if( !Meets( N, S, E ) ) return N; return null; }
	public bool InSphere( int t, double x, double y, double z ) { float a = (float)(Cen[t * 3] - x), b = (float)(Cen[t * 3 + 1] - y), c = (float)(Cen[t * 3 + 2] - z); return !((float)((double)a * a + (double)b * b + (double)c * c) > R2[t]); }
}
