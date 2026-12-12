//////////////////////////////////////////////////////////////////////////////////////
// BumpHeight.cs - a bump map's height map worked back out of its compiled normal map.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm compiles a texture_usage=bump TGA by reading its alpha as a height map and turning
// it into a normal map (Lib\nv_norm_lib NormalMapGen.cpp ConvertAlphaToNormalMap_3x3, called
// from CompileDlg.cpp), then compressing that as DXT1.  The height is not in the master.
// What is: at every texel the normal n = (-du, -dv, 1) / |..|, stored (n + 1) x 127.5, with
//
//   du = scale x 1/6 x sum over the three rows of ( h[x + 1] - h[x - 1] )
//   dv = scale x 1/6 x sum over the three columns of ( h[y + 1] - h[y - 1] )
//
// h the alpha as 0 to 1, rows counted from the top, edges wrapping (bump_wrap's default),
// scale the .aid's bump_scale or 600 / width.  (Checked against the art's own height maps,
// which compile to retail's normal maps bit for bit: this reading is 5 to 10 levels from the
// decoded DXT1 on average, every other choice of sign or order 16 or more.)
//
// So du and dv are known, less DXT1's damage, and the height is the surface whose two
// filtered slopes fit them best.  Both filters are convolutions, so on a wrapping image the
// least-squares answer is one division per frequency: H = (Ku* Du + Kv* Dv) / (|Ku|^2 +
// |Kv|^2), with Ku = i/3 sin(wx) (1 + 2 cos(wy)) and Kv the same the other way.  The
// frequencies neither filter sees (the mean, and the one-texel checkerboards) stay zero.
// The result is stretched over the whole 0 to 255 of the alpha, and the stretch is the
// bump_scale that makes pasm's own conversion give the slopes back.
//
// That first fit takes the master's texels for pasm's normals, but they are its normals after
// DXT1, which moves each texel onto its block's line of four colours (2-3 times as far across
// that line as along it) and has the mips box-filtered from the full-size normals.  Fitted
// as they are, the fine grain (2-4 texels) came out 0.77 of the art's and the large shapes
// 1.6-2.4 times: blurred and warped.  So FromMaster runs the fit's answer through the same
// pipeline (8 bits, pasm's normals, its mips, a DXT1 encoder weighted as NVIDIA's is: the
// art's own normals through it land 1.6-4.1 levels from retail's texels, against 4.3-17.8
// unencoded), and moves the target normals by what that still misses, a step of 0.3 at a
// time for 20 rounds, keeping the round that comes closest.  Over retail's 19 that is 5.2 to
// 3.0 levels from the master, and pasm's own compile of them 5.18 to 3.10 from retail's
// (12/11, every one closer); against the art's height maps correlation 0.892 to 0.911.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/18/26 3DS port    Created.
// 12/11/26 3DS port    FromMaster: the first fit corrected by feedback through a model of pasm's pipeline (8-bit
//                      heights, its normals, its box-filtered mips, DXT1 with NVIDIA's luminance weights) until that
//                      gives the master's texels; IsNormalMap, for colour textures in a bump slot.
// 12/11/26 unpasm      One source for unpasm and lmtools: UNPASM_BUMPSMOOTH / BUMPROUNDS / BUMPFEEDBACK read by lmtools only
//                      (LMTOOLS); unpasm's are constants.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;

namespace Unpasm {

	static class BumpHeight {
#if LMTOOLS
		// How much the fit prefers a smooth surface (UNPASM_BUMPSMOOTH to try others; 0 = the plain least squares)...
		public static double Smooth = _Env( "UNPASM_BUMPSMOOTH", 0.003 );
		// How many rounds of correction in the normals follow the first fit (UNPASM_BUMPROUNDS)...
#else
		// How much the fit prefers a smooth surface (0 = the plain least squares)...
		public const double Smooth = 0.003;
		// How many rounds of correction in the normals follow the first fit...
#endif
		// (none by default: six of them bring the normals from 6.65 to 6.27 levels off, but by fitting DXT1's noise, and the
		// height drifts from the art's, correlation 0.892 to 0.878 over retail's 19)
#if LMTOOLS
		public static int Rounds = (int)_Env( "UNPASM_BUMPROUNDS", 0 );
		// How many rounds of feedback through pasm's pipeline FromMaster runs (UNPASM_BUMPFEEDBACK; 0 = the first fit
		// alone, as before 12/11), and the step each takes...
		public static int Feedback = (int)_Env( "UNPASM_BUMPFEEDBACK", 20 );
#else
		public const int Rounds = 0;
		// How many rounds of feedback through pasm's pipeline FromMaster runs, and the step each takes...
		public const int Feedback = 20;
#endif
		const double FEEDBACK_STEP = 0.3;
		const int FEEDBACK_LEVELS = 6;
#if LMTOOLS
		static double _Env( string sName, double fDefault ) {
			string s = Environment.GetEnvironmentVariable( sName );
			double f;
			return s != null && double.TryParse( s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f ) ? f : fDefault;
		}
#endif

