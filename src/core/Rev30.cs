// Rev30: a retail animation back to a 30 fps source of proper rotations that pasm compiles back to retail's exact bytes
// (lmtools mtx30, and the first try of unpasm's animation step: Assets.cs).  With it: Rev30Solve.cs (a compressed key's
// rotations), Rev30Tie.cs (the same when pasm's branch test ties), Rev30U.cs (an uncompressed key's exact matrix),
// Rev30T.cs (translations).  AnimHints.cs saves what a search found.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 Duet        Created (lmtools mtx30).
// 12/17/26 unpasm      Moved to core\ for unpasm's animation step.  The frame grid's step as the exporter's float (csc folded
//                      1.0f / 4800.0f in double).  The search's state each thread's own, Rebuild() an animation; candidate lists
//                      made as they are read and kept an animation long; the key scans by halving; steps counted (Work) in
//                      place of stopwatches, so a search ends the same on every PC; a found frame set as a line (Hint).
// 12/17/26 unpasm      The search for the 42 left: threshold 0.7 tried; frames that pasm's own key test rules out left out first
//                      (SureDrops); a key's candidates that no whole choice of keys can use found exactly (the tests form a tree)
//                      and the key whose frames are wrong named at once; a step limit a bone (BoneWork); copies of the key before
//                      in a run of frames (as the exporter writes them).
// 12/17/26 unpasm      The scaled bones' one row length (_BuildLenAll): found from the keys when the search fails with the middle
//                      of pasm's scale band, and saved in the line (len=).
//////////////////////////////////////////////////////////////////////////////////////
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class Rev30 {
		static readonly System.Globalization.CultureInfo _Inv = System.Globalization.CultureInfo.InvariantCulture;

		// A float's bits and back (BitConverter has neither in the .NET Framework)...
		public static unsafe int Bits( float f ) { return *(int*)&f; }
		public static unsafe float FromBits( int n ) { return *(float*)&n; }
		// The next float up and down (MathF.BitIncrement / BitDecrement)...
		public static float Up( float f ) {
			if( float.IsNaN( f ) || float.IsPositiveInfinity( f ) ) return f;
			if( f == 0.0f ) return float.Epsilon;
			int n = Bits( f ); return FromBits( n >= 0 ? n + 1 : n - 1 );
		}
		public static float Down( float f ) {
			if( float.IsNaN( f ) || float.IsNegativeInfinity( f ) ) return f;
			if( f == 0.0f ) return -float.Epsilon;
			int n = Bits( f ); return FromBits( n >= 0 ? n - 1 : n + 1 );
		}
		// The table's entry for a quaternion, replaced...
		public static void Put( double[] q, float[] m ) { _ExactTable()[q] = m; }

		// The search's own measure of how much it has done: pasm's quaternion of a matrix worked out once is one step, and
		// the scans count their turns in the same coin.  Its limits are counted in these steps, never in seconds, so that
		// a run finds the same on any PC, however busy (the limits were 40 s a drop search and 240 s an animation)...
		[ThreadStatic] public static long Work;
		[ThreadStatic] static long _WorkStop;			// the animation is given up when Work passes this
		public const long SEED_WORK = 20000000;			// a bone's drop search from one start, times Effort
		public static long MaxWork;						// an animation's whole search (0: no limit)
		public class OverWork : Exception { }
		public static float[] BQ( float[] m ) { if( ++Work > _WorkStop ) throw new OverWork(); return PasmMath.BuildQuatT( m ); }
		public static void Did( long n ) { Work += n; if( Work > _WorkStop ) throw new OverWork(); }

		public static short CompT( float f ) { return (short)(int)((double)f * 256.0 + 0.5); }
		public static short CompO( float f ) { return (short)(int)((double)f * 16384.0 + 0.5); }
		// (The step is kept in a field: written as a constant inside the double product, the .NET Framework's csc folds
		// 1.0f / 4800.0f at double precision, and frame 50 comes out 1.66666663 where the exporter wrote 1.66666675...)
		static readonly float _TickSecs = 1.0f / 4800.0f;
		static float GridSecs( int k ) { return (float)((double)(float)(k * 160) * _TickSecs); }

		static float[] Lerp3( float f, float[] a, float[] b ) {
			float f1 = (float)(1.0 - f);
			return new float[] {
				(float)((double)(float)((double)a[0] * f1) + (float)((double)b[0] * f)),
				(float)((double)(float)((double)a[1] * f1) + (float)((double)b[1] * f)),
				(float)((double)(float)((double)a[2] * f1) + (float)((double)b[2] * f)) };
		}

		// Exact rotation matrix (f32) from a double unit quaternion (Fang convention)...
		// Rotations solved to the ulp (row 0 nudged), by the quaternion array they were solved for...
		// (each thread's own table, emptied at each animation: one table for all, weak-keyed, was a lock every thread met at
		// every lookup, and its handles a cost at every garbage collection...)
		class _ByRef : IEqualityComparer<double[]> {
			public bool Equals( double[] a, double[] b ) { return ReferenceEquals( a, b ); }
			public int GetHashCode( double[] a ) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode( a ); }
		}
		[ThreadStatic] static Dictionary<double[], float[]> _Exact;
		static Dictionary<double[], float[]> _ExactTable() { return _Exact ?? (_Exact = new Dictionary<double[], float[]>( new _ByRef() )); }
		public static double[] Neg( double[] q ) { double[] r = Minus( q ); float[] m; if( _ExactTable().TryGetValue( q, out m ) ) Put( r, m ); return r; }
		public static float[] Mtx( double[] q, float[] p ) {
			float[] mx; if( _ExactTable().TryGetValue( q, out mx ) ) { float[] mm = (float[])mx.Clone(); if( Mirror ) for( int i = 0; i < 9; i++ ) mm[i] = -mm[i]; mm[9] = p[0]; mm[10] = p[1]; mm[11] = p[2]; return _Ax( mm ); }
			double n = Math.Sqrt( q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3] );
			double x = q[0] / n, y = q[1] / n, z = q[2] / n, w = q[3] / n;
			float[] m = new float[12];
			m[0] = (float)(1 - 2 * (y * y + z * z)); m[1] = (float)(2 * (x * y + w * z)); m[2] = (float)(2 * (x * z - w * y));
			m[3] = (float)(2 * (x * y - w * z)); m[4] = (float)(1 - 2 * (x * x + z * z)); m[5] = (float)(2 * (y * z + w * x));
			m[6] = (float)(2 * (x * z + w * y)); m[7] = (float)(2 * (y * z - w * x)); m[8] = (float)(1 - 2 * (x * x + y * y));
			m[9] = p[0]; m[10] = p[1]; m[11] = p[2];
			if( Scale != 1.0f ) { double L = ScaleLen; for( int i = 0; i < 9; i++ ) m[i] = (float)((double)m[i] * L); FixScale( m ); }
			if( Mirror ) for( int i = 0; i < 9; i++ ) m[i] = -m[i];
			return _Ax( m );
		}
		// A bone whose node was scaled unevenly in Max (the Miner's bedroll: about 1.5 across, 1 along): each frame's
		// matrix is a rotation with its second and third rows longer by one constant factor.  Pasm reads the scale from
		// the first row alone (so the scale keys say 1) and its quaternion comes out longer than a unit...
		[ThreadStatic] static double _AxisK;
		[ThreadStatic] static bool _AxisSet;
		static double AxisK { get { return _AxisSet ? _AxisK : 1.0; } set { _AxisK = value; _AxisSet = value != 1.0; _CandMemo = null; } }
		static float[] _Ax( float[] m ) {
			if( _AxisSet ) for( int i = 3; i < 9; i++ ) m[i] = (float)((double)m[i] * _AxisK);
			if( _RowS != null ) for( int i = 0; i < 9; i++ ) m[i] = (float)((double)m[i] * _RowS[i / 3]);
			return m;
		}
		public static int CandCount = 24;		// rotations tried for a key (mtx30 -cands)
		public static bool ScaleScan = true;
		public static bool DbgLen;
		public static bool LenAllOn = true;		// (mtx30 -nolen: without the search for the scaled bones' one row length)
		// The one row length of an animation's scaled bones (0: not known; each scale then takes the middle of its band, and
		// the lengths at nine places in it for the exact solver).  Changing it empties everything made with the old one...
		[ThreadStatic] static double _LenAll;
		static void SetLenAll( double L ) {
			if( _LenAll == L ) return;
			_LenAll = L; _SCacheT = null; _CandMemo = null; _Exact = null;
			bool bNF = Rev30Solve.NoFlip; Rev30Solve.Reset(); Rev30Solve.NoFlip = bNF;
			float fS = _Scale; _Scale = 1.0f; ScaleLen = 1.0; ScaleLens = new List<double>(); if( fS != 1.0f ) Scale = fS;
		}
		[ThreadStatic] static double[] _RowS;		// each row's length for such a node (null: 1)
		[ThreadStatic] static double[] _SeedQ;		// a rotation found for the key _SeedK by RowSolve: MatchKey's first answer for that key
		[ThreadStatic] static int[] _SeedK;
		// How far pasm's quaternion r is outside the key's compression steps (0: inside all four).  pasm rounds
		// (int)( v + 0.5 ), toward zero: a negative K holds ( K - 1.5, K - 0.5 ]...
		static double CellMiss( float[] r, int[] K ) {
			double d = 0;
			for( int c = 0; c < 4; c++ ) {
				double v = (double)r[c] * 16384.0, mid = K[c] > 0 ? K[c] : K[c] < 0 ? K[c] - 1.0 : -0.5, half = K[c] == 0 ? 1.0 : 0.5;
				d += Math.Max( 0.0, Math.Abs( v - mid ) - half );
			}
			return d;
		}
		// A node pasm measures as scale 1 whose three axes are not exactly 1 long (pasm reads every length from 0.99 to 1.01
		// as 1): a rotation near the key's own and one length for each row within 0.001 of 1, both moved at random ever closer
		// around the best so far.  Returns the three lengths, the rotation in _SeedQ; null when none gives the key...
		static double[] RowSolve( int[] K ) {
			double[] Kc = K.Select( n => (double)XbAnim.FixedCenter( n, 16384.0f ) ).ToArray();
			double[] q0 = Norm( Kc );
			float[] zero = new float[3];
			var rnd = new Random( K[0] * 7919 + K[1] * 31 + K[2] * 7 + K[3] );
			try {
				for( int start = 0; start < 16; start++ ) {
					double[] kB = { 1.0, 1.0, 1.0 }, qB = q0; double dB = double.MaxValue;
					for( int it = 0; it < 8000; it++ ) {
						double rad = it == 0 ? 0.0 : 5e-4 * Math.Pow( 0.999, it ), radQ = it == 0 ? 0.0 : 3e-4 * Math.Pow( 0.999, it );
						double[] k = { kB[0] + (rnd.NextDouble() * 2 - 1) * rad, kB[1] + (rnd.NextDouble() * 2 - 1) * rad, kB[2] + (rnd.NextDouble() * 2 - 1) * rad };
						if( k.Any( v => v < 0.999 || v > 1.001 ) ) continue;
						double[] qn = Norm( new[] { qB[0] + (rnd.NextDouble() * 2 - 1) * radQ, qB[1] + (rnd.NextDouble() * 2 - 1) * radQ, qB[2] + (rnd.NextDouble() * 2 - 1) * radQ, qB[3] + (rnd.NextDouble() * 2 - 1) * radQ } );
						_RowS = k;
						float[] r = Signed( BQ( Mtx( qn, zero ) ), K );
						double d = CellMiss( r, K );
						if( d < dB ) { dB = d; kB = k; qB = qn; }
						if( d == 0.0 && Miss( r, K ) == 0 ) { _SeedQ = qn; _SeedK = K; return k; }
					}
					if( DbgBone != null ) Console.Error.WriteLine( "   [start {0}: nearest {1:F3} steps outside the key at row lengths {2:F6} {3:F6} {4:F6}]", start, dB, kB[0], kB[1], kB[2] );
				}
				return null;
			} finally { _RowS = null; }
		}
		public static bool AxisScale = true;		// (false: such bones stay unsolved, as before)
		// The factor for which a rotation gives pasm the bone's first key: by halving on the key's length, then the
		// nearest values either side...
		static double AxisFit( int[] K ) {
			double[] Kc = K.Select( n => (double)XbAnim.FixedCenter( n, 16384.0f ) ).ToArray();
			double dLen = Math.Sqrt( DotD( Kc, Kc ) );
			if( dLen < 1.0005 ) return 1.0;
			float[] zero = new float[3];
			Func<double, double[]> Fit = k => {
				AxisK = k;
				double[] q = Norm( Kc );
				for( int it = 0; it < 40; it++ ) {
					float[] r = Signed( BQ( Mtx( q, zero ) ), K );
					if( Miss( r, K ) == 0 ) return q;
					double[] qn = new double[4]; double rl = Math.Sqrt( (double)r[0] * r[0] + (double)r[1] * r[1] + (double)r[2] * r[2] + (double)r[3] * r[3] );
					for( int i = 0; i < 4; i++ ) qn[i] = q[i] + (Kc[i] / dLen - (double)r[i] / rl);
					q = Norm( qn );
				}
				float[] rf = BQ( Mtx( q, zero ) );
				_FitLen = Math.Sqrt( (double)rf[0] * rf[0] + (double)rf[1] * rf[1] + (double)rf[2] * rf[2] + (double)rf[3] * rf[3] );
				return null;
			};
			try {
				double lo = 1.0, hi = 4.0;
				for( int it = 0; it < 40; it++ ) {
					double mid = 0.5 * (lo + hi);
					if( Fit( mid ) != null ) return mid;
					if( _FitLen < dLen ) lo = mid; else hi = mid;
				}
				double k0 = 0.5 * (lo + hi);
				for( int st = 1; st <= 2000; st++ ) {
					double k = k0 + (st % 2 == 0 ? 1 : -1) * (st / 2) * 2e-6;
					if( Fit( k ) != null ) return k;
				}
				return 1.0;
			} finally { AxisK = 1.0; }
		}
		[ThreadStatic] static double _FitLen;
		// A mirrored bone (the artist's mirror in Max: a matrix with determinant -1): each frame's matrix
		// is minus a rotation, -R(q), which pasm turns into a quaternion that isn't unit length...
		[ThreadStatic] public static bool Mirror;
		// The rotation R whose mirror -R pasm keys as k (where pasm takes its trace branch): pasm's vector
		// part is -2 w v / sqrt(2 - 4 w^2) for R's (v, w), so its length gives w and its direction v.
		// Null when the vector part is zero: then -R is a plain reflection, its plane any (MirrorAxes).
		public static double[] KeyRot( double[] k ) {
			double s = Math.Sqrt( k[0] * k[0] + k[1] * k[1] + k[2] * k[2] );
			if( s == 0.0 ) return null;
			if( s >= 0.866 ) return null;
			double lo = 0, hi = 0.5;
			for( int it = 0; it < 80; it++ ) {
				double w = (lo + hi) / 2, f = 2 * w * Math.Sqrt( 1 - w * w ) / Math.Sqrt( 2 - 4 * w * w );
				if( f < s ) lo = w; else hi = w;
			}
			double pw = (lo + hi) / 2, v = Math.Sqrt( 1 - pw * pw ) / s;
			double sg = k[3] < 0 ? -1 : 1;
			return Norm( new[] { -k[0] * v * sg, -k[1] * v * sg, -k[2] * v * sg, pw } );
		}
		static readonly double[][] MirrorAxes = { new double[] { 0, 0, 1, 0 }, new double[] { 1, 0, 0, 0 }, new double[] { 0, 1, 0, 0 } };
		static List<double[]> MirrorStarts( double[] k ) {
			var L = new List<double[]>(); double[] p = KeyRot( k );
			if( p != null ) L.Add( p ); else L.AddRange( MirrorAxes );
			return L;
		}
		// A double unit quaternion from a (scaled) rotation matrix in this file's convention...
		static double[] RotQ( float[] m ) {
			double L = Math.Sqrt( (double)m[0] * m[0] + (double)m[1] * m[1] + (double)m[2] * m[2] );
			double[] a = Enumerable.Range( 0, 9 ).Select( i => m[i] / L ).ToArray();
			double t = a[0] + a[4] + a[8]; double[] q = new double[4];
			if( t > 0 ) { double r = Math.Sqrt( t + 1 ) * 2; q[3] = r / 4; q[0] = (a[5] - a[7]) / r; q[1] = (a[6] - a[2]) / r; q[2] = (a[1] - a[3]) / r; }
			else if( a[0] >= a[4] && a[0] >= a[8] ) { double r = Math.Sqrt( 1 + a[0] - a[4] - a[8] ) * 2; q[0] = r / 4; q[1] = (a[1] + a[3]) / r; q[2] = (a[2] + a[6]) / r; q[3] = (a[5] - a[7]) / r; }
			else if( a[4] >= a[8] ) { double r = Math.Sqrt( 1 + a[4] - a[0] - a[8] ) * 2; q[1] = r / 4; q[0] = (a[1] + a[3]) / r; q[2] = (a[5] + a[7]) / r; q[3] = (a[6] - a[2]) / r; }
			else { double r = Math.Sqrt( 1 + a[8] - a[0] - a[4] ) * 2; q[2] = r / 4; q[0] = (a[2] + a[6]) / r; q[1] = (a[5] + a[7]) / r; q[3] = (a[1] - a[3]) / r; }
			return Norm( q );
		}
		// The bone's constant scale (pasm measures row 0's length); 1 = unscaled...
		[ThreadStatic] static float _Scale;
		[ThreadStatic] static Dictionary<float, Tuple<double, List<double>>> _SCacheT;
		static Dictionary<float, Tuple<double, List<double>>> _SCache { get { return _SCacheT ?? (_SCacheT = new Dictionary<float, Tuple<double, List<double>>>()); } }
		static void UseS( float s ) { if( _Scale != s ) Scale = s; }
		[ThreadStatic] public static double ScaleLen;
		[ThreadStatic] public static List<double> ScaleLens;		// the uniform row length pasm measures as Scale (its sqrt is approximate)
		public static float Scale {
			get { return _Scale; }
			set {
				_Scale = value; ScaleLen = value;
				if( value == 1.0f ) return;
				Tuple<double, List<double>> sc; if( _SCache.TryGetValue( value, out sc ) ) { ScaleLen = sc.Item1; ScaleLens = new List<double>( sc.Item2 ); return; }
				var hits = new List<double>();
				int b0 = Rev30.Bits( (float)((double)value * value * (1 - 3e-3)) ), b1 = Rev30.Bits( (float)((double)value * value * (1 + 3e-3)) );
				for( int b = b0; b <= b1; b++ ) {
					float x = Rev30.FromBits( b );
					if( PasmMath.Sqrt( x ) == value ) hits.Add( x );
				}
				Did( (b1 - b0) / 4 );
				ScaleLens.Clear();
				if( hits.Count > 0 ) {
					ScaleLen = Math.Sqrt( hits[hits.Count / 2] );
					for( int i = 0; i < 9; i++ ) ScaleLens.Add( Math.Sqrt( hits[(int)((hits.Count - 1) * (0.02 + 0.96 * i / 8.0))] ) );
				}
				// (the animation's one row length, when it has been found and pasm measures it as this scale)
				if( _LenAll > 0 && PasmMath.Sqrt( (float)(_LenAll * _LenAll) ) == value ) { ScaleLen = _LenAll; ScaleLens.Clear(); ScaleLens.Add( _LenAll ); }
				_SCache[value] = Tuple.Create( ScaleLen, new List<double>( ScaleLens ) );
			}
		}
		// Nudge row 0 until pasm measures its length as Scale exactly...
		public static bool FixScale( float[] m ) {
			if( PasmMath.Mag( m, 0 ) == Scale ) return true;
			var order = Enumerable.Range( 0, 3 ).OrderByDescending( i => Math.Abs( m[i] ) ).ToArray();
			float[] f0 = { m[0], m[1], m[2] };
			foreach( int big in order ) {
				for( int d = 1; d <= 2048; d++ ) foreach( int sd in new[] { d, -d } ) {
					m[big] = Rev30.FromBits( Rev30.Bits( f0[big] ) + sd );
					if( PasmMath.Mag( m, 0 ) == Scale ) return true;
				}
				m[big] = f0[big];
			}
			return false;
		}

		// (These small helpers run millions of times an animation: plain loops, the sums in the order Sum() took them...)
		public static double[] Norm( double[] q ) {
			double n2 = 0.0; for( int i = 0; i < q.Length; i++ ) n2 += q[i] * q[i];
			double n = Math.Sqrt( n2 ); double[] r = new double[q.Length];
			for( int i = 0; i < q.Length; i++ ) r[i] = q[i] / n;
			return r;
		}
		static double[] Minus( double[] q ) { return new[] { -q[0], -q[1], -q[2], -q[3] }; }
		public static double DotD( double[] a, double[] b ) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3]; }
		public static double[] SlerpD( double[] a, double[] b, double u ) {
			double c = DotD( a, b ); double[] bb = b;
			if( c < 0 ) { c = -c; bb = Minus( b ); }
			if( c > 0.9999999 ) return Norm( new[] { a[0] * (1 - u) + bb[0] * u, a[1] * (1 - u) + bb[1] * u, a[2] * (1 - u) + bb[2] * u, a[3] * (1 - u) + bb[3] * u } );
			double th = Math.Acos( Math.Min( 1, c ) ), s = Math.Sin( th );
			double k0 = Math.Sin( (1 - u) * th ) / s, k1 = Math.Sin( u * th ) / s;
			return new[] { a[0] * k0 + bb[0] * k1, a[1] * k0 + bb[1] * k1, a[2] * k0 + bb[2] * k1, a[3] * k0 + bb[3] * k1 };
		}
		public static double AngD( double[] a, double[] b ) { return 2 * Math.Acos( Math.Min( 1, Math.Abs( DotD( Norm( a ), Norm( b ) ) ) ) ) * 180 / Math.PI; }
		static double[] D( float[] f ) { double[] r = new double[f.Length]; for( int i = 0; i < f.Length; i++ ) r[i] = f[i]; return r; }

		static float[] Signed( float[] r, int[] K ) {
			double d = 0; for( int i = 0; i < 4; i++ ) d += (double)r[i] * K[i];
			return d < 0 ? new[] { -r[0], -r[1], -r[2], -r[3] } : r;
		}
		static int Miss( float[] r, int[] K ) { int n = 0; for( int i = 0; i < 4; i++ ) n += Math.Abs( CompO( r[i] ) - K[i] ); return n; }

		// A proper rotation whose pasm quaternion lands on the retail key K (1/16384 steps)...
		[ThreadStatic] public static int KeyTries, KeySearches, KeyMisses;
		public static double[] MatchKey( int[] K, double[] qHint ) {
			if( Mirror ) return MatchKeyM( K, qHint );
			if( _SeedQ != null && _SeedK != null && K.SequenceEqual( _SeedK ) && Miss( Signed( BQ( Mtx( _SeedQ, new float[3] ) ), K ), K ) == 0 ) return _SeedQ;
			double[] Kc = K.Select( n => (double)XbAnim.FixedCenter( n, 16384.0f ) ).ToArray();
			double[] q = Norm( qHint ?? Kc );
			if( DotD( q, Kc ) < 0 ) q = Neg( q );
			float[] zero = new float[3];
			for( int it = 0; it < 30; it++ ) {
				KeyTries++;
				float[] r = Signed( BQ( Mtx( q, zero ) ), K );
				if( Miss( r, K ) == 0 ) return q;
				double[] qn = new double[4];
				for( int i = 0; i < 4; i++ ) qn[i] = q[i] + (Kc[i] - (double)r[i]);
				q = Norm( qn );
			}
			{ float[] ms; double[] qs = Rev30Solve.Solve( K, null, out ms ); if( qs != null ) { Put( qs, ms ); return qs; } }
			// pasm's quaternion is the rotation with one component (the one from rsqrtss) shrunk by
			// rsqrtss's error and the other three grown by it: scan that error, for each component...
			KeySearches++;
			double[] Kn = Norm( Kc );
			for( int c = 0; c < 4; c++ ) {
				if( Math.Abs( Kn[c] ) < 0.2 ) continue;
				for( int st = 0; st <= 4000; st++ ) {
					double e = (st % 2 == 0 ? 1 : -1) * (st / 2) * 1e-6;
					double[] qn = Norm( Enumerable.Range( 0, 4 ).Select( i => i == c ? Kn[i] * (1 + e) : Kn[i] / (1 + e) ).ToArray() );
					KeyTries++;
					if( Miss( Signed( BQ( Mtx( qn, zero ) ), K ), K ) == 0 ) return qn;
				}
			}
			// Last, small random rotations...
			double[] q0 = q; var rnd = new Random( K[0] * 7919 + K[1] * 31 + K[2] * 7 + K[3] );
			for( int it = 0; it < 20000; it++ ) {
				double sc = (it < 10000 ? 1.0 : 3.0) / 16384.0;
				double[] qn = Norm( Enumerable.Range( 0, 4 ).Select( i => q0[i] + (rnd.NextDouble() * 2 - 1) * sc ).ToArray() );
				KeyTries++;
				if( Miss( Signed( BQ( Mtx( qn, zero ) ), K ), K ) == 0 ) return qn;
			}
			KeyMisses++;
			return null;
		}

		// MatchKey for a mirrored bone: from KeyRot's rotation (or each plain reflection), steps
		// that move pasm's key toward K as KeyRot reads it, then small random rotations...
		static double[] MatchKeyM( int[] K, double[] qHint ) {
			double[] Kc = K.Select( n => (double)XbAnim.FixedCenter( n, 16384.0f ) ).ToArray();
			float[] zero = new float[3];
			var starts = MirrorStarts( Kc );
			if( qHint != null ) starts.Insert( 0, Norm( qHint ) );
			double[] kr = KeyRot( Kc );
			foreach( double[] s0 in starts ) {
				double[] q = s0;
				for( int it = 0; it < 30; it++ ) {
					KeyTries++;
					float[] r = Signed( BQ( Mtx( q, zero ) ), K );
					if( Miss( r, K ) == 0 ) return q;
					double[] rr = KeyRot( D( r ) );
					if( kr == null || rr == null ) break;
					double[] a = DotD( kr, q ) < 0 ? kr.Select( v => -v ).ToArray() : kr, b = DotD( rr, q ) < 0 ? rr.Select( v => -v ).ToArray() : rr;
					q = Norm( Enumerable.Range( 0, 4 ).Select( i => q[i] + a[i] - b[i] ).ToArray() );
				}
			}
			KeySearches++;
			var rnd = new Random( K[0] * 7919 + K[1] * 31 + K[2] * 7 + K[3] );
			foreach( double[] q0 in starts ) {
				for( int it = 0; it < 20000; it++ ) {
					double sc = (it < 10000 ? 1.0 : 3.0) / 16384.0;
					double[] qn = Norm( Enumerable.Range( 0, 4 ).Select( i => q0[i] + (rnd.NextDouble() * 2 - 1) * sc ).ToArray() );
					KeyTries++;
					if( Miss( Signed( BQ( Mtx( qn, zero ) ), K ), K ) == 0 ) return qn;
				}
			}
			KeyMisses++;
			return null;
		}

		public class Fr {
			public float t;
			public bool KT, KO;			// a retail key at this frame
			public int iS = -1, iT = -1, iO = -1;
			public double[] q;			// orientation (double unit)
			public float[] p;			// translation
			public float s = 1.0f;		// the frame's scale (pasm's measure of row 0)
		}

		public class Result { public MtxBone Bone; public string Fail; public int OFixes, Dropped, OffGrid; public HashSet<int> Drops; public double AxisK, ScaleLen; public double[] RowS; }

		static int FrameFor( int nUnit, bool bLast, List<float> grid, float fTotal, int nBits ) {
			if( bLast ) return grid.Count - 1;
			for( int k = 0; k < grid.Count - 1; k++ ) if( PasmAnim.Unit( grid[k], fTotal, nBits, false ) == nUnit ) return k;
			return -1;
		}

		// The grid cut to the frames where some channel of the bone has a retail key...
		static List<float> KeyGrid( XbAnim A, XbAnimBone X, List<float> grid ) {
			var keep = new SortedSet<int> { 0, grid.Count - 1 };
			foreach( var C in new[] { X.S, X.O, X.T } ) for( int k = 0; k < C.Unit.Length; k++ ) {
				int f = FrameFor( C.Unit[k], k == C.Unit.Length - 1, grid, A.TotalSecs, A.TimeBits );
				if( f >= 0 ) keep.Add( f );
			}
			return keep.Select( f => grid[f] ).ToList();
		}

		public static Result BuildBone( XbAnim A, XbAnimBone X, List<float> grid ) {
			Result R = new Result();
			// Scale: only 1.0 supported here...
			if( X.S.Unit.Length != 2 || X.S.Val[1][0] != X.S.Val[0][0] ) {
				// Animated scale: build the rotations unscaled, then give each frame its scale
				// with the rotation's bits (as pasm reads them) unchanged...
				// Pasm's measure of a matrix's scale takes only a coarse set of values, so a frame between two
				// scale keys can rarely land on the exact value pasm would interpolate there.  The game's exporter
				// leaves such frames out (its sources skip frames), so on a miss, try again with this bone's
				// frames cut to the ones where some channel has a retail key...
				Result RF = _BuildScaled( A, X, grid, R );
				if( RF.Fail == null || !RF.Fail.StartsWith( "scale" ) ) return RF;
				var g2 = KeyGrid( A, X, grid );
				if( g2.Count == grid.Count ) return RF;
				Result R2 = _BuildScaled( A, X, g2, new Result() );
				if( R2.Fail != null ) R2.Fail = RF.Fail + "; with key frames only: " + R2.Fail;
				return R2;
			}
			Scale = X.S.Val[0][0];
			try {
				Result R0 = _BuildBone( A, X, grid, R );
				if( R0.Fail == null || !R0.Fail.Contains( "not reachable by a rotation" ) ) return R0;
				// A scaled node: pasm's measure of the scale takes one value for a whole band of row lengths, and what it makes
				// of a rotation moves with the length inside the band.  The node had ONE length: look for the length in the
				// band at which every key is a rotation's (the keys that failed first, then the whole bone)...
				if( ScaleScan && Scale != 1.0f && UseCO && X.O.Fixed != null && !(_LenAll > 0 && ScaleLen == _LenAll) ) {
					float fS = Scale;
					var Hits = new List<double>();
					int b0 = Bits( (float)((double)fS * fS * (1 - 3e-3)) ), b1 = Bits( (float)((double)fS * fS * (1 + 3e-3)) );
					for( int b = b0; b <= b1; b++ ) { float x = FromBits( b ); if( PasmMath.Sqrt( x ) == fS ) Hits.Add( x ); }
					Did( (b1 - b0) / 4 );
					var Hard = new List<int>();
					Func<string, int> KeyNo = f => { var m = System.Text.RegularExpressions.Regex.Match( f, @"^O key (\d+) not reachable" ); return m.Success ? int.Parse( m.Groups[1].Value ) : -1; };
					if( KeyNo( R0.Fail ) >= 0 ) Hard.Add( KeyNo( R0.Fail ) );
					int nSteps = Math.Min( Hits.Count, 400 );
					for( int st = 0; st < nSteps && Hard.Count > 0 && Hard.Count < 12; st++ ) {
						// (from the middle of the band outward)
						int iH = Hits.Count / 2 + (st % 2 == 0 ? 1 : -1) * ((st + 1) / 2) * Math.Max( 1, Hits.Count / nSteps );
						if( iH < 0 || iH >= Hits.Count ) continue;
						double L = Math.Sqrt( Hits[iH] );
						ScaleLen = L; ScaleLens = new List<double> { L }; _CandMemo = null;
						if( Hard.Any( k => MatchKey( X.O.Fixed[k], null ) == null ) ) continue;
						Result RL = _BuildBone( A, X, grid, new Result() );
						if( RL.Fail == null ) { RL.ScaleLen = L; return RL; }
						int nK = KeyNo( RL.Fail );
						if( nK < 0 ) { R0.Fail += "; at row length " + L.ToString( "R", System.Globalization.CultureInfo.InvariantCulture ) + ": " + RL.Fail; break; }
						if( !Hard.Contains( nK ) ) Hard.Add( nK );
					}
					_CandMemo = null; Scale = 1.0f; Scale = fS;
				}
				// No rotation gives retail's key: try the bone as a mirror (determinant -1).  Pasm's slerp
				// doesn't hold a mirror's quaternion (it isn't unit length) even between two equal keys, so
				// a mirrored bone keeps only the frames where some channel has a retail key, as the game's
				// exporter left them...
				Mirror = true;
				try {
					Result RM = _BuildBone( A, X, KeyGrid( A, X, grid ), new Result() );
					if( RM.Fail == null ) return RM;
					R0.Fail += "; as a mirror: " + RM.Fail;
				} finally { Mirror = false; }
				// Nor a mirror: a rotation of a node scaled unevenly (one constant factor on its second and third axes)...
				if( !AxisScale || !UseCO || X.O.Fixed == null ) return R0;
				double dK = AxisFit( X.O.Fixed[0] );
				if( dK == 1.0 ) {
					// (...or one with its three axes a hair off 1, each by its own constant)
					var mR = System.Text.RegularExpressions.Regex.Match( R0.Fail, @"^O key (\d+) not reachable" );
					double[] kR = mR.Success && FrameS == null ? RowSolve( X.O.Fixed[int.Parse( mR.Groups[1].Value )] ) : null;
					if( kR == null ) return R0;
					_RowS = kR; _CandMemo = null;
					try {
						Result RR = _BuildBone( A, X, grid, new Result() );
						if( RR.Fail == null ) { RR.RowS = kR; return RR; }
						R0.Fail += "; as a rotation with its axes scaled by " + string.Join( " ", kR.Select( v => v.ToString( "R", System.Globalization.CultureInfo.InvariantCulture ) ) ) + ": " + RR.Fail;
						return R0;
					} finally { _RowS = null; _SeedQ = null; _SeedK = null; _CandMemo = null; }
				}
				AxisK = dK;
				try {
					Result RX = _BuildBone( A, X, grid, new Result() );
					if( RX.Fail == null ) { RX.AxisK = dK; return RX; }
					R0.Fail += "; as a rotation with its 2nd and 3rd axes scaled by " + dK.ToString( "R", System.Globalization.CultureInfo.InvariantCulture ) + ": " + RX.Fail;
					return R0;
				} finally { AxisK = 1.0; }
			} finally { Scale = 1.0f; }
		}
		static Result _BuildScaled( XbAnim A, XbAnimBone X, List<float> grid, Result R ) {
			Scale = 1.0f;
			string sWhy; FrameS = FrameScales( A, X, grid, out sWhy );
			if( FrameS == null ) { R.Fail = sWhy; return R; }
			try {
				Result RA = _BuildBone( A, X, grid, R );
				if( RA.Fail != null ) return RA;
				XbAnimBone YS = PasmAnim.CompileBone( RA.Bone, UseCT, UseCO, Tol, A.TimeBits, A.TotalSecs );
				if( !ChanSame( YS.S, X.S ) ) RA.Fail = "scale keys come out " + YS.S.Unit.Length + " (" + string.Join( " ", YS.S.Val.Select( v => v[0] ) ) + ")";
				return RA;
			} finally { FrameS = null; Scale = 1.0f; }
		}
		[ThreadStatic] static float[] FrameS;
		// Each grid frame's scale: retail's key at a keyed frame, else the straight line between keys...
		static float[] FrameScales( XbAnim A, XbAnimBone X, List<float> grid, out string sWhy ) {
			sWhy = null; int n = grid.Count;
			float[] tgt = new float[n]; bool[] keyed = new bool[n];
			for( int k = 0; k < X.S.Unit.Length; k++ ) {
				int f = k == X.S.Unit.Length - 1 ? n - 1 : grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == X.S.Unit[k] );
				if( f < 0 ) { sWhy = "scale key " + k + " off the grid"; return null; }
				tgt[f] = X.S.Val[k][0]; keyed[f] = true;
			}
			if( !keyed[0] || !keyed[n - 1] ) { sWhy = "scale: first or last frame has no key"; return null; }
			// Between keys a and b, pasm keeps no key at frame k when its scale is the interpolation from
			// its held value L (set at a: the interpolated value there, not the key) to frame k+1's scale.
			// So fill each run backward from b for an L, and iterate L to the value pasm holds at a...
			float fLastPrev = tgt[0], tLastPrev = grid[0];
			for( int a = 0; a < n - 1; ) {
				int b = a + 1; while( !keyed[b] ) b++;
				float L = tgt[a];
				for( int it = 0; it < 60; it++ ) {
					for( int k = b - 1; k > a; k-- ) {
						float sl = (float)(((double)grid[k] - grid[a]) / ((double)grid[k + 1] - grid[a]));
						tgt[k] = SClamp1( (float)((double)L * (1.0 - sl) + (double)tgt[k + 1] * sl) );
					}
					if( a == 0 ) break;
					float slA = (float)(((double)grid[a] - tLastPrev) / ((double)grid[a + 1] - tLastPrev));
					float L2 = SClamp1( (float)((double)fLastPrev * (1.0 - slA) + (double)tgt[a + 1] * slA) );
					if( L2 == L ) break;
					L = L2;
				}
				fLastPrev = L; tLastPrev = grid[a];
				a = b;
			}
			for( int f = 0; f < n; f++ ) {
				if( tgt[f] > 0.99f && tgt[f] < 1.01f ) tgt[f] = 1.0f;
				if( !(tgt[f] > 1e-3f) ) { sWhy = "scale " + tgt[f] + " at frame " + f + " (a flattened matrix, not a rotation)"; return null; }
			}
			return tgt;
		}
		static float SClamp1( float f ) { return (f > 0.99f && f < 1.01f) ? 1.0f : f; }
		static bool ChanSame( AnimChannel a, AnimChannel b ) {
			if( a.Unit.Length != b.Unit.Length || !a.Unit.SequenceEqual( b.Unit ) ) return false;
			for( int k = 0; k < a.Unit.Length; k++ ) {
				if( a.Fixed != null || b.Fixed != null ) { if( a.Fixed == null || b.Fixed == null || !a.Fixed[k].SequenceEqual( b.Fixed[k] ) ) return false; }
				else if( !a.Val[k].Select( Rev30.Bits ).SequenceEqual( b.Val[k].Select( Rev30.Bits ) ) ) return false;
			}
			return true;
		}
		static Result _BuildBone( XbAnim A, XbAnimBone X, List<float> grid, Result R ) {
			float fTotal = A.TotalSecs; int nBits = A.TimeBits;
			float sConst = Scale;
			List<Fr> F = grid.Select( (t, j) => new Fr { t = t, s = FrameS != null ? FrameS[j] : sConst } ).ToList();
			foreach( var ch in new[] { 'T', 'O' } ) {
				AnimChannel C = ch == 'T' ? X.T : X.O;
				for( int k = 0; k < C.Unit.Length; k++ ) {
					int f = FrameFor( C.Unit[k], k == C.Unit.Length - 1, grid, fTotal, nBits );
					if( f < 0 ) { R.Fail = ch + " key " + k + " unit " + C.Unit[k] + " off the grid"; R.OffGrid++; return R; }
					if( ch == 'T' ) { F[f].KT = true; F[f].iT = k; } else { F[f].KO = true; F[f].iO = k; }
				}
			}
			UseCO = A.CompO; UseCT = A.CompT;
			// Orientations: key by key, each a rotation inside its retail step chosen so pasm's key test
			// at the frame before it comes out as retail's; between keys, the slerp, moved where needed...
			string sOFail = BuildO( F, X, nBits, fTotal );
			if( sOFail != null ) { R.Fail = sOFail; return R; }
			Did( 4 * F.Count );
			{ string sT = UseCT ? Rev30T.Build( F, X ) : Rev30T.BuildU( F, X ); if( sT != null ) { R.Fail = sT; return R; } }
			float fTol = Tol;
			// Compile and fix the orientation path where pasm's keys come out elsewhere...
			for( int pass = 0; pass < 4 * F.Count + 10; pass++ ) {
				MtxBone Bone = ToBone( X.Name, F );
				Did( 2 * F.Count );
				XbAnimBone Y = PasmAnim.CompileBone( Bone, UseCT, UseCO, fTol, nBits, fTotal );
				R.Bone = Bone;
				string sT, sO; int fT = DiffFrame( Y.T, X.T, F, 'T', out sT ), fO = DiffFrame( Y.O, X.O, F, 'O', out sO );
				if( sT == null && sO == null ) { R.Fail = null; return R; }
				if( fT <= fO ) { R.Fail = "T " + sT + " at frame " + fT; return R; }
				int k = fO;
				if( DbgBone != null && pass < 6 ) Console.Error.WriteLine( "   [fix pass {0}: {1} at frame {2} of {3}]", pass, sO, fO, F.Count );
				if( k < 0 || k + 1 >= F.Count ) { R.Fail = "O " + sO + " (frame " + k + ")"; return R; }
				bool bWantKey = F[k].KO;
				if( F[k + 1].KO ) { R.Fail = "O " + sO + " (next frame is a key)"; return R; }
				if( k == 0 ) { R.Fail = "O " + sO + " (frame 0)"; return R; }
				int L = k - 1; while( L > 0 && !F[L].KO ) L--;		// pasm's last key (all before k agree)
				// Move frame k+1 along the arc from key L: out for a key, in for none...
				double[] qL = F[L].q, qN = F[k + 1].q;
				double ang = AngD( qL, qN );
				double[] dir = qN;
				if( ang < 1e-6 ) { int P = L - 1; while( P >= 0 && !F[P].KO ) P--; if( P < 0 ) { R.Fail = "O " + sO + " (no direction)"; return R; } dir = SlerpD( F[P].q, qL, 2.0 ); ang = AngD( qL, dir ); }
				bool bOk = false;
				for( int st = 1; st <= 400 && !bOk; st++ ) {
					double f = bWantKey ? 1.0 + st * 0.01 : 1.0 - st * 0.0025;
					if( f <= 0 ) break;
					double[] qTry = SlerpD( qL, dir, f * (dir == qN ? 1.0 : 1.0) );
					F[k + 1].q = qTry;
					Did( 2 * F.Count );
					XbAnimBone Y2 = PasmAnim.CompileBone( ToBone( X.Name, F ), UseCT, UseCO, fTol, nBits, fTotal );
					string s2; int f2 = DiffFrame( Y2.O, X.O, F, 'O', out s2 );
					if( f2 > k ) bOk = true;
				}
				if( !bOk ) { R.Fail = "O " + sO + " (frame " + (k + 1) + " can't be moved to fix it)"; return R; }
				R.OFixes++;
			}
			R.Fail = "too many fixes";
			return R;
		}

		[ThreadStatic] public static float Thr, Tol;
		[ThreadStatic] public static bool UseCO, UseCT;
		// The search's state is each thread's own (animations are built side by side): set to its start values here,
		// before a thread's first animation (a [ThreadStatic] field's initializer runs on one thread only)...
		[ThreadStatic] static bool _bInit;
		public static void Init() {
			if( _bInit ) return;
			_bInit = true;
			_Scale = 1.0f; ScaleLen = 1.0; ScaleLens = new List<double>();
			Thr = -1.0f; Tol = 0.9995f; UseCO = true; UseCT = true; Mirror = false; FrameS = null;
		}
		// Uncompressed key: the matrix unpasm solves for retail's exact floats (a rotation to the last bits)...
		static List<double[]> UCands( float[] Kv, double[] hint ) {
			var L = new List<double[]>();
			foreach( float sg in new[] { 1.0f, -1.0f } ) {
				float[] Kt = Kv.Select( v => v * sg ).ToArray();
				bool bExact = false;
				float[] m = Mirror ? null : PasmAnim.OrientMatrix( Kt, null, Scale, out bExact );
				float[] mm = new float[12];
				if( m != null ) Array.Copy( m, mm, Math.Min( 12, m.Length ) );
				if( m == null || RotDev( mm ) > 3e-7 || !SameBits( BQ( mm ), Kt ) ) {
					string sWhyU = "mirror";
					float[] mx = Mirror ? UExactMtx( Kt ) : Rev30U.Solve( Kt, out sWhyU );
					if( mx == null ) continue;
					mm = mx;
				}
				float[] r = BQ( mm );
				if( !Enumerable.Range( 0, 4 ).All( i => r[i] == Kv[i] || r[i] == -Kv[i] ) ) continue;
				if( !(Enumerable.Range( 0, 4 ).All( i => r[i] == Kv[i] ) || Enumerable.Range( 0, 4 ).All( i => r[i] == -Kv[i] )) ) continue;
				double[] q;
				if( Mirror ) { float[] rot = mm.Select( v => -v ).ToArray(); for( int j = 9; j < rot.Length; j++ ) rot[j] = mm[j]; q = RotQ( rot ); Put( q, rot ); }
				else { q = Norm( D( r ) ); Put( q, mm ); }
				if( hint != null && DotD( q, hint ) < 0 ) q = Neg( q );
				L.Add( q );
				break;
			}
			return L;
		}
		// Matrix rotation error: row-length spread and normalized row dots...
		public static double RotDev( float[] m ) {
			double[] ln = new double[3];
			for( int r = 0; r < 3; r++ ) ln[r] = Math.Sqrt( (double)m[r * 3] * m[r * 3] + (double)m[r * 3 + 1] * m[r * 3 + 1] + (double)m[r * 3 + 2] * m[r * 3 + 2] );
			double s = (ln[0] + ln[1] + ln[2]) / 3, dev = ln.Max() / ln.Min() - 1;
			foreach( int[] pr in new[] { new[] { 0, 1 }, new[] { 0, 2 }, new[] { 1, 2 } } ) {
				double d = (double)m[pr[0] * 3] * m[pr[1] * 3] + (double)m[pr[0] * 3 + 1] * m[pr[1] * 3 + 1] + (double)m[pr[0] * 3 + 2] * m[pr[1] * 3 + 2];
				dev = Math.Max( dev, Math.Abs( d ) / (s * s) );
			}
			return dev;
		}
		static long UCost( float[] r, float[] K ) {
			long c = 0;
			// For a mirror, the component pasm takes from its square root (the largest) moves in coarse steps
			// that also rescale the other three, so it's matched first...
			int iBig = -1;
			if( Mirror ) { iBig = 0; for( int i = 1; i < 4; i++ ) if( Math.Abs( K[i] ) > Math.Abs( K[iBig] ) ) iBig = i; }
			for( int i = 0; i < 4; i++ ) {
				int a = Rev30.Bits( r[i] ), b = Rev30.Bits( K[i] );
				long d;
				if( (a < 0) != (b < 0) && r[i] != K[i] ) d = 1L << 30; else d = Math.Abs( (long)(a & 0x7fffffff) - (b & 0x7fffffff) );
				c += i == iBig ? d * 64 : d;
			}
			return c;
		}
		// A true rotation (with the bone's scale) whose quaternion, as pasm reads it, has exactly K's bits...
		public static int UTries = 400;
		static readonly int[][] _Pairs = { new[] { 1, 3 }, new[] { 2, 6 }, new[] { 5, 7 } };
		// A mirror's last bits: where an antisymmetric pair is only float noise (both entries tiny), its
		// component of pasm's key (trace branch: x from m12 - m21, y from m20 - m02, z from m01 - m10) can be
		// set outright, by one entry, with the other at zero...
		static readonly int[][] _Anti = { new[] { 5, 7 }, new[] { 6, 2 }, new[] { 1, 3 } };
		// Pasm's own map, rotation to key, fitted by numeric Gauss-Newton steps on the three angles...
		static double[] _GaussNewton( double[] q, float[] K ) {
			double[] Kd = D( K );
			for( int it = 0; it < 8; it++ ) {
				double[] r = D( BQ( MtxRaw( q ) ) );
				if( DotD( r, Kd ) < 0 ) r = r.Select( v => -v ).ToArray();
				double[] e = Enumerable.Range( 0, 4 ).Select( i => Kd[i] - r[i] ).ToArray();
				if( e.All( v => Math.Abs( v ) < 1e-9 ) ) break;
				double[,] J = new double[4, 3]; const double eps = 2e-6;
				for( int a = 0; a < 3; a++ ) {
					double[] dq = new double[4]; dq[a] = eps / 2;
					// q * (dq, 1): a small rotation about axis a
					double[] qa = Norm( new[] { q[3] * dq[0] + q[0] + q[1] * dq[2] - q[2] * dq[1], q[3] * dq[1] + q[1] + q[2] * dq[0] - q[0] * dq[2], q[3] * dq[2] + q[2] + q[0] * dq[1] - q[1] * dq[0], q[3] - q[0] * dq[0] - q[1] * dq[1] - q[2] * dq[2] } );
					double[] ra = D( BQ( MtxRaw( qa ) ) );
					if( DotD( ra, Kd ) < 0 ) ra = ra.Select( v => -v ).ToArray();
					for( int i = 0; i < 4; i++ ) J[i, a] = (ra[i] - r[i]) / eps;
				}
				// least squares: (J^T J) x = J^T e
				double[,] A = new double[3, 3]; double[] bv = new double[3];
				for( int a = 0; a < 3; a++ ) { for( int b = 0; b < 3; b++ ) for( int i = 0; i < 4; i++ ) A[a, b] += J[i, a] * J[i, b]; for( int i = 0; i < 4; i++ ) bv[a] += J[i, a] * e[i]; }
				double[] x = Solve3( A, bv );
				if( x == null ) break;
				double[] dd = x.Select( v => v / 2 ).ToArray();
				q = Norm( new[] { q[3] * dd[0] + q[0] + q[1] * dd[2] - q[2] * dd[1], q[3] * dd[1] + q[1] + q[2] * dd[0] - q[0] * dd[2], q[3] * dd[2] + q[2] + q[0] * dd[1] - q[1] * dd[0], q[3] - q[0] * dd[0] - q[1] * dd[1] - q[2] * dd[2] } );
			}
			return q;
		}
		static double[] Solve3( double[,] A, double[] b ) {
			double det = A[0, 0] * (A[1, 1] * A[2, 2] - A[1, 2] * A[2, 1]) - A[0, 1] * (A[1, 0] * A[2, 2] - A[1, 2] * A[2, 0]) + A[0, 2] * (A[1, 0] * A[2, 1] - A[1, 1] * A[2, 0]);
			if( Math.Abs( det ) < 1e-30 ) return null;
			double[] x = new double[3];
			for( int c = 0; c < 3; c++ ) {
				double[,] M = (double[,])A.Clone();
				for( int r = 0; r < 3; r++ ) M[r, c] = b[r];
				x[c] = (M[0, 0] * (M[1, 1] * M[2, 2] - M[1, 2] * M[2, 1]) - M[0, 1] * (M[1, 0] * M[2, 2] - M[1, 2] * M[2, 0]) + M[0, 2] * (M[1, 0] * M[2, 1] - M[1, 1] * M[2, 0])) / det;
			}
			return x;
		}
		static long _TinyPairs( float[] m, float[] K, long c ) {
			for( int comp = 0; comp < 3 && c > 0; comp++ ) {
				int ia = _Anti[comp][0], ib = _Anti[comp][1];
				if( Math.Abs( m[ia] ) > 1e-5f || Math.Abs( m[ib] ) > 1e-5f ) continue;
				float oa = m[ia], ob = m[ib];
				m[ib] = 0.0f;
				// pasm's component rises with m[ia]: bisect for K's value...
				double lo = -2e-5, hi = 2e-5;
				for( int it = 0; it < 200; it++ ) {
					double mid = (lo + hi) / 2; m[ia] = (float)mid;
					if( BQ( m )[comp] < K[comp] ) lo = mid; else hi = mid;
				}
				float v0 = (float)((lo + hi) / 2); long cBest = long.MaxValue; float vBest = v0;
				for( int d = -64; d <= 64; d++ ) {
					m[ia] = Rev30.FromBits( Rev30.Bits( v0 ) + d );
					if( RotDev( m ) > 3e-7 ) continue;
					long cc = UCost( BQ( m ), K );
					if( cc < cBest ) { cBest = cc; vBest = m[ia]; }
				}
				m[ia] = vBest;
				if( cBest > 0 ) {
					// m[ia]'s steps are coarser than the key's: fine-tune with a far smaller m[ib]
					// (the component falls as m[ib] rises)...
					double lo2 = -1e-13, hi2 = 1e-13;
					for( int it = 0; it < 200; it++ ) {
						double mid = (lo2 + hi2) / 2; m[ib] = (float)mid;
						if( BQ( m )[comp] > K[comp] ) lo2 = mid; else hi2 = mid;
					}
					float w0 = (float)((lo2 + hi2) / 2);
					for( int d = -64; d <= 64; d++ ) {
						m[ib] = Rev30.FromBits( Rev30.Bits( w0 ) + d );
						long cc = UCost( BQ( m ), K );
						if( cc < cBest ) { cBest = cc; vBest = m[ib]; }
					}
					m[ib] = cBest < c ? vBest : 0.0f;
					if( cBest < c && UCost( BQ( m ), K ) != cBest ) m[ib] = 0.0f;
				}
				long cNow = UCost( BQ( m ), K );
				if( cNow < c && RotDev( m ) <= 3e-7 ) c = cNow; else { m[ia] = oa; m[ib] = ob; }
			}
			return c;
		}
		// A mirror's key can sit just past a step of pasm's coarse square root, where no small move reaches it:
		// walk the rotation's angle about its own axis, with row 0's largest entry a few bits either way
		// (row 0's length picks pasm's coarse normalizing, which moves that step)...
		static long _AngleScan( ref float[] m, double[] q, float[] K, long c ) {
			double sw = q[3] < 0 ? -1 : 1, ang = 2 * Math.Acos( Math.Min( 1, Math.Abs( q[3] ) ) ), sn = Math.Sqrt( Math.Max( 0, 1 - q[3] * q[3] ) );
			if( sn < 1e-9 ) return c;
			double[] ax = { q[0] / sn * sw, q[1] / sn * sw, q[2] / sn * sw };
			float[] best = m; long cBest = c;
			for( int d = -2000; d <= 2000; d++ ) {
				double a2 = ang + d * 1e-6, h = Math.Sin( a2 / 2 );
				float[] m2 = MtxRaw( new[] { ax[0] * h, ax[1] * h, ax[2] * h, Math.Cos( a2 / 2 ) } );
				int ib = 0; for( int i = 1; i < 3; i++ ) if( Math.Abs( m2[i] ) > Math.Abs( m2[ib] ) ) ib = i;
				float o = m2[ib];
				for( int u = -2; u <= 2; u++ ) {
					m2[ib] = Rev30.FromBits( Rev30.Bits( o ) + u );
					if( Scale != 1.0f && PasmMath.Mag( m2, 0 ) != Scale ) continue;
					if( RotDev( m2 ) > 3e-7 ) continue;
					long cc = UCost( BQ( m2 ), K );
					if( cc < cBest ) { cBest = cc; best = (float[])m2.Clone(); }
				}
			}
			m = best;
			return cBest;
		}
		static float[] UExactMtx( float[] K ) {
			var kStarts = Mirror ? MirrorStarts( D( K ) ) : new List<double[]> { Norm( D( K ) ) };
			var rnd = new Random( K.Aggregate( 17, ( h, v ) => h * 31 + Rev30.Bits( v ) ) );
			int[] steps = Mirror ? new[] { 1, -1, 2, -2, 3, -3, 5, -5, 20, -20, 100, -100, 1000, -1000, 10000, -10000 } : new[] { 1, -1, 2, -2, 3, -3, 5, -5 };
			for( int t = 0; t < UTries; t++ ) {
				double sc = t == 0 ? 0 : 3e-8 * (1 + t / 25.0);
				double[] k = kStarts[t % kStarts.Count];
				double[] q = Norm( k.Select( v => v + (rnd.NextDouble() * 2 - 1) * sc ).ToArray() );
				if( Mirror ) {
					// Pasm's coarse square root moves the key off KeyRot's: step the rotation by the gap first...
					double[] kr = KeyRot( D( K ) );
					for( int it = 0; kr != null && it < 12; it++ ) {
						double[] rr = KeyRot( D( BQ( MtxRaw( q ) ) ) );
						if( rr == null ) break;
						double[] a = DotD( kr, q ) < 0 ? kr.Select( v => -v ).ToArray() : kr, bb = DotD( rr, q ) < 0 ? rr.Select( v => -v ).ToArray() : rr;
						q = Norm( Enumerable.Range( 0, 4 ).Select( i => q[i] + a[i] - bb[i] ).ToArray() );
					}
				}
				if( Mirror ) q = _GaussNewton( q, K );
				float[] m = MtxRaw( q );
				if( Scale != 1.0f && PasmMath.Mag( m, 0 ) != Scale ) continue;
				long c = UCost( BQ( m ), K );
				if( Mirror && c > 0 && t < 8 ) c = _AngleScan( ref m, q, K, c );
				for( int it = 0; it < 300 && c > 0; it++ ) {
					long cBest = c; int iBest = -1, dBest = 0;
					// A mirror also steps an entry and its transpose together, which moves a row's length
					// (and with it pasm's coarse normalizing) without moving the antisymmetric part...
					for( int i = 0; i < (Mirror ? 12 : 9); i++ ) foreach( int d in steps ) {
						int i0 = i < 9 ? i : _Pairs[i - 9][0], i1 = i < 9 ? -1 : _Pairs[i - 9][1];
						float o = m[i0], o1 = i1 >= 0 ? m[i1] : 0;
						m[i0] = Rev30.FromBits( Rev30.Bits( o ) + d );
						if( i1 >= 0 ) m[i1] = Rev30.FromBits( Rev30.Bits( o1 ) + d );
						if( (i0 >= 3 || Scale == 1.0f || PasmMath.Mag( m, 0 ) == Scale) && RotDev( m ) <= 3e-7 ) {
							long cc = UCost( BQ( m ), K );
							if( cc < cBest || (cc == cBest && cc < c + 1 && iBest < 0 && rnd.Next( 6 ) == 0) ) { cBest = cc; iBest = i; dBest = d; }
						}
						m[i0] = o;
						if( i1 >= 0 ) m[i1] = o1;
					}
					if( (iBest < 0 || cBest == c) && Mirror && c < 4096 && it % 10 == 9 ) {
						// Close but stuck: two entries at once, by a few bits each...
						int[] sm = { 1, -1, 2, -2, 3, -3 };
						int bi = -1, bj = -1, bdi = 0, bdj = 0; long cb = c;
						for( int i2 = 0; i2 < 9; i2++ ) for( int j2 = i2 + 1; j2 < 9; j2++ ) foreach( int di in sm ) foreach( int dj in sm ) {
							float oi = m[i2], oj = m[j2];
							m[i2] = Rev30.FromBits( Rev30.Bits( oi ) + di );
							m[j2] = Rev30.FromBits( Rev30.Bits( oj ) + dj );
							if( (Scale == 1.0f || PasmMath.Mag( m, 0 ) == Scale) && RotDev( m ) <= 3e-7 ) {
								long cc = UCost( BQ( m ), K );
								if( cc < cb ) { cb = cc; bi = i2; bj = j2; bdi = di; bdj = dj; }
							}
							m[i2] = oi; m[j2] = oj;
						}
						if( bi < 0 && iBest < 0 ) break;
						if( bi < 0 ) goto single;
						m[bi] = Rev30.FromBits( Rev30.Bits( m[bi] ) + bdi );
						m[bj] = Rev30.FromBits( Rev30.Bits( m[bj] ) + bdj );
						c = cb;
						continue;
					}
					single:
					if( iBest < 0 ) break;
					{
						int i0 = iBest < 9 ? iBest : _Pairs[iBest - 9][0], i1 = iBest < 9 ? -1 : _Pairs[iBest - 9][1];
						m[i0] = Rev30.FromBits( Rev30.Bits( m[i0] ) + dBest );
						if( i1 >= 0 ) m[i1] = Rev30.FromBits( Rev30.Bits( m[i1] ) + dBest );
					}
					c = cBest;
				}
				if( c > 0 && c < 4096 && Mirror ) c = _TinyPairs( m, K, c );
				if( c == 0 ) return m;
			}
			return null;
		}
		static float[] MtxRaw( double[] q ) {
			double x = q[0], y = q[1], z = q[2], w = q[3];
			float[] m = new float[12];
			m[0] = (float)(1 - 2 * (y * y + z * z)); m[1] = (float)(2 * (x * y + w * z)); m[2] = (float)(2 * (x * z - w * y));
			m[3] = (float)(2 * (x * y - w * z)); m[4] = (float)(1 - 2 * (x * x + z * z)); m[5] = (float)(2 * (y * z + w * x));
			m[6] = (float)(2 * (x * z + w * y)); m[7] = (float)(2 * (y * z - w * x)); m[8] = (float)(1 - 2 * (x * x + y * y));
			if( Scale != 1.0f ) { double L = ScaleLen; for( int i = 0; i < 9; i++ ) m[i] = (float)((double)m[i] * L); FixScale( m ); }
			if( Mirror ) for( int i = 0; i < 9; i++ ) m[i] = -m[i];
			return _Ax( m );
		}
		static bool SameBits( float[] a, float[] b ) { return Enumerable.Range( 0, 4 ).All( i => Rev30.Bits( a[i] ) == Rev30.Bits( b[i] ) ); }
		public static void SetThr( float t ) { Thr = t; Tol = PasmAnim.Tolerance( new PasmAnimOptions { Threshold = t } ); }
		[ThreadStatic] public static int Backtracks;

		// pasm's orientation test at frame k: last stored qL (as pasm holds it), frame k+1's raw quaternion...
		static bool TestO( float[] qL, float tL, float tK, float tN, float[] rN ) {
			float s = (float)(((double)tK - tL) / ((double)tN - tL));
			Did( 1 );
			return PasmAnim.SigO( qL, PasmMath.SlerpA( s, qL, rN ), UseCO, Tol );
		}
		static float[] Raw( double[] q ) { return BQ( Mtx( q, new float[3] ) ); }
		static float[] Flip( float[] r, float[] qPrev ) { return qPrev != null && PasmMath.Dot( r, qPrev ) < 0.0 ? new[] { -r[0], -r[1], -r[2], -r[3] } : r; }

		// A key's candidate rotations, worked out one at a time as the search asks for them (it mostly takes the first), in
		// the order and with the random numbers the whole list would have had.  The key's scale (and, for a bone's first
		// key, pasm's unflipped quaternion) are set again around each step, as they were when the list was asked for...
		public class CandList {
			readonly List<double[]> _L = new List<double[]>();
			IEnumerator<double[]> _Gen;
			readonly float _fScale; readonly bool _bNoFlip;
			public CandList( IEnumerable<double[]> Gen, bool bNoFlip ) { _Gen = Gen.GetEnumerator(); _fScale = Scale; _bNoFlip = bNoFlip; }
			public bool Has( int i ) {
				while( _L.Count <= i && _Gen != null ) {
					float sWas = Scale; bool bWas = Rev30Solve.NoFlip;
					UseS( _fScale ); Rev30Solve.NoFlip = _bNoFlip;
					try { if( _Gen.MoveNext() ) _L.Add( _Gen.Current ); else _Gen = null; }
					finally { Rev30Solve.NoFlip = bWas; UseS( sWas ); }
				}
				return i < _L.Count;
			}
			public double[] this[int i] { get { return Has( i ) ? _L[i] : null; } }
			// pasm's quaternion of candidate i's matrix (a rotation and its negative give the same matrix), kept...
			readonly List<float[]> _Raw = new List<float[]>();
			public float[] RawAt( int i ) {
				if( !Has( i ) ) return null;
				while( _Raw.Count <= i ) _Raw.Add( null );
				if( _Raw[i] == null ) { float sWas = Scale; UseS( _fScale ); try { _Raw[i] = Raw( _L[i] ); } finally { UseS( sWas ); } }
				return _Raw[i];
			}
			// Candidate i turned the other way round (the same rotation), made once...
			readonly List<double[]> _Neg = new List<double[]>();
			public double[] NegAt( int i ) {
				if( !Has( i ) ) return null;
				while( _Neg.Count <= i ) _Neg.Add( null );
				return _Neg[i] ?? (_Neg[i] = Neg( _L[i] ));
			}
			public int CountSoFar { get { return _L.Count; } }
		}
		// The lists already begun in this animation, by key, hint and scale: a bone is built again and again with other
		// frames left out, and meets the same keys with the same hints each time...
		[ThreadStatic] static Dictionary<string, CandList> _CandMemo;
		static string _CandKey( char cKind, int[] K, float[] Kv, double[] qHint ) {
			var sb = new System.Text.StringBuilder( 96 );
			sb.Append( cKind ).Append( Mirror ? 'm' : 'r' ).Append( Bits( Scale ) );
			if( K != null ) for( int i = 0; i < 4; i++ ) sb.Append( ',' ).Append( K[i] );
			if( Kv != null ) for( int i = 0; i < 4; i++ ) sb.Append( ',' ).Append( Bits( Kv[i] ) );
			if( qHint != null ) for( int i = 0; i < 4; i++ ) sb.Append( ';' ).Append( BitConverter.DoubleToInt64Bits( qHint[i] ) );
			return sb.ToString();
		}
		static CandList _Memo( string sKey, Func<CandList> Make ) {
			if( _CandMemo == null ) _CandMemo = new Dictionary<string, CandList>();
			CandList C;
			if( !_CandMemo.TryGetValue( sKey, out C ) ) { C = Make(); _CandMemo[sKey] = C; }
			return C;
		}

		// Rotations inside key K's step, the first the one MatchKey finds...
		static IEnumerable<double[]> Cands( int[] K, double[] qHint, int nWant ) {
			double[] q0 = MatchKey( K, qHint );
			if( q0 == null && Mirror ) yield break;
			if( q0 == null ) {
				// (the tie scan's own list is shared by every hint: a hint only turns a rotation's sign)
				bool bNoFlip = Rev30Solve.NoFlip;
				CandList T = _Memo( _CandKey( bNoFlip ? 't' : 'T', K, null, null ) + "/" + nWant, () => new CandList( Rev30Tie.Solve( K, bNoFlip, nWant ), bNoFlip ) );
				for( int k = 0; T.Has( k ); k++ ) { double[] q = T[k]; yield return qHint != null && DotD( q, qHint ) < 0 ? Neg( q ) : q; }
				yield break;
			}
			int nCount = 1;
			yield return q0;
			var rnd = new Random( K[0] * 7919 + K[1] * 31 + K[2] * 7 + K[3] );
			for( int it = 0; !Mirror && it < nWant * 3 && nCount < nWant / 2; it++ ) {
				float[] ms; double[] qs = Rev30Solve.Solve( K, rnd, out ms );
				if( qs != null ) { Put( qs, ms ); if( DotD( qs, q0 ) < 0 ) qs = Neg( qs ); nCount++; yield return qs; }
			}
			for( int it = 0; it < nWant * 40 && nCount < nWant; it++ ) {
				double sc = 0.7 / 16384.0;
				double[] qn = Norm( new[] { q0[0] + (rnd.NextDouble() * 2 - 1) * sc, q0[1] + (rnd.NextDouble() * 2 - 1) * sc, q0[2] + (rnd.NextDouble() * 2 - 1) * sc, q0[3] + (rnd.NextDouble() * 2 - 1) * sc } );
				if( Miss( Signed( Raw( qn ), K ), K ) == 0 ) { nCount++; yield return qn; }
			}
		}
		// A bone's first key: the candidates pasm stores unflipped, then more from the branch solver up to 12...
		static IEnumerable<double[]> Cands0( int[] K0 ) {
			int nCount = 0;
			foreach( double[] q in Cands( K0, null, 24 ) ) if( Miss( Raw( q ), K0 ) == 0 ) { nCount++; yield return q; }
			var rnd0 = new Random( 99 );
			for( int it = 0; !Mirror && it < 200 && nCount < 12; it++ ) {
				float[] ms; double[] qs = Rev30Solve.Solve( K0, it == 0 ? null : rnd0, out ms );
				if( qs != null ) { Put( qs, ms ); if( Miss( Raw( qs ), K0 ) == 0 ) { nCount++; yield return qs; } }
			}
		}

		// (how far the last orientation search got: for the report when a bone is given up at its limit)
		[ThreadStatic] static int _DeepKey, _DeepOf, _DeepFrame, _DeepFrames;
		public static bool Backjump = true;
		static string BuildO( List<Fr> F, XbAnimBone X, int nBits, float fTotal ) {
			_DeepKey = 0;
			// (a bone with animated scale keeps the plain search: its frames' scales were fitted to that search's rotations)
			bool bJump = Backjump && FrameS == null;
			int n = F.Count;
			List<int> keys = Enumerable.Range( 0, n ).Where( j => F[j].KO ).ToList();
			var cand = new CandList[keys.Count];
			int[] choice = new int[keys.Count];
			float[][] stored = new float[n][];		// pasm's stored quaternion at key frames
			bool[] segDone = new bool[keys.Count]; string[] segFail = new string[keys.Count];
			double[][] segQa = new double[keys.Count][], segQb = new double[keys.Count][]; float[][] segSa = new float[keys.Count][], segSp = new float[keys.Count][];
			int nBack = 0;
			int i = 0;
			bool[][] viable = null;		// per key, once the search has had to back up: the candidates some whole choice of keys can use
			var dead = new HashSet<int>[keys.Count];		// per key: the choices of the key its test depends on that no candidate passed with
			UseS( F[0].s );
			if( !UseCO ) { float[] Kv0 = X.O.Val[0]; cand[0] = _Memo( _CandKey( 'U', null, Kv0, null ), () => new CandList( UCands( Kv0, null ).Where( q => SameBits( Raw( q ), Kv0 ) ).ToList(), false ) ); }
			else { int[] K0 = X.O.Fixed[0]; cand[0] = _Memo( _CandKey( '0', K0, null, null ), () => new CandList( Cands0( K0 ), true ) ); }
			if( !cand[0].Has( 0 ) ) return "O key 0 not reachable by a rotation";
			while( i < keys.Count ) {
				int b = keys[i];
				if( i > _DeepKey ) { _DeepKey = i; _DeepOf = keys.Count; _DeepFrame = b; _DeepFrames = n; }
				if( i == 0 ) {
					UseS( F[0].s );
					while( viable != null && cand[0].Has( choice[0] ) && !viable[0][choice[0]] ) choice[0]++;
					if( !cand[0].Has( choice[0] ) ) return "O key " + F[keys[Math.Min( 1, keys.Count - 1 )]].iO + " (frame " + keys[Math.Min( 1, keys.Count - 1 )] + "): no rotation fits, back to the start";
					F[0].q = cand[0][choice[0]]; stored[0] = cand[0].RawAt( choice[0] );
					i++; continue;
				}
				int a = keys[i - 1];
				if( cand[i] == null ) {
					UseS( F[b].s );
					double[] qH = F[a].q;
					if( UseCO ) { int[] Kb = X.O.Fixed[F[b].iO]; cand[i] = _Memo( _CandKey( 'C', Kb, null, qH ), () => new CandList( Cands( Kb, qH, CandCount ), false ) ); }
					else { float[] Kvb = X.O.Val[F[b].iO]; cand[i] = _Memo( _CandKey( 'V', null, Kvb, qH ), () => new CandList( UCands( Kvb, qH ), false ) ); }
					if( !cand[i].Has( 0 ) ) return "O key " + F[b].iO + " not reachable by a rotation";
				}
				// The frames between a and b, each set so that the test at the frame before it is right...
				double[] kB = UseCO ? X.O.Fixed[F[b].iO].Select( v => (double)XbAnim.FixedCenter( v, 16384.0f ) ).ToArray() : D( X.O.Val[F[b].iO] );
				double[] qBc = Mirror ? (KeyRot( kB ) ?? F[b].q ?? cand[i][0]) : Norm( kB );
				if( DotD( qBc, F[a].q ) < 0 ) qBc = qBc.Select( v => -v ).ToArray();
				string sSegFail = null;
				// (Coming back to this key for its next candidate, the frames before it are as they were: filled again
				// only when the key before, or what pasm holds there, or the arc's end has changed...)
				int Lp = a > 0 ? PrevKey( F, a ) : 0;
				bool bSegSame = segDone[i] && segQa[i] == F[a].q && segSa[i] == stored[a] && segSp[i] == stored[Lp]
					&& segQb[i][0] == qBc[0] && segQb[i][1] == qBc[1] && segQb[i][2] == qBc[2] && segQb[i][3] == qBc[3];
				if( bSegSame ) sSegFail = segFail[i];
				for( int j = a + 1; j < b && sSegFail == null && !bSegSame; j++ ) {
					double u = ((double)F[j].t - F[a].t) / ((double)F[b].t - F[a].t);
					double[] qNat = SlerpD( F[a].q, qBc, u );
					int k = j - 1;
					UseS( F[j].s );
					if( k == 0 ) { F[j].q = qNat; continue; }
					bool bNeed = k == a;		// the frame before j: a key only at a
					int Lk = k == a ? PrevKey( F, a ) : a;
					float[] qL = stored[Lk];
					double[] qLd = D( qL );
					double[] qPick = null;
					for( int st = 0; st <= 600 && qPick == null; st++ ) {
						double f = st == 0 ? 1.0 : bNeed ? 1.0 + st * 0.01 : 1.0 - st * 0.00166;
						double[] qTry = st == 0 ? qNat : SlerpD( qLd, qNat, f );
						if( AngD( qLd, qNat ) < 1e-7 && st > 0 ) break;
						if( TestO( qL, F[Lk].t, F[k].t, F[j].t, Raw( qTry ) ) == bNeed ) qPick = qTry;
					}
					// (a copy of the key before, as the exporter writes after a run of unchanged frames: never a key)
					if( qPick == null && !bNeed && bJump && TestO( qL, F[Lk].t, F[k].t, F[j].t, Raw( F[a].q ) ) == bNeed ) qPick = F[a].q;
					if( qPick == null ) {
						// off the arc: nearby rotations, nearest first...
						var rr = new Random( j * 7919 + b );
						for( int it = 0; it < 3000 && qPick == null; it++ ) {
							double r = 2e-6 * Math.Pow( 1.004, it );
							double[] qTry = Norm( Enumerable.Range( 0, 4 ).Select( c => qNat[c] + (rr.NextDouble() * 2 - 1) * r ).ToArray() );
							if( TestO( qL, F[Lk].t, F[k].t, F[j].t, Raw( qTry ) ) == bNeed ) qPick = qTry;
						}
					}
					if( qPick == null ) sSegFail = "frame " + j;
					F[j].q = qPick ?? qNat;
				}
				if( !bSegSame ) { segDone[i] = true; segQa[i] = F[a].q; segSa[i] = stored[a]; segSp[i] = stored[Lp]; segQb[i] = qBc; segFail[i] = sSegFail; }
				// Key b: a candidate for which the test at b-1 is right...
				bool bFound = false;
				if( sSegFail == null ) {
					int k = b - 1;
					UseS( F[b].s );
					for( ; cand[i].Has( choice[i] ); choice[i]++ ) {
						if( viable != null && !viable[i][choice[i]] ) continue;
						double[] q = cand[i][choice[i]];
						float[] rq = cand[i].RawAt( choice[i] );
						if( DotD( q, F[a].q ) < 0 ) q = cand[i].NegAt( choice[i] );
						if( k > 0 ) {
							bool bNeed = k == a;
							int Lk = k == a ? PrevKey( F, a ) : a;
							if( TestO( stored[Lk], F[Lk].t, F[k].t, F[b].t, rq ) != bNeed ) continue;
						}
						F[b].q = q;
						stored[b] = Flip( rq, stored[a] );
						bFound = true;
						break;
					}
				}
				if( bFound ) { i++; continue; }
				// Each key's test reads two keys only (its own rotation and what pasm holds at the key the test starts from),
				// and each key has one such test: the keys form a tree.  So which candidates can be part of a whole choice
				// is worked out exactly, from the last key back; and when there is none, the first key at which the
				// keys before it run out is the one whose frames are wrong...
				if( bJump && viable == null && sSegFail == null && nBack >= 8 ) {
					for( int j = 1; j < keys.Count; j++ ) if( cand[j] == null ) {
						UseS( F[keys[j]].s );
						double[] qH = F[keys[j - 1]].q ?? cand[j - 1][0];
						if( UseCO ) { int[] Kj = X.O.Fixed[F[keys[j]].iO]; cand[j] = _Memo( _CandKey( 'C', Kj, null, qH ), () => new CandList( Cands( Kj, qH, CandCount ), false ) ); }
						else { float[] Kvj = X.O.Val[F[keys[j]].iO]; cand[j] = _Memo( _CandKey( 'V', null, Kvj, qH ), () => new CandList( UCands( Kvj, qH ), false ) ); }
						if( !cand[j].Has( 0 ) ) return "O key " + F[keys[j]].iO + " not reachable by a rotation";
					}
					int nK = keys.Count;
					int[] dep = new int[nK], cnt = new int[nK]; bool[] need = new bool[nK];
					bool[][,] ok = new bool[nK][,];
					for( int j = 0; j < nK; j++ ) { int c = 0; while( cand[j].Has( c ) ) c++; cnt[j] = c; dep[j] = -1; }
					for( int j = 1; j < nK; j++ ) {
						int bj = keys[j], aj = keys[j - 1], kj = bj - 1;
						if( kj <= 0 ) continue;
						need[j] = kj == aj;
						dep[j] = kj == aj ? j - 2 : j - 1;
						if( dep[j] < 0 ) { dep[j] = -1; continue; }
						int Lj = keys[dep[j]];
						ok[j] = new bool[cnt[dep[j]], cnt[j]];
						for( int c = 0; c < cnt[dep[j]]; c++ ) {
							float[] qLc = cand[dep[j]].RawAt( c ), qLn = new[] { -qLc[0], -qLc[1], -qLc[2], -qLc[3] };
							for( int c2 = 0; c2 < cnt[j]; c2++ ) {
								float[] r2 = cand[j].RawAt( c2 );
								// (pasm may hold the key with either sign: allowed if either passes; the search itself tests the real one)
								ok[j][c, c2] = TestO( qLc, F[Lj].t, F[kj].t, F[bj].t, r2 ) == need[j] || TestO( qLn, F[Lj].t, F[kj].t, F[bj].t, r2 ) == need[j];
							}
						}
					}
					Func<int, bool[][]> Solve = m => {
						bool[][] v = new bool[nK][];
						for( int j = m; j >= 0; j-- ) {
							v[j] = new bool[cnt[j]]; bool bAnyV = false;
							for( int c = 0; c < cnt[j]; c++ ) {
								bool bOkC = true;
								for( int ch = j + 1; bOkC && ch <= j + 2 && ch <= m; ch++ ) {
									if( dep[ch] != j ) continue;
									bool bEx = false;
									for( int c2 = 0; !bEx && c2 < cnt[ch]; c2++ ) if( v[ch][c2] && ok[ch][c, c2] ) bEx = true;
									bOkC = bEx;
								}
								v[j][c] = bOkC; bAnyV |= bOkC;
							}
							if( !bAnyV ) return null;
						}
						return v;
					};
					viable = Solve( nK - 1 );
					if( viable == null ) {
						int lo = 0, hi = nK - 1;		// (the keys up to lo can be chosen, up to hi not)
						while( hi - lo > 1 ) { int mid = (lo + hi) / 2; if( Solve( mid ) != null ) lo = mid; else hi = mid; }
						return "O key " + F[keys[hi]].iO + " (frame " + keys[hi] + "): no rotation fits (key)";
					}
					// (start again, with only those)
					for( int j = 0; j < nK; j++ ) { choice[j] = 0; segDone[j] = false; }
					i = 0; nBack = 0;
					continue;
				}
				// Back up a key...
				if( ++nBack > 4000 ) return "O key " + F[b].iO + " (frame " + b + "): no rotation fits (" + (sSegFail ?? "key") + ")";
				// (No candidate of key b passes the test at b - 1.  When the frame b - 1 is the key before, that test reads
				// only b's rotation and what pasm holds at the key before that: no other choice of the key between
				// can help, so go back to that one directly...)
				int nTo = i - 1;
				if( bJump && sSegFail == null && b - 1 == a && i >= 2 ) nTo = i - 2;
				// (...and when every candidate of the key that test depends on has failed it this way, nothing further back
				// can help either: the frames are wrong.  Say so at once, so that other frames are tried.)
				if( bJump && sSegFail == null && i >= 1 && (b - 1 != a || i >= 2) ) {
					int nDep = b - 1 == a ? i - 2 : i - 1;
					if( dead[i] == null ) {
						// (once per key: every candidate of the one against every candidate of the other)
						dead[i] = new HashSet<int>();
						int kT = b - 1, LT = keys[nDep];
						bool bNeedT = kT == a;
						UseS( F[b].s );
						for( int c = 0; cand[nDep].Has( c ); c++ ) {
							float[] qLc = nDep == 0 ? cand[nDep].RawAt( c ) : Flip( cand[nDep].RawAt( c ), stored[keys[nDep - 1]] );
							bool bAny = false;
							for( int c2 = 0; !bAny && cand[i].Has( c2 ); c2++ ) if( TestO( qLc, F[LT].t, F[kT].t, F[b].t, cand[i].RawAt( c2 ) ) == bNeedT ) bAny = true;
							if( !bAny ) dead[i].Add( c );
						}
					}
					dead[i].Add( choice[nDep] );
					bool bAll = true;
					for( int c = 0; bAll && cand[nDep].Has( c ); c++ ) if( !dead[i].Contains( c ) ) bAll = false;
					if( bAll ) return "O key " + F[b].iO + " (frame " + b + "): no rotation fits (key)";
				}
				for( int j = nTo + 1; j <= i; j++ ) choice[j] = 0;
				i = nTo;
				choice[i]++;
				Backtracks++;
				if( i == 0 && !cand[0].Has( choice[0] ) ) return "O key " + F[b].iO + " (frame " + b + "): no rotation fits, back to the start";
				while( i > 0 && !cand[i].Has( choice[i] ) ) { choice[i] = 0; i--; choice[i]++; }
				if( !cand[i].Has( choice[i] ) ) return "O key " + F[b].iO + " (frame " + b + "): no rotation fits, back to the start";
			}
			return null;
		}
		static int PrevKey( List<Fr> F, int a ) { int p = a - 1; while( p > 0 && !F[p].KO ) p--; return p; }

		static MtxBone ToBone( string sName, List<Fr> F ) {
			MtxBone B = new MtxBone { Name = sName };
			float s0 = Scale;
			foreach( Fr f in F ) { UseS( f.s ); B.Frames.Add( new MtxFrame { Secs = f.t, M = Mtx( f.q, f.p ) } ); }
			UseS( s0 );
			return B;
		}

		// The first frame where pasm's channel and retail's part (int.MaxValue: none)...
		static int DiffFrame( AnimChannel A, AnimChannel B, List<Fr> F, char ch, out string s ) {
			int n = Math.Min( A.Unit.Length, B.Unit.Length );
			for( int k = 0; k < n; k++ ) {
				int fa = F.FindIndex( fr => fr.t == A.Secs[k] ), fb = F.FindIndex( fr => (ch == 'T' ? fr.iT : fr.iO) == k );
				if( fa != fb ) { s = "key " + k + " at frame " + fa + "/" + fb; return Math.Min( fa, fb ); }
				for( int j = 0; j < A.Val[k].Length; j++ ) if( A.Fixed != null && B.Fixed != null ? A.Fixed[k][j] != B.Fixed[k][j] : Rev30.Bits( A.Val[k][j] ) != Rev30.Bits( B.Val[k][j] ) ) { s = "key " + k + " value"; return fa; }
			}
			if( A.Unit.Length != B.Unit.Length ) {
				s = "keys " + A.Unit.Length + "/" + B.Unit.Length;
				return A.Unit.Length > n ? F.FindIndex( fr => fr.t == A.Secs[n] ) : F.FindIndex( fr => (ch == 'T' ? fr.iT : fr.iO) == n );
			}
			s = null; return int.MaxValue;
		}

		public static List<float> Grid( float fTotal ) {
			List<float> g = new List<float>();
			for( int k = 0; GridSecs( k ) < fTotal; k++ ) g.Add( GridSecs( k ) );
			g.Add( fTotal );
			return g;
		}

		public static int Effort = 1;		// -effort <n>: n times the search rounds, drop sets and time caps
		static Result BuildFull( XbAnim A, XbAnimBone X, List<float> grid ) {
			// An O key that no frame path reaches: drop frames before it (the exporter skipped unchanged
			// frames the same way), segment by segment...
			var Keep = KeyFrames( A, X, grid );
			Func<HashSet<int>, Result> TryDrop = D => { Result r = Try( A, X, grid.Where( (t, k) => !D.Contains( k ) ).ToList() ); r.Drops = D; return r; };
			Func<Result, int> KeyOf = r => {
				var m = r.Fail == null ? null : System.Text.RegularExpressions.Regex.Match( r.Fail, @"^O key (\d+) \(frame" );
				return r.Fail == null ? int.MaxValue : m.Success ? int.Parse( m.Groups[1].Value ) : -1;
			};
			// The game's exporter leaves out the frames inside a held pose (every channel's keys on both sides
			// the same), and can leave out the frame before the last: start from those drops, then from none...
			var Hold = HoldFrames( A, X, grid, Keep );
			var Seeds = new List<HashSet<int>> { Hold };
			// (first of all with the frames that pasm's own test says were not there)
			// (then with the whole stretch before such a key left out: the run began at the key before)
			if( SureDropsOn ) {
				HashSet<int> Whole; var Sure = SureDrops( A, X, grid, Keep, out Whole );
				if( Sure.Count > 0 && !Sure.IsSubsetOf( Hold ) ) {
					Sure.UnionWith( Hold ); Whole.UnionWith( Hold ); Seeds.Insert( 0, Sure );
					if( !Whole.SetEquals( Sure ) ) Seeds.Insert( 1, Whole );
				}
			}
			int nLast = grid.Count - 2;
			if( nLast > 0 && !Keep.Contains( nLast ) && !Hold.Contains( nLast ) ) Seeds.Add( new HashSet<int>( Hold ) { nLast } );
			if( Hold.Count > 0 ) Seeds.Add( new HashSet<int>() );
			Result RAll = null;
			foreach( var Seed in Seeds ) {
				Result RS;
				// (under a bone's limit each start gets an equal share of it)
				long nWas = _WorkStop;
				if( BoneWork > 0 ) _WorkStop = Math.Min( nWas, Work + BoneWork / Seeds.Count );
				try { RS = _DropRounds( Seed, TryDrop, KeyOf, A, X, grid, Keep, Work + SEED_WORK * Effort ); }
				catch( OverWork ) {
					if( Work > nWas ) throw;
					_CandMemo = null; Scale = 1.0f; Mirror = false; FrameS = null;
					RS = new Result { Fail = "O search given up at the bone's limit of " + BoneWork + " steps (last try: at key " + _DeepKey + " of " + _DeepOf + ", frame " + _DeepFrame + ", " + _DeepFrames + " frames kept)" };
				}
				finally { _WorkStop = nWas; }
				if( DbgBone != null ) Console.Error.WriteLine( "   [{0} at {1}: start with {2} frames out ({3}): {4}]", X.Name, Thr, Seed.Count, string.Join( " ", Seed.OrderBy( v => v ).Take( 40 ) ), RS.Fail ?? "fits" );
				if( RS.Fail == null ) return RS;
				if( RAll == null || KeyOf( RS ) > KeyOf( RAll ) ) RAll = RS;
			}
			return RAll;
		}
		// Frames that were surely not in the source: a frame k without a key, followed by the key at b, would have become a
		// key itself if it had been the frame before b, since pasm's test at k reads only the key before (as stored) and
		// b's rotation (within its compression step).  So from b back, every frame whose test fires for any rotations
		// within the two keys' steps was left out by the exporter (a run of unchanged frames; before the last frame it
		// writes no copy of the frame the run began with)...
		public static bool SureDropsOn = true;
		static HashSet<int> SureDrops( XbAnim A, XbAnimBone X, List<float> grid, HashSet<int> Keep, out HashSet<int> Whole ) {
			var D = new HashSet<int>(); Whole = new HashSet<int>();
			if( !UseCO && !A.CompO ) return D;
			if( X.O.Fixed == null ) return D;
			int n = X.O.Unit.Length;
			int[] f = new int[n];
			for( int i = 0; i < n; i++ ) { f[i] = i == n - 1 ? grid.Count - 1 : grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == X.O.Unit[i] ); if( f[i] < 0 ) return D; }
			double dLim = (double)Tol * 16384.0; dLim *= dLim;
			for( int i = 0; i + 1 < n; i++ ) {
				int a = f[i], b = f[i + 1];
				int[] KL = X.O.Fixed[i];
				float[] qL = KL.Select( v => XbAnim.FixedCenter( v, 16384.0f ) ).ToArray(), qN = X.O.Fixed[i + 1].Select( v => XbAnim.FixedCenter( v, 16384.0f ) ).ToArray();
				if( PasmMath.Dot( qN, qL ) < 0.0 ) qN = qN.Select( v => -v ).ToArray();
				double dCos = PasmMath.Dot( qL, qN );
				// (on a wide arc pasm's slerp takes its 1 / sin from rsqrtss: the point's length moves with the operands' last bits)
				double dWide = 1.0 - dCos * dCos > 0.00008 ? 110000.0 : 0.0;
				for( int k = b - 1; k > a; k-- ) {
					if( Keep.Contains( k ) ) break;
					float s = (float)(((double)grid[k] - grid[a]) / ((double)grid[b] - grid[a]));
					float[] p = PasmMath.SlerpA( s, qL, qN );
					double d = 0, e = dWide; bool bSame = true;
					// (the same compressed point as the key, within the keys' steps: no key whatever the threshold)
					for( int c = 0; c < 4; c++ ) { int P = (int)CompO( p[c] ); if( Math.Abs( (double)p[c] * 16384.0 - KL[c] ) >= 1.0 ) bSame = false; d += (double)KL[c] * P; e += 2.0 * Math.Abs( KL[c] ); }
					if( bSame || d + e > dLim ) break;
					D.Add( k );
				}
				if( D.Contains( b - 1 ) ) for( int k = b - 1; k > a && !Keep.Contains( k ); k-- ) Whole.Add( k );
			}
			return D;
		}
		// The grid frames that hold a key of the bone's...
		static HashSet<int> KeyFrames( XbAnim A, XbAnimBone X, List<float> grid ) {
			var Keep = new HashSet<int>();
			foreach( var C in new[] { X.T, X.O, X.S } ) for( int k = 0; k < C.Unit.Length; k++ ) {
				int f = k == C.Unit.Length - 1 ? grid.Count - 1 : grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == C.Unit[k] );
				if( f >= 0 ) Keep.Add( f );
			}
			return Keep;
		}
		// Grid frames inside a held pose: no key of the bone's, and each channel's keys either side the same...
		static HashSet<int> HoldFrames( XbAnim A, XbAnimBone X, List<float> grid, HashSet<int> Keep ) {
			var H = new HashSet<int>();
			var Fr = new List<int[]>();
			foreach( var C in new[] { X.T, X.O, X.S } ) {
				int[] f = new int[C.Unit.Length];
				for( int k = 0; k < C.Unit.Length; k++ ) f[k] = k == C.Unit.Length - 1 ? grid.Count - 1 : grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == C.Unit[k] );
				if( f.Any( v => v < 0 ) ) return H;
				Fr.Add( f );
			}
			var Chans = new[] { X.T, X.O, X.S };
			for( int j = 1; j < grid.Count - 1; j++ ) {
				if( Keep.Contains( j ) ) continue;
				bool bHeld = true;
				for( int c = 0; c < 3 && bHeld; c++ ) {
					var C = Chans[c]; int[] f = Fr[c];
					int k = Array.FindLastIndex( f, v => v < j );
					if( k < 0 || k + 1 >= f.Length ) { bHeld = false; break; }
					bool bSame = C.Fixed != null ? C.Fixed[k].SequenceEqual( C.Fixed[k + 1] ) : C.Val[k].Select( v => Rev30.Bits( v ) ).SequenceEqual( C.Val[k + 1].Select( v => Rev30.Bits( v ) ) );
					if( !bSame ) bHeld = false;
				}
				if( bHeld ) H.Add( j );
			}
			return H;
		}
		static Result _DropRounds( HashSet<int> Drop, Func<HashSet<int>, Result> TryDrop, Func<Result, int> KeyOf, XbAnim A, XbAnimBone X, List<float> grid, HashSet<int> Keep, long nWorkEnd ) {
			Result R = TryDrop( Drop );
			if( Drop.Count > 0 ) R.Dropped = Drop.Count;
			for( int round = 0; round < 40 * Effort && R.Fail != null && Work < nWorkEnd; round++ ) {
				int nKey = KeyOf( R );
				if( nKey < 0 ) break;
				int b = X.O.Unit.Length - 1 == nKey ? grid.Count - 1 : grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == X.O.Unit[nKey] );
				int a = nKey > 0 ? grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == X.O.Unit[nKey - 1] ) : 0;
				if( a < 0 || b < 0 ) break;
				var Free = Enumerable.Range( a + 1, Math.Max( 0, b - a - 1 ) ).Where( k => !Keep.Contains( k ) && !Drop.Contains( k ) ).ToList();
				if( Free.Count == 0 ) break;
				// candidate drop sets: all of them, then runs ending before b, then runs starting after a...
				// (a held pose: the first changed frame kept, the unchanged ones after it skipped)
				var Sets = new List<List<int>> { Free };
				for( int n = 1; n < Free.Count && Sets.Count < 24 * Effort; n++ ) { Sets.Add( Free.Skip( Free.Count - n ).ToList() ); Sets.Add( Free.Take( n ).ToList() ); }
				for( int m = 1; m <= 3 * Effort && m < Free.Count - 12; m++ ) { Sets.Add( Free.Skip( m ).ToList() ); Sets.Add( Free.Take( Free.Count - m ).ToList() ); }
				Result RBest = null; HashSet<int> DBest = null;
				foreach( var S in Sets ) {
					if( Work > nWorkEnd ) break;
					var D = new HashSet<int>( Drop ); D.UnionWith( S );
					Result R2 = TryDrop( D );
					if( KeyOf( R2 ) > nKey && (RBest == null || KeyOf( R2 ) > KeyOf( RBest )) ) { RBest = R2; DBest = D; if( R2.Fail == null ) break; }
				}
				if( RBest == null ) break;
				R = RBest; Drop = DBest; R.Dropped = Drop.Count;
			}
			return R;
		}
		// A bone's search within BoneWork steps of its own (0: no limit of its own), so one hard bone does not take the
		// animation's whole budget.  The candidate lists begun are dropped: one may have been cut off half made...
		public static long BoneWork;
		public static string DbgBone;		// (lmtools mtx30 -bone: only this bone, each start's result shown)
		static Result _BuildCapped( XbAnim A, XbAnimBone X, List<float> grid ) {
			if( DbgBone != null && X.Name != DbgBone ) return new Result { Fail = "O (not looked at)" };
			if( BoneWork <= 0 ) return BuildFull( A, X, grid );
			long nWas = _WorkStop;
			_WorkStop = Math.Min( nWas, Work + BoneWork );
			try { return BuildFull( A, X, grid ); }
			catch( OverWork ) {
				if( Work > nWas ) throw;
				_CandMemo = null; Scale = 1.0f; Mirror = false; FrameS = null;
				return new Result { Fail = "O search given up at the bone's limit of " + BoneWork + " steps (last try: at key " + _DeepKey + " of " + _DeepOf + ", frame " + _DeepFrame + ", " + _DeepFrames + " frames kept)" };
			}
			finally { _WorkStop = nWas; }
		}
		// (0.7: nine of retail's animations compile back at it and at none of the others)
		public static float[] _Thrs = { -1.0f, 0.0f, 0.5f, 0.7f, 0.25f, 1.0f, 1.5f, 2.0f, 3.0f, 5.0f };
		// All bones at the first threshold (.aid) for which every bone builds, else at the one that builds most...
		static Dictionary<XbAnimBone, Result> BuildAnim( XbAnim A, List<float> grid, out float fThr ) {
			Dictionary<XbAnimBone, Result> Best = null; float fBest = -1.0f; int nBest = -1;
			long nWorkEnd = Work + 6 * SEED_WORK * Effort;
			foreach( float t in _Thrs ) {
				SetThr( t );
				var Res = new Dictionary<XbAnimBone, Result>();
				if( Best != null ) {
					// the bones that failed at the best threshold so far, first: skip a threshold that doesn't fix them
					var Bad = A.Bones.Where( b => Best[b].Fail != null ).ToList();
					bool bAny = false;
					foreach( var X in Bad.Take( 3 ) ) { Res[X] = _BuildCapped( A, X, grid ); if( Res[X].Fail == null ) { bAny = true; break; } }
					if( !bAny ) continue;
				}
				foreach( var X in A.Bones ) if( !Res.ContainsKey( X ) ) Res[X] = _BuildCapped( A, X, grid );
				int n = Res.Values.Count( r => r.Fail == null );
				if( n > nBest ) { nBest = n; Best = Res; fBest = t; }
				if( n == A.Bones.Count || Work > nWorkEnd ) break;
				// a failure a threshold can't change (translations, scale, uncompressed): stop
				if( Res.Values.Where( r => r.Fail != null ).All( r => !r.Fail.StartsWith( "O " ) ) ) break;
			}
			SetThr( -1.0f );
			if( nBest < A.Bones.Count && LenAllOn && A.CompO && Best != null ) {
				float fT2; var R2 = _BuildLenAll( A, grid, Best, out fT2 );
				if( R2 != null ) { Best = R2; fBest = fT2; }
			}
			fThr = fBest;
			return Best;
		}
		//==============================================================================
		// The scaled bones' one row length.
		//
		// pasm measures a scaled node's row length with an approximate square root that gives one value for a whole band
		// of lengths (16,384 floats wide at 0.494), divides the rows by that value, and builds its quaternion from what is
		// left: a rotation times (true length / measured length).  So the quaternion pasm holds for a frame is longer or
		// shorter than a unit one by where the node's true length lies in the band, and pasm's key test turns on those
		// lengths (its slerp takes the plain mean only of two quaternions close to unit length, and the dot product it
		// compares with the threshold is of the compressed, unnormalised points).  A node animated under one scale has ONE
		// length in every frame, and so have all the bones scaled together: with the right one, each key is a plain
		// rotation's and the key test gives retail's keys from frames chosen the ordinary way; with another (the middle
		// of the band, the search's first assumption) keys that repeat a value cannot be had at all.
		//
		// The length is found from the keys alone: first the part of the band where every key of every scaled bone is a
		// plain rotation's (counted at 256 places, by MatchKey's first, cheap way), then each length there in turn, at
		// each threshold, bones that failed before first, until every bone builds.  Null when none does...
		//==============================================================================
		public static float[] _LenThrs = { -1.0f, 0.0f, 0.5f, 0.6f, 0.7f, 0.25f, 0.8f, 0.4f, 0.9f, 1.0f };
		const long LEN_BONE_WORK = 300000, LEN_WORK = 150000000;
		static bool _Plain( int[] K ) {
			double[] Kc = K.Select( n => (double)XbAnim.FixedCenter( n, 16384.0f ) ).ToArray();
			double[] q = Norm( Kc ); float[] zero = new float[3];
			for( int it = 0; it < 30; it++ ) {
				float[] r = Signed( BQ( Mtx( q, zero ) ), K );
				if( Miss( r, K ) == 0 ) return true;
				double[] qn = new double[4];
				for( int i = 0; i < 4; i++ ) qn[i] = q[i] + (Kc[i] - (double)r[i]);
				q = Norm( qn );
			}
			return false;
		}
		static Dictionary<XbAnimBone, Result> _BuildLenAll( XbAnim A, List<float> grid, Dictionary<XbAnimBone, Result> Best, out float fThr ) {
			fThr = -1.0f;
			var Scaled = A.Bones.Where( X => X.O.Fixed != null && X.S.Unit.Length == 2 && X.S.Val[1][0] == X.S.Val[0][0] && X.S.Val[0][0] != 1.0f ).ToList();
			if( Scaled.Count == 0 ) return null;
			float fS = Scaled.GroupBy( X => X.S.Val[0][0] ).OrderByDescending( g => g.Count() ).ThenBy( g => g.Key ).First().Key;
			Scaled = Scaled.Where( X => X.S.Val[0][0] == fS ).ToList();
			if( !Scaled.Any( X => Best[X].Fail != null && Best[X].Fail.StartsWith( "O " ) ) ) return null;
			long nEnd = Work + LEN_WORK * Effort, nStopWas = _WorkStop;
			var Hits = new List<float>();
			int b0 = Bits( (float)((double)fS * fS * (1 - 3e-3)) ), b1 = Bits( (float)((double)fS * fS * (1 + 3e-3)) );
			for( int b = b0; b <= b1; b++ ) { float x = FromBits( b ); if( PasmMath.Sqrt( x ) == fS ) Hits.Add( x ); }
			Did( (b1 - b0) / 4 );
			if( Hits.Count < 2 ) return null;
			var Keys = new List<int[]>(); var Seen = new HashSet<string>();
			foreach( XbAnimBone X in Scaled ) foreach( int[] K in X.O.Fixed ) if( Seen.Add( string.Join( ",", K ) ) ) Keys.Add( K );
			bool bFound = false;
			try {
				// Where in the band every key is a plain rotation's (nearly every: the cheap way misses a few)...
				int nStep = Math.Max( 1, Hits.Count / 256 );
				var At = new List<int>(); var Cnt = new List<int>();
				bool bCO = UseCO; UseCO = true; Scale = fS;
				try {
					for( int i = 0; i < Hits.Count; i += nStep ) {
						ScaleLen = Math.Sqrt( Hits[i] );
						int n = 0; foreach( int[] K in Keys ) if( _Plain( K ) ) n++;
						At.Add( i ); Cnt.Add( n );
					}
				} finally { UseCO = bCO; Scale = 1.0f; }
				int nMax = Cnt.Max(), nNeed = nMax - Math.Max( 1, Keys.Count / 50 );
				if( DbgBone != null || DbgLen ) Console.Error.WriteLine( "   [row length: scale {0:R}, band of {1}, {2} bones, {3} keys; plain at most {4}; counts {5}]", fS, Hits.Count, Scaled.Count, Keys.Count, nMax, string.Join( " ", Cnt ) );
				int iA = Cnt.FindIndex( n => n >= nNeed ), iB = Cnt.FindLastIndex( n => n >= nNeed );
				int iFrom = Math.Max( 0, At[iA] - nStep ), iTo = Math.Min( Hits.Count - 1, At[iB] + nStep );
				// Each length there, at each threshold: the bones that failed before first, and on to the next at the first
				// that fails...
				var Order = A.Bones.OrderBy( X => Best[X].Fail == null ? 1 : 0 ).ToList();
				int nPass = 0;
				for( int i = iFrom; i <= iTo; i++ ) {
					if( Work > nEnd ) return null;
					SetLenAll( Math.Sqrt( Hits[i] ) );
					// (only a length at which EVERY key is a rotation's, by the exact solver where the cheap way misses; the
					// key that ruled out the last length first)
					{
						bool bAllK = true; bCO = UseCO; UseCO = true; Scale = fS;
						try {
							for( int k = 0; k < Keys.Count; k++ ) {
								float[] ms;
								if( _Plain( Keys[k] ) || Rev30Solve.Solve( Keys[k], null, out ms ) != null ) continue;
								bAllK = false; int[] Kh = Keys[k]; Keys.RemoveAt( k ); Keys.Insert( 0, Kh ); break;
							}
						} finally { UseCO = bCO; Scale = 1.0f; }
						if( !bAllK ) continue;
					}
					nPass++;
					if( DbgLen ) Console.Error.WriteLine( "   [row length {0:R} (place {1} of the band): every key a rotation's; {2} steps so far]", Math.Sqrt( Hits[i] ), i, Work );
					foreach( float t in _LenThrs ) {
						if( Work > nEnd ) return null;
						SetThr( t );
						var Res = new Dictionary<XbAnimBone, Result>(); XbAnimBone Bad = null;
						foreach( XbAnimBone X in Order ) {
							Result R;
							_WorkStop = Math.Min( nStopWas, Work + LEN_BONE_WORK );
							try { R = BuildFull( A, X, grid ); }
							catch( OverWork ) {
								if( Work > nStopWas ) throw;
								_CandMemo = null; Scale = 1.0f; Mirror = false; FrameS = null;
								R = new Result { Fail = "O search given up" };
							}
							finally { _WorkStop = nStopWas; }
							if( R.Fail != null ) { Bad = X; break; }
							Res[X] = R;
						}
						if( Bad == null ) { fThr = t; bFound = true; return Res; }
						Order.Remove( Bad ); Order.Insert( 0, Bad );
					}
				}
				return null;
			}
			finally { _WorkStop = nStopWas; SetThr( -1.0f ); if( !bFound ) SetLenAll( 0 ); }
		}
		static Result Try( XbAnim A, XbAnimBone X, List<float> grid ) {
			try { return BuildBone( A, X, grid ); } catch( OverWork ) { throw; } catch( Exception ex ) { return new Result { Fail = "exception " + ex.StackTrace.Replace( "\n", " | " ) }; }
		}
		//==============================================================================
		// What a search found, in a line, so that the animation can be built again without searching: the .aid's threshold
		// and, for each bone whose left-out frames are not just its held poses (HoldFrames, the search's first try), the
		// frames left out:  "<threshold> [len=<row length>] [<bone index>:<frame>[-<frame>][,...] ...]"  ("-": no frame left
		// out; threshold -1: pasm's own; len: the scaled bones' one row length, when the search had to find it).  Everything else of the build follows from the animation itself...
		//==============================================================================
		static string _Ranges( IEnumerable<int> Set ) {
			var sb = new System.Text.StringBuilder(); int[] a = Set.OrderBy( v => v ).ToArray();
			for( int i = 0; i < a.Length; ) {
				int j = i; while( j + 1 < a.Length && a[j + 1] == a[j] + 1 ) j++;
				if( sb.Length > 0 ) sb.Append( ',' );
				sb.Append( a[i] ); if( j > i ) sb.Append( '-' ).Append( a[j] );
				i = j + 1;
			}
			return sb.Length > 0 ? sb.ToString() : "-";
		}
		static HashSet<int> _FromRanges( string s ) {
			var H = new HashSet<int>();
			if( s == "-" ) return H;
			foreach( string r in s.Split( ',' ) ) {
				int d = r.IndexOf( '-' );
				int a = int.Parse( d < 0 ? r : r.Substring( 0, d ), _Inv ), b = d < 0 ? a : int.Parse( r.Substring( d + 1 ), _Inv );
				for( int k = a; k <= b; k++ ) H.Add( k );
			}
			return H;
		}
		static string _Hint( XbAnim A, List<float> grid, Dictionary<XbAnimBone, Result> Res, float fThr ) {
			var sb = new System.Text.StringBuilder( fThr.ToString( "R", _Inv ) );
			if( _LenAll > 0 ) sb.Append( " len=" ).Append( _LenAll.ToString( "R", _Inv ) );
			for( int b = 0; b < A.Bones.Count; b++ ) {
				XbAnimBone X = A.Bones[b]; Result R = Res[X];
				if( R.Fail != null || R.Drops == null ) return null;
				if( !R.Drops.SetEquals( HoldFrames( A, X, grid, KeyFrames( A, X, grid ) ) ) ) sb.Append( ' ' ).Append( b ).Append( ':' ).Append( _Ranges( R.Drops ) );
			}
			return sb.ToString();
		}
