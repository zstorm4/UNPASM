//////////////////////////////////////////////////////////////////////////////////////
// MaskTexel.cs - the alpha lmtexel.csv gives a mask's top-left texel, checked against the master's compiled texture.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/25/26 Claude      Created.
// 12/25/26 Claude      DXT1 with 1-bit alpha: any alpha the .aid's cutout threshold leaves as the master's bit, with
//                      texture_usage=cutout written (Repair 1's tegc_grat01: 225).
//////////////////////////////////////////////////////////////////////////////////////

using System;

namespace Unpasm {

	// pasm's lightmapper lets 1 - alpha of a mask's top-left texel through, in all 256 steps of the TGA's alpha.  The
	// master's DXT3 keeps 16 of them, so a TGA made from it has the step's middle and passes a little more or less light
	// than the original did (Hangar's tesh_wind02: 221 from the master, 214 by retail's lightmaps).  lmtexel.csv can give the
	// alpha back, as long as the texture still compiles to what the master holds.
	// A DXT1 mask keeps one bit of it: pasm puts every alpha of a cutout to 0 or 255, at the top level too
	// (GenMipMaps.cpp GenerateMipMapLOD), by the .aid's threshold, so any alpha on the same side of it compiles alike.  But
	// pasm sees a cutout by itself only where every alpha is 0 or 255 (WillTGABeACutout), and else makes DXT3 of it: the
	// .aid has to say so (texture_usage=cutout; xb_tex_format=dxt1 alone would leave the alpha out)...
	static class MaskTexel {

		// The 4-bit alpha the compressor makes of an 8-bit one: the nearest of 0, 17, 34 .. 255 (12/25: none of 4.5 million
		// texels of 150 textures differs)...
		public static int Step( int nAlpha ) { return (nAlpha + 8) / 17; }

		// The alpha to write into the texel, or -1 to leave it: no row, or a value that would change the compiled texture,
		// which is said on the error stream.  Tex: the texture as its TGA will be written; sAid: its .aid as TextureAid.Make
		// wrote it (from the alpha before this one), which gets the cutout's line where the alpha needs it...
		public static int Alpha( string sName, byte[] aData, XbTex Tex, bool bBump, bool bGameCube, ref string sAid ) {
			MaskTexelRow Row;
			if( bBump || bGameCube || Tex.ARGB.Length == 0 || !DataFiles.LmTexel().TryGetValue( sName, out Row ) || Row.Alpha < 0 ) {
				return -1;
			}
			string sWhy = Tex.Format == XbTex.Fmt.DXT1 ? _WhyNotCutout( aData, Tex, Row.Alpha, sAid ) : _WhyNot( aData, Tex, Row.Alpha );
			if( sWhy != null ) {
				Console.Error.WriteLine( "unpasm: lmtexel.csv: {0}: alpha {1} not used, {2} kept: {3}", sName, Row.Alpha, Tex.ARGB[0] >> 24, sWhy );
				return -1;
			}
			if( Tex.Format == XbTex.Fmt.DXT1 && Row.Alpha != 0 && Row.Alpha != 255 ) {
				sAid += "texture_usage=cutout\r\n";
			}
			return Row.Alpha;
		}

		// Why the compiled texture would not stay as it is, or null...
		static string _WhyNot( byte[] aData, XbTex Tex, int nAlpha ) {
			if( Tex.Format != XbTex.Fmt.DXT3 ) {
				return "the master's texture is " + Tex.Format + ", neither DXT3 nor DXT1";
			}
			if( !Tex.HasAlpha ) {
				return "the texture has no alpha (its TGA is 24-bit)";
			}
			int nW, nH;
			uint[] anTop = XbTex.DecodeLevel( aData, Tex, 0, out nW, out nH );
			if( anTop == null || anTop.Length != Tex.ARGB.Length ) {
				return "the master's texture could not be read again";
			}
			for( int i = 1; i < anTop.Length; i++ ) {
				if( anTop[i] >> 24 != Tex.ARGB[i] >> 24 ) {
					return "its alpha is not written as the master has it (a detail map)";
				}
			}
			int nStep = (int)(anTop[0] >> 24) / 17;
			if( Step( nAlpha ) != nStep ) {
				return string.Format( "outside the master's step of {0} ({1} to {2})", nStep * 17, Math.Max( 0, nStep * 17 - 8 ), Math.Min( 255, nStep * 17 + 8 ) );
			}
			// (the lower levels: pasm makes each from the TGA itself, a box average cut to a whole number, and where the alpha is
			// all 0 and 255 then 0 or 255 again, which one other alpha in the picture ends: GenMipMaps.cpp.  None may get further
			// from the master's)
			for( int nLevel = 1; nLevel < Tex.LodCount; nLevel++ ) {
				uint[] anMip = XbTex.DecodeLevel( aData, Tex, nLevel, out nW, out nH );
				if( anMip == null ) {
					break;
				}
				int nWas = _Off( Tex, (int)(Tex.ARGB[0] >> 24), anMip, nW, nH ), nNow = _Off( Tex, nAlpha, anMip, nW, nH );
				if( nNow > nWas ) {
					return string.Format( "its {0}x{1} level would no longer compile to the master's ({2} texels off, {3} without it)", nW, nH, nNow, nWas );
				}
			}
			return null;
		}