		// The height map of a compiled normal map (ARGB, top row first): alpha = height, colour the same grey (pasm reads
		// the colour instead when the alpha is all one value).  fScale: the bump_scale to compile it with (0: none, pasm's
		// own 600 / width).  fFit: how far
		// the normal map pasm's conversion makes of it is from the one given, mean levels a channel (before DXT1)...
		public static uint[] FromNormals( uint[] anNormals, int nW, int nH, out double fScale, out double fFit ) {
			int nN = nW * nH;
			double[] afDu = new double[nN], afDv = new double[nN];
			for( int i = 0; i < nN; i++ ) {
				uint c = anNormals[i];
				// (a byte holds the truncated (n + 1) x 127.5: take the middle of what it stands for)
				double nx = (((c >> 16) & 0xff) + 0.5) / 127.5 - 1, ny = (((c >> 8) & 0xff) + 0.5) / 127.5 - 1, nz = ((c & 0xff) + 0.5) / 127.5 - 1;
				if( nz < 0.05 ) {
					nz = 0.05;
				}
				afDu[i] = -nx / nz;
				afDv[i] = -ny / nz;
			}

			// The surface whose filtered slopes fit those best...
			double[] afHr = _Solve( afDu, afDv, nW, nH );

			// Then a few corrections in the normals themselves, which is what gets compared in the end.  Where a normal
			// lies nearly flat its slope is a guess (a small error in its byte is a large one in the slope), so each round
			// takes the normals this surface would give, turns what is still off into a damped change of slope texel by
			// texel, and fits a change of surface to those...
			for( int nRound = 0; nRound < Rounds; nRound++ ) {
				double[] afSu = new double[nN], afSv = new double[nN];
				for( int y = 0; y < nH; y++ ) {
					for( int x = 0; x < nW; x++ ) {
						double su = 0, sv = 0;
						for( int k = -1; k <= 1; k++ ) {
							int yk = (y + k + nH) % nH, xk = (x + k + nW) % nW;
							su += afHr[yk * nW + (x + 1) % nW] - afHr[yk * nW + (x - 1 + nW) % nW];
							sv += afHr[((y + 1) % nH) * nW + xk] - afHr[((y - 1 + nH) % nH) * nW + xk];
						}
						su /= 6; sv /= 6;
						double m = Math.Sqrt( su * su + sv * sv + 1 ), m3 = m * m * m;
						uint c = anNormals[y * nW + x];
						double rx = (((c >> 16) & 0xff) + 0.5) / 127.5 - 1 + su / m, ry = (((c >> 8) & 0xff) + 0.5) / 127.5 - 1 + sv / m, rz = ((c & 0xff) + 0.5) / 127.5 - 1 - 1 / m;
						// (how the normal moves with each slope, and the damped least squares step for this texel)
						double ux = -1 / m + su * su / m3, uy = su * sv / m3, uz = -su / m3;
						double vx = su * sv / m3, vy = -1 / m + sv * sv / m3, vz = -sv / m3;
						double a = ux * ux + uy * uy + uz * uz + 0.05, b = ux * vx + uy * vy + uz * vz, d = vx * vx + vy * vy + vz * vz + 0.05;
						double p = ux * rx + uy * ry + uz * rz, q = vx * rx + vy * ry + vz * rz, fDet = a * d - b * b;
						afSu[y * nW + x] = (d * p - b * q) / fDet;
						afSv[y * nW + x] = (a * q - b * p) / fDet;
					}
				}
				double[] afStep = _Solve( afSu, afSv, nW, nH );
				for( int i = 0; i < nN; i++ ) {
					afHr[i] += afStep[i];
				}
			}

			double fMin = double.MaxValue, fMax = double.MinValue;
			for( int i = 0; i < nN; i++ ) {
				if( afHr[i] < fMin ) fMin = afHr[i];
				if( afHr[i] > fMax ) fMax = afHr[i];
			}
			double fRange = fMax - fMin;
			uint[] anOut = new uint[nN];
			if( fRange < 1e-6 ) {
				// (a flat normal map: any constant height)
				fScale = 600.0 / Math.Max( 1, nW );
				for( int i = 0; i < nN; i++ ) {
					anOut[i] = 0x80808080;
				}
			} else {
				// The scale pasm will use: it clamps an .aid's bump_scale to 0-10 (AidFile.cpp), and with none it takes
				// 600 / width.  The whole alpha range under a scale of our own when 10 is enough; else pasm's own scale
				// with the heights over part of the range (a narrow texture: 600 / 8 = 75); else the larger of the two
				// with the heights squeezed to fit, the slopes then too gentle by that much...
				double fOwn = 600.0 / Math.Max( 1, nW ), fSpan;
				if( fRange <= 10 ) {
					fScale = Math.Max( fRange, 0.01 );
					fSpan = fScale;
				} else if( fRange <= fOwn ) {
					fScale = 0;
					fSpan = fOwn;
				} else {
					fScale = fOwn > 10 ? 0 : 10;
					fSpan = fRange;
				}
				for( int i = 0; i < nN; i++ ) {
					uint h = (uint)Math.Max( 0, Math.Min( 255, (int)Math.Round( (afHr[i] - fMin) / fSpan * 255 ) ) );
					anOut[i] = h << 24 | h << 16 | h << 8 | h;
				}
			}

			// How close pasm's conversion of this height comes to the normal map we were given...
			uint[] anBack = ToNormals( anOut, nW, nH, fScale > 0 ? fScale : 600.0 / Math.Max( 1, nW ) );
			double fSum = 0;
			for( int i = 0; i < nN; i++ ) {
				for( int s = 0; s < 24; s += 8 ) {
					fSum += Math.Abs( (int)((anBack[i] >> s) & 0xff) - (int)((anNormals[i] >> s) & 0xff) );
				}
			}
			fFit = fSum / (nN * 3.0);
			return anOut;
		}