#if LMTOOLS
		// The line for a source found elsewhere by this search (mtx30 -fromsources): its threshold and the frames each
		// bone leaves out; null when the source is not the animation's bones with frames on the grid...
		public static string HintOf( XbAnim A, MtxFile M, float fThr ) {
			List<float> grid = Grid( A.TotalSecs );
			var At = new Dictionary<int, int>();
			for( int k = 0; k < grid.Count; k++ ) At[Bits( grid[k] )] = k;
			var sb = new System.Text.StringBuilder( fThr.ToString( "R", _Inv ) );
			for( int b = 0; b < A.Bones.Count; b++ ) {
				XbAnimBone X = A.Bones[b];
				MtxBone MB = M.Bones.FirstOrDefault( m => m.Name == X.Name );
				if( MB == null ) return null;
				var D = new HashSet<int>( Enumerable.Range( 0, grid.Count ) );
				foreach( MtxFrame F in MB.Frames ) { int k; if( !At.TryGetValue( Bits( F.Secs ), out k ) ) return null; D.Remove( k ); }
				if( !D.SetEquals( HoldFrames( A, X, grid, KeyFrames( A, X, grid ) ) ) ) sb.Append( ' ' ).Append( b ).Append( ':' ).Append( _Ranges( D ) );
			}
			return sb.ToString();
		}
