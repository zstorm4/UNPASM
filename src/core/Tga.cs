//////////////////////////////////////////////////////////////////////////////////////
// Tga.cs - Targa files as pasm reads them (App/pasm2/TGAFileLoader.cpp).
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Written as the art department's are: uncompressed true color (type 2), 32 bits with 8
// alpha bits when any texel isn't opaque, otherwise 24 bits; rows bottom-up; the TGA 2.0
// footer.  Read: types 2 and 10 (RLE), 24 or 32 bits, either row order.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.IO;
using System.Text;

namespace Unpasm {

	static class Tga {
		public static void Write( string sPath, int nWidth, int nHeight, uint[] anARGB, bool bAlpha ) {
			int nBytesPerTexel = bAlpha ? 4 : 3;
			byte[] aFile = new byte[18 + nWidth * nHeight * nBytesPerTexel + 26];
			aFile[2] = 2;
			aFile[12] = (byte)nWidth; aFile[13] = (byte)(nWidth >> 8);
			aFile[14] = (byte)nHeight; aFile[15] = (byte)(nHeight >> 8);
			aFile[16] = (byte)(nBytesPerTexel * 8);
			aFile[17] = (byte)(bAlpha ? 8 : 0);		// Alpha bits; bottom-up rows
			int n = 18;
			for( int nY = nHeight - 1; nY >= 0; nY-- ) {
				for( int nX = 0; nX < nWidth; nX++ ) {
					uint c = anARGB[nY * nWidth + nX];
					aFile[n++] = (byte)c;
					aFile[n++] = (byte)(c >> 8);
					aFile[n++] = (byte)(c >> 16);
					if( bAlpha ) {
						aFile[n++] = (byte)(c >> 24);
					}
				}
			}
			byte[] aSig = Encoding.ASCII.GetBytes( "TRUEVISION-XFILE." );
			Array.Copy( aSig, 0, aFile, n + 8, aSig.Length );
			Directory.CreateDirectory( Path.GetDirectoryName( Path.GetFullPath( sPath ) ) );
			File.WriteAllBytes( sPath, aFile );
		}

		// Returns row-major ARGB, top row first...
		public static uint[] Read( string sPath, out int nWidth, out int nHeight ) {
			byte[] a = File.ReadAllBytes( sPath );
			int nType = a[2], nBits = a[16], nDesc = a[17];
			nWidth = Bin.U16( a, 12 );
			nHeight = Bin.U16( a, 14 );
			if( (nType != 2 && nType != 10) || (nBits != 24 && nBits != 32) ) {
				throw new FormatException( string.Format( "{0}: TGA type {1}, {2} bits not handled", sPath, nType, nBits ) );
			}
			int nBpp = nBits / 8, n = 18 + a[0], nCount = nWidth * nHeight;
			uint[] anFile = new uint[nCount];
			int i = 0;
			while( i < nCount ) {
				int nRun = 1;
				bool bRepeat = false;
				if( nType == 10 ) {
					int nHead = a[n++];
					nRun = (nHead & 0x7f) + 1;
					bRepeat = (nHead & 0x80) != 0;
				}
				for( int r = 0; r < nRun && i < nCount; r++ ) {
					uint c = (uint)(a[n] | (a[n + 1] << 8) | (a[n + 2] << 16)) | (nBpp == 4 ? (uint)a[n + 3] << 24 : 0xff000000);
					anFile[i++] = c;
					if( !bRepeat || r == nRun - 1 ) {
						n += nBpp;
					}
				}
				if( nType == 2 ) {
					continue;
				}
			}
			bool bTopDown = (nDesc & 0x20) != 0;
			uint[] anOut = new uint[nCount];
			for( int nY = 0; nY < nHeight; nY++ ) {
				int nSrcRow = bTopDown ? nY : nHeight - 1 - nY;
				Array.Copy( anFile, nSrcRow * nWidth, anOut, nY * nWidth, nWidth );
			}
			return anOut;
		}
	}
}