		// Whether a texture in a material's bump slot is a normal map pasm made: a quarter or more of its texels of unit
		// length (within 0.1) and facing out.  Retail's 19 are 58-100%; the four colour textures materials have in the slot
		// (tewj_met07, tewj_tile02, tewt_tile02, tewz_scrws, DXT3, no texture_usage=bump in the art) 0-2%...
		public static bool IsNormalMap( XbTex Tex ) {
			int nUnit = 0;
			foreach( uint c in Tex.ARGB ) {
				double nx = (((c >> 16) & 0xff) + 0.5) / 127.5 - 1, ny = (((c >> 8) & 0xff) + 0.5) / 127.5 - 1, nz = ((c & 0xff) + 0.5) / 127.5 - 1;
				double fLen = Math.Sqrt( nx * nx + ny * ny + nz * nz );
				if( Math.Abs( fLen - 1 ) < 0.1 && nz > 0 ) {
					nUnit++;
				}
			}
			return Tex.ARGB.Length > 0 && nUnit * 4 >= Tex.ARGB.Length;
		}

		// The height map of a compiled bump map, from the master's entry: the first fit (as FromNormals), then rounds of
		// feedback through pasm's pipeline, keeping the round whose compile comes closest to the master's texels.  fScale
		// as FromNormals'; fFit: how far that modelled compile is from the master's top level, mean levels a channel...
		public static uint[] FromMaster( byte[] aData, XbTex Tex, out double fScale, out double fFit ) {
			int nW = Tex.Width, nH = Tex.Height, nN = nW * nH;
			if( Feedback <= 0 || nW % 4 != 0 || nH % 4 != 0 ) {
				return FromNormals( Tex.ARGB, nW, nH, out fScale, out fFit );
			}
			// The master's levels, each half the last, while whole DXT1 blocks (at most six)...
			List<uint[]> Levels = new List<uint[]> { Tex.ARGB };
			for( int L = 1; L < Math.Min( Tex.LodCount, FEEDBACK_LEVELS ); L++ ) {
				int lw, lh;
				uint[] an = XbTex.DecodeLevel( aData, Tex, L, out lw, out lh );
				if( an == null || lw << L != nW || lh << L != nH || lw % 4 != 0 || lh % 4 != 0 ) {
					break;
				}
				Levels.Add( an );
			}
			uint[] D = Tex.ARGB;
			int nLv = Levels.Count;
			double[] afH = _SolveNormals( D, nW, nH ), afTgt = new double[nN * 3];
			for( int i = 0; i < nN; i++ ) {
				for( int c = 0; c < 3; c++ ) {
					afTgt[i * 3 + c] = (D[i] >> (16 - 8 * c)) & 255;
				}
			}
			uint[] anBest = null;
			double fBest = double.MaxValue, fBestScale = 0;
			for( int k = 0; k <= Feedback; k++ ) {
				// This surface as pasm would compile it...
				double fSc;
				uint[] an8 = _ToBytes( afH, nW, out fSc );
				uint[] anN8 = ToNormals( an8, nW, nH, fSc );
				uint[] anE = Dxt1Enc.RoundTrip( anN8, nW, nH );
				double fSim = 0;
				for( int i = 0; i < nN; i++ ) {
					for( int s = 0; s < 24; s += 8 ) {
						fSim += Math.Abs( (int)((anE[i] >> s) & 255) - (int)((D[i] >> s) & 255) );
					}
				}
				fSim /= nN * 3;
				if( fSim < fBest ) {
					fBest = fSim;
					anBest = an8;
					fBestScale = fSc;
				}
				if( k == Feedback ) {
					break;
				}
				// ...and what it still misses: at full size, and at each lower level what that level misses beyond the full
				// size's, spread over its block (pasm's mips: the full-size normals box-averaged, truncated)...
				double[] afCorr = new double[nN * 3];
				for( int i = 0; i < nN; i++ ) {
					for( int c = 0; c < 3; c++ ) {
						int s = 16 - 8 * c;
						afCorr[i * 3 + c] = (int)((D[i] >> s) & 255) - (int)((anE[i] >> s) & 255);
					}
				}
				for( int L = 1; L < nLv; L++ ) {
					int d = 1 << L, lw = nW / d, lh = nH / d;
					uint[] anAvg = new uint[lw * lh];
					for( int y = 0; y < lh; y++ ) {
						for( int x = 0; x < lw; x++ ) {
							uint cc = 0xff000000;
							for( int s = 0; s < 24; s += 8 ) {
								double a = 0;
								for( int yy = 0; yy < d; yy++ ) {
									for( int xx = 0; xx < d; xx++ ) {
										a += (anN8[(y * d + yy) * nW + x * d + xx] >> s) & 255;
									}
								}
								cc |= (uint)(int)(a / (d * d)) << s;
							}
							anAvg[y * lw + x] = cc;
						}
					}
					uint[] anEL = Dxt1Enc.RoundTrip( anAvg, lw, lh );
					for( int y = 0; y < lh; y++ ) {
						for( int x = 0; x < lw; x++ ) {
							for( int c = 0; c < 3; c++ ) {
								int s = 16 - 8 * c;
								double rL = (int)((Levels[L][y * lw + x] >> s) & 255) - (int)((anEL[y * lw + x] >> s) & 255);
								double r0 = 0;
								for( int yy = 0; yy < d; yy++ ) {
									for( int xx = 0; xx < d; xx++ ) {
										r0 += afCorr[((y * d + yy) * nW + x * d + xx) * 3 + c];
									}
								}
								double fAdd = (rL - r0 / (d * d)) / (nLv - 1);
								for( int yy = 0; yy < d; yy++ ) {
									for( int xx = 0; xx < d; xx++ ) {
										afCorr[((y * d + yy) * nW + x * d + xx) * 3 + c] += fAdd;
									}
								}
							}
						}
					}
				}
				// (the target normals move a step by that, and the surface is fitted to them again)
				uint[] anC = new uint[nN];
				for( int i = 0; i < nN; i++ ) {
					uint cc = 0xff000000;
					for( int c = 0; c < 3; c++ ) {
						int s = 16 - 8 * c;
						afTgt[i * 3 + c] += FEEDBACK_STEP * afCorr[i * 3 + c];
						cc |= (uint)Math.Max( 0, Math.Min( 255, (int)Math.Round( afTgt[i * 3 + c] ) ) ) << s;
					}
					anC[i] = cc;
				}
				afH = _SolveNormals( anC, nW, nH );
			}
			// (pasm clamps an .aid's bump_scale to 0-10: above that it is pasm's own 600 / width, written as none)
			fScale = fBestScale > 10 ? 0 : fBestScale;
			fFit = fBest;
			return anBest;
		}