		// The same for a DXT1 texture: the corner's bit, and that of the texel it is averaged into at each level pasm makes, must
		// come out as they do without the new alpha...
		static string _WhyNotCutout( byte[] aData, XbTex Tex, int nAlpha, string sAid ) {
			if( !Tex.HasAlpha ) {
				return "the texture has no alpha (its TGA is 24-bit)";
			}
			int nW, nH;
			uint[] anTop = XbTex.DecodeLevel( aData, Tex, 0, out nW, out nH );
			if( anTop == null || anTop.Length != Tex.ARGB.Length ) {
				return "the master's texture could not be read again";
			}
			for( int i = 0; i < anTop.Length; i++ ) {
				if( anTop[i] >> 24 != Tex.ARGB[i] >> 24 || (anTop[i] >> 24 != 0 && anTop[i] >> 24 != 255) ) {
					return "its alpha is not written as the master has it";
				}
			}
			string sKeys = sAid.Replace( " ", "" ).ToLowerInvariant();
			if( sKeys.Contains( "texture_usage=" ) || sKeys.Contains( "xb_tex_format=" ) ) {
				return "its .aid already says how it is compiled";
			}
			int nWas = (int)(anTop[0] >> 24), nCut = sKeys.Contains( "mip_to=1" ) ? 64 : 192;
			for( int nLevel = 0; nLevel < Tex.LodCount; nLevel++ ) {
				Tex.LevelSize( nLevel, out nW, out nH );
				int nDX = Tex.Width / nW, nDY = Tex.Height / nH, nSum = 0;
				for( int j = 0; j < nDY; j++ ) {
					for( int i = 0; i < nDX; i++ ) {
						if( i + j > 0 ) nSum += (int)(anTop[j * Tex.Width + i] >> 24);
					}
				}
				int nBefore = (nSum + nWas) / (nDX * nDY), nNow = (nSum + nAlpha) / (nDX * nDY);
				if( nBefore < nCut != nNow < nCut ) {
					return string.Format( "its {0}x{1} level's corner would be {2} for the master's {3} (pasm cuts at {4}: {5} there, {6} without it)", nW, nH, nNow < nCut ? "clear" : "solid", nBefore < nCut ? "clear" : "solid", nCut, nNow, nBefore );
				}
			}
			return null;
		}

		// How many of a lower level's texels would compile to another alpha step than the master's, with this alpha at the
		// top-left...
		static int _Off( XbTex Tex, int nAlpha0, uint[] anMip, int nW, int nH ) {
			bool bCutout = nAlpha0 == 0 || nAlpha0 == 255;
			for( int i = 1; i < Tex.ARGB.Length && bCutout; i++ ) {
				uint a = Tex.ARGB[i] >> 24;
				bCutout = a == 0 || a == 255;
			}
			int nDX = Tex.Width / nW, nDY = Tex.Height / nH, nOff64 = 0, nOff192 = 0;
			for( int y = 0; y < nH; y++ ) {
				for( int x = 0; x < nW; x++ ) {
					int nSum = 0;
					for( int j = 0; j < nDY; j++ ) {
						for( int i = 0; i < nDX; i++ ) {
							int k = (y * nDY + j) * Tex.Width + x * nDX + i;
							nSum += k == 0 ? nAlpha0 : (int)(Tex.ARGB[k] >> 24);
						}
					}
					int nAvg = nSum / (nDX * nDY), nWant = (int)(anMip[y * nW + x] >> 24) / 17;
					nOff64 += Step( bCutout ? (nAvg < 64 ? 0 : 255) : nAvg ) != nWant ? 1 : 0;
					nOff192 += Step( bCutout ? (nAvg < 192 ? 0 : 255) : nAvg ) != nWant ? 1 : 0;
				}
			}
			return Math.Min( nOff64, nOff192 );		// (mip_to of the .aid: TextureAid.cs chooses it the same way)
		}
	}
}
