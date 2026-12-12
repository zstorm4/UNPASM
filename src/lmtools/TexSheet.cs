//////////////////////////////////////////////////////////////////////////////////////
// TexSheet.cs - our textures beside the art's own, as thumbnail sheets for a page.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// unpasm texsheet <local TGA tree> <art TGA tree> <out folder> [-tile n] [-rows n]
//
// Every TGA under the local tree (pasm's local folder: what unpasm decoded from the master)
// that has a TGA of the same name under the art tree, as four tiles in a row: ours and the
// art's colour (alpha ignored, so what lies under clear texels shows), then ours and the
// art's alpha as grey.  The rows go into JPEG sheets (sheet_NNN.jpg, -rows of them each,
// tiles -tile pixels square), and data.json lists each texture: name, the art's folder,
// both sizes, whether either has alpha, the mean difference in colour (where ours is not
// clear) and in alpha when the sizes match, its sheet and row.  lightmap_tools\texview's
// page draws from those.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/18/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Unpasm {

	static class TexSheet {
		const int _BACK = 0x18181c;		// (the page's plate colour, behind a texture that isn't square)

		public static int Run( string[] asArgs ) {
			if( asArgs.Length < 4 ) {
				Console.Error.WriteLine( "lmtools texsheet <local TGA tree> <art TGA tree> <out folder> [-tile n] [-rows n]" );
				return 1;
			}
			Func<string, int, int> Opt = ( k, d ) => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? int.Parse( asArgs[i + 1] ) : d; };
			int nTile = Opt( "-tile", 128 ), nRows = Opt( "-rows", 48 );
			string sLocal = Path.GetFullPath( asArgs[1] ).TrimEnd( '\\', '/' ), sArt = Path.GetFullPath( asArgs[2] ).TrimEnd( '\\', '/' ), sOut = asArgs[3];
			Directory.CreateDirectory( sOut );

			// The art's TGAs by name (the first found of a name)...
			Dictionary<string, string> Art = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			foreach( string f in Directory.EnumerateFiles( sArt, "*.tga", SearchOption.AllDirectories ) ) {
				string sBase = Path.GetFileNameWithoutExtension( f );
				if( !Art.ContainsKey( sBase ) ) {
					Art[sBase] = f;
				}
			}

			List<string> Ours = Directory.EnumerateFiles( sLocal, "*.tga", SearchOption.AllDirectories ).OrderBy( f => Path.GetFileNameWithoutExtension( f ), StringComparer.OrdinalIgnoreCase ).ToList();
			int nNoArt = 0, nUnread = 0, nRow = 0, nSheet = 0;
			int[] anSheet = new int[nTile * 4 * nTile * nRows];
			List<string> Items = new List<string>(), Sheets = new List<string>();
			CultureInfo IC = CultureInfo.InvariantCulture;
			Action Flush = () => {
				if( nRow == 0 ) {
					return;
				}
				string sName = string.Format( "sheet_{0:000}.jpg", nSheet );
				_Save( anSheet, nTile * 4, nTile * nRows, nTile * nRow, Path.Combine( sOut, sName ) );
				Sheets.Add( sName );
				nSheet++;
				nRow = 0;
			};
			foreach( string sFile in Ours ) {
				string sBase = Path.GetFileNameWithoutExtension( sFile ), sArtFile;
				if( !Art.TryGetValue( sBase, out sArtFile ) ) {
					nNoArt++;
					continue;
				}
				int nW, nH, nAW, nAH;
				uint[] anOurs, anArt;
				try {
					anOurs = Tga.Read( sFile, out nW, out nH );
					anArt = Tga.Read( sArtFile, out nAW, out nAH );
				} catch( Exception ) {
					nUnread++;
					continue;
				}
				bool bAlpha = anOurs.Any( c => (c >> 24) != 0xff ) || anArt.Any( c => (c >> 24) != 0xff );
				// (the same measure as the textures command's: colour where ours shows, alpha everywhere)
				double fColour = -1, fAlphaDiff = -1;
				if( nW == nAW && nH == nAH ) {
					double fC = 0, fA = 0;
					long nC = 0;
					for( int i = 0; i < anOurs.Length; i++ ) {
						uint a = anArt[i], b = anOurs[i];
						fA += Math.Abs( (int)(a >> 24) - (int)(b >> 24) );
						if( (b >> 24) == 0 ) {
							continue;
						}
						for( int s = 0; s < 24; s += 8 ) {
							fC += Math.Abs( (int)((a >> s) & 0xff) - (int)((b >> s) & 0xff) );
						}
						nC += 3;
					}
					fColour = nC > 0 ? fC / nC : 0;
					fAlphaDiff = fA / anOurs.Length;
				}
				if( nRow == 0 ) {
					for( int i = 0; i < anSheet.Length; i++ ) {
						anSheet[i] = _BACK;
					}
				}
				_Tile( anSheet, nTile * 4, 0, nRow * nTile, nTile, anOurs, nW, nH, false );
				_Tile( anSheet, nTile * 4, nTile, nRow * nTile, nTile, anArt, nAW, nAH, false );
				if( bAlpha ) {
					_Tile( anSheet, nTile * 4, nTile * 2, nRow * nTile, nTile, anOurs, nW, nH, true );
					_Tile( anSheet, nTile * 4, nTile * 3, nRow * nTile, nTile, anArt, nAW, nAH, true );
				}
				string sDir = Path.GetDirectoryName( sArtFile );
				sDir = sDir.Length > sArt.Length ? sDir.Substring( sArt.Length + 1 ).Replace( '\\', '/' ) : "";
				Items.Add( string.Format( IC, "{{\"n\":\"{0}\",\"d\":\"{1}\",\"w\":{2},\"h\":{3},\"aw\":{4},\"ah\":{5},\"a\":{6},\"c\":{7},\"al\":{8},\"s\":{9},\"r\":{10}}}",
					_Json( sBase.ToLowerInvariant() ), _Json( sDir ), nW, nH, nAW, nAH, bAlpha ? 1 : 0,
					fColour < 0 ? "null" : fColour.ToString( "0.0", IC ), fAlphaDiff < 0 ? "null" : fAlphaDiff.ToString( "0.0", IC ), nSheet, nRow ) );
				if( ++nRow == nRows ) {
					Flush();
				}
			}
			Flush();
			File.WriteAllText( Path.Combine( sOut, "data.json" ), string.Format( IC, "{{\"made\":\"{0}\",\"tile\":{1},\"rows\":{2},\"noArt\":{3},\"unread\":{4},\"sheets\":[{5}],\"items\":[\n{6}\n]}}\n",
				DateTime.Now.ToString( "d MMM yyyy HH:mm", IC ), nTile, nRows, nNoArt, nUnread, string.Join( ",", Sheets.Select( s => "\"" + s + "\"" ) ), string.Join( ",\n", Items ) ), new UTF8Encoding( false ) );
			Console.WriteLine( "unpasm: {0} textures beside their art in {1} sheets ({2} px tiles, {3} rows a sheet); {4} with no art of that name, {5} unread.", Items.Count, Sheets.Count, nTile, nRows, nNoArt, nUnread );
			return 0;
		}

		static string _Json( string s ) { return s.Replace( "\\", "\\\\" ).Replace( "\"", "\\\"" ); }

		// A texture into a square tile of the sheet: shrunk by averaging to fit (a small one enlarged a whole number of
		// times, texels kept sharp), centred; colour with alpha ignored, or alpha as grey...
		static void _Tile( int[] anSheet, int nSheetW, int nX0, int nY0, int nTile, uint[] an, int nW, int nH, bool bAlpha ) {
			if( nW <= 0 || nH <= 0 ) {
				return;
			}
			int nBig = Math.Max( nW, nH ), nOutW, nOutH;
			if( nBig <= nTile ) {
				int nUp = nTile / nBig;
				nOutW = nW * nUp; nOutH = nH * nUp;
			} else {
				nOutW = Math.Max( 1, nW * nTile / nBig ); nOutH = Math.Max( 1, nH * nTile / nBig );
			}
			int nOffX = nX0 + (nTile - nOutW) / 2, nOffY = nY0 + (nTile - nOutH) / 2;
			for( int y = 0; y < nOutH; y++ ) {
				int nSY0 = y * nH / nOutH, nSY1 = Math.Max( nSY0 + 1, (y + 1) * nH / nOutH );
				for( int x = 0; x < nOutW; x++ ) {
					int nSX0 = x * nW / nOutW, nSX1 = Math.Max( nSX0 + 1, (x + 1) * nW / nOutW );
					long nR = 0, nG = 0, nB = 0, nA = 0, nN = 0;
					for( int sy = nSY0; sy < nSY1; sy++ ) {
						for( int sx = nSX0; sx < nSX1; sx++ ) {
							uint c = an[sy * nW + sx];
							nA += c >> 24; nR += (c >> 16) & 0xff; nG += (c >> 8) & 0xff; nB += c & 0xff;
							nN++;
						}
					}
					int nPix = bAlpha ? (int)(nA / nN) * 0x010101 : (int)(nR / nN) << 16 | (int)(nG / nN) << 8 | (int)(nB / nN);
					anSheet[(nOffY + y) * nSheetW + nOffX + x] = nPix;
				}
			}
		}

		static void _Save( int[] an, int nW, int nFullH, int nH, string sFile ) {
			using( Bitmap Bmp = new Bitmap( nW, nH, PixelFormat.Format32bppRgb ) ) {
				BitmapData D = Bmp.LockBits( new Rectangle( 0, 0, nW, nH ), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb );
				for( int y = 0; y < nH; y++ ) {
					Marshal.Copy( an, y * nW, D.Scan0 + y * D.Stride, nW );
				}
				Bmp.UnlockBits( D );
				ImageCodecInfo Jpeg = ImageCodecInfo.GetImageEncoders().First( c => c.FormatID == ImageFormat.Jpeg.Guid );
				EncoderParameters P = new EncoderParameters( 1 );
				P.Param[0] = new EncoderParameter( System.Drawing.Imaging.Encoder.Quality, 86L );
				Bmp.Save( sFile, Jpeg, P );
			}
		}
	}
}
