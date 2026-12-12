//////////////////////////////////////////////////////////////////////////////////////
// Shaders.cs - Fang's shader register tables (Lib/Fang2/fshaders.h, fshaders.cpp), as the
// Xbox build has them (FSH_DYNAMIC_SREFLECT on).
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// The surface table was taken from fshaders.cpp's FShaders_aShaderRegs[] by script; its
// order is the FShaders_Types_e numbering the compiled materials use.  Every light shader
// has the same ten registers (ZMASK, EMASK, SMASK, BUMPMAP, BUMPMAP_TILE_FACTOR, DMOTIF,
// EMOTIF, SMOTIF, SEXP, LMCOUNT), then each lightmap's texture, ST index and motif until
// 0xffffffff.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

namespace Unpasm {

	static class ShaderRegs {
		public enum R { LAYER0, TC0, LAYER1, TC1, LAYER2, TC2, LAYER3, TC3, ENV_MOTIF, DETAILMAP, DETAILMAP_TILE_FACTOR, MAX, NULL = 0xff }

		public static class SF {
			public const int OPAQUE = 1, CUTOUT = 2, TRANSLUCENT = 4, DETAIL_MAP = 8;
		}

		public class SurfReg {
			public string Name;
			public int RegisterCount, TexLayerCount, UVCount, SurfaceFlags;
			public R[] Regs;
			public SurfReg( string sName, int nRegs, int nTexLayers, int nUVs, int nFlags, params R[] aRegs ) {
				Name = sName.Replace( "FSHADERS_", "" );
				RegisterCount = nRegs;
				TexLayerCount = nTexLayers;
				UVCount = nUVs;
				SurfaceFlags = nFlags;
				Regs = aRegs;
			}
		}
	}

	static class Shaders {
		// FShaders_Diffuse_Types_e on the Xbox (no lightmap shaders: lightmaps ride in the registers)...
		public static readonly string[] Light = { "FULLBRIGHT", "FULLBRIGHT_CO", "VLIGHT_BASIC", "VLIGHT_BASIC_CO", "VLIGHT_MASK_EMISSIVE", "VLIGHT_MASK_EMISSIVE_CO" };
		// FShaders_Specular_Types_e...
		public static readonly string[] Specular = { "VSPEC_BASIC", "VSPEC_MASK", "VSPEC_BASIC_CO", "VSPEC_BASIC_MASK_CO" };

		public static string LightName( int n ) { return n < Light.Length ? Light[n] : "light" + n; }
		public static string SpecularName( int n ) { return n < Specular.Length ? Specular[n] : (n == 255 ? "none" : "spec" + n); }

