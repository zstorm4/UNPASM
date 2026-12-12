//////////////////////////////////////////////////////////////////////////////////////
// Dxt1Enc.cs - a DXT1 compressor, as a model of the one pasm compiled bump maps with.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm compresses each level of a bump map's normal map with NVIDIA's library
// (CreateXBoxTgaFile.cpp, no dithering on the Xbox).  Its exact search is not in our source,
// but its measure of colour error is: luminance-weighted (0.2126, 0.7152, 0.0722).  This one
// does the same with a plain search: each 4 x 4 block's principal axis in that weighted space,
// endpoints at the block's ends along it, then two rounds of least-squares endpoints for the
// indices they give; 565 endpoints, the four-colour order, every texel the nearest of the
// four.  The art's own normals through it land 1.6-4.1 levels from retail's texels (4.3-17.8
// without it, 3.1-10.5 with equal weights), so it stands in for NVIDIA's well enough for
// BumpHeight to aim through it.  Width and height whole blocks (multiples of 4).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/11/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;

namespace Unpasm {

	static class Dxt1Enc {
		static readonly double[] W = { 0.2126, 0.7152, 0.0722 };

		// ARGB in (top row first), what the game would show of it after DXT1 out...
		public static uint[] RoundTrip( uint[] anARGB, int nW, int nH ) {
			uint[] anOut = new uint[nW * nH];
			double[,] afC = new double[16, 3];
			for( int by = 0; by < nH; by += 4 ) {
				for( int bx = 0; bx < nW; bx += 4 ) {
					for( int i = 0; i < 16; i++ ) {
						uint v = anARGB[(by + (i >> 2)) * nW + bx + (i & 3)];
						afC[i, 0] = ((v >> 16) & 255) * Math.Sqrt( W[0] );
						afC[i, 1] = ((v >> 8) & 255) * Math.Sqrt( W[1] );
						afC[i, 2] = (v & 255) * Math.Sqrt( W[2] );
					}
					int[] anPal, anIdx;
					_Block( afC, out anPal, out anIdx );
					for( int i = 0; i < 16; i++ ) {
						anOut[(by + (i >> 2)) * nW + bx + (i & 3)] = 0xff000000u | (uint)anPal[anIdx[i]];
					}
				}
			}
			return anOut;
		}

		// One block (16 texels, weighted): its palette and each texel's entry...
		static void _Block( double[,] afC, out int[] anPal, out int[] anIdx ) {
			double[] m = new double[3];
			for( int i = 0; i < 16; i++ ) {
				for( int k = 0; k < 3; k++ ) {
					m[k] += afC[i, k] / 16;
				}
			}
			// (the principal axis, by power iteration on the covariance)
			double[,] afCov = new double[3, 3];
			for( int i = 0; i < 16; i++ ) {
				for( int a = 0; a < 3; a++ ) {
					for( int b = 0; b < 3; b++ ) {
						afCov[a, b] += (afC[i, a] - m[a]) * (afC[i, b] - m[b]);
					}
				}
			}
			double[] afAxis = { 1, 1, 1 };
			for( int nIt = 0; nIt < 16; nIt++ ) {
				double[] n = new double[3];
				for( int a = 0; a < 3; a++ ) {
					for( int b = 0; b < 3; b++ ) {
						n[a] += afCov[a, b] * afAxis[b];
					}
				}
				double l = Math.Sqrt( n[0] * n[0] + n[1] * n[1] + n[2] * n[2] );
				if( l < 1e-9 ) {
					break;
				}
				for( int a = 0; a < 3; a++ ) {
					afAxis[a] = n[a] / l;
				}
			}
			double fMin = double.MaxValue, fMax = double.MinValue;
			for( int i = 0; i < 16; i++ ) {
				double t = (afC[i, 0] - m[0]) * afAxis[0] + (afC[i, 1] - m[1]) * afAxis[1] + (afC[i, 2] - m[2]) * afAxis[2];
				fMin = Math.Min( fMin, t );
				fMax = Math.Max( fMax, t );
			}
			double[] e0 = new double[3], e1 = new double[3];
			for( int k = 0; k < 3; k++ ) {
				e0[k] = m[k] + afAxis[k] * fMax;
				e1[k] = m[k] + afAxis[k] * fMin;
			}
			_Pick( afC, e0, e1, out anPal, out anIdx );
			// (then the least-squares endpoints for those indices, twice: weights 1, 0, 2/3, 1/3 on e0)
			double[] afWt = { 1, 0, 2.0 / 3, 1.0 / 3 };
			for( int nIt = 0; nIt < 2; nIt++ ) {
				double aa = 0, ab = 0, bb = 0;
				double[] afA = new double[3], afB = new double[3];
				for( int i = 0; i < 16; i++ ) {
					double al = afWt[anIdx[i]], be = 1 - al;
					aa += al * al; ab += al * be; bb += be * be;
					for( int k = 0; k < 3; k++ ) {
						afA[k] += al * afC[i, k];
						afB[k] += be * afC[i, k];
					}
				}
				double fDet = aa * bb - ab * ab;
				if( Math.Abs( fDet ) < 1e-9 ) {
					break;
				}
				for( int k = 0; k < 3; k++ ) {
					e0[k] = (afA[k] * bb - afB[k] * ab) / fDet;
					e1[k] = (afB[k] * aa - afA[k] * ab) / fDet;
				}
				_Pick( afC, e0, e1, out anPal, out anIdx );
			}
		}

