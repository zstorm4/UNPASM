//////////////////////////////////////////////////////////////////////////////////////
// GcTex.cs - a GameCube master's texture in the Xbox's layout, and its height maps.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// The GameCube's FTexInfo_t is 32 bytes (the Xbox's 128) with its fields at the same places, and
// its formats are its own.  Texels lie in 32-byte tiles, big-endian (App/pasm2/CreateGCTgaFile.cpp,
// Lib/Fang2/gc/fgctex):
//   0 R8G8B8A8, 1 R8G8B8X8   tiles of 4x4: 16 pairs of alpha and red, then 16 of green and blue
//   2 R4G4B4A3               4x4: a 3-bit alpha, then 4 bits each
//   3 R5G5B5X1, 4 R5G6B5     4x4
//   5 S3TC, 6 S3TCA1         8x8, four DXT1 blocks, each row's first texel in its byte's top bits
//   7 S3TCx2                 two S3TC images, all levels of the colour and then all of the alpha, which is in
//                            the second's green
//   8 I8, 9 IA8 (as pasm writes it, the red and then the alpha), 10 IA4, 11 I4
// 5 and 6 come out as the Xbox's DXT1, block for block; everything else as A8R8G8B8, which holds
// each exactly.  (pasm's encoder wrote 5 and 7 as DXT1 without alpha, where the last entry of a
// three-colour block is black, not clear: a 5 with such a texel comes out as X8R8G8B8.)  The
// format pasm made is kept beside it: XbTex.GcFormat, from the master.
//
// A bump map is another thing there: pasm made IA8 of a height map, the intensity the step in
// height to the next texel and the alpha the step to the next row (CompileDlg.cpp ConvertTgaFile_GC:
// step x 128 + 127, heights 0 to 1), then box-averaged it to half size.  Heights() finds the
// heights whose steps those are.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 unpasm      Created: GameCube masters.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;

namespace Unpasm {

	static partial class GcMaster {
		public enum TexFmt { R8G8B8A8 = 0, R8G8B8X8, R4G4B4A3, R5G5B5X1, R5G6B5, S3TC, S3TCA1, S3TCx2, I8, IA8, IA4, I4, Count }
		const int _TEXINFO_BYTES = 32, _XB_TEXINFO_BYTES = 128;

		// The name an .aid's gc_tex_format has for it (GetFormatFromString), null if none...
		public static string FormatName( TexFmt nFmt ) {
			switch( nFmt ) {
			case TexFmt.R8G8B8A8: return "argb8888";
			case TexFmt.R8G8B8X8: return "rgb888";
			case TexFmt.R4G4B4A3: return "argb4443";
			case TexFmt.R5G6B5: return "rgb565";
			case TexFmt.S3TC: return "s3tc";
			case TexFmt.S3TCA1: return "s3tca1";
			case TexFmt.S3TCx2: return "s3tcx2";
			case TexFmt.I8: return "intensity8";
			case TexFmt.IA8: return "ia8";
			case TexFmt.IA4: return "ia4";
			default: return null;
			}
		}

		// The Xbox format pasm gives the same picture: what the GameCube's format says of it, where the two choose alike
		// ("auto" makes s3tc and s3tcx2 here and DXT3 there, s3tca1 here and DXT1 there)...
		public static XbTex.Fmt XboxFormat( TexFmt nFmt ) {
			switch( nFmt ) {
			case TexFmt.R8G8B8A8: return XbTex.Fmt.A8R8G8B8;
			case TexFmt.R8G8B8X8: return XbTex.Fmt.X8R8G8B8;
			case TexFmt.R4G4B4A3: return XbTex.Fmt.A4R4G4B4;
			case TexFmt.R5G5B5X1: return XbTex.Fmt.X1R5G5B5;
			case TexFmt.R5G6B5: return XbTex.Fmt.R5G6B5;
			case TexFmt.S3TCA1: return XbTex.Fmt.DXT1;
			default: return XbTex.Fmt.DXT3;
			}
		}