		public static readonly ShaderRegs.SurfReg[] Surface = {
			new ShaderRegs.SurfReg( "FSHADERS_oBASE", 2, 1, 1, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_cBASE", 2, 1, 1, ShaderRegs.SF.CUTOUT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_tBASE", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_etBASE", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_tBASE_ADD_SPEC", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_etBASE_ADD_SPEC", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_etBASE_ADD_bSPEC", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_ADD_BASE", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_tLAYER", 4, 2, 2, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_vLAYER", 4, 2, 2, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_pLAYER", 4, 2, 2, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_cBASE_LERP_tLAYER", 4, 2, 2, ShaderRegs.SF.CUTOUT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_cBASE_LERP_vLAYER", 4, 2, 2, ShaderRegs.SF.CUTOUT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_cBASE_LERP_pLAYER", 4, 2, 2, ShaderRegs.SF.CUTOUT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_tBASE_LERP_tLAYER", 4, 2, 2, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_tBASE_ADD_SPEC_LERP_tLAYER", 4, 2, 2, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_ADD_rbENV", 5, 2, 1, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.ENV_MOTIF, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_etBASE_ADD_rbENV", 5, 2, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.ENV_MOTIF, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_DETAIL", 4, 2, 1, ShaderRegs.SF.OPAQUE|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_cBASE_DETAIL", 4, 2, 1, ShaderRegs.SF.CUTOUT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_tBASE_DETAIL", 4, 2, 1, ShaderRegs.SF.TRANSLUCENT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_etBASE_DETAIL", 4, 2, 1, ShaderRegs.SF.TRANSLUCENT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_tBASE_ADD_SPEC_DETAIL", 4, 2, 1, ShaderRegs.SF.TRANSLUCENT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_etBASE_ADD_SPEC_DETAIL", 4, 2, 1, ShaderRegs.SF.TRANSLUCENT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_etBASE_ADD_bSPEC_DETAIL", 4, 2, 1, ShaderRegs.SF.TRANSLUCENT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_ADD_BASE_DETAIL", 4, 2, 1, ShaderRegs.SF.TRANSLUCENT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_tLAYER_DETAIL", 6, 3, 2, ShaderRegs.SF.OPAQUE|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_vLAYER_DETAIL", 6, 3, 2, ShaderRegs.SF.OPAQUE|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_pLAYER_DETAIL", 6, 3, 2, ShaderRegs.SF.CUTOUT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_cBASE_LERP_tLAYER_DETAIL", 6, 3, 2, ShaderRegs.SF.CUTOUT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_cBASE_LERP_vLAYER_DETAIL", 6, 3, 2, ShaderRegs.SF.CUTOUT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_cBASE_LERP_pLAYER_DETAIL", 6, 3, 2, ShaderRegs.SF.CUTOUT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_tBASE_LERP_tLAYER_DETAIL", 6, 3, 2, ShaderRegs.SF.TRANSLUCENT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_tBASE_ADD_SPEC_LERP_tLAYER_DETAIL", 6, 3, 2, ShaderRegs.SF.TRANSLUCENT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_ADD_rbENV_DETAIL", 7, 3, 1, ShaderRegs.SF.OPAQUE|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.ENV_MOTIF, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_etBASE_ADD_rbENV_DETAIL", 7, 3, 1, ShaderRegs.SF.TRANSLUCENT|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.ENV_MOTIF, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_ADD_rbSREFLECT", 5, 2, 1, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.ENV_MOTIF, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_tBASE_vALPHA", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_LIQUID_ENV", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_LIQUID_LAYER_ENV", 4, 2, 2, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_LIQUID_TEXTURE", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_LIQUID_MOLTEN_1LAYER", 2, 1, 1, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_LIQUID_MOLTEN_2LAYER", 4, 2, 2, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_tLAYER_ADD_rbENV", 6, 3, 2, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.LAYER2, ShaderRegs.R.ENV_MOTIF, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_vLAYER_ADD_rbENV", 6, 3, 2, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.LAYER2, ShaderRegs.R.ENV_MOTIF, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_pLAYER_ADD_rbENV", 6, 3, 2, ShaderRegs.SF.OPAQUE, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.LAYER2, ShaderRegs.R.ENV_MOTIF, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_tLAYER_ADD_rbENV_DETAIL", 8, 4, 2, ShaderRegs.SF.OPAQUE|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.LAYER2, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.ENV_MOTIF ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_vLAYER_ADD_rbENV_DETAIL", 8, 4, 2, ShaderRegs.SF.OPAQUE|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.LAYER2, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.ENV_MOTIF ),
			new ShaderRegs.SurfReg( "FSHADERS_oBASE_LERP_pLAYER_ADD_rbENV_DETAIL", 8, 4, 2, ShaderRegs.SF.OPAQUE|ShaderRegs.SF.DETAIL_MAP, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.LAYER1, ShaderRegs.R.TC1, ShaderRegs.R.LAYER2, ShaderRegs.R.DETAILMAP, ShaderRegs.R.DETAILMAP_TILE_FACTOR, ShaderRegs.R.ENV_MOTIF ),
			new ShaderRegs.SurfReg( "FSHADERS_pBASE", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_epBASE", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_pBASE_ADD_SPEC", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_epBASE_ADD_SPEC", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_epBASE_ADD_bSPEC", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
			new ShaderRegs.SurfReg( "FSHADERS_ADD_vBASE", 2, 1, 1, ShaderRegs.SF.TRANSLUCENT, ShaderRegs.R.LAYER0, ShaderRegs.R.TC0, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL, ShaderRegs.R.NULL ),
		};
	}
}