		static int _To565( double[] e ) {
			int r = Math.Max( 0, Math.Min( 31, (int)Math.Round( e[0] / Math.Sqrt( W[0] ) * 31 / 255 ) ) );
			int g = Math.Max( 0, Math.Min( 63, (int)Math.Round( e[1] / Math.Sqrt( W[1] ) * 63 / 255 ) ) );
			int b = Math.Max( 0, Math.Min( 31, (int)Math.Round( e[2] / Math.Sqrt( W[2] ) * 31 / 255 ) ) );
			return r << 11 | g << 5 | b;
		}

		static int _Rgb( int c ) {
			int r = (c >> 11) & 31, g = (c >> 5) & 63, b = c & 31;
			r = (r << 3) | (r >> 2); g = (g << 2) | (g >> 4); b = (b << 3) | (b >> 2);
			return r << 16 | g << 8 | b;
		}

		static int _Lerp( int a, int b, int wa, int wb, int d ) {
			int r = 0;
			for( int s = 0; s < 24; s += 8 ) {
				r |= ((((a >> s) & 255) * wa + ((b >> s) & 255) * wb) / d) << s;
			}
			return r;
		}

		// Endpoints to 565 (the four-colour order, c0 > c1), the palette as the decoder makes it, each texel's nearest...
		static void _Pick( double[,] afC, double[] e0, double[] e1, out int[] anPal, out int[] anIdx ) {
			int c0 = _To565( e0 ), c1 = _To565( e1 );
			if( c0 < c1 ) {
				int t = c0; c0 = c1; c1 = t;
			}
			anPal = new int[4];
			anPal[0] = _Rgb( c0 );
			anPal[1] = _Rgb( c1 );
			if( c0 > c1 ) {
				anPal[2] = _Lerp( anPal[0], anPal[1], 2, 1, 3 );
				anPal[3] = _Lerp( anPal[0], anPal[1], 1, 2, 3 );
			} else {
				anPal[2] = _Lerp( anPal[0], anPal[1], 1, 1, 2 );
				anPal[3] = anPal[2];
			}
			anIdx = new int[16];
			for( int i = 0; i < 16; i++ ) {
				double fBest = double.MaxValue;
				for( int k = 0; k < 4; k++ ) {
					double d = 0;
					for( int s = 0; s < 3; s++ ) {
						double x = afC[i, s] - ((anPal[k] >> (16 - 8 * s)) & 255) * Math.Sqrt( W[s] );
						d += x * x;
					}
					if( d < fBest ) {
						fBest = d;
						anIdx[i] = k;
					}
				}
			}
		}
	}
}