		// Is this texture a bump map's steps?  pasm makes IA8 of nothing else unless an .aid asks for it, and steps over a
		// wrapping image add up to nothing: both halves average about 126 (127 with the fractions cut off)...
		public static bool IsSteps( XbTex Tex ) {
			if( Tex.GcFormat != TexFmt.IA8 ) {
				return false;
			}
			double fI = 0, fA = 0;
			foreach( uint c in Tex.ARGB ) { fI += c & 0xff; fA += c >> 24; }
			return Math.Abs( fI / Tex.ARGB.Length - 126.5 ) < 2 && Math.Abs( fA / Tex.ARGB.Length - 126.5 ) < 2;
		}

		// Would pasm have made a level below one this size?  (None under the format's tile)...
		public static bool CouldMip( TexFmt nFmt, int nW, int nH ) {
			int nTile = nFmt == TexFmt.S3TC || nFmt == TexFmt.S3TCA1 || nFmt == TexFmt.S3TCx2 || nFmt == TexFmt.I4 ? 8 : 4;
			return nW >= nTile * 2 && nH >= nTile * 2;
		}

		static int _LevelBytes( TexFmt nFmt, int nW, int nH ) {
			int nTile4 = ((nW + 3) / 4) * ((nH + 3) / 4), nTile8 = ((nW + 7) / 8) * ((nH + 7) / 8), nTile84 = ((nW + 7) / 8) * ((nH + 3) / 4);
			switch( nFmt ) {
			case TexFmt.R8G8B8A8: case TexFmt.R8G8B8X8: return nTile4 * 64;
			case TexFmt.S3TC: case TexFmt.S3TCA1: case TexFmt.S3TCx2: case TexFmt.I4: return nTile8 * 32;		// (S3TCx2: one of its two images)
			case TexFmt.I8: case TexFmt.IA4: return nTile84 * 32;
			default: return nTile4 * 32;
			}
		}

		static byte[] _Tga( byte[] a ) {
			if( a.Length < _TEXINFO_BYTES ) {
				throw new FormatException( "shorter than a texture header" );
			}
			TexFmt nFmt = (TexFmt)a[20];
			int nLods = a[23], nW = (a[28] << 8) | a[29], nH = (a[30] << 8) | a[31];
			if( nFmt >= TexFmt.Count ) {
				throw new FormatException( "unknown GameCube texel format " + (int)nFmt );
			}
			if( nW == 0 || nH == 0 || nW > 4096 || nH > 4096 || nLods == 0 ) {
				throw new FormatException( string.Format( "bad size {0}x{1}, {2} levels", nW, nH, nLods ) );
			}
			// (the levels halve while both sides stay over the format's tile, and must end on the file's end)
			bool bBlocks = nFmt == TexFmt.S3TC || nFmt == TexFmt.S3TCA1, bTwo = nFmt == TexFmt.S3TCx2;
			int nTotal = 0;
			for( int l = 0; l < nLods; l++ ) nTotal += _LevelBytes( nFmt, Math.Max( 1, nW >> l ), Math.Max( 1, nH >> l ) );
			if( _TEXINFO_BYTES + nTotal * (bTwo ? 2 : 1) > a.Length ) {
				throw new FormatException( "texels are short" );
			}
			if( nFmt == TexFmt.S3TC && _HasClear( a, nTotal ) ) {
				bBlocks = false;
			}
			BinWriter W = new BinWriter();
			byte[] aHead = new byte[_XB_TEXINFO_BYTES];
			Array.Copy( a, 0, aHead, 0, 24 );
			aHead[20] = (byte)(bBlocks ? XbTex.Fmt.DXT1 : nFmt == TexFmt.S3TC ? XbTex.Fmt.X8R8G8B8 : XbTex.Fmt.A8R8G8B8);
			aHead[28] = a[29]; aHead[29] = a[28]; aHead[30] = a[31]; aHead[31] = a[30];
			W.Bytes( aHead );
			int nAt = _TEXINFO_BYTES;
			for( int l = 0; l < nLods; l++ ) {
				int w = Math.Max( 1, nW >> l ), h = Math.Max( 1, nH >> l );
				if( bBlocks ) {
					_Blocks( a, nAt, w, h, W );
				} else {
					uint[] an = bTwo || nFmt == TexFmt.S3TC ? _S3TCx2( a, nAt, bTwo ? nAt + nTotal : -1, w, h ) : _Texels( nFmt, a, nAt, w, h );
					byte[] o = new byte[w * h * 4];
					for( int y = 0; y < h; y++ ) {
						for( int x = 0; x < w; x++ ) {
							int n = XbTex.Swizzle( x, y, w, h ) * 4;
							uint c = an[y * w + x];
							o[n] = (byte)c; o[n + 1] = (byte)(c >> 8); o[n + 2] = (byte)(c >> 16); o[n + 3] = (byte)(c >> 24);
						}
					}
					W.Bytes( o );
				}
				nAt += _LevelBytes( nFmt, w, h );
			}
			return W.ToArray();
		}

