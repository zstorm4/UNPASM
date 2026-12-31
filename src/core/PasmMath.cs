//////////////////////////////////////////////////////////////////////////////////////
// PasmMath.cs - the Fang math pasm.exe runs (Lib/Fang2 built for Windows: dx/fdx8math*),
// so unpasm can work out what pasm will make of a source file.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// pasm's Release build links fang2win_r.lib: FANG_PLATFORM_DX, whose fmath_InvSqrt is
// rsqrtss, fmath_Inv rcpss, fmath_Div rcpss * n and fmath_Sqrt rcpss( rsqrtss ) (all
// single precision, SSE); pasm.exe has 101 rsqrtss and 166 rcpss and no sqrtss.  Those
// two instructions are run here as themselves (a few bytes of machine code), not
// modelled.  Everything else in pasm is MSVC x87 code: an expression is worked in double
// precision and rounded to f32 where it's stored, which is what the (float)( ... ) casts
// below do.  fmath_Sin / fmath_Atan are Fang's tables (fsintbl.cpp is sin(i*90/16384 deg)
// rounded to f32, which Math.Sin gives back exactly; FMath_afAtanTable is fmath.cpp's).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 Claude      Created.
// 12/11/26 Claude      rsqrtss / rcpss called without the security stack walk and their results kept by input
//                      (_Native); BuildQuatA into a quaternion of the caller's.  The same results, faster.
// 12/11/26 Claude      One source for unpasm and lmtools: UNPASM_AMD, NativeRsqrt and NativeRcp behind LMTOOLS.
// 12/17/26 Claude      NativeIntel: the CPU check asked once.
// 12/17/26 Claude      SinD (the camera compiler's slerp): the table index from the scaled angle rounded to a float, as
//                      fmath_FloatToS32 loads it (cedm_free in real pasm; _SinXD already did).  The camera compiler's
//                      BuildQuat() and slerp as real pasm runs them: which values it rounds to floats (see Slerp).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Runtime.InteropServices;

namespace Unpasm {

	// A float's bits and back, without an array each time...
	static class FBits {
		public static unsafe int Of( float f ) { return *(int *)&f; }
		public static unsafe float To( int n ) { return *(float *)&n; }
	}

	static class PasmMath {
		[DllImport( "kernel32.dll", SetLastError = true )]
		static extern IntPtr VirtualAlloc( IntPtr pAddress, UIntPtr nSize, uint nType, uint nProtect );

		// (no security check on each call: it cost more than the instruction)
		[UnmanagedFunctionPointer( CallingConvention.Cdecl ), System.Security.SuppressUnmanagedCodeSecurity]
		delegate float _FloatFn( float f );

		static readonly _FloatFn _Rsqrt, _Rcp;

		static PasmMath() {
			// x64: the argument and the result in xmm0...
			byte[] aCode = {
				0xF3, 0x0F, 0x52, 0xC0, 0xC3, 0x90, 0x90, 0x90,		// rsqrtss xmm0, xmm0; ret
				0xF3, 0x0F, 0x53, 0xC0, 0xC3, 0x90, 0x90, 0x90,		// rcpss xmm0, xmm0; ret
			};
			IntPtr p = VirtualAlloc( IntPtr.Zero, (UIntPtr)4096, 0x3000, 0x40 );	// MEM_COMMIT|MEM_RESERVE, PAGE_EXECUTE_READWRITE
			if( p == IntPtr.Zero ) {
				throw new InvalidOperationException( "VirtualAlloc failed" );
			}
			Marshal.Copy( aCode, 0, p, aCode.Length );
			_Rsqrt = (_FloatFn)Marshal.GetDelegateForFunctionPointer( p, typeof( _FloatFn ) );
			_Rcp = (_FloatFn)Marshal.GetDelegateForFunctionPointer( p + 8, typeof( _FloatFn ) );

			for( int i = 0; i < 16385; i++ ) {
				_SinTable[i] = (float)Math.Sin( i * Math.PI / 32768.0 );
			}
			for( int i = 0; i < 256; i++ ) {
				_Interp2[i] = (float)i / 256.0f;
				_Interp1[i] = 1.0f - _Interp2[i];
			}
		}

