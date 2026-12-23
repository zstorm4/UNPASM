//////////////////////////////////////////////////////////////////////////////////////
// PasmShape.cs - a world shape's source matrix and sizes from its compiled ones.
//
// Author: unpasm
//////////////////////////////////////////////////////////////////////////////////////
// What pasm did (App/pasm2/KongToWorldInitFile.cpp StoreNonMeshShapes, 600-790; pasm.exe
// 0042B5F8.., CFVec3::Mag 00422DD0, CFMtx33::UnitizeWithUniformScale 00429B90):
//   size *= row.Mag()                         Mag = rcpss( rsqrtss( float( x*x + y*y + z*z ) ) ), the sum on the x87
//   k = right.InvMag()                        rsqrtss( float( x*x + y*y + z*z ) )
//   right *= k, up *= k, front *= k           each product rounded to a float
// rsqrtss is a table with 11 bits of the input, so a unit right row comes out 4095/4096
// long.  Written back as it is, pasm unitizes that again (rows 0.99999994) and scales the
// sizes once more.  Solve() finds a source that pasm's own arithmetic turns into the
// compiled floats: the scale k of each table entry whose inputs can give the compiled
// right row's length (nearest a scale of 1 first), each compiled float over k and the
// floats beside it, the right row's sum checked to land in that entry, each size over
// its source row's Mag.  Compile() is the port of pasm's steps (Intel's tables,
// IntelSse.cs: the retail master was built with them).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/23/26 unpasm      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;

namespace Unpasm {

	static class PasmShape {
		// Which row scales which size: 0 right, 1 up, 2 front...
		public const int ROW_RIGHT = 0, ROW_UP = 1, ROW_FRONT = 2;

		static float _Sum( float x, float y, float z ) { return (float)((double)x * x + (double)y * y + (double)z * z); }
		static float _Mul( float a, float b ) { return (float)((double)a * b); }

		// pasm's steps on a source matrix (9 floats: right, up, front) and sizes (each with the row that scales it)...
		public static void Compile( float[] afMtx, float[] afSizes, int[] anRows, float[] afMtxOut, float[] afSizesOut ) {
			for( int i = 0; i < afSizes.Length; i++ ) {
				int r = anRows[i] * 3;
				afSizesOut[i] = _Mul( afSizes[i], IntelSse.Rcp( IntelSse.Rsqrt( _Sum( afMtx[r], afMtx[r + 1], afMtx[r + 2] ) ) ) );
			}
			float k = IntelSse.Rsqrt( _Sum( afMtx[0], afMtx[1], afMtx[2] ) );
			for( int i = 0; i < 9; i++ ) {
				afMtxOut[i] = _Mul( afMtx[i], k );
			}
		}

		// The floats f with f * k rounding to fWant, nearest fWant / k first (at most 5 looked at)...
		static List<float> _Pre( float fWant, float k ) {
			List<float> Found = new List<float>();
			if( fWant == 0 ) {
				Found.Add( fWant );			// (a signed zero stays as it is: k is positive)
				return Found;
			}
			float f0 = (float)((double)fWant / k);
			int n0 = FBits.Of( f0 );
			foreach( int d in new[] { 0, 1, -1, 2, -2 } ) {
				float f = FBits.To( n0 + d );
				if( FBits.Of( _Mul( f, k ) ) == FBits.Of( fWant ) ) {
					Found.Add( f );
				}
			}
			return Found;
		}

		// The table's scales that can give a right row of this compiled length, nearest a source scale of 1 first: for
		// each entry (1,024 mantissas at an even and an odd exponent: inputs from 0.5 up to 2; any other power of two
		// gives the same floats) the input the length asks for, kept where the table answers it with that entry...
		static List<float> _Scales( double fLen2 ) {
			List<KeyValuePair<double, float>> Found = new List<KeyValuePair<double, float>>();
			float fLast = 0;
			for( uint e = 0x7E; e <= 0x7F; e++ ) {
				for( uint m = 0; m < 0x400; m++ ) {
					float k = IntelSse.Rsqrt( FBits.To( (int)(e << 23 | m << 13) ) );
					if( k == fLast ) {
						continue;			// (the table falls with its input: the same scale again only from the entry before)
					}
					fLast = k;
					double fIn = fLen2 / ((double)k * k);
					if( FBits.Of( IntelSse.Rsqrt( (float)fIn ) ) == FBits.Of( k ) ) {
						Found.Add( new KeyValuePair<double, float>( Math.Abs( Math.Log( fIn ) ), k ) );
					}
				}
			}
			Found.Sort( ( a, b ) => a.Key != b.Key ? a.Key.CompareTo( b.Key ) : a.Value.CompareTo( b.Value ) );
			List<float> Scales = new List<float>();
			foreach( KeyValuePair<double, float> x in Found ) {
				Scales.Add( x.Value );
			}
			return Scales;
		}

