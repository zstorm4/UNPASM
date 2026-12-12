//////////////////////////////////////////////////////////////////////////////////////
// TextureAid.cs - a compiled texture's compile settings (.aid), worked back out.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// What pasm reads from a texture's .aid (App/pasm2/CompileDlg.cpp, GenMipMaps.cpp,
// CreateXBoxTgaFile.cpp) and what it left in the compiled texture:
//   xb_tex_format   The compiled format.  Written only when "auto" wouldn't give it (auto: DXT1
//                   for a 32-bit image with only 0/255 alpha, else DXT3, 24-bit included; DXT3
//                   for detail).  Always for lightmaps, as pasm's own lightmap .aids have it.
//   generate_mips   0 when the texture has only its top level.
//   mip_to          Its mips' cutout alpha threshold: 192 by default, 64 with mip_to=1.  Seen by
//                   rebuilding the second level from the first both ways.
//   aniso_filter    FTEX_FLAG_ANISOTROPIC in the texture.
//   texture_usage   detail: a material's detail map (pasm halved every byte, so the TGA is
//                   doubled back), but only when the compiled texture shows it was halved (nothing
//                   left above 127): a texture a material uses as its detail map without the art
//                   having said so was compiled at full range (tfm_scorch1), and doubling that
//                   clips it.  cutout: not needed (the TGA's alpha is only 0/255, which pasm
//                   treats as a cutout itself).  bump: not written: the compiled texture is the
//                   normal map pasm made from a height map, so it's compiled as it is (a note says so).
//   dither, bump_scale, bump_wrap, gc_*: no trace in an Xbox texture.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Unpasm {

	static class TextureAid {
		public enum Usage { Normal, Detail, Bump }

		static string _FormatName( XbTex.Fmt nFmt ) {
			switch( nFmt ) {
			case XbTex.Fmt.DXT1: return "dxt1";
			case XbTex.Fmt.DXT3: return "dxt3";
			case XbTex.Fmt.DXT5: return "dxt5";
			case XbTex.Fmt.A8R8G8B8: return "argb8888";
			case XbTex.Fmt.X8R8G8B8: return "argb8888";		// (rgb888 compiles the same; the art wrote argb8888)
			case XbTex.Fmt.A4R4G4B4: return "argb4444";
			case XbTex.Fmt.A1R5G5B5:
			case XbTex.Fmt.X1R5G5B5: return "argb1555";
			case XbTex.Fmt.R5G6B5: return "argb565";
			default: return null;
			}
		}

		static bool _OnlyBinaryAlpha( uint[] anARGB ) {
			foreach( uint c in anARGB ) {
				uint a = c >> 24;
				if( a != 0 && a != 0xff ) {
					return false;
				}
			}
			return true;
		}

		// Which cutout threshold rebuilds the second level's alpha from the first's (GenerateMipMapLOD(): a 2x2 box
		// average, then 0 under the threshold, 255 at or over): 192 (the default), 64 (mip_to=1), or 0 if unsure...
		static int _MipThreshold( uint[] an0, int nW0, int nH0, uint[] an1, int nW1, int nH1 ) {
			if( an1 == null || nW0 != nW1 * 2 || nH0 != nH1 * 2 ) {
				return 0;
			}
			int nAgree192 = 0, nAgree64 = 0, nTell = 0;
			for( int y = 0; y < nH1; y++ ) {
				for( int x = 0; x < nW1; x++ ) {
					int nSum = 0;
					for( int j = 0; j < 2; j++ ) {
						for( int i = 0; i < 2; i++ ) {
							nSum += (int)(an0[(y * 2 + j) * nW0 + x * 2 + i] >> 24);
						}
					}
					int nAvg = nSum / 4;
					int a192 = nAvg < 192 ? 0 : 255, a64 = nAvg < 64 ? 0 : 255, nActual = (int)(an1[y * nW1 + x] >> 24);
					if( a192 == a64 ) {
						continue;
					}
					nTell++;
					if( nActual == a192 ) nAgree192++;
					if( nActual == a64 ) nAgree64++;
				}
			}
			if( nTell < 4 ) {
				return 0;
			}
			return nAgree64 > nAgree192 * 2 ? 64 : (nAgree192 > nAgree64 * 2 ? 192 : 0);
		}

		// Could pasm have halved this texture (texture_usage=detail)?  It halves every byte, so nothing is left above
		// 127, give or take what DXT's rounding puts back (a 5-bit 127 decodes to 132, a 4-bit alpha to 136).  A texture
		// with texels well above that was compiled as it is: a material names it as its detail map, but its .aid never
		// said detail (tfm_scorch1, 11/18: doubled, it lost everything over half range and its mask texel was twice the
		// art's)...
		public static bool WasHalved( XbTex Tex ) {
			int nOver = 0;
			bool bAlpha = Tex.HasAlpha;
			foreach( uint c in Tex.ARGB ) {
				if( (c & 0xff) > 140 || ((c >> 8) & 0xff) > 140 || ((c >> 16) & 0xff) > 140 || (bAlpha && (c >> 24) > 140) ) {
					nOver++;
				}
			}
			return (long)nOver * 200 <= Tex.ARGB.Length;		// (under half a percent of the texels)
		}

		// The .aid text ("" for none); detail textures' texels are doubled back in place.  Texels: called with the
		// texture as the TGA will hold it (after the doubling), before the .aid's format is worked out from it, for a
		// caller that sets texels itself (the art's corner texel)...
		public static string Make( byte[] aData, XbTex Tex, Usage nUsage, bool bLightMap, Action<XbTex> Texels = null ) {
			StringBuilder a = new StringBuilder();
			if( nUsage == Usage.Detail ) {
				for( int i = 0; i < Tex.ARGB.Length; i++ ) {
					uint c = Tex.ARGB[i], o = 0;
					for( int s = 0; s < 32; s += 8 ) {
						uint v = (c >> s) & 0xff;
						o |= (v >= 127 ? 255u : v * 2) << s;		// (255 halved is 127)
					}
					Tex.ARGB[i] = o;
				}
				a.Append( "texture_usage=detail\r\n" );
			}
			if( Texels != null ) {
				Texels( Tex );
			}
			if( nUsage == Usage.Bump ) {
				a.Append( "# bump map: this is the normal map pasm made from the art's height map, so it's compiled as it is (no texture_usage=bump)\r\n" );
			}

			bool bAlpha = Tex.HasAlpha, bBinary = _OnlyBinaryAlpha( Tex.ARGB );
			// "auto": DXT1 for a cutout, which DoesImageContainOnly01AlphaValues() says only a 32-bit image with just 0/255
			// alpha is (24-bit isn't, whatever GetFormatFromString()'s comment says), else DXT3.  (The TGA is written 24-bit
			// when its alpha is all 255.)
			XbTex.Fmt nAuto = (nUsage != Usage.Detail && bAlpha && bBinary) ? XbTex.Fmt.DXT1 : XbTex.Fmt.DXT3;
			string sFormat = _FormatName( Tex.Format );
			if( sFormat == null ) {
				a.Append( "# format " + Tex.Format + " (bump data) has no xb_tex_format name\r\n" );
			} else if( Tex.Format != nAuto || nUsage == Usage.Bump || bLightMap ) {
				a.Append( "xb_tex_format=" + sFormat + "\r\n" );
			}

			// Only the top level, where pasm would have made more...
			int nLastW, nLastH;
			Tex.LevelSize( 1, out nLastW, out nLastH );
			bool bCouldMip = Tex.IsDXT ? (Tex.Width >= 8 && Tex.Height >= 8) : (Tex.Width > 1 || Tex.Height > 1);
			if( Tex.LodCount == 1 && bCouldMip ) {
				a.Append( "generate_mips=0\r\n" );
			}

			// The mips' cutout threshold, for a cutout with mips...
			if( bAlpha && bBinary && Tex.LodCount > 1 ) {
				int nW1, nH1;
				uint[] an1 = XbTex.DecodeLevel( aData, Tex, 1, out nW1, out nH1 );
				if( _MipThreshold( Tex.ARGB, Tex.Width, Tex.Height, an1, nW1, nH1 ) == 64 ) {
					a.Append( "mip_to=1\r\n" );
				}
			}

			if( (Tex.Flags & 0x20) != 0 ) {
				a.Append( "aniso_filter=1\r\n" );
			}

			// pasm refuses an .aid of only comments...
			string sAid = a.ToString();
			if( sAid != "" && sAid.Split( '\n' ).All( l => l.Trim() == "" || l.Contains( "#" ) ) ) {
				sAid += "generate_mips=" + (Tex.LodCount > 1 ? "1" : "0") + "\r\n";
			}
			return sAid;
		}

		// Which textures materials use as detail and bump maps (every mesh, and every world's meshes)...
		public static Dictionary<string, Usage> Usages( Mst Master ) {
			Dictionary<string, Usage> Map = new Dictionary<string, Usage>( StringComparer.OrdinalIgnoreCase );
			Action<XbMesh> Scan = Mesh => {
				foreach( XbMaterial m in Mesh.Materials ) {
					if( m.DetailMap != null && m.DetailMap.Name != "" ) {
						Map[m.DetailMap.Name] = Usage.Detail;
					}
					if( m.BumpMap != null && m.BumpMap.Name != "" && !Map.ContainsKey( m.BumpMap.Name ) ) {
						Map[m.BumpMap.Name] = Usage.Bump;
					}
				}
			};
			foreach( MstEntry Entry in Master.Entries ) {
				if( Entry.Ext == "ape" ) {
					Scan( XbMesh.Read( Master.Read( Entry ) ) );
				} else if( Entry.Ext == "wld" ) {
					foreach( XbMesh Mesh in XbWorld.Read( Master.Read( Entry ) ).Meshes ) {
						Scan( Mesh );
					}
				}
			}
			return Map;
		}
	}
}