		// Intel: the retail build machine's rcpss/rsqrtss (IntelSse.cs) in place of this CPU's...
#if LMTOOLS
		public static bool Intel = Environment.GetEnvironmentVariable( "UNPASM_AMD" ) == null;		// UNPASM_AMD: this PC's own
#else
		public static bool Intel = true;		// (false: this PC's own)
#endif

		public static float InvSqrt( float f ) { return Intel ? IntelSse.Rsqrt( f ) : _Native( _RsqrtSeen, _Rsqrt, f ); }
		public static float Inv( float f ) { return Intel ? IntelSse.Rcp( f ) : _Native( _RcpSeen, _Rcp, f ); }

		// The CPU's own results kept by their input (a call into the machine code costs more than the instruction, and
		// pasm's math asks the same of it again and again: a matrix's row length on every step of a search).  An entry is
		// the input's bits, inverted, over the result's: one 64-bit write, so threads share the tables without locks, and
		// a slot only answers for the input it holds...
		const int _SEEN_BITS = 16;
		static readonly long[] _RsqrtSeen = new long[1 << _SEEN_BITS], _RcpSeen = new long[1 << _SEEN_BITS];
		static unsafe float _Native( long[] aSeen, _FloatFn Fn, float f ) {
			uint u = *(uint*)&f;
			if( u == 0xFFFFFFFFu ) {
				return Fn( f );			// (the one input an empty slot would seem to hold)
			}
			int i = (int)((u * 0x9E3779B1u) >> (32 - _SEEN_BITS));
			long n = System.Threading.Volatile.Read( ref aSeen[i] );
			if( (uint)((ulong)n >> 32) == ~u ) {
				uint r = (uint)n;
				return *(float*)&r;
			}
			float fGot = Fn( f );
			System.Threading.Volatile.Write( ref aSeen[i], (long)((ulong)~u << 32 | *(uint*)&fGot) );
			return fGot;
		}
		public static float Div( float fNum, float fDen ) { return Inv( fDen ) * fNum; }		// mulss
#if LMTOOLS
		// The CPU's own instructions, whatever Intel is set to (mathcheck)...
		public static float NativeRsqrt( float f ) { return _Rsqrt( f ); }
		public static float NativeRcp( float f ) { return _Rcp( f ); }
#endif

		// Whether this CPU's two instructions give Intel's results: every mantissa at an even and an odd exponent...
		public static unsafe bool NativeIsIntel() {
			for( uint e = 0x7F; e <= 0x80; e++ ) {
				for( uint m = 0; m < 0x800000; m++ ) {
					uint u = e << 23 | m;
					float f = *(float*)&u, fA = _Rcp( f ), fB = IntelSse.Rcp( f ), fC = _Rsqrt( f ), fD = IntelSse.Rsqrt( f );
					if( *(uint*)&fA != *(uint*)&fB || *(uint*)&fC != *(uint*)&fD ) {
						return false;
					}
				}
			}
			return true;
		}
		// (the same, asked once: the check is 16 million calls)
		static int _nNativeIntel;		// 0: not asked yet, 1: Intel's, 2: not
		// OwnCpu (unpasm --own-cpu): the output is for the stock pasm on this PC, with this CPU's own rcpss / rsqrtss.  Otherwise (the
		// default) it is for a pasm that does Intel's arithmetic, retail's: pasm on an Intel CPU, or pasm_intel.exe (unpasm intelpasm)
		// on any CPU; then everything is written as on an Intel CPU, with Intel's tables, whatever this CPU is...
		public static bool OwnCpu;
		public static bool NativeIntel { get { return !OwnCpu || CpuIsIntel; } }
		// Does this CPU's own rcpss / rsqrtss give Intel's results?
		public static bool CpuIsIntel {
			get {
				if( _nNativeIntel == 0 ) _nNativeIntel = NativeIsIntel() ? 1 : 2;
				return _nNativeIntel == 1;
			}
		}
		public static float Sqrt( float f ) { return Inv( InvSqrt( f ) ); }

