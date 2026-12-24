//////////////////////////////////////////////////////////////////////////////////////
// FixedMath.cs - exp, log and powers by additions and multiplications alone.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Math.Exp, Math.Log and Math.Pow are the C library's: the last bit may be another on another processor or Windows, and in
// a search drawn at random one bit takes every step after it another way.  Here they are made of doubles' + - * / only,
// which are the same everywhere, in pairs of doubles (some 106 bits) rounded once at the end: the nearest double but for
// about one argument in 10^15, which is also what the C library gives nearly always.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/24/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;

namespace Unpasm {

	static class FixedMath {
		// (a number as the sum of two doubles, L under half a last bit of H)
		struct _D2 {
			public double H, L;
			public _D2( double h, double l ) { H = h; L = l; }
		}
		static readonly _D2 _Ln2 = new _D2( BitConverter.Int64BitsToDouble( 0x3FE62E42FEFA39EF ), BitConverter.Int64BitsToDouble( 0x3C7ABC9E3B39803F ) );
		static readonly _D2[] _InvFact = _MakeInvFact();		// (1 / n!)

		static _D2 _Two( double a, double b ) { double s = a + b, v = s - a; return new _D2( s, (a - (s - v)) + (b - v) ); }
		static _D2 _Quick( double a, double b ) { double s = a + b; return new _D2( s, b - (s - a) ); }
		static _D2 _Prod( double a, double b ) {
			double p = a * b, t = 134217729.0 * a, ah = t - (t - a), al = a - ah;
			t = 134217729.0 * b;
			double bh = t - (t - b), bl = b - bh;
			return new _D2( p, ((ah * bh - p) + ah * bl + al * bh) + al * bl );
		}
		static _D2 _Add( _D2 a, _D2 b ) {
			_D2 s = _Two( a.H, b.H ), t = _Two( a.L, b.L );
			s = _Quick( s.H, s.L + t.H );
			return _Quick( s.H, s.L + t.L );
		}
		static _D2 _Mul( _D2 a, _D2 b ) { _D2 p = _Prod( a.H, b.H ); return _Quick( p.H, p.L + (a.H * b.L + a.L * b.H) ); }
		static _D2 _Mul( _D2 a, double b ) { _D2 p = _Prod( a.H, b ); return _Quick( p.H, p.L + a.L * b ); }
		static _D2 _Div( _D2 a, double b ) {
			double q = a.H / b;
			_D2 p = _Prod( q, b );
			return _Quick( q, ((a.H - p.H) - p.L + a.L) / b );
		}
		static _D2[] _MakeInvFact() {
			_D2[] a = new _D2[10];
			a[0] = new _D2( 1, 0 );
			for( int n = 1; n < a.Length; n++ ) a[n] = _Div( a[n - 1], n );
			return a;
		}
		// (n 2^k, k as far as a double's exponent goes in two steps)
		static double _Scale( double f, int k ) {
			int k1 = k / 2, k2 = k - k1;
			return f * BitConverter.Int64BitsToDouble( (long)(1023 + k1) << 52 ) * BitConverter.Int64BitsToDouble( (long)(1023 + k2) << 52 );
		}

		// (e^x = 2^k (1 + s), s from the series of (x - k ln 2) / 512, doubled up nine times)
		static _D2 _Exp( _D2 x, out int k ) {
			k = (int)Math.Floor( x.H / _Ln2.H + 0.5 );
			_D2 r = _Add( x, _Mul( _Ln2, -(double)k ) );
			r.H /= 512; r.L /= 512;
			_D2 s = _InvFact[9];
			for( int n = 8; n >= 1; n-- ) s = _Add( _Mul( s, r ), _InvFact[n] );
			s = _Mul( s, r );
			for( int n = 0; n < 9; n++ ) s = _Add( new _D2( s.H * 2, s.L * 2 ), _Mul( s, s ) );
			return _Add( new _D2( 1, 0 ), s );
		}
		// (x over 0: near enough in doubles, then one step of Newton's in pairs)
		static _D2 _Log( double x ) {
			long n = BitConverter.DoubleToInt64Bits( x );
			int e = 0;
			if( (n >> 52) == 0 ) { x *= 18014398509481984.0; e = -54; n = BitConverter.DoubleToInt64Bits( x ); }
			e += (int)(n >> 52) - 1023;
			double m = BitConverter.Int64BitsToDouble( (n & 0xFFFFFFFFFFFFFL) | 0x3FF0000000000000L );
			if( m > 1.4142135623730951 ) { m /= 2; e++; }
			double t = (m - 1) / (m + 1), t2 = t * t, f = 0;
			for( int k = 23; k >= 1; k -= 2 ) f = f * t2 + 1.0 / k;
			f *= 2 * t;
			int nK;
			_D2 E = _Exp( new _D2( -f, 0 ), out nK );
			E = _Mul( E, m );
			E.H = _Scale( E.H, nK ); E.L = _Scale( E.L, nK );
			return _Add( _Mul( _Ln2, (double)e ), _Add( new _D2( f, 0 ), _Add( E, new _D2( -1, 0 ) ) ) );
		}

		public static double Exp( double x ) {
			if( double.IsNaN( x ) ) return x;
			if( x > 709.782712893384 ) return double.PositiveInfinity;
			if( x < -745.1332191019412 ) return 0;
			int k;
			_D2 a = _Exp( new _D2( x, 0 ), out k );
			return _Scale( a.H, k );
		}
		public static double Log( double x ) {
			if( double.IsNaN( x ) || x < 0 ) return double.NaN;
			if( x == 0 ) return double.NegativeInfinity;
			if( double.IsPositiveInfinity( x ) ) return x;
			return _Log( x ).H;
		}
		// (the same counts come again and again: kept)
		static readonly double[] _Log2Of = new double[1 << 16];
		public static double Log2( double x ) {
			int n = x >= 1 && x < _Log2Of.Length ? (int)x : 0;
			if( n == 0 || n != x ) return Log( x ) / _Ln2.H;
			if( n > 1 && _Log2Of[n] == 0 ) _Log2Of[n] = Log( x ) / _Ln2.H;
			return _Log2Of[n];
		}
		public static double Sq( double x ) { return x * x; }
		public static double Cube( double x ) { _D2 a = _Mul( _Prod( x, x ), x ); return a.H; }
		// (x over 0)
		public static double Pow( double x, double y ) {
			if( y == 0 || x == 1 ) return 1;
			int k;
			_D2 a = _Exp( _Mul( _Log( x ), y ), out k );
			return _Scale( a.H, k );
		}
	}
}
