//////////////////////////////////////////////////////////////////////////////////////
// XbTex.cs - a compiled Xbox texture (.tga in the master file) decoded to ARGB.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// The file is an FTexInfo_t (ftex.h) padded to 128 bytes, then the texels of every LOD
// (largest first).  DXT formats are 4x4 blocks in rows; the others are swizzled, x and y
// address bits interleaved, x first, while each has bits left.  The decode is the one in
// Lib/Fang2/3ds/f3DStexconv.cpp (the game's), so the two agree texel for texel.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
// 12/11/26 unpasm      One source for unpasm and lmtools: FormatName behind LMTOOLS.
//////////////////////////////////////////////////////////////////////////////////////

using System;

namespace Unpasm {

	class XbTex {
		public const int TEXINFO_BYTES = 128;

		// FTexFmt_e on the Xbox (ftex.h)...
		public enum Fmt { A8R8G8B8 = 0, X8R8G8B8, A4R4G4B4, A1R5G5B5, X1R5G5B5, R5G6B5, DXT1, DXT3, DXT5, X8L8V8U8, Count }

		public const int FLAG_LOAD_IN_PLACE = 0x40;
		public const int FLAG_STREAMING = 0x80;

		static readonly int[] _anBitsPerTexel = { 32, 32, 16, 16, 16, 16, 4, 8, 8, 32 };

		public string Name;
		public Fmt Format;
		public int Flags, LodCount, Width, Height;
		public uint[] ARGB;			// Level 0, row-major, top row first
		// A GameCube master's texture: the format pasm made there (Mst.Read gives its texels in an Xbox format that holds them
		// exactly, which Format then is).  Null for an Xbox master's...
		public GcMaster.TexFmt? GcFormat;
#if LMTOOLS

		public static string FormatName( Fmt nFmt ) { return nFmt.ToString(); }
#endif

		public bool HasAlpha {
			get {
				foreach( uint n in ARGB ) {
					if( (n >> 24) != 0xff ) {
						return true;
					}
				}
				return false;
			}
		}