		// fmath_FloatToS32: fistp, round to nearest even...
		static int _FloatToS32( double d ) { return (int)Math.Round( d, MidpointRounding.ToEven ); }

		//------------------------------------------------------------------------------
		// fmath_Sin (dx/fdx8math.inl)
		//------------------------------------------------------------------------------
		static readonly float[] _SinTable = new float[16385];
		static readonly float[] _Interp1 = new float[256], _Interp2 = new float[256];
		const float _PI = 3.1415926535897932384626433832795f;
		const float _2PI = _PI * 2.0f;
		static readonly float _SIN_SCALE = 65536.0f * 256.0f / _2PI;

		public static float Sin( float fAngle ) {
			if( fAngle < -(_2PI * 100.0f) || fAngle > _2PI * 100.0f ) {
				fAngle = (float)Math.IEEERemainder( fAngle, _2PI );
			}
			int nAngle = _FloatToS32( (double)fAngle * _SIN_SCALE );
			int i = nAngle & 255;
			int a1 = nAngle >> 8, a2 = a1 + 1;
			int i1 = a1 & 16383, i2 = a2 & 16383;
			float v1 = _SinTable[(a1 & 16384) != 0 ? 16384 - i1 : i1];
			float v2 = _SinTable[(a2 & 16384) != 0 ? 16384 - i2 : i2];
			if( (a1 & 32768) != 0 ) { v1 = -v1; }
			if( (a2 & 32768) != 0 ) { v2 = -v2; }
			return (float)((double)v1 * _Interp1[i] + (double)v2 * _Interp2[i]);
		}

		//------------------------------------------------------------------------------
		// fmath_Atan (fmath.h)
		//------------------------------------------------------------------------------
		static readonly float[] _AtanTable = {
			0.000000f, 0.007812f, 0.015624f, 0.023433f, 0.031240f, 0.039043f, 0.046841f, 0.054633f,
			0.062419f, 0.070197f, 0.077967f, 0.085727f, 0.093477f, 0.101215f, 0.108942f, 0.116655f,
			0.124355f, 0.132040f, 0.139709f, 0.147361f, 0.154997f, 0.162614f, 0.170212f, 0.177790f,
			0.185348f, 0.192884f, 0.200399f, 0.207890f, 0.215358f, 0.222801f, 0.230220f, 0.237612f,
			0.244979f, 0.252318f, 0.259630f, 0.266913f, 0.274167f, 0.281392f, 0.288587f, 0.295752f,
			0.302885f, 0.309986f, 0.317056f, 0.324092f, 0.331096f, 0.338066f, 0.345002f, 0.351904f,
			0.358771f, 0.365602f, 0.372398f, 0.379159f, 0.385883f, 0.392570f, 0.399221f, 0.405834f,
			0.412410f, 0.418949f, 0.425450f, 0.431912f, 0.438337f, 0.444722f, 0.451070f, 0.457378f,
			0.463648f, 0.469878f, 0.476069f, 0.482221f, 0.488334f, 0.494407f, 0.500441f, 0.506435f,
			0.512389f, 0.518304f, 0.524180f, 0.530015f, 0.535811f, 0.541568f, 0.547284f, 0.552962f,
			0.558599f, 0.564198f, 0.569756f, 0.575276f, 0.580756f, 0.586198f, 0.591600f, 0.596963f,
			0.602287f, 0.607573f, 0.612820f, 0.618029f, 0.623199f, 0.628332f, 0.633426f, 0.638482f,
			0.643501f, 0.648482f, 0.653426f, 0.658333f, 0.663203f, 0.668036f, 0.672833f, 0.677593f,
			0.682317f, 0.687005f, 0.691657f, 0.696273f, 0.700854f, 0.705400f, 0.709912f, 0.714388f,
			0.718830f, 0.723238f, 0.727611f, 0.731951f, 0.736257f, 0.740530f, 0.744770f, 0.748977f,
			0.753151f, 0.757293f, 0.761403f, 0.765480f, 0.769526f, 0.773541f, 0.777524f, 0.781477f,
			0.785398f };
		static readonly float _DEG2RAD = _2PI / 360.0f;
		static readonly float[] _AtanCoef = { 1.0f, -1.0f, -1.0f, 1.0f, -1.0f, 1.0f, 1.0f, -1.0f };
		static readonly float[] _AtanOffset = {
			0.0f * _DEG2RAD, 90.0f * _DEG2RAD, 180.0f * _DEG2RAD, 90.0f * _DEG2RAD,
			360.0f * _DEG2RAD - _2PI, 270.0f * _DEG2RAD - _2PI, 180.0f * _DEG2RAD - _2PI, 270.0f * _DEG2RAD - _2PI };