		// Does any block of an S3TC image have a texel on the last entry of three colours?...
		static bool _HasClear( byte[] a, int nBytes ) {
			for( int n = _TEXINFO_BYTES; n + 8 <= _TEXINFO_BYTES + nBytes; n += 8 ) {
				if( ((a[n] << 8) | a[n + 1]) > ((a[n + 2] << 8) | a[n + 3]) ) continue;
				for( int i = 4; i < 8; i++ ) {
					if( (a[n + i] & (a[n + i] >> 1) & 0x55) != 0 ) return true;
				}
			}
			return false;
		}

		// An S3TC image's block at block column bx, row by: four to a tile, its rows' texels from the top bits...
		static void _Block( byte[] a, int nAt, int nW, int bx, int by, byte[] o ) {
			int nTilesW = (nW + 7) / 8, n = nAt + ((by / 2) * nTilesW + bx / 2) * 32 + ((by & 1) * 2 + (bx & 1)) * 8;
			o[0] = a[n + 1]; o[1] = a[n]; o[2] = a[n + 3]; o[3] = a[n + 2];
			for( int i = 4; i < 8; i++ ) {
				int b = a[n + i];
				o[i] = (byte)((b >> 6) | ((b >> 2) & 0x0c) | ((b << 2) & 0x30) | (b << 6));
			}
		}

		static void _Blocks( byte[] a, int nAt, int nW, int nH, BinWriter W ) {
			byte[] o = new byte[8];
			for( int by = 0; by < Math.Max( 1, nH / 4 ); by++ ) {
				for( int bx = 0; bx < Math.Max( 1, nW / 4 ); bx++ ) {
					_Block( a, nAt, nW, bx, by, o );
					W.Bytes( o );
				}
			}
		}

		// The two images of an S3TCx2 level as one: the first's colour, the second's green as the alpha (nAlpha -1: an S3TC
		// image alone, opaque)...
		static uint[] _S3TCx2( byte[] a, int nColour, int nAlpha, int nW, int nH ) {
			uint[] an = new uint[nW * nH], c = new uint[16], g = new uint[16];
			byte[] o = new byte[8];
			for( int by = 0; by < (nH + 3) / 4; by++ ) {
				for( int bx = 0; bx < (nW + 3) / 4; bx++ ) {
					_Block( a, nColour, nW, bx, by, o );
					XbTex.DecodeDXT1Block( o, 0, c );
					if( nAlpha >= 0 ) {
						_Block( a, nAlpha, nW, bx, by, o );
						XbTex.DecodeDXT1Block( o, 0, g );
					}
					for( int i = 0; i < 16; i++ ) {
						int x = bx * 4 + (i & 3), y = by * 4 + (i >> 2);
						if( x < nW && y < nH ) {
							an[y * nW + x] = (c[i] & 0xffffff) | ((nAlpha >= 0 ? (g[i] >> 8) & 0xff : 0xff) << 24);
						}
					}
				}
			}
			return an;
		}