		// The surface whose filtered slopes fit a normal map's, each slope no steeper than 8-bit heights can make at the
		// largest scale pasm takes (a texel's step half of it: a nearly flat normal's slope is mostly DXT1's noise)...
		static double[] _SolveNormals( uint[] anNormals, int nW, int nH ) {
			int nN = nW * nH;
			double fMaxS = Math.Max( 10.0, 600.0 / nW ) / 2;
			double[] afDu = new double[nN], afDv = new double[nN];
			for( int i = 0; i < nN; i++ ) {
				uint c = anNormals[i];
				double nx = (((c >> 16) & 0xff) + 0.5) / 127.5 - 1, ny = (((c >> 8) & 0xff) + 0.5) / 127.5 - 1, nz = ((c & 0xff) + 0.5) / 127.5 - 1;
				if( nz < 0.05 ) {
					nz = 0.05;
				}
				afDu[i] = Math.Max( -fMaxS, Math.Min( fMaxS, -nx / nz ) );
				afDv[i] = Math.Max( -fMaxS, Math.Min( fMaxS, -ny / nz ) );
			}
			return _Solve( afDu, afDv, nW, nH );
		}

		// A surface to 8-bit heights and the scale that compiles them back to its slopes: the whole 0-255 under a scale of
		// our own when 10 is enough; pasm's own 600 / width with the heights over part of the range when that is enough;
		// else the larger of the two, and the window of heights that holds the most texels, the rest clipped flat (as the
		// art's own plateaus at 0 and 255 are)...
		static uint[] _ToBytes( double[] afH, int nW, out double fScale ) {
			int nN = afH.Length;
			double fMin = double.MaxValue, fMax = double.MinValue;
			foreach( double f in afH ) {
				if( f < fMin ) fMin = f;
				if( f > fMax ) fMax = f;
			}
			double fRange = fMax - fMin, fOwn = 600.0 / nW, fSpan;
			if( fRange <= 10 ) {
				fScale = Math.Max( fRange, 0.01 );
				fSpan = fScale;
			} else if( fRange <= fOwn ) {
				fScale = fOwn;
				fSpan = fOwn;
			} else {
				fScale = fOwn > 10 ? fOwn : 10;
				fSpan = fScale;
				double[] afSorted = (double[])afH.Clone();
				Array.Sort( afSorted );
				int nBest = -1, j = 0;
				for( int i = 0; i < nN; i++ ) {
					while( j < nN && afSorted[j] <= afSorted[i] + fSpan ) {
						j++;
					}
					if( j - i > nBest ) {
						nBest = j - i;
						fMin = afSorted[i];
					}
				}
			}
			uint[] anOut = new uint[nN];
			for( int i = 0; i < nN; i++ ) {
				uint v = (uint)Math.Max( 0, Math.Min( 255, (int)Math.Round( (afH[i] - fMin) / fSpan * 255 ) ) );
				anOut[i] = v << 24 | v << 16 | v << 8 | v;
			}
			return anOut;
		}