		public static float Atan( float fY, float fX ) {
			int nOctant = 0;
			if( fX < 0.0f ) { nOctant = 2; fX = -fX; }
			if( fY < 0.0f ) { nOctant += 4; fY = -fY; }
			if( fY > fX ) { float f = fX; fX = fY; fY = f; nOctant++; }
			if( fX == 0.0f ) {
				return nOctant > 3 ? 90.0f : 0.0f;
			}
			float fIndex = Div( fY, fX ) * 128.0f;
			float fTable;
			int i = (int)fIndex;
			if( fIndex <= 0.0f ) {
				fTable = _AtanTable[0];
			} else if( i >= 128 ) {
				fTable = _AtanTable[128];
			} else {
				fIndex -= (float)i;
				fTable = (float)((double)_AtanTable[i] * (1.0f - fIndex) + (double)_AtanTable[i + 1] * fIndex);
			}
			fTable = fTable * _AtanCoef[nOctant];
			return (float)((double)fTable + _AtanOffset[nOctant]);
		}

		//------------------------------------------------------------------------------
		// CFQuatA (dx/fdx8math_quat.cpp): BuildQuat( const CFMtx33 & ), ReceiveSlerpOf()
		// Matrices are aa[row][col] at m[nAt + row*3 + col] (right, up, front).
		//------------------------------------------------------------------------------
		public static float[] BuildQuatA( float[] m, int nAt ) {
			float[] q = new float[4];
			BuildQuatA( m, nAt, q );
			return q;
		}

		// ...into q (searches that build millions)...
		public static void BuildQuatA( float[] m, int nAt, float[] q ) {
			float m00 = m[nAt], m01 = m[nAt + 1], m02 = m[nAt + 2];
			float m10 = m[nAt + 3], m11 = m[nAt + 4], m12 = m[nAt + 5];
			float m20 = m[nAt + 6], m21 = m[nAt + 7], m22 = m[nAt + 8];
			// pasm.exe 0x463ce0: the trace sums m11 + m22 first and is tested at double precision;
			// case 0 reuses that sum rounded to a float.
			double dT = ((double)m11 + m22) + m00; float fS;
			float fSum12 = (float)((double)m11 + m22);
			if( !(dT > 0.0) ) {
				int i = 0;
				if( m11 > m00 ) { i = 1; }
				if( m22 > (i == 0 ? m00 : m11) ) { i = 2; }
				switch( i ) {
				case 0:
					fS = (float)(0.5 * InvSqrt( (float)((double)m00 - (double)fSum12 + 1.0) ));
					q[0] = Div( 0.25f, fS );
					q[1] = (float)(((double)m10 + m01) * fS);
					q[2] = (float)(((double)m02 + m20) * fS);
					q[3] = (float)(((double)m12 - m21) * fS);
					break;
				case 1:
					fS = (float)(0.5 * InvSqrt( (float)((double)m11 - ((double)m22 + m00) + 1.0) ));
					q[0] = (float)(((double)m10 + m01) * fS);
					q[1] = Div( 0.25f, fS );
					q[2] = (float)(((double)m21 + m12) * fS);
					q[3] = (float)(((double)m20 - m02) * fS);
					break;
				default:
					fS = (float)(0.5 * InvSqrt( (float)((double)m22 - ((double)m00 + m11) + 1.0) ));
					q[0] = (float)(((double)m02 + m20) * fS);
					q[1] = (float)(((double)m21 + m12) * fS);
					q[2] = Div( 0.25f, fS );
					q[3] = (float)(((double)m01 - m10) * fS);
					break;
				}
			} else {
				fS = (float)(0.5 * InvSqrt( (float)(dT + 1.0) ));
				q[0] = (float)(((double)m12 - m21) * fS);
				q[1] = (float)(((double)m20 - m02) * fS);
				q[2] = (float)(((double)m01 - m10) * fS);
				q[3] = Div( 0.25f, fS );
			}
		}