		// Is this name of the form pasm gives lightmaps: three lowercase hex digits, then the level's name without its first
		// three characters (e.g. 000jjourn01)?  The form alone also takes ordinary textures (decal_jt, 10ft): ask
		// Mst.IsLightMap()...
		public static bool IsLightMapName( string sBase ) {
			if( sBase.Length < 4 ) {
				return false;
			}
			for( int i = 0; i < 3; i++ ) {
				char c = sBase[i];
				if( !((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')) ) {
					return false;
				}
			}
			return true;
		}

		public static XbTex Decode( byte[] aData ) {
			if( aData.Length < TEXINFO_BYTES ) {
				throw new FormatException( "shorter than a texture header" );
			}
			XbTex Tex = new XbTex();
			Tex.Name = Bin.Str( aData, 0, 16 );
			Tex.Format = (Fmt)aData[20];
			Tex.Flags = aData[22];
			Tex.LodCount = aData[23];
			Tex.Width = Bin.U16( aData, 28 );
			Tex.Height = Bin.U16( aData, 30 );
			if( Tex.Format >= Fmt.Count ) {
				throw new FormatException( "unknown texel format " + (int)Tex.Format );
			}
			if( Tex.Width == 0 || Tex.Height == 0 || Tex.Width > 4096 || Tex.Height > 4096 ) {
				throw new FormatException( string.Format( "bad size {0}x{1}", Tex.Width, Tex.Height ) );
			}
			int nLevelBytes = _LevelBytes( Tex.Format, Tex.Width, Tex.Height );
			if( TEXINFO_BYTES + nLevelBytes > aData.Length ) {
				throw new FormatException( "texels are short (streamed?)" );
			}
			Tex.ARGB = new uint[Tex.Width * Tex.Height];
			_DecodeLevel( Tex.Format, aData, TEXINFO_BYTES, Tex.Width, Tex.Height, Tex.ARGB );
			return Tex;
		}

		public bool IsDXT { get { return Format == Fmt.DXT1 || Format == Fmt.DXT3 || Format == Fmt.DXT5; } }

		// Level n's size: DXT levels kept the aspect ratio (pasm stopped them at 4), the others halve each side to 1...
		public void LevelSize( int nLevel, out int nW, out int nH ) {
			nW = Width; nH = Height;
			for( int i = 0; i < nLevel; i++ ) {
				if( IsDXT ) {
					nW >>= 1; nH >>= 1;
				} else {
					if( nW > 1 ) nW >>= 1;
					if( nH > 1 ) nH >>= 1;
				}
			}
			nW = Math.Max( 1, nW ); nH = Math.Max( 1, nH );
		}

		// One of the lower levels decoded (row-major ARGB), or null if the file hasn't it...
		public static uint[] DecodeLevel( byte[] aData, XbTex Tex, int nLevel, out int nW, out int nH ) {
			int nOffset = TEXINFO_BYTES;
			for( int i = 0; i < nLevel; i++ ) {
				int w, h;
				Tex.LevelSize( i, out w, out h );
				nOffset += _LevelBytes( Tex.Format, w, h );
			}
			Tex.LevelSize( nLevel, out nW, out nH );
			if( nLevel >= Tex.LodCount || nOffset + _LevelBytes( Tex.Format, nW, nH ) > aData.Length ) {
				return null;
			}
			uint[] anARGB = new uint[nW * nH];
			_DecodeLevel( Tex.Format, aData, nOffset, nW, nH, anARGB );
			return anARGB;
		}

		static int _LevelBytes( Fmt nFmt, int nWidth, int nHeight ) {
			if( nFmt == Fmt.DXT1 || nFmt == Fmt.DXT3 || nFmt == Fmt.DXT5 ) {
				int nBlocks = Math.Max( 1, nWidth / 4 ) * Math.Max( 1, nHeight / 4 );
				return nBlocks * (nFmt == Fmt.DXT1 ? 8 : 16);
			}
			return nWidth * nHeight * _anBitsPerTexel[(int)nFmt] / 8;
		}

		public static int Swizzle( int nX, int nY, int nWidth, int nHeight ) {
			int nOffset = 0, nBit = 0;
			for( int nMask = 1; nMask < nWidth || nMask < nHeight; nMask <<= 1 ) {
				if( nMask < nWidth ) {
					if( (nX & nMask) != 0 ) {
						nOffset |= 1 << nBit;
					}
					nBit++;
				}
				if( nMask < nHeight ) {
					if( (nY & nMask) != 0 ) {
						nOffset |= 1 << nBit;
					}
					nBit++;
				}
			}
			return nOffset;
		}

		static uint _ARGBFrom565( uint n565 ) {
			uint nR = (n565 >> 11) & 0x1f, nG = (n565 >> 5) & 0x3f, nB = n565 & 0x1f;
			return 0xff000000 | (((nR << 3) | (nR >> 2)) << 16) | (((nG << 2) | (nG >> 4)) << 8) | ((nB << 3) | (nB >> 2));
		}

		static uint _ARGBLerp( uint n0, uint n1, uint nW0, uint nW1, uint nDiv ) {
			uint nR = (((n0 >> 16) & 0xff) * nW0 + ((n1 >> 16) & 0xff) * nW1) / nDiv;
			uint nG = (((n0 >> 8) & 0xff) * nW0 + ((n1 >> 8) & 0xff) * nW1) / nDiv;
			uint nB = ((n0 & 0xff) * nW0 + (n1 & 0xff) * nW1) / nDiv;
			return 0xff000000 | (nR << 16) | (nG << 8) | nB;
		}

		// One 4x4 DXT block to 16 ARGB texels (row-major)...
		static void _DecodeDXTBlock( int nDXT, byte[] a, int n, uint[] anOut ) {
			int nColor = (nDXT == 1) ? n : n + 8;
			uint nColor0 = Bin.U16( a, nColor ), nColor1 = Bin.U16( a, nColor + 2 ), nIndices = Bin.U32( a, nColor + 4 );
			uint[] anPal = new uint[4];
			anPal[0] = _ARGBFrom565( nColor0 );
			anPal[1] = _ARGBFrom565( nColor1 );
			if( nDXT != 1 || nColor0 > nColor1 ) {
				anPal[2] = _ARGBLerp( anPal[0], anPal[1], 2, 1, 3 );
				anPal[3] = _ARGBLerp( anPal[0], anPal[1], 1, 2, 3 );
			} else {
				// DXT1's three-color mode: the last entry is transparent black...
				anPal[2] = _ARGBLerp( anPal[0], anPal[1], 1, 1, 2 );
				anPal[3] = 0;
			}
			for( int i = 0; i < 16; i++ ) {
				anOut[i] = anPal[(nIndices >> (i * 2)) & 3];
			}

			if( nDXT == 3 ) {
				for( int i = 0; i < 16; i++ ) {
					uint nAlpha = (uint)(a[n + (i >> 1)] >> ((i & 1) * 4)) & 0xf;
					anOut[i] = (anOut[i] & 0x00ffffff) | ((nAlpha * 17) << 24);
				}
			} else if( nDXT == 5 ) {
				uint[] anAlpha = new uint[8];
				anAlpha[0] = a[n];
				anAlpha[1] = a[n + 1];
				if( anAlpha[0] > anAlpha[1] ) {
					for( uint i = 1; i < 7; i++ ) {
						anAlpha[i + 1] = (anAlpha[0] * (7 - i) + anAlpha[1] * i) / 7;
					}
				} else {
					for( uint i = 1; i < 5; i++ ) {
						anAlpha[i + 1] = (anAlpha[0] * (5 - i) + anAlpha[1] * i) / 5;
					}
					anAlpha[6] = 0;
					anAlpha[7] = 255;
				}
				ulong nAlphaIndices = 0;
				for( int i = 0; i < 6; i++ ) {
					nAlphaIndices |= (ulong)a[n + 2 + i] << (i * 8);
				}
				for( int i = 0; i < 16; i++ ) {
					anOut[i] = (anOut[i] & 0x00ffffff) | (anAlpha[(nAlphaIndices >> (i * 3)) & 7] << 24);
				}
			}
		}

		public static void DecodeDXT1Block( byte[] a, int n, uint[] anOut ) { _DecodeDXTBlock( 1, a, n, anOut ); }

		static void _DecodeLevel( Fmt nFmt, byte[] a, int nSrc, int nWidth, int nHeight, uint[] anARGB ) {
			if( nFmt == Fmt.DXT1 || nFmt == Fmt.DXT3 || nFmt == Fmt.DXT5 ) {
				int nDXT = nFmt == Fmt.DXT1 ? 1 : (nFmt == Fmt.DXT3 ? 3 : 5);
				int nBlockBytes = nDXT == 1 ? 8 : 16;
				uint[] anBlock = new uint[16];
				for( int nY = 0; nY < nHeight; nY += 4 ) {
					for( int nX = 0; nX < nWidth; nX += 4, nSrc += nBlockBytes ) {
						_DecodeDXTBlock( nDXT, a, nSrc, anBlock );
						for( int i = 0; i < 16; i++ ) {
							int nTX = nX + (i & 3), nTY = nY + (i >> 2);
							if( nTX < nWidth && nTY < nHeight ) {
								anARGB[nTY * nWidth + nTX] = anBlock[i];
							}
						}
					}
				}
				return;
			}

			for( int nY = 0; nY < nHeight; nY++ ) {
				for( int nX = 0; nX < nWidth; nX++ ) {
					int nTexel = Swizzle( nX, nY, nWidth, nHeight );
					uint nValue, nA, nR, nG, nB, nOut;
					switch( nFmt ) {
					case Fmt.A8R8G8B8:
					case Fmt.X8L8V8U8:
						nOut = Bin.U32( a, nSrc + nTexel * 4 );
						break;
					case Fmt.X8R8G8B8:
						nOut = Bin.U32( a, nSrc + nTexel * 4 ) | 0xff000000;
						break;
					case Fmt.A4R4G4B4:
						nValue = Bin.U16( a, nSrc + nTexel * 2 );
						nA = (nValue >> 12) & 0xf; nR = (nValue >> 8) & 0xf; nG = (nValue >> 4) & 0xf; nB = nValue & 0xf;
						nOut = ((nA * 17) << 24) | ((nR * 17) << 16) | ((nG * 17) << 8) | (nB * 17);
						break;
					case Fmt.A1R5G5B5:
					case Fmt.X1R5G5B5:
						nValue = Bin.U16( a, nSrc + nTexel * 2 );
						nA = ((nValue & 0x8000) != 0 || nFmt == Fmt.X1R5G5B5) ? 0xffu : 0u;
						nR = (nValue >> 10) & 0x1f; nG = (nValue >> 5) & 0x1f; nB = nValue & 0x1f;
						nOut = (nA << 24) | (((nR << 3) | (nR >> 2)) << 16) | (((nG << 3) | (nG >> 2)) << 8) | ((nB << 3) | (nB >> 2));
						break;
					case Fmt.R5G6B5:
						nOut = _ARGBFrom565( Bin.U16( a, nSrc + nTexel * 2 ) );
						break;
					default:
						nOut = 0xffffffff;
						break;
					}
					anARGB[nY * nWidth + nX] = nOut;
				}
			}
		}
	}
}