		// The surface (zero mean) whose two filtered slopes fit the given ones best: both to frequencies, one division
		// each, and back.  The slope arrays are used up...
		static double[] _Solve( double[] afDu, double[] afDv, int nW, int nH ) {
			int nN = nW * nH;
			double[] afUr = afDu, afUi = new double[nN], afVr = afDv, afVi = new double[nN];
			_Dft2( afUr, afUi, nW, nH, false );
			_Dft2( afVr, afVi, nW, nH, false );
			double[] afHr = new double[nN], afHi = new double[nN];
			for( int y = 0; y < nH; y++ ) {
				double wy = 2 * Math.PI * y / nH;
				for( int x = 0; x < nW; x++ ) {
					double wx = 2 * Math.PI * x / nW;
					// (Ku = i a, Kv = i b: both purely imaginary)
					double a = Math.Sin( wx ) * (1 + 2 * Math.Cos( wy )) / 3, b = Math.Sin( wy ) * (1 + 2 * Math.Cos( wx )) / 3;
					// (and a little weight on the surface being smooth, |Laplacian|^2: next to nothing where the filters see
					// well, all of it at the finest patterns, which they barely see and DXT1's noise fills)
					double fLap = 4 * (Math.Pow( Math.Sin( wx / 2 ), 2 ) + Math.Pow( Math.Sin( wy / 2 ), 2 ));
					double fDen = a * a + b * b + Smooth * fLap * fLap;
					if( a * a + b * b < 1e-9 ) {
						continue;
					}
					int i = y * nW + x;
					// conj( i a ) x D = -i a x (Dr + i Di) = a Di - i a Dr
					afHr[i] = (a * afUi[i] + b * afVi[i]) / fDen;
					afHi[i] = -(a * afUr[i] + b * afVr[i]) / fDen;
				}
			}
			_Dft2( afHr, afHi, nW, nH, true );
			return afHr;
		}