		// CFVec3::Mag() of three floats at m[nAt]...
		public static float Mag( float[] m, int nAt ) {
			return Sqrt( (float)((double)m[nAt] * m[nAt] + (double)m[nAt + 1] * m[nAt + 1] + (double)m[nAt + 2] * m[nAt + 2]) );
		}

		public static float Mag2( float[] m, int nAt ) {
			return (float)((double)m[nAt] * m[nAt] + (double)m[nAt + 1] * m[nAt + 1] + (double)m[nAt + 2] * m[nAt + 2]);
		}

		// CFTQuatA::BuildQuat( const CFMtx43 &, TRUE ): the rotation divided by the right
		// vector's length first...
		public static float[] BuildQuatT( float[] m ) {
			float fScale = Mag( m, 0 );
			float fInv = Inv( fScale );
			float[] u = new float[9];
			for( int i = 0; i < 9; i++ ) {
				u[i] = (float)((double)m[i] * fInv);
			}
			return BuildQuatA( u, 0 );
		}

		public static double Dot( float[] a, float[] b ) {
			return (double)a[3] * b[3] + (double)a[2] * b[2] + (double)a[1] * b[1] + (double)a[0] * b[0];
		}

		public static float[] SlerpA( float fUnit, float[] q0, float[] q1 ) {
			// pasm.exe 0x464720 (CFQuatA::ReceiveSlerpOf), as its x87 code runs it
			float fCos = (float)Dot( q0, q1 );
			if( fCos < -1.0f ) { fCos = -1.0f; } else if( fCos > 1.0f ) { fCos = 1.0f; }
			double dTemp = 1.0 - (double)fCos * fCos;
			float fScale0; double fScale1;
			if( dTemp > (double)0.0001f ) {
				float fOOSin = InvSqrt( (float)dTemp );
				float fSin = Inv( fOOSin );
				double fRadians = AtanD( fSin, Math.Abs( fCos ) );
				float fScaled = (float)(fRadians * fUnit);
				fScale0 = (float)(_SinXD( fRadians - fScaled ) * fOOSin);
				fScale1 = _SinXD( fScaled ) * fOOSin;
			} else {
				fScale0 = (float)(1.0 - fUnit);
				fScale1 = fUnit;
			}
			float[] q = new float[4];
			for( int j = 0; j < 4; j++ ) {
				q[j] = fCos < 0.0f ? (float)((double)fScale0 * q0[j] - fScale1 * q1[j]) : (float)((double)fScale0 * q0[j] + fScale1 * q1[j]);
			}
			return q;
		}