		static uint[] _Texels( TexFmt nFmt, byte[] a, int nAt, int nW, int nH ) {
			uint[] an = new uint[nW * nH];
			int nTW = nFmt == TexFmt.I8 || nFmt == TexFmt.IA4 || nFmt == TexFmt.I4 ? 8 : 4, nTH = nFmt == TexFmt.I4 ? 8 : 4;
			int nTileBytes = nFmt <= TexFmt.R8G8B8X8 ? 64 : 32, nAcross = (nW + nTW - 1) / nTW;
			for( int y = 0; y < nH; y++ ) {
				for( int x = 0; x < nW; x++ ) {
					int nTile = nAt + ((y / nTH) * nAcross + x / nTW) * nTileBytes, i = (y % nTH) * nTW + x % nTW;
					uint nA = 255, nR, nG, nB, v;
					switch( nFmt ) {
					case TexFmt.R8G8B8A8:
					case TexFmt.R8G8B8X8:
						if( nFmt == TexFmt.R8G8B8A8 ) nA = a[nTile + i * 2];
						nR = a[nTile + i * 2 + 1]; nG = a[nTile + 32 + i * 2]; nB = a[nTile + 32 + i * 2 + 1];
						break;
					case TexFmt.R4G4B4A3:
						v = (uint)((a[nTile + i * 2] << 8) | a[nTile + i * 2 + 1]);
						// (the top bit: no alpha, 5 bits a colour; pasm's writer never sets it)
						if( (v & 0x8000) != 0 ) {
							goto case TexFmt.R5G5B5X1;
						}
						nA = (v >> 12) & 7; nA = (nA << 5) | (nA << 2) | (nA >> 1);
						nR = ((v >> 8) & 0xf) * 17; nG = ((v >> 4) & 0xf) * 17; nB = (v & 0xf) * 17;
						break;
					case TexFmt.R5G5B5X1:
						v = (uint)((a[nTile + i * 2] << 8) | a[nTile + i * 2 + 1]);
						nR = (v >> 10) & 0x1f; nG = (v >> 5) & 0x1f; nB = v & 0x1f;
						nR = (nR << 3) | (nR >> 2); nG = (nG << 3) | (nG >> 2); nB = (nB << 3) | (nB >> 2);
						break;
					case TexFmt.R5G6B5:
						v = (uint)((a[nTile + i * 2] << 8) | a[nTile + i * 2 + 1]);
						nR = (v >> 11) & 0x1f; nG = (v >> 5) & 0x3f; nB = v & 0x1f;
						nR = (nR << 3) | (nR >> 2); nG = (nG << 2) | (nG >> 4); nB = (nB << 3) | (nB >> 2);
						break;
					case TexFmt.IA8:
						// (the hardware takes the alpha from the first byte, but pasm writes its image's red there and its alpha in
						// the second: the image pasm had)
						nR = nG = nB = a[nTile + i * 2]; nA = a[nTile + i * 2 + 1];
						break;
					case TexFmt.IA4:
						nA = (uint)(a[nTile + i] >> 4) * 17; nR = nG = nB = (uint)(a[nTile + i] & 0xf) * 17;
						break;
					case TexFmt.I8:
						nA = nR = nG = nB = a[nTile + i];		// (the hardware gives an intensity texture's value to all four)
						break;
					default:		// I4
						nA = nR = nG = nB = (uint)((a[nTile + (i >> 1)] >> ((i & 1) == 0 ? 4 : 0)) & 0xf) * 17;
						break;
					}
					an[y * nW + x] = (nA << 24) | (nR << 16) | (nG << 8) | nB;
				}
			}
			return an;
		}