		// pasm's conversion (the 3x3 kernel, wrapping): the normal map of a height map held in the alpha...
		public static uint[] ToNormals( uint[] anHeight, int nW, int nH, double fScale ) {
			uint[] anOut = new uint[nW * nH];
			for( int y = 0; y < nH; y++ ) {
				for( int x = 0; x < nW; x++ ) {
					double du = 0, dv = 0;
					for( int k = -1; k <= 1; k++ ) {
						int yk = (y + k + nH) % nH, xk = (x + k + nW) % nW;
						du += (anHeight[yk * nW + (x + 1) % nW] >> 24) - (double)(anHeight[yk * nW + (x - 1 + nW) % nW] >> 24);
						dv += (anHeight[((y + 1) % nH) * nW + xk] >> 24) - (double)(anHeight[((y - 1 + nH) % nH) * nW + xk] >> 24);
					}
					du *= fScale / 6 / 255; dv *= fScale / 6 / 255;
					double fMag = Math.Sqrt( du * du + dv * dv + 1 );
					uint r = (uint)((-du / fMag + 1) * 127.5), g = (uint)((-dv / fMag + 1) * 127.5), b = (uint)((1 / fMag + 1) * 127.5);
					anOut[y * nW + x] = 0xff000000 | r << 16 | g << 8 | b;
				}
			}
			return anOut;
		}

		// A plain two-dimensional discrete Fourier transform, rows then columns (any size; these textures are small).
		// Forward: sum f e^(-i w x); inverse: the same with +i, divided by the count...
		static void _Dft2( double[] afRe, double[] afIm, int nW, int nH, bool bInverse ) {
			_Lines( afRe, afIm, nW, nH, 1, nW, bInverse );
			_Lines( afRe, afIm, nH, nW, nW, 1, bInverse );
		}

		// (nCount lines of nLen values each: a line's values nStep apart, lines nLineStep apart)
		static void _Lines( double[] afRe, double[] afIm, int nLen, int nCount, int nStep, int nLineStep, bool bInverse ) {
			double[] afCos = new double[nLen], afSin = new double[nLen], afR = new double[nLen], afI = new double[nLen];
			for( int k = 0; k < nLen; k++ ) {
				double w = 2 * Math.PI * k / nLen;
				afCos[k] = Math.Cos( w );
				afSin[k] = bInverse ? Math.Sin( w ) : -Math.Sin( w );
			}
			for( int l = 0; l < nCount; l++ ) {
				int nBase = l * nLineStep;
				for( int k = 0; k < nLen; k++ ) {
					double r = 0, i = 0;
					int t = 0;
					for( int n = 0; n < nLen; n++ ) {
						double fr = afRe[nBase + n * nStep], fi = afIm[nBase + n * nStep];
						r += fr * afCos[t] - fi * afSin[t];
						i += fr * afSin[t] + fi * afCos[t];
						t += k;
						if( t >= nLen ) {
							t -= nLen;
						}
					}
					afR[k] = r; afI[k] = i;
				}
				double fDiv = bInverse ? 1.0 / nLen : 1.0;
				for( int k = 0; k < nLen; k++ ) {
					afRe[nBase + k * nStep] = afR[k] * fDiv;
					afIm[nBase + k * nStep] = afI[k] * fDiv;
				}
			}
		}
	}
}