		// pasm's fmath_Sin as SlerpA inlines it: the scaled angle is rounded to a float before
		// fistp, and the table interpolation stays at double precision.
		static double _SinXD( double fAngle ) {
			if( fAngle < -628.3185424804688 || fAngle > 628.3185424804688 ) {
				int nTurns = (int)(fAngle * 0.15915493667125702);
				fAngle -= nTurns * 6.2831854820251465;
			}
			int nAngle = _FloatToS32( (float)(fAngle * 2670176.75) );
			int i = nAngle & 255;
			int a1 = nAngle >> 8, a2 = a1 + 1;
			int i1 = a1 & 16383, i2 = a2 & 16383;
			double v1 = _SinTable[(a1 & 16384) != 0 ? 16384 - i1 : i1];
			double v2 = _SinTable[(a2 & 16384) != 0 ? 16384 - i2 : i2];
			if( (a1 & 32768) != 0 ) { v1 = -v1; }
			if( (a2 & 32768) != 0 ) { v2 = -v2; }
			return v1 * _Interp1[i] + v2 * _Interp2[i];
		}

		//------------------------------------------------------------------------------
		// CFQuat (non-aligned; the camera compiler): BuildQuat( const CFMtx33 & ),
		// ReceiveSlerpOf( f32, ... )
		//------------------------------------------------------------------------------
		public static float[] BuildQuat( float[] m, int nAt ) {
			float m00 = m[nAt], m01 = m[nAt + 1], m02 = m[nAt + 2];
			float m10 = m[nAt + 3], m11 = m[nAt + 4], m12 = m[nAt + 5];
			float m20 = m[nAt + 6], m21 = m[nAt + 7], m22 = m[nAt + 8];
			float[] q = new float[4];
			float fT = (float)((double)m00 + m11 + m22), fR;
			double fS;
			if( fT >= 0.0f ) {
				fR = Sqrt( (float)((double)fT + 1.0) );
				q[3] = (float)(0.5 * fR);
				fS = 0.5 / fR;		// kept at double precision in an x87 register (MSVC), not rounded to a float
				q[0] = (float)(((double)m12 - m21) * fS);
				q[1] = (float)(((double)m20 - m02) * fS);
				q[2] = (float)(((double)m01 - m10) * fS);
			} else {
				int i = 0;
				if( m11 > m00 ) { i = 1; }
				if( m22 > (i == 0 ? m00 : m11) ) { i = 2; }
				switch( i ) {
				case 0:
					// (this case alone has m11 + m22 rounded to a float first: pasm stores every one of 13,860 test frames so, 323 of
					// them otherwise; the other two cases and the trace keep the whole sum in the register.  12/17)
					fR = Sqrt( (float)((double)m00 - (float)((double)m11 + m22) + 1.0) );
					q[0] = (float)(0.5 * fR);
					fS = 0.5 / fR;		// kept at double precision in an x87 register (MSVC), not rounded to a float
					q[1] = (float)(((double)m10 + m01) * fS);
					q[2] = (float)(((double)m02 + m20) * fS);
					q[3] = (float)(((double)m12 - m21) * fS);
					break;
				case 1:
					fR = Sqrt( (float)((double)m11 - ((double)m22 + m00) + 1.0) );
					q[1] = (float)(0.5 * fR);
					fS = 0.5 / fR;		// kept at double precision in an x87 register (MSVC), not rounded to a float
					q[2] = (float)(((double)m21 + m12) * fS);
					q[0] = (float)(((double)m10 + m01) * fS);
					q[3] = (float)(((double)m20 - m02) * fS);
					break;
				default:
					fR = Sqrt( (float)((double)m22 - ((double)m00 + m11) + 1.0) );
					q[2] = (float)(0.5 * fR);
					fS = 0.5 / fR;		// kept at double precision in an x87 register (MSVC), not rounded to a float
					q[0] = (float)(((double)m02 + m20) * fS);
					q[1] = (float)(((double)m21 + m12) * fS);
					q[3] = (float)(((double)m01 - m10) * fS);
					break;
				}
			}
			return q;
		}