		// A source matrix and sizes that Compile() turns into the compiled ones, bit for bit; false where none is found
		// (the outputs are then not set)...
		public static bool Solve( float[] afMtx, float[] afSizes, int[] anRows, float[] afMtxOut, float[] afSizesOut ) {
			double fLen2 = (double)afMtx[0] * afMtx[0] + (double)afMtx[1] * afMtx[1] + (double)afMtx[2] * afMtx[2];
			for( int i = 0; i < 9; i++ ) {
				if( float.IsNaN( afMtx[i] ) || float.IsInfinity( afMtx[i] ) ) return false;
			}
			if( !(fLen2 > 0.5 && fLen2 < 2.0) ) {
				return false;			// (not a unitized row: pasm did not make this matrix)
			}
			float[] afTry = new float[9], afGot = new float[9], afSizeGot = new float[afSizes.Length];
			foreach( float k in _Scales( fLen2 ) ) {
				List<float>[] aPre = new List<float>[9];
				bool bAll = true;
				for( int i = 0; i < 9 && bAll; i++ ) {
					aPre[i] = _Pre( afMtx[i], k );
					bAll = aPre[i].Count > 0;
				}
				if( !bAll ) {
					continue;
				}
				// (the right row's floats: every choice until its sum lands in k's entry; then the other rows' until each
				// size has a source)...
				foreach( float x in aPre[0] ) foreach( float y in aPre[1] ) foreach( float z in aPre[2] ) {
					if( FBits.Of( IntelSse.Rsqrt( _Sum( x, y, z ) ) ) != FBits.Of( k ) ) {
						continue;
					}
					afTry[0] = x; afTry[1] = y; afTry[2] = z;
					if( _Rows( afTry, aPre, afSizes, anRows, afSizesOut ) ) {
						Compile( afTry, afSizesOut, anRows, afGot, afSizeGot );
						bool bSame = true;
						for( int i = 0; i < 9 && bSame; i++ ) bSame = FBits.Of( afGot[i] ) == FBits.Of( afMtx[i] );
						for( int i = 0; i < afSizes.Length && bSame; i++ ) bSame = FBits.Of( afSizeGot[i] ) == FBits.Of( afSizes[i] );
						if( bSame ) {
							Array.Copy( afTry, afMtxOut, 9 );
							return true;
						}
					}
				}
			}
			return false;
		}

		// The up and front rows chosen so that every size has a source float (the right row is set)...
		static bool _Rows( float[] afTry, List<float>[] aPre, float[] afSizes, int[] anRows, float[] afSizesOut ) {
			for( int r = 1; r <= 2; r++ ) {
				bool bRow = false;
				foreach( float x in aPre[r * 3] ) {
					foreach( float y in aPre[r * 3 + 1] ) {
						foreach( float z in aPre[r * 3 + 2] ) {
							afTry[r * 3] = x; afTry[r * 3 + 1] = y; afTry[r * 3 + 2] = z;
							if( _Sizes( afTry, r, afSizes, anRows, afSizesOut ) ) { bRow = true; break; }
						}
						if( bRow ) break;
					}
					if( bRow ) break;
				}
				if( !bRow ) {
					return false;
				}
			}
			return _Sizes( afTry, ROW_RIGHT, afSizes, anRows, afSizesOut );
		}

		// The sizes one row scales, each over the row's Mag...
		static bool _Sizes( float[] afTry, int nRow, float[] afSizes, int[] anRows, float[] afSizesOut ) {
			float fMag = IntelSse.Rcp( IntelSse.Rsqrt( _Sum( afTry[nRow * 3], afTry[nRow * 3 + 1], afTry[nRow * 3 + 2] ) ) );
			for( int i = 0; i < afSizes.Length; i++ ) {
				if( anRows[i] != nRow ) {
					continue;
				}
				if( !(fMag > 0) || float.IsInfinity( fMag ) ) {
					return false;
				}
				List<float> Pre = _Pre( afSizes[i], fMag );
				if( Pre.Count == 0 ) {
					return false;
				}
				afSizesOut[i] = Pre[0];
			}
			return true;
		}
	}
}