#endif
		// Every bone built once, as the line says; null when the line does not fit the animation...
		static Dictionary<XbAnimBone, Result> _BuildHinted( XbAnim A, List<float> grid, string sHint, out float fThr ) {
			fThr = -1.0f;
			try {
				string[] a = sHint.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
				fThr = float.Parse( a[0], _Inv );
				var Drops = new Dictionary<int, HashSet<int>>();
				foreach( string p in a.Skip( 1 ) ) {
					if( p.StartsWith( "len=" ) ) { double dL = double.Parse( p.Substring( 4 ), _Inv ); if( !(dL > 0) ) return null; SetLenAll( dL ); continue; }
					int c = p.IndexOf( ':' ); Drops[int.Parse( p.Substring( 0, c ), _Inv )] = _FromRanges( p.Substring( c + 1 ) );
				}
				if( Drops.Keys.Any( b => b < 0 || b >= A.Bones.Count ) ) return null;
				SetThr( fThr );
				var Res = new Dictionary<XbAnimBone, Result>();
				for( int b = 0; b < A.Bones.Count; b++ ) {
					XbAnimBone X = A.Bones[b];
					HashSet<int> D; if( !Drops.TryGetValue( b, out D ) ) D = HoldFrames( A, X, grid, KeyFrames( A, X, grid ) );
					if( D.Any( k => k <= 0 || k >= grid.Count - 1 ) ) return null;
					Result R = Try( A, X, grid.Where( (t, k) => !D.Contains( k ) ).ToList() );
					if( R.Fail != null ) return null;
					R.Drops = D; Res[X] = R;
				}
				return Res;
			} catch( FormatException ) { return null; }
			finally { SetThr( -1.0f ); }
		}

		// One animation rebuilt: its source, the .aid pasm needs with it, and whether unpasm's port of pasm compiles
		// the two back to the animation's own bytes (Diff null)...
		public class Rebuilt {
			public MtxFile Mtx = new MtxFile();
			public string Aid = "";					// the .aid's text ("": none needed)
			public float Threshold = -1.0f;			// the .aid's threshold (-1: pasm's own)
			public string Diff;						// null: compiles back to the same animation
			public string Hint;						// what the search found, in a line (null: nothing that compiles back)
			public bool FromHint;					// built from a line given, without searching
			public int BonesOk, Bones, KeySearches, KeyMisses;
			public long Work;						// the search's steps
			public List<string> BoneFails = new List<string>();		// "<bone>: <why>", in bone order
		}
		// (nothing kept from the animation before: its count of steps must not depend on what the thread built earlier)
		static void _Fresh() {
			Init();
			_CandMemo = null; _Exact = null; _SCacheT = null; Rev30Solve.Reset(); Rev30U.Reset();
			_Scale = 1.0f; ScaleLen = 1.0; ScaleLens = new List<double>(); Mirror = false; FrameS = null; _LenAll = 0;
			Work = 0; _WorkStop = MaxWork > 0 ? MaxWork : long.MaxValue;
			KeySearches = KeyMisses = 0;
		}
		// sHint: what an earlier search of this animation found (Rebuilt.Hint), to build it without searching; when the
		// line does not give the animation back, the search runs as without it...
		public static Rebuilt Rebuild( XbAnim A, string sHint = null ) {
			_Fresh();
			Rebuilt B = new Rebuilt { Bones = A.Bones.Count };
			List<float> grid = Grid( A.TotalSecs );
			float fThr; Dictionary<XbAnimBone, Result> Res = null;
			if( sHint != null ) {
				_WorkStop = long.MaxValue;
				Res = _BuildHinted( A, grid, sHint, out fThr );
				if( Res != null ) {
					// (kept only when it compiles back; else the search, from a clean start)
					Rebuilt H = _Finish( A, grid, Res, fThr );
					if( H.Diff == null ) { H.FromHint = true; return H; }
				}
				_Fresh();
			}
			try { Res = BuildAnim( A, grid, out fThr ); }
			catch( OverWork ) { SetThr( -1.0f ); Mirror = false; FrameS = null; B.Mtx = null; B.Diff = "search given up at its limit of " + MaxWork + " steps"; B.Work = Work; return B; }
			return _Finish( A, grid, Res, fThr );
		}
		static Rebuilt _Finish( XbAnim A, List<float> grid, Dictionary<XbAnimBone, Result> Res, float fThr ) {
			Rebuilt B = new Rebuilt { Bones = A.Bones.Count };
			B.Threshold = fThr;
			foreach( XbAnimBone X in A.Bones ) {
				Result R = Res[X];
				if( R.Fail == null ) B.BonesOk++; else B.BoneFails.Add( X.Name + ": " + R.Fail );
				if( R.Bone != null ) B.Mtx.Bones.Add( R.Bone );
			}
			B.Diff = B.BoneFails.Count > 0 ? B.BoneFails[0] : null;
			if( B.Diff == null ) {
				string sErr; XbAnim Y = PasmAnim.Compile( B.Mtx, new PasmAnimOptions { CompressAnim = A.CompO, CompressTime = A.TimeBits != 32, Threshold = fThr }, out sErr );
				B.Diff = Y == null ? sErr : PasmAnim.Differs( Y, A );
				if( B.Diff != null ) B.Diff = "anim: " + B.Diff;
			}
			var aid = new List<string>();
			if( !A.CompO ) aid.Add( "anim_compress=0" );
			if( A.TimeBits == 32 ) aid.Add( "time_compress=0" );
			if( fThr >= 0 ) aid.Add( "threshold=" + fThr.ToString( _Inv ) );
			B.Aid = aid.Count > 0 ? string.Join( "\r\n", aid ) + "\r\n" : "";
			B.KeySearches = KeySearches; B.KeyMisses = KeyMisses; B.Work = Work;
			if( B.Diff == null ) B.Hint = _Hint( A, grid, Res, fThr );
			return B;
		}
	}
}