		// fmath_Sin with the angle as the x87 register holds it (double, not rounded to a float), and its result left there...
		public static double SinD( double fAngle ) {
			int nAngle = _FloatToS32( (float)(fAngle * _SIN_SCALE) );		// (fmath_FloatToS32 takes a float in memory: fld fVal)
			int i = nAngle & 255;
			int a1 = nAngle >> 8, a2 = a1 + 1;
			int i1 = a1 & 16383, i2 = a2 & 16383;
			float v1 = _SinTable[(a1 & 16384) != 0 ? 16384 - i1 : i1];
			float v2 = _SinTable[(a2 & 16384) != 0 ? 16384 - i2 : i2];
			if( (a1 & 32768) != 0 ) { v1 = -v1; }
			if( (a2 & 32768) != 0 ) { v2 = -v2; }
			return (double)v1 * _Interp1[i] + (double)v2 * _Interp2[i];
		}

		// fmath_Atan as the x87 register holds its result (inlined: the interpolation, sign and
		// octant offset at double precision, not rounded to a float)...
		static double AtanD( float fY, float fX ) {
			int nOctant = 0;
			if( fX < 0.0f ) { nOctant = 2; fX = -fX; }
			if( fY < 0.0f ) { nOctant += 4; fY = -fY; }
			if( fY > fX ) { float f = fX; fX = fY; fY = f; nOctant++; }
			if( fX == 0.0f ) {
				return nOctant > 3 ? 90.0f : 0.0f;
			}
			float fIndex = Div( fY, fX ) * 128.0f;
			double fTable;
			int i = (int)fIndex;
			if( fIndex <= 0.0f ) {
				fTable = _AtanTable[0];
			} else if( i >= 128 ) {
				fTable = _AtanTable[128];
			} else {
				double f = (double)fIndex - i;
				fTable = (double)_AtanTable[i] * (1.0 - f) + (double)_AtanTable[i + 1] * f;
			}
			return fTable * _AtanCoef[nOctant] + _AtanOffset[nOctant];
		}

		// CFQuat::ReceiveSlerpOf() as pasm.exe's x87 code runs it: the angle (fmath_Atan,
		// inlined), the scaled angle, the angles fmath_Sin (inlined) is given and 1/sin stay at
		// double precision in registers.  Checked on the user's pasm builds: rounding the scaled
		// angle missed 1 of 20 cameras (11/04 sources), rounding the angle 1 of 20 (the steered
		// ones); 1/sin either way, and the sine's own result either way, gave the same.  The
		// cosine and the scales are rounded to floats...
		// 12/17: settled on 168 test cameras compiled by pasm on an Intel PC (864,000 frames of random smooth turning: the
		// version above matched 118 of 144, this one 144 once BuildQuat()'s case 0 was right): the scaled angle and 1/sin
		// are rounded to floats (variables stored and read again), the angle is not; the sine's result is not; the first
		// scale is rounded to a float, the second stays in the register...
		public static float[] Slerp( float fUnit, float[] q0, float[] q1 ) {
			float fCos = (float)Dot( q0, q1 );
			float fScale0;
			double fScale1;
			if( (float)(1.0 - fCos) > 0.0001f ) {
				if( fCos < -1.0f ) { fCos = -1.0f; }
				float fSin = Sqrt( (float)(1.0 - (double)fCos * fCos) );
				float fOOSin = (float)(1.0 / fSin);
				double fRadians = AtanD( fSin, Math.Abs( fCos ) );
				float fScaled = (float)(fRadians * fUnit);
				fScale0 = (float)(SinD( fRadians - fScaled ) * fOOSin);
				fScale1 = SinD( fScaled ) * fOOSin;
			} else {
				fScale0 = (float)(1.0 - fUnit);
				fScale1 = fUnit;
			}
			float[] q = new float[4];
			for( int j = 0; j < 4; j++ ) {
				q[j] = fCos < 0.0f ? (float)((double)fScale0 * q0[j] - fScale1 * q1[j]) : (float)((double)fScale0 * q0[j] + fScale1 * q1[j]);
			}
			return q;
		}
	}
}