		// A bump map's heights (in the alpha, the colour the same grey, as BumpHeight gives them) from its steps: the
		// surface whose steps to the right and down are nearest these, then each height moved, a level at a time, while that
		// brings pasm's bytes nearer.  fFit: how far pasm's bytes of these heights are from the master's, mean levels...
		public static uint[] Heights( XbTex Tex, out double fFit ) {
			int nW = Tex.Width, nH = Tex.Height, nN = nW * nH;
			double[] afDx = new double[nN], afDy = new double[nN], afH = new double[nN];
			for( int i = 0; i < nN; i++ ) {
				// (a byte holds the truncated value: the middle of what it stands for, and 127 itself is no step at all)
				afDx[i] = _Step( (int)(Tex.ARGB[i] & 0xff) );
				afDy[i] = _Step( (int)(Tex.ARGB[i] >> 24) );
			}
			// (least squares by successive over-relaxation on the wrapping image)
			double fOmega = 2 / (1 + Math.Sin( Math.PI / Math.Max( nW, nH ) ));
			for( int k = 0; k < Math.Max( nW, nH ) * 8; k++ ) {
				for( int y = 0; y < nH; y++ ) {
					for( int x = 0; x < nW; x++ ) {
						int i = y * nW + x, r = y * nW + (x + 1) % nW, l = y * nW + (x + nW - 1) % nW, d = ((y + 1) % nH) * nW + x, u = ((y + nH - 1) % nH) * nW + x;
						double f = (afH[r] + afDx[i] + afH[l] - afDx[l] + afH[d] + afDy[i] + afH[u] - afDy[u]) / 4;
						afH[i] += fOmega * (f - afH[i]);
					}
				}
			}
			double fMin = double.MaxValue, fMax = double.MinValue;
			foreach( double f in afH ) { fMin = Math.Min( fMin, f ); fMax = Math.Max( fMax, f ); }
			// (the steps tell nothing of the level: the middle of the range in the middle of the 256)
			double fBase = 127.5 - (fMin + fMax) / 2;
			int[] anH = new int[nN];
			for( int i = 0; i < nN; i++ ) anH[i] = Math.Max( 0, Math.Min( 255, (int)Math.Round( afH[i] + fBase ) ) );
			Func<int, int, int, int> Off = ( a, b, v ) => Math.Abs( _Byte( anH[a] - anH[b] ) - v );
			Func<int, int, int> Cost = ( x, y ) => {
				int i = y * nW + x, r = y * nW + (x + 1) % nW, l = y * nW + (x + nW - 1) % nW, d = ((y + 1) % nH) * nW + x, u = ((y + nH - 1) % nH) * nW + x;
				return Off( i, r, (int)(Tex.ARGB[i] & 0xff) ) + Off( l, i, (int)(Tex.ARGB[l] & 0xff) ) + Off( i, d, (int)(Tex.ARGB[i] >> 24) ) + Off( u, i, (int)(Tex.ARGB[u] >> 24) );
			};
			for( int k = 0, nMoved = 1; k < 50 && nMoved > 0; k++ ) {
				nMoved = 0;
				for( int y = 0; y < nH; y++ ) {
					for( int x = 0; x < nW; x++ ) {
						int i = y * nW + x, nWas = anH[i], nBest = nWas, nCost = Cost( x, y );
						for( int j = -2; j <= 2 && nCost > 0; j++ ) {
							if( j == 0 || nWas + j < 0 || nWas + j > 255 ) continue;
							anH[i] = nWas + j;
							int c = Cost( x, y );
							if( c < nCost ) { nCost = c; nBest = nWas + j; }
						}
						anH[i] = nBest;
						if( nBest != nWas ) nMoved++;
					}
				}
			}
			long nSum = 0;
			uint[] anOut = new uint[nN];
			for( int y = 0; y < nH; y++ ) {
				for( int x = 0; x < nW; x++ ) {
					int i = y * nW + x;
					nSum += Off( i, y * nW + (x + 1) % nW, (int)(Tex.ARGB[i] & 0xff) ) + Off( i, ((y + 1) % nH) * nW + x, (int)(Tex.ARGB[i] >> 24) );
					uint h = (uint)anH[i];
					anOut[i] = h << 24 | h << 16 | h << 8 | h;
				}
			}
			fFit = nSum / (2.0 * nN);
			return anOut;
		}

		// A step between two heights (0-255 each) as pasm's byte, and back...
		static int _Byte( int nStep ) { return (int)Math.Max( 0f, Math.Min( 255f, nStep / 255f * 128f + 127f ) ); }
		static double _Step( int nByte ) { return nByte == 127 ? 0 : (nByte + 0.5 - 127) / 128 * 255; }
	}
}
