//////////////////////////////////////////////////////////////////////////////////////
// Decompile.cs - a compiled Xbox mesh back to the APE (and .aid) pasm compiled it from.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// What pasm did, undone (App/pasm2: KongDef.cpp SetShaderTypes, KongToMLMesh.cpp,
// KongToVisFile.cpp's lights, MLMaterial.cpp's registers):
//
// - Segments: one per compiled segment (FMeshSeg_t).  A rigid segment (one bone) is named
//   after its bone, as the Max node it came from was; its vertices were stored in that
//   bone's space and go back through AtRestBoneToModelMtx.  A skinned segment's vertices
//   are in model space, weighted over the segment's anBoneMtxIndex[] (the last weight is
//   1 - the others).  Every vertex is written skinned, as the exporter did.
// - Materials: one per compiled material, segment and LOD that has triangles; the APE
//   shader number is the inverse of SetShaderTypes(), the textures go back in the slots
//   it read them from (environment maps of 1-layer shaders as the second layer's diffuse,
//   the exporter's "legacy" way, as the art did), the colors from the motifs.
// - Bones, lights and the .aid's LOD switches, shadow LOD bias and part lists from the
//   mesh.
//
// Not recovered (not in the compiled mesh, or not yet): per-triangle collision properties
// (they live in the kDOP trees: written as collide-with-everything), two-sided flags
// (pasm doubled the triangles; they stay doubled), the original vertex order and
// segment names of skinned segments.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
// 12/11/26 unpasm      An object mesh's lights take pasm's object rule (LIGHT_ATTACHED, not the world's NOLIGHT_TERRAIN).
// 12/11/26 unpasm      A texture flip rate of N frames writes 60 / (N + 0.01) fps: 60 / N came back as N - 1.
// 12/11/26 unpasm      One source for unpasm and lmtools: the experiment switches and diagnostics (UNPASM_ENVLEGACY, NOFOLD,
//                      NOORDER, NOFLIP, TURNFOLD_OWN, the *DIAG prints), VrGuessOf, StepFloat and ExactModelPos behind LMTOOLS.
// 12/17/26 unpasm      The bones are written in the exporter's order (BoneOrder.cs), not the compiled one.
// 12/17/26 unpasm      A stripped display list's triangles in the collision data's order and first corners (StripOrder.Refine).
// 12/18/26 unpasm      The triangle order searched among the first-use orders, in the collision data's order (StripOrder.Solve's Chain),
//                      and for one that gives the material's average position (its Sum) and the segment's sphere centre (_SegmentSum).
// 12/18/26 unpasm      A rigid segment's normals as the model-space floats pasm turns back into the compiled bits (PasmNormal.cs).
// 12/22/26 3DS port    A mesh from its saved order (MeshOrders.cs), with nothing searched (_bPlain, PlainMesh, PlainRight).
// 12/21/26 unpasm      Segment 0's model-space positions chosen to give the lightmap UVs pasm makes from them (PasmLmUV.cs, --nolmuvfit).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Unpasm {

	static partial class Decompile {
		// Worlds keep their shipped lightmaps (an extension pasm doesn't read): the lightmap's name in the base
		// layer's texture slot LIGHTMAP_SLOT (APE_LAYER_TEXTURE_UNUSED_1), its UVs in each vertex's UV set
		// LIGHTMAP_UV_SET (no shader uses four layers)...
		public const int LIGHTMAP_SLOT = 9, LIGHTMAP_UV_SET = 3;
		public static bool KeepLightMaps;
		static int _nLMSet = -1;

		// Set by the world decompiler: the world has lightmaps (so its unlit, lightable materials were kept from them)...
		public static bool WorldLightMapped;

		// Set by the world decompiler: APE_MAT_FLAGS_* to add to a compiled material's APE materials (what the shipped
		// lightmaps say the bake did with it: DO_NOT_BLOCK_LM 0x40, found by LightBlock)...
		public static Dictionary<XbMaterial, uint> ExtraMtlFlags;
		// (and whether an unlit world material is vertex radiosity lit, where its stored answer says: without it that is
		// read from its colours, varied = baked)
		public static Dictionary<XbMaterial, bool> VertRadOverride;
		// (and a compiled material's area light, r/g/b/intensity, as its stored answer has it: pasm drops it too)
		public static Dictionary<XbMaterial, float[]> ExtraMtlLight;

		// APE_MAT_FLAGS_* the lightmapper reads...
		public const uint MAT_DO_NOT_LM = 0x04, MAT_NO_LM_USE = 0x20, MAT_DO_NOT_BLOCK_LM = 0x40, MAT_VERT_RADIOSITY = 0x80;

		// A material's vertex colors: more than a few distinct RGB values means pasm baked vertex radiosity into them
		// (ApeToWorldFile.cpp overwrites them); the art's own are one color...
		static bool _VariedColors( XbMesh Mesh, XbMaterial Mtl ) {
			HashSet<uint> Colors = new HashSet<uint>();
			foreach( XbCluster c in Mtl.Clusters ) {
				foreach( int[] t in Mesh.Triangles( c ) ) {
					foreach( int i in t ) {
						Colors.Add( Mesh.GetVertex( c.VB, i ).ARGB & 0x00ffffff );
						if( Colors.Count > 4 ) {
							return true;
						}
					}
				}
			}
			return false;
		}

		// The two tests of worker 1's audit (11/28) on a material the rule above, or its stored answer, calls vertex radiosity,
		// only with VrTests (a data file's "#! vrtests", or UNPASM_VRTESTS=1):
		//   - every corner R=G=B and none at the world's ambient floor: art (we06's sign prism, six grey levels; a baked
		//     grey surface has corners in full shadow, at the floor: we12's dirt at 30/30/30);
		//   - a triangle with a corner under the floor on any channel: art, since pasm's ambient is a per-channel minimum
		//     on everything it bakes.  The material is then split: such triangles stay, not vertex radiosity, and the
		//     others go into a *vertrad copy (VrSplits; worlds --recover runs apetris -vertrad for each, after the data
		//     file's own edits).  we02's vol15:009 tecf_trim2: 36 of 228 triangles at 0/0/0 under the floor 16/16/16...
		// (A stored "#! vertrad" / "#! novertrad" line is never overridden.  The floor a material is tested against is the
		// world's without that material's own vote, -1 on a channel no other material speaks for: nothing is under it and
		// nothing at it, so we06's prism, the only varied unlit material of its world, is still caught as grey...)
		public static bool VrTests;
		// Who set an unlit world material's vertex colours, told by the colours alone (12/24, agent W5; both programs, lmtools worlds --novrrule):
		//   - a triangle with a channel under 2 is painted. pasm bakes no vertex darker than its ambient minimum, and that is never under 2
		//     (a minimum of 0 compiles as 2), so black is always the art's. Over retail's 58 worlds no triangle has only some of its corners
		//     like that, and of the 26,195 the designers' sources hold whole none is *vertrad. pasm merges a painted material with a *vertrad
		//     one (KongMatProperties_t::Equals does not compare the flag), so one compiled material can hold both: it is split (VrSplits).
		//   - what is left of the material is painted where every corner is grey and none lies at the floor, else vertex radiosity: right for
		//     all but 25 of the designers' 264,309 triangles. Until now more than four colours were asked for, so a small or dark vertex-lit
		//     material was written as painted, in retail's baked colours, and a two-sided one had its front's light on both sides...
		// A stored "#! vertrad" / "#! novertrad" answers for a material that holds only one of the two...
		public static bool VrRule = true;
		// (the corners the rule told: painted ones with retail's colour, vertex radiosity ones it alone found with black, as the art's are)
		public static List<KeyValuePair<ApeVert, uint>> VrCorners = new List<KeyValuePair<ApeVert, uint>>();
		public static bool IsPainted( uint nARGB ) { return ((nARGB >> 16) & 255) < 2 || ((nARGB >> 8) & 255) < 2 || (nARGB & 255) < 2; }
		public static bool VrRuleOf( XbMesh Mesh, XbMaterial Mtl, int[] anFloor, out int nPainted, out int nTris ) {
			bool bGrey = true;
			nPainted = 0; nTris = 0;
			foreach( XbCluster c in Mtl.Clusters ) {
				foreach( int[] t in Mesh.Triangles( c ) ) {
					nTris++;
					if( t.Any( i => IsPainted( Mesh.GetVertex( c.VB, i ).ARGB ) ) ) { nPainted++; continue; }
					foreach( int i in t ) {
						uint n = Mesh.GetVertex( c.VB, i ).ARGB;
						int r = (int)((n >> 16) & 255), g = (int)((n >> 8) & 255), b = (int)(n & 255);
						if( r != g || g != b || (r == anFloor[0] && g == anFloor[1] && b == anFloor[2]) ) bGrey = false;
					}
				}
			}
			return nPainted < nTris && !bGrey;
		}
		// (the vertex radiosity corners before a stored answer's "#! colors" lines, which may know better, and only where no scene of the art
		// answered; the painted ones after them, since those lines name a vertex radiosity material's corners all alike)...
		public static void SetVrCorners( bool bPainted ) {
			foreach( var p in VrCorners ) {
				if( (p.Value != 0xff000000) != bPainted ) continue;
				p.Key.R = ((p.Value >> 16) & 255) / 255f; p.Key.G = ((p.Value >> 8) & 255) / 255f; p.Key.B = (p.Value & 255) / 255f;
			}
			if( bPainted ) VrCorners.Clear();
		}
		// Two-sided faces kept by their front (11/28, worker 4, Night Sneak 2): pasm wrote a two-sided material's fronts, then all
		// their backs (v1, v0, v2: ApeToKongFormat.cpp 747-786), and a world volume's material went into two containers, the
		// triangles facing the directional light, then those facing away, when four or more face away (MLSegment.cpp 121-240).
		// So a compiled material is fronts and backs facing the light, then fronts and backs facing away, and "the earlier one
		// stands for both" keeps the back of every front that faces away.  With this on ("#! turnfold", or UNPASM_TURNFOLD=1),
		// a lightmapped world material keeps the front where the pairs' order shows it (_BackBlocks); counted in TurnFoldCount...
		public static bool TurnFold;
		// ("#! fold volNN:MM" in the data file, 12/08 worker 1, Ruins 1: that compiled material folded as two-sided whatever its strips or
		// unpaired triangles; the designers' source shows it two-sided, and pasm wrote its fronts, then their backs, so the explicit reversed
		// copies the compile holds are its backs; each pair keeps one triangle, unpaired ones stay one-sided)...
		public static HashSet<XbMaterial> ForceFold;
		// ("#! nofold" / "#! nofold volNN:MM": the world's, or that compiled material's, back faces kept as triangles of their own in a
		// one-sided material, as the compile holds them, so each can take the designers' place and corners; 12/09 worker 1)...
		public static bool NoFoldAll;
		public static bool NoFoldLM;		// #! nofold lm: only lightmapped materials stay unfolded (a vertex-lit one keeps its fold: pasm lights explicit backs brighter)...
		public static HashSet<XbMaterial> NoFold;
		public static int TurnFoldCount, TurnFoldTris;
		public static VrFloors VrFloor;
		public class VrFloors {
			public Dictionary<int, int>[] Hist = { new Dictionary<int, int>(), new Dictionary<int, int>(), new Dictionary<int, int>() };
			public Dictionary<XbMaterial, int[]> Vote = new Dictionary<XbMaterial, int[]>();	// (lowest r, g, b and the corners at each)
			public int[] For( XbMaterial Mtl ) {
				int[] anVote;
				if( Mtl == null ) anVote = null; else Vote.TryGetValue( Mtl, out anVote );
				int[] an = new int[3];
				for( int k = 0; k < 3; k++ ) {
					int nBest = -1, nMost = 0;
					foreach( var p in Hist[k].OrderBy( p => p.Key ) ) {
						int n = p.Value - (anVote != null && anVote[k] == p.Key ? anVote[3 + k] : 0);
						if( n > nMost ) { nMost = n; nBest = p.Key; }
					}
					an[k] = nBest;
				}
				return an;
			}
		}
		public class VrSplit { public ApeSegment Seg; public ApeMaterial Mtl; public HashSet<string> Under; public int[] Floor; }
		public static List<VrSplit> VrSplits = new List<VrSplit>();

		static bool _UnderFloor( uint nARGB, int[] anFloor ) {
			return (int)((nARGB >> 16) & 255) < anFloor[0] || (int)((nARGB >> 8) & 255) < anFloor[1] || (int)(nARGB & 255) < anFloor[2];
		}

		public static void VrVerdict( XbMesh Mesh, XbMaterial Mtl, int[] anFloor, out bool bGrey, out int nUnder, out int nTris ) {
			bGrey = true; nUnder = 0; nTris = 0;
			foreach( XbCluster c in Mtl.Clusters ) {
				foreach( int[] t in Mesh.Triangles( c ) ) {
					bool bUnder = false;
					foreach( int i in t ) {
						uint n = Mesh.GetVertex( c.VB, i ).ARGB & 0x00ffffff;
						int r = (int)(n >> 16), g = (int)((n >> 8) & 255), b = (int)(n & 255);
						if( r != g || g != b || (r == anFloor[0] && g == anFloor[1] && b == anFloor[2]) ) bGrey = false;
						if( _UnderFloor( n, anFloor ) ) bUnder = true;
					}
					nTris++;
					if( bUnder ) nUnder++;
				}
			}
			if( nTris == 0 ) bGrey = false;
#if LMTOOLS
		}

		// Whether a world material is one the lightmapper left unlit, and what the colour rule alone says of it (vrguess)...
		public static bool VrGuessOf( XbMesh Mesh, XbMaterial Mtl, out bool bGuess ) {
			bGuess = false;
			if( Mtl.LightMaps.Count > 0 || Shaders.Surface[Mtl.SurfaceShader].Name.StartsWith( "ADD_" ) ) return false;
			bGuess = _VariedColors( Mesh, Mtl );
			return true;
#endif
		}

		// A world's ambient floor as its vertex radiosity bake shows it: on each channel the commonest lowest value of an
		// unlit material with varied colours, each such material counted by its corners at that value (the lightmaps'
		// darkest texels are stray DXT texels: worker 4, 11/28)...
		public static VrFloors WorldVrFloor( XbWorld w ) {
			VrFloors F = new VrFloors();
			var Hist = F.Hist;
			foreach( XbMesh Mesh in w.Meshes ) {
				foreach( XbMaterial Mtl in Mesh.Materials ) {
					if( Mtl.LightMaps.Count > 0 || Shaders.Surface[Mtl.SurfaceShader].Name.StartsWith( "ADD_" ) || !_VariedColors( Mesh, Mtl ) ) continue;
					int[] anMin = { 256, 256, 256 }, anAt = new int[3];
					foreach( XbCluster c in Mtl.Clusters ) {
						foreach( int[] t in Mesh.Triangles( c ) ) {
							if( VrRule && t.Any( i => IsPainted( Mesh.GetVertex( c.VB, i ).ARGB ) ) ) continue;
							foreach( int i in t ) {
								uint n = Mesh.GetVertex( c.VB, i ).ARGB;
								int[] an = { (int)((n >> 16) & 255), (int)((n >> 8) & 255), (int)(n & 255) };
								for( int k = 0; k < 3; k++ ) {
									if( an[k] < anMin[k] ) { anMin[k] = an[k]; anAt[k] = 0; }
									if( an[k] == anMin[k] ) anAt[k]++;
								}
							}
						}
					}
					if( anMin[0] > 255 ) continue;
					for( int k = 0; k < 3; k++ ) {
						int nHave; Hist[k].TryGetValue( anMin[k], out nHave ); Hist[k][anMin[k]] = nHave + anAt[k];
					}
					F.Vote[Mtl] = new[] { anMin[0], anMin[1], anMin[2], anAt[0], anAt[1], anAt[2] };
				}
			}
			return F;
		}

		// The lightmapper's flags for a material, from what it left: in a mesh or world that has lightmaps, a material
		// it could have lit (not additive) but didn't was kept from it; a world's with baked vertex colors was vertex
		// radiosity lit (APE_MAT_FLAGS_VERT_RADIOSITY), the others had no lightmap (APE_MAT_FLAGS_DO_NOT_LM; NO_LM_USE
		// leaves the same trace, but also stops it blocking light, which can't be seen)...
		static uint _LightMapFlags( XbMesh Mesh, XbMaterial Mtl, bool bLightMapped ) {
			if( !bLightMapped || Mtl.LightMaps.Count > 0 || Shaders.Surface[Mtl.SurfaceShader].Name.StartsWith( "ADD_" ) ) {
				return 0;
			}
			// (A uniformly, highly emissive material (no emissive mask, R, G, B each over 0.9) is no exception: this pasm's
			// source keeps such materials from lightmaps itself (KongDef.cpp SetShaderTypes(), at the emissive mask; a
			// copy near the top is commented out), but retail lightmapped them in 21 meshes (gom_ctytwr1's temh_lit7,
			// goss_cwall's tess_blt_02, ...), so retail's pasm didn't, and the one left unlit (gobcmagslce's tebc_trgt02,
			// grdwcratb00) was the art's *notinlm.  A pasm with the rule leaves those 21 unlit: nothing in the APE can
			// open them (`funccheck` counts them).)
			// (The art flags vertex radiosity materials DO_NOT_LM too; VERT_RADIOSITY alone compiles the same)
			return (KeepLightMaps && _VariedColors( Mesh, Mtl )) ? (MAT_VERT_RADIOSITY | MAT_DO_NOT_LM) : MAT_DO_NOT_LM;
		}

		// APE shader numbers (ApeShaderType_e)...
		const int APE_oBASE = 0, APE_cBASE = 1, APE_tBASE = 2, APE_obsBASE = 3, APE_beoBASE = 4, APE_etbsBASE = 5,
			APE_oBASE_LERP_tLAYER = 6, APE_cBASE_LERP_tLAYER = 7, APE_tBASE_LERP_tLAYER = 8,
			APE_oBASE_LERP_vLAYER = 9, APE_cBASE_LERP_vLAYER = 10, APE_oBASE_LERP_pLAYER = 11, APE_cBASE_LERP_pLAYER = 12,
			APE_oBASE_ADD_rbENV = 15, APE_etBASE_ADD_rbENV = 16, APE_ADD_BASE = 18, APE_oBASE_ADD_rbSREFLECT = 19,
			APE_tBASE_vALPHA = 20, APE_LIQUID_ENV = 21, APE_LIQUID_LAYER_ENV = 22, APE_LIQUID_TEXTURE = 23,
			APE_LIQUID_MOLTEN_1LAYER = 24, APE_LIQUID_MOLTEN_2LAYER = 25,
			APE_oBASE_LERP_tLAYER_ADD_rbENV = 26, APE_oBASE_LERP_vLAYER_ADD_rbENV = 27, APE_oBASE_LERP_pLAYER_ADD_rbENV = 28,
			APE_pBASE = 29, APE_epbsBASE = 30, APE_ADD_vBASE = 31;

		// Engine shader (name, less any _DETAIL) to the APE shader, and the layers that shader has...
		static int _ApeShader( string sSurface, out int nLayers, out bool bEnvInLayer ) {
			bEnvInLayer = false;
			nLayers = 1;
			switch( sSurface ) {
			case "oBASE": return APE_oBASE;
			case "cBASE": return APE_cBASE;
			case "tBASE": case "etBASE": case "tBASE_ADD_SPEC": case "etBASE_ADD_SPEC": return APE_tBASE;
			case "etBASE_ADD_bSPEC": return APE_etbsBASE;
			case "pBASE": case "epBASE": case "pBASE_ADD_SPEC": case "epBASE_ADD_SPEC": return APE_pBASE;
			case "epBASE_ADD_bSPEC": return APE_epbsBASE;
			case "ADD_BASE": return APE_ADD_BASE;
			case "ADD_vBASE": return APE_ADD_vBASE;
			case "tBASE_vALPHA": return APE_tBASE_vALPHA;
			case "oBASE_ADD_rbENV": bEnvInLayer = true; nLayers = 2; return APE_oBASE_ADD_rbENV;
			case "etBASE_ADD_rbENV": bEnvInLayer = true; nLayers = 2; return APE_etBASE_ADD_rbENV;
			case "oBASE_ADD_rbSREFLECT": bEnvInLayer = true; nLayers = 2; return APE_oBASE_ADD_rbSREFLECT;
			case "oBASE_LERP_tLAYER": nLayers = 2; return APE_oBASE_LERP_tLAYER;
			case "cBASE_LERP_tLAYER": nLayers = 2; return APE_cBASE_LERP_tLAYER;
			case "tBASE_LERP_tLAYER": case "tBASE_ADD_SPEC_LERP_tLAYER": nLayers = 2; return APE_tBASE_LERP_tLAYER;
			case "oBASE_LERP_vLAYER": nLayers = 2; return APE_oBASE_LERP_vLAYER;
			case "cBASE_LERP_vLAYER": nLayers = 2; return APE_cBASE_LERP_vLAYER;
			case "oBASE_LERP_pLAYER": nLayers = 2; return APE_oBASE_LERP_pLAYER;
			case "cBASE_LERP_pLAYER": nLayers = 2; return APE_cBASE_LERP_pLAYER;
			case "oBASE_LERP_tLAYER_ADD_rbENV": nLayers = 2; return APE_oBASE_LERP_tLAYER_ADD_rbENV;
			case "oBASE_LERP_vLAYER_ADD_rbENV": nLayers = 2; return APE_oBASE_LERP_vLAYER_ADD_rbENV;
			case "oBASE_LERP_pLAYER_ADD_rbENV": nLayers = 2; return APE_oBASE_LERP_pLAYER_ADD_rbENV;
			case "LIQUID_ENV": return APE_LIQUID_ENV;
			case "LIQUID_LAYER_ENV": nLayers = 2; return APE_LIQUID_LAYER_ENV;
			case "LIQUID_TEXTURE": return APE_LIQUID_TEXTURE;
			case "LIQUID_MOLTEN_1LAYER": return APE_LIQUID_MOLTEN_1LAYER;
			case "LIQUID_MOLTEN_2LAYER": nLayers = 2; return APE_LIQUID_MOLTEN_2LAYER;
			}
			throw new FormatException( "no APE shader for surface shader " + sSurface );
		}

		// How a base + environment material's environment map came into pasm (MLMaterial::Set()): 1 = from the base
		// layer's environment slot with one layer used, 2 = the legacy way, as a second layer's diffuse, 0 = can't tell.
		// pasm writes a material's texture instances as one block (CopyTextureData()): each used layer's diffuse, the
		// bump, detail and mask textures, the environment map, then the lightmaps.  With one layer LAYER1 points to
		// the environment map; with two it points to layer 1's own diffuse (the block's second), and the environment
		// texture pasm makes as well (KongDef.cpp: the legacy copy of layer 1's diffuse, nEnvironmentMap = DIFFUSE +
		// MAX, or the base layer's environment slot when the art filled it: gormsewfld1) sits in the block with no
		// register pointing to it (sEnvSlot: its name when it isn't layer 1's).  Most of retail's oBASE_ADD_rbENV
		// materials are the first kind (lightmap at ST 2); written as two layers they compiled one texture more (ST 3)...
#if LMTOOLS
		static readonly bool _bEnvLegacy = Environment.GetEnvironmentVariable( "UNPASM_ENVLEGACY" ) == "1";

#endif
		static int _EnvKind( XbMesh Mesh, XbMaterial Mtl, out string sEnvSlot ) {
			sEnvSlot = null;
			XbTexRef Base = Mtl.Layers[0], Env = Mtl.Layers[1];
			if( Base == null || Env == null || Env.Name == "" ) {
				return 0;
			}
			// The block's end: the next material's first texture instance, else what pasm writes after them all...
			uint nEnd = uint.MaxValue;
			foreach( XbMaterial m in Mesh.Materials ) {
				if( m.Layers[0] != null && m.Layers[0].Offset > Base.Offset && m.Layers[0].Offset < nEnd ) {
					nEnd = m.Layers[0].Offset;
				}
				if( m.FirstAfterTexInsts > Base.Offset && m.FirstAfterTexInsts < nEnd ) {
					nEnd = m.FirstAfterTexInsts;
				}
			}
			if( nEnd == uint.MaxValue || (nEnd - Base.Offset) % 28 != 0 || Env.Offset < Base.Offset || Env.Offset >= nEnd ) {
				return 0;
			}
			HashSet<uint> Refd = new HashSet<uint>();
			foreach( XbTexRef r in Mtl.Layers.Concat( new[] { Mtl.DetailMap, Mtl.ZMask, Mtl.EMask, Mtl.SMask, Mtl.BumpMap } ) ) {
				if( r != null ) Refd.Add( r.Offset );
			}
			foreach( XbLightMap l in Mtl.LightMaps ) {
				if( l.Tex != null ) Refd.Add( l.Tex.Offset );
			}
			List<XbTexRef> Unref = new List<XbTexRef>();
			for( uint o = Base.Offset; o < nEnd; o += 28 ) {
				if( !Refd.Contains( o ) ) {
					XbTexRef r = Mesh.TexRefAt( o );
					if( r != null ) Unref.Add( r );
				}
			}
			if( Unref.Count == 0 ) {
				return 1;
			}
			if( Unref.Count != 1 || Env.Offset != Base.Offset + 28 ) {
				return 0;
			}
			// (Names compared trimmed: Research 1's "tewr_sky " layer has a plain "tewr_sky" copy)...
			if( !Unref[0].Name.Trim().Equals( Env.Name.Trim(), StringComparison.OrdinalIgnoreCase ) ) {
				sEnvSlot = Unref[0].Name;
			}
			return 2;
		}

		public static bool OneLayerLerp = true, EnvSlotUnused = true;
		public static bool OneLayerWorlds = true;		// (--noonelayerworlds: the lerp rule for object meshes only, as before)
		public static int OneLayerLerpCount, EnvSlotUnusedCount;
		public static bool LooseInWorlds = true;			// (the same in a world: Rocket 1's banks, whose second layer their shader does not draw; found by W2 in bake h12)
		static bool _bObjectMesh;

		// The one texture instance in a material's block that nothing of the material points to (null: none,
		// or more than one, or the block's bounds are not clear)...
		static XbTexRef _LooseTexInst( XbMesh Mesh, XbMaterial Mtl ) {
			XbTexRef Base = Mtl.Layers[0];
			if( Base == null ) {
				return null;
			}
			uint nEnd = uint.MaxValue;
			foreach( XbMaterial m in Mesh.Materials ) {
				if( m.Layers[0] != null && m.Layers[0].Offset > Base.Offset && m.Layers[0].Offset < nEnd ) {
					nEnd = m.Layers[0].Offset;
				}
				if( m.FirstAfterTexInsts > Base.Offset && m.FirstAfterTexInsts < nEnd ) {
					nEnd = m.FirstAfterTexInsts;
				}
			}
			if( nEnd == uint.MaxValue || (nEnd - Base.Offset) % 28 != 0 || nEnd - Base.Offset > 28 * 12 ) {
				return null;
			}
			HashSet<uint> Refd = new HashSet<uint>();
			foreach( XbTexRef r in Mtl.Layers.Concat( new[] { Mtl.DetailMap, Mtl.ZMask, Mtl.EMask, Mtl.SMask, Mtl.BumpMap } ) ) {
				if( r != null ) Refd.Add( r.Offset );
			}
			foreach( XbLightMap l in Mtl.LightMaps ) {
				if( l.Tex != null ) Refd.Add( l.Tex.Offset );
			}
			XbTexRef Loose = null;
			for( uint o = Base.Offset; o < nEnd; o += 28 ) {
				if( !Refd.Contains( o ) ) {
					XbTexRef r = Mesh.TexRefAt( o );
					if( r == null || r.Name == "" || Loose != null ) {
						return null;
					}
					Loose = r;
				}
			}
			return Loose;
		}

		static string _Tex( XbTexRef Ref ) { return Ref == null ? "" : Ref.Name; }

		static Vec3 _Xform( Mtx43 m, Vec3 v ) {
			return new Vec3( v.X * m.Right.X + v.Y * m.Up.X + v.Z * m.Front.X + m.Pos.X,
							 v.X * m.Right.Y + v.Y * m.Up.Y + v.Z * m.Front.Y + m.Pos.Y,
							 v.X * m.Right.Z + v.Y * m.Up.Z + v.Z * m.Front.Z + m.Pos.Z );
		}

		static Vec3 _Rotate( Mtx43 m, Vec3 v ) {
			return new Vec3( v.X * m.Right.X + v.Y * m.Up.X + v.Z * m.Front.X,
							 v.X * m.Right.Y + v.Y * m.Up.Y + v.Z * m.Front.Y,
							 v.X * m.Right.Z + v.Y * m.Up.Z + v.Z * m.Front.Z );
		}

		// The material's layers and commands, as the artist set them in Max...
		static ApeMaterial _Material( XbMesh Mesh, XbMaterial Mtl, int nLOD ) {
			string sSurface = Shaders.Surface[Mtl.SurfaceShader].Name;
			bool bDetail = sSurface.EndsWith( "_DETAIL" );
			if( bDetail ) {
				sSurface = sSurface.Substring( 0, sSurface.Length - 7 );
			}
			int nLayers;
			bool bEnvInLayer;
			int nShader = _ApeShader( sSurface, out nLayers, out bEnvInLayer );
			// pasm's legacy one-layer shaders (KongDef.cpp SetShaderTypes()): obsBASE always takes VSPEC_MASK with the
			// diffuse texture as the specular mask, and beoBASE VLIGHT_MASK_EMISSIVE with it as the emissive mask, whether
			// specular / emissive are on or not.  oBASE gets VSPEC_MASK no other way (a specular mask leaves it VSPEC_BASIC),
			// and VLIGHT_MASK_EMISSIVE only with emissive on (a motif), so these come back as what they were...
			if( nShader == APE_oBASE ) {
				if( Shaders.SpecularName( Mtl.SpecShader ) == "VSPEC_MASK" ) {
					nShader = APE_obsBASE;
				} else if( Shaders.LightName( Mtl.LightShader ) == "VLIGHT_MASK_EMISSIVE" && !Mtl.HasEMotif ) {
					nShader = APE_beoBASE;
				}
			}

			ApeMaterial m = new ApeMaterial();
			for( int i = 0; i < 4; i++ ) {
				m.Layers.Add( new ApeLayer() );
			}
			// A two-layer lerp shader on a material of one layer (the art names the shader itself): pasm made one texture
			// instance and both layer registers point to it (gocc_prptk0, gomc_ghut00; in worlds too: Station 1 tess_grat01)...
			if( OneLayerLerp && (_bObjectMesh || OneLayerWorlds) && nLayers == 2 && !bEnvInLayer && Mtl.Layers[0] != null && Mtl.Layers[1] != null && Mtl.Layers[1].Offset == Mtl.Layers[0].Offset
				&& (Mtl.Layers[2] == null || (!_bObjectMesh && (nShader == APE_oBASE_LERP_tLAYER_ADD_rbENV || nShader == APE_oBASE_LERP_vLAYER_ADD_rbENV || nShader == APE_oBASE_LERP_pLAYER_ADD_rbENV))) ) {		// (in a world the third register holds the environment map there: Sneak 2's Corrosive in volume 35)
				nLayers = 1;
				OneLayerLerpCount++;
			}
			m.LayersUsed = (uint)nLayers;
			m.LODIndex = (ushort)nLOD;
			m.Commands.ShaderNum = nShader;
			for( int i = 0; i < nLayers; i++ ) {
				m.Layers[i].Commands.ShaderNum = nShader;
				m.Layers[i].Textured = 1;
			}

			ApeLayer Base = m.Layers[0];
			Base.Texnames[ApeLayer.TEXTURE_DIFFUSE] = _Tex( Mtl.Layers[0] );
			if( bEnvInLayer ) {
				// The environment map as the second layer's diffuse, as most of the art has it (pasm's "legacy" way; the
				// base layer's reflection slot compiles the same)...
				m.Layers[1].Texnames[ApeLayer.TEXTURE_DIFFUSE] = _Tex( Mtl.Layers[1] );
			} else if( nLayers == 2 ) {
				m.Layers[1].Texnames[ApeLayer.TEXTURE_DIFFUSE] = _Tex( Mtl.Layers[1] );
				// The lerp-and-reflect shaders have the environment map as a third texture, read from the base
				// layer's reflection slot...
				if( nShader == APE_oBASE_LERP_tLAYER_ADD_rbENV || nShader == APE_oBASE_LERP_vLAYER_ADD_rbENV || nShader == APE_oBASE_LERP_pLAYER_ADD_rbENV ) {
					Base.Texnames[ApeLayer.TEXTURE_ENVIRONMENT] = _Tex( Mtl.Layers[2] );
				}
			} else if( !_bObjectMesh && Mtl.Layers[2] != null && (nShader == APE_oBASE_LERP_tLAYER_ADD_rbENV || nShader == APE_oBASE_LERP_vLAYER_ADD_rbENV || nShader == APE_oBASE_LERP_pLAYER_ADD_rbENV) ) {
				Base.Texnames[ApeLayer.TEXTURE_ENVIRONMENT] = _Tex( Mtl.Layers[2] );
			}
			// The transparency mask (ZMASK): the texture whose alpha cuts or blends the surface (pasm's default is the
			// diffuse texture, so only another texture needs naming)...
			if( Mtl.ZMask != null && Mtl.ZMask.Name != "" && !Mtl.ZMask.Name.Equals( Base.Texnames[ApeLayer.TEXTURE_DIFFUSE], StringComparison.OrdinalIgnoreCase ) ) {
				Base.Texnames[ApeLayer.TEXTURE_ALPHA_MASK] = Mtl.ZMask.Name;
			}
			if( bDetail && Mtl.DetailMap != null ) {
				Base.Texnames[ApeLayer.TEXTURE_DETAIL] = Mtl.DetailMap.Name;
				m.Commands.DetailTile = Mtl.DetailTile;
				Base.Commands.DetailTile = Mtl.DetailTile;
			}
			if( Mtl.EMask != null ) {
				Base.Texnames[ApeLayer.TEXTURE_EMISSIVE_MASK] = Mtl.EMask.Name;
			}
			if( Mtl.SMask != null ) {
				Base.Texnames[ApeLayer.TEXTURE_SPECULAR_MASK] = Mtl.SMask.Name;
			}
			if( Mtl.BumpMap != null ) {
				Base.Texnames[ApeLayer.TEXTURE_BUMP] = Mtl.BumpMap.Name;
				m.Commands.BumpTile = Mtl.BumpTile;
				Base.Commands.BumpTile = Mtl.BumpTile;
			}

			// Wrap (CFTexInst::FLAG_WRAP_S/T came from the layer's tiling)...
			for( int i = 0; i < nLayers; i++ ) {
				XbTexRef Ref = Mtl.Layers[i];
				if( Ref != null ) {
					m.Layers[i].TileU = (byte)((Ref.InstFlags & 1) != 0 ? 1 : 0);
					m.Layers[i].TileV = (byte)((Ref.InstFlags & 2) != 0 ? 1 : 0);
					// The layer's ID: 0-127 the artist's (kept), 128-254 automatic (pasm numbers each 128+ ID itself from
					// 128 on: ApeToKongFormat.cpp; the art writes 128), 255 none.  pasm only makes a layer's scroll /
					// flip / rotation when it has an ID (MLMaterial::AddLayer())...
					// The compiled ID as is: pasm merges identical materials first, then numbers each layer with an
					// ID over 127 from 128 in segment / material order (ApeToKongFormat.cpp), so distinct numbers
					// mean the art's values differed (which kept the materials apart); writing them all as 128 made
					// them identical and pasm merged them.  Kept distinct, pasm renumbers them the same way...
					m.Layers[i].Commands.ID = (byte)Ref.LayerID;
					// A later layer with no ID entry of its own (TexLayerIDIndex 255) showing layer 0's ID only echoes
					// it (godm_forc1's environment layer): the art gave it none, else pasm numbers it apart...
					// (Automatic IDs only: a manual one, under 128, pasm keeps as written: trmctank_01's #11 layers)
					if( i > 0 && Ref.LayerID != 255 && Ref.LayerID >= 128 && i < Mtl.TexLayerIDIndex.Length && Mtl.TexLayerIDIndex[i] == 255
						&& Mtl.Layers[0] != null && Mtl.Layers[0].LayerID == Ref.LayerID ) {
						m.Layers[i].Commands.ID = 255;
					}
				}
			}

			// Colors: emissive and specular are "on" when there's a motif for them...
			if( Mtl.HasEMotif ) {
				Base.SelfIllumRGB = new Vec3( Mtl.EMotif.R, Mtl.EMotif.G, Mtl.EMotif.B );
				m.Commands.UseEmissiveColor = 1;
				m.Commands.EmissiveMotifID = Mtl.EMotif.Motif;
			}
			// Specular is on (shininess > 0) exactly when pasm wrote a specular motif (MLMaterial::CopyLightShaderMSR());
			// its color is the specular color times the shine strength, the exponent the shininess...
			if( Mtl.HasSMotif ) {
				Base.Shininess = Mtl.SpecExp > 0 ? Mtl.SpecExp : 1.0f;
				Base.ShinStr = 1.0f;
				Base.SpecularRGB = new Vec3( Mtl.SMotif.R, Mtl.SMotif.G, Mtl.SMotif.B );
				m.Commands.UseSpecularColor = 1;
				m.Commands.SpecularMotifID = Mtl.SMotif.Motif;
			}

			// The base layer's alpha multiplier: pasm stores it as the environment motif's color (all four channels)...
			if( Mtl.HasEnvMotif ) {
				Base.UnitAlphaMultiplier = Mtl.EnvMotif.R;
			}
			if( Mtl.HasDMotif ) {
				Base.DiffuseRGB = new Vec3( Mtl.DMotif.R, Mtl.DMotif.G, Mtl.DMotif.B );
				if( Mtl.DMotif.Motif != 0 || Mtl.DMotif.R != 1 || Mtl.DMotif.G != 1 || Mtl.DMotif.B != 1 ) {
					m.Commands.UseDiffuseColor = 1;
					m.Commands.DiffuseMotifID = Mtl.DMotif.Motif;
				}
			}

			// The environment map in the base layer's environment slot: pasm's environment texture always takes layer
			// 0's ID (MLMaterial.cpp), with no ID entry of its own, so an environment texture showing layer 0's automatic
			// ID without an entry came from that slot with one layer used (godm_forc1, gormpdual); as a second layer pasm
			// would number it apart.  (Manual IDs rebuild the same either way: the tank's #11 layers.)
			// The material's texture instances decide it where they can (_EnvKind(); UNPASM_ENVLEGACY=1: the IDs alone, as
			// before)...
			string sEnvSlot = null;
#if LMTOOLS
			int nEnvKind = bEnvInLayer && !_bEnvLegacy ? _EnvKind( Mesh, Mtl, out sEnvSlot ) : 0;
#else
			int nEnvKind = bEnvInLayer ? _EnvKind( Mesh, Mtl, out sEnvSlot ) : 0;
#endif
			if( nEnvKind == 2 && sEnvSlot != null ) {
				Base.Texnames[ApeLayer.TEXTURE_ENVIRONMENT] = sEnvSlot;
			}
			if( nLayers == 2 && (nEnvKind == 1 || (nEnvKind == 0 && (bEnvInLayer || nShader == APE_LIQUID_LAYER_ENV) && Mtl.Layers[0] != null && Mtl.Layers[1] != null
				&& Mtl.Layers[0].LayerID != 255 && Mtl.Layers[0].LayerID >= 128 && Mtl.Layers[1].LayerID == Mtl.Layers[0].LayerID
				&& Mtl.TexLayerIDIndex.Length > 1 && Mtl.TexLayerIDIndex[1] == 255)) ) {
				Base.Texnames[ApeLayer.TEXTURE_ENVIRONMENT] = _Tex( Mtl.Layers[1] );
				m.Layers[1] = new ApeLayer();
				nLayers = 1;
				m.LayersUsed = 1;
			}

			// A one-layer material with a texture instance in its block that no register points to.  Measured in this pasm
			// (meshwork\a2\sv: every shader number, the environment slot filled / a second layer used): the liquid shaders
			// of one layer make it from the base layer's environment slot (gorrwater's demorefl); any other one-layer
			// shader makes it from a second layer the art has in use, which the shader never draws (gorrgrate01's
			// temc_ref03).  In worlds too (Rocket 1)...
			if( EnvSlotUnused && (_bObjectMesh || LooseInWorlds) && nLayers == 1 && !bEnvInLayer && Base.Texnames[ApeLayer.TEXTURE_ENVIRONMENT] == "" ) {
				XbTexRef Loose = _LooseTexInst( Mesh, Mtl );
				if( Loose != null ) {
					if( nShader == APE_LIQUID_ENV || nShader == APE_LIQUID_MOLTEN_1LAYER ) {
						Base.Texnames[ApeLayer.TEXTURE_ENVIRONMENT] = Loose.Name;
					} else {
						ApeLayer Second = m.Layers[1];
						Second.Textured = 1;
						Second.Texnames[ApeLayer.TEXTURE_DIFFUSE] = Loose.Name;
						Second.TileU = (byte)((Loose.InstFlags & 1) != 0 ? 1 : 0);
						Second.TileV = (byte)((Loose.InstFlags & 2) != 0 ? 1 : 0);
						Second.Commands.ShaderNum = nShader;
						Second.Commands.ID = (byte)Loose.LayerID;
						m.LayersUsed = 2;
					}
					EnvSlotUnusedCount++;
				}
			}

			// Texture animation (FMeshTexLayerID_t, by the layer's ID)...
			for( int i = 0; i < nLayers; i++ ) {
				XbTexRef Ref = Mtl.Layers[i];
				if( Ref == null || Ref.LayerID == 255 ) {
					continue;
				}
				// The material's own entry (FMeshMaterial_t's TexLayerIDIndex): materials can share an ID with
				// different animation each (gfd_respwn1's three #1 layers), so not the first entry with the ID...
				int nEntry = i < Mtl.TexLayerIDIndex.Length ? Mtl.TexLayerIDIndex[i] : 255;
				XbTexLayerID ID = nEntry < Mesh.TexLayerIDs.Count && Mesh.TexLayerIDs[nEntry].ID == Ref.LayerID ? Mesh.TexLayerIDs[nEntry]
					: Mesh.TexLayerIDs.FirstOrDefault( t => t.ID == Ref.LayerID );
				if( ID == null ) {
					continue;
				}
				ApeCommands c = m.Layers[i].Commands;
				if( (ID.Flags & 0x01) != 0 ) {
					c.DeltaUPerSec = ID.ScrollS;
					c.DeltaVPerSec = ID.ScrollT;
				}
				if( (ID.Flags & 0x02) != 0 && ID.FlipPageCount > 0 ) {
					c.NumTexFrames = (uint)ID.FlipPageCount;
					// pasm stores (u8)(1 / (fps * (1/60))), truncated (MLMaterial.cpp 615-625): 60 / N comes back a hair under N and
					// truncates to N - 1, so aim a hundredth of a frame above N...
					c.FramesPerSec = ID.FramesPerFlip > 0 ? (float)(60.0 / (ID.FramesPerFlip + 0.01)) : 0;
				}
				if( ID.RotationPerSec != 0 ) {
					c.UVRotationPerSec = ID.RotationPerSec;
					c.RotateU = ID.RotAnchorU / 255.0f;
					c.RotateV = ID.RotAnchorV / 255.0f;
				}
			}

			// Flags (FMESH_MTLFLAG_* back to APE_MAT_FLAGS_* and the layer flags above them)...
			uint nFlags = 0;
			if( (Mtl.MtlFlags & 0x0004) != 0 ) nFlags |= 0x08;			// ZWRITE_ON
			if( (Mtl.MtlFlags & 0x0008) != 0 ) nFlags |= 0x10;			// DO_NOT_TINT
			if( (Mtl.MtlFlags & 0x0010) != 0 ) nFlags |= 0x100;			// DO_NOT_CAST_SHADOWS
			if( (Mtl.MtlFlags & 0x0020) != 0 ) nFlags |= 0x200;			// INVERT_EMISSIVE_MASK
			if( (Mtl.MtlFlags & 0x0040) != 0 ) nFlags |= 0x400;			// ANGULAR_EMISSIVE
			if( (Mtl.MtlFlags & 0x0080) != 0 ) nFlags |= 0x800;			// ANGULAR_TRANSLUCENCY
			if( (Mtl.MtlFlags & 0x0100) != 0 ) nFlags |= 0x1000;		// NO_ALPHA_SCROLL
			m.Flags = nFlags;
			m.Commands.Flags = (byte)(nFlags & 0xff);
			if( (Mtl.MtlFlags & 0x0001) != 0 ) {
				m.Commands.NoColl = 1;
				m.Commands.CollMask = 0;
			}
			// *order (any order number): pasm keeps only "render last" (FMESH_MTLFLAG_RENDER_LAST)...
			if( (Mtl.MtlFlags & 0x0002) != 0 ) {
				m.Commands.OrderNum = 1;
			}
			// The affect angle: pasm stores cos( angle / 2 ) (and 0 for a translucency angle of 180)...
			if( (Mtl.MtlFlags & 0x00c0) != 0 && Mtl.AffectAngle >= -1 && Mtl.AffectAngle <= 1 ) {
				m.AffectAngle = (ushort)Math.Round( 2.0 * Math.Acos( Mtl.AffectAngle ) * 180.0 / Math.PI );
			}
			m.Commands.ZTugValue = (uint)Mtl.DepthBias;
			m.Commands.Tint = Mtl.Tint;
			Base.Commands = _CopyCommands( m.Commands, Base.Commands );

			// The shipped lightmap (unpasm's extension, which pasm doesn't read): its name in the base layer's last
			// spare texture slot (APE_LAYER_TEXTURE_UNUSED_1); its UVs are each vertex's UV set 3...
			if( KeepLightMaps && Mtl.LightMaps.Count > 0 && Mtl.LightMaps[0].Tex != null ) {
				Base.Texnames[LIGHTMAP_SLOT] = Mtl.LightMaps[0].Tex.Name;
			}
			return m;
		}

		// The material-level commands also go on the base layer (the exporter fills both)...
		static ApeCommands _CopyCommands( ApeCommands From, ApeCommands Layer ) {
			ApeCommands c = new ApeCommands();
			c.ShaderNum = From.ShaderNum; c.OrderNum = From.OrderNum;
			c.EmissiveMotifID = From.EmissiveMotifID; c.SpecularMotifID = From.SpecularMotifID; c.DiffuseMotifID = From.DiffuseMotifID;
			c.UseEmissiveColor = From.UseEmissiveColor; c.UseSpecularColor = From.UseSpecularColor; c.UseDiffuseColor = From.UseDiffuseColor;
			c.ZTugValue = From.ZTugValue; c.NoColl = From.NoColl; c.CollMask = From.CollMask; c.Flags = From.Flags;
			c.Tint = From.Tint; c.BumpTile = From.BumpTile; c.DetailTile = From.DetailTile;
			c.ID = Layer.ID; c.DeltaUPerSec = Layer.DeltaUPerSec; c.DeltaVPerSec = Layer.DeltaVPerSec;
			c.NumTexFrames = Layer.NumTexFrames; c.FramesPerSec = Layer.FramesPerSec;
			c.UVRotationPerSec = Layer.UVRotationPerSec; c.RotateU = Layer.RotateU; c.RotateV = Layer.RotateV;
			return c;
		}

		// (from its saved order when there is one that is right for it, MeshOrders.cs; else searched)
		public static ApeFile Mesh( XbMesh Mesh, out string sAid ) {
			ApeFile f = MeshOrders.Replay( Mesh, out sAid );
			if( f == null ) { f = _MeshOf( Mesh, out sAid ); f = _SiblingPass( Mesh, f, ref sAid ); }
			_KeptEnd( Mesh );
			Prof.Dump( Mesh.Name );
			return f;
		}

		// The mesh with nothing searched: every display list in its compiled order, the positions and normals by the plain
		// transform.  What the saved orders are the difference from (MeshOrders.cs); PlainDone() after it...
		static bool _bPlain;
		class _PlainList { public XbCluster C; public List<uint[]> Tris; }		// (a display list's triangles as .ape vertices, in Triangles( C )'s order)
		static List<_PlainList> _PlainLists = new List<_PlainList>();
		public static ApeFile PlainMesh( XbMesh Mesh, out string sAid ) {
			PlainDone();
			int[] an = { ColorNudges, OrphansUncovered, FlipsWritten, FlipsLeft, FacesKeptApart, CopiesWritten };
			_bPlain = true;
			try {
				return _MeshOf( Mesh, out sAid );
			} finally {
				_bPlain = false;
				ColorNudges = an[0]; OrphansUncovered = an[1]; FlipsWritten = an[2]; FlipsLeft = an[3]; FacesKeptApart = an[4]; CopiesWritten = an[5];
			}
		}
		public static int PlainLists { get { return _PlainLists.Count; } }
		public static void PlainDone() {
			_PlainLists.Clear();
			_SegCtxs.Clear();
			_FitSegs.Clear();
			_FinalOrder.Clear();
		}
		// What is right in f, the plain mesh with an order put in: the display lists the stripper draws as compiled, the
		// materials whose average position comes out as compiled, the spheres (each segment's, the header's)...
		public static int[] PlainRight( XbMesh Mesh, ApeFile f ) {
			int nLists = 0;
			_FinalOrder.Clear();
			if( f.Segments.Count == Mesh.Segs.Count ) {
				foreach( _PlainList L in _PlainLists ) {
					List<int[]> VBTris = Mesh.Triangles( L.C );
					Dictionary<uint, int> ToVB = new Dictionary<uint, int>();
					for( int t = 0; t < VBTris.Count; t++ ) for( int k = 0; k < 3; k++ ) ToVB[L.Tris[t][k]] = VBTris[t][k];
					Func<IEnumerable<uint[]>, string> Key = T => string.Join( ";", T.Select( t => string.Join( ",", t.OrderBy( n => n ) ) ).OrderBy( x => x, StringComparer.Ordinal ) );
					string sKey = Key( L.Tris );
					ApeSegment g = f.Segments[L.C.Seg];
					foreach( ApeMaterial m in g.Materials ) {
						if( m.NumIndices != VBTris.Count * 3 ) continue;
						List<uint[]> T = MeshOrders.TrisOf( g, m );
						if( Key( T ) != sKey ) continue;
						List<int[]> P = T.Select( t => t.Select( n => ToVB[n] ).ToArray() ).ToList();
						if( StripOrder.DrawsAs( P, VBTris.Take( L.C.ListTriCount ).ToList(), VBTris.Skip( L.C.ListTriCount ).ToList() ) ) nLists++;
						_FinalOrder[L.C] = P;
						break;
					}
				}
			}
			int nMtls = Mesh.Materials.Count( m => m.Clusters.Count > 0 && _MtlSumRight( Mesh, m, null, null ) == 1 );
			return new[] { nLists, nMtls, SphereFit.RightSpheres( Mesh, _FitSegs ) };
		}

		static ApeFile _MeshOf( XbMesh Mesh, out string sAid ) {
			ApeFile f = new ApeFile();
			f.Name = Mesh.Name;
			f.WorldFile = 0;

			// Bones...
			for( int b = 0; b < Mesh.Bones.Count; b++ ) {
				XbBone x = Mesh.Bones[b];
				ApeBone Bone = new ApeBone();
				Bone.Name = x.Name;
				Bone.Index = (uint)b;
				Bone.Parent = x.Parent;
				Bone.Flags = (uint)((x.Flags & 0x01) != 0 ? 1 : 0);		// FMESH_BONEFLAG_VOIDBONE -> APE_BONE_FLAG_NOT_USED
				Bone.ModelToBone = x.ModelToBone;
				Bone.Children.AddRange( x.Children );
				f.Bones.Add( Bone );
			}

			// Lights...
			foreach( XbLight x in Mesh.Lights ) {
				f.Lights.Add( Light( x, x.ParentBone >= 0 && x.ParentBone < Mesh.Bones.Count ? Mesh.Bones[x.ParentBone].Name : "", true ) );
			}
			if( !_bPlain ) _BoxSides( Mesh );
			_bObjectMesh = true;
			int nCollLOD;
#if LMTOOLS
			_ResumeOpen( Mesh );
#endif
			_CopySeatOrders.Clear();
			try {
				_MtlPlaces.Clear(); _MtlAlike.Clear();
				Prof.In( "segments" );
				nCollLOD = DecompileSegments( Mesh, f );
				Prof.Out();
			} finally {
				_bObjectMesh = false;
			}
			sAid = _MeshAid( Mesh, nCollLOD );
			_afBoxCur = null;
			_SegBoxCur.Clear();
			_NoDrawPackets.Clear();
			if( _bPlain ) {
				int[] anPlain = BoneOrder.Solve( Mesh );
				if( anPlain != null ) BoneOrder.Apply( f, anPlain );
				return f;
			}
#if LMTOOLS
			if( _Given == null ) _ResumeRest( Mesh, f );		// (_SiblingPass's second time: its orders, not the file's)
			if( _ResumeApe == null )
#endif
			{ Prof.In( "twinpass" ); if( TwinCarry && _Given == null ) _TwinPass( Mesh ); Prof.Out(); }
			_TwinSolved.Clear(); _TwinLeft.Clear();
			_ShapeSolved.Clear(); _ShapeLeft.Clear();
			_SibSolved.Clear(); _SibLeft.Clear();
#if LMTOOLS
			if( _ResumeApe == null ) {
#endif
			Prof.In( "mtlsum" );
			if( MultiSum && _SegCtxs.Count > 0 && _Given == null ) _MaterialSumPass( Mesh );
			Prof.Out(); Prof.In( "mtljoint" );
			if( MultiSum && MtlJoint && _SegCtxs.Count > 0 && _Given == null ) _MaterialJointPass( Mesh );
			Prof.Out();
#if LMTOOLS
			}
#endif
			// (copies of a triangle put where pasm's lightmap clusters give the master's lightmap UVs: PasmLmUV.PlaceCopies)
			if( !KeepLightMaps && !Mesh.GameCube ) PasmLmUV.PlaceCopies( f, Mesh );
			// (the rigid segments' positions for their spheres, last: SphereFit.cs)
			if( _CopySeatOrders.Count > 0 ) _CopySeatSums( Mesh, _SegCtxs );
			if( PacketSeat && !KeepLightMaps && !Mesh.GameCube ) _PacketSeatPass( Mesh, _SegCtxs );
			Prof.In( "fit" );
			_FitSpheresAndLightmapUVs( Mesh, f );
			Prof.Out(); Prof.In( "combo" );
			// (what is still off: lists' orders by many legal changes at once: ComboOrder.cs)
			_ComboFinish( Mesh, f, _SegCtxs );
			Prof.Out();
			_SegCtxs.Clear();
			_FitSegs.Clear();
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_MTLDIAG" ) != null ) {
				for( int nM = 0; nM < Mesh.Materials.Count; nM++ ) {
					XbMaterial m = Mesh.Materials[nM];
					if( m.Clusters.Count < 2 ) continue;
					MtlSumDiag = true;
					int n = _MtlSumRight( Mesh, m, null, null );
					MtlSumDiag = false;
					Console.WriteLine( "  mtldiag: {0} mtl {1}: {2} lists ({3}): {4}", Mesh.Name, nM, m.Clusters.Count, string.Join( " ", m.Clusters.Select( c => "s" + c.Seg + "L" + c.LOD + ":" + Mesh.Triangles( c ).Count + (_FinalOrder.ContainsKey( c ) ? "" : c.StripCount == 0 && c.ListTriCount < 12 ? "=" : "?") ) ), n == 1 ? "RIGHT" : n == 2 ? "box" : n == 0 ? "not" : "unknown" );
				}
			}
			if( Environment.GetEnvironmentVariable( "UNPASM_MTLEMU" ) != null ) {
				// (every material: our sum as _MtlSumRight takes it, against the .ape as written, summed as pasm does)
				for( int nM = 0; nM < Mesh.Materials.Count; nM++ ) {
					MtlSumDiag = true;
					int n = _MtlSumRight( Mesh, Mesh.Materials[nM], null, null );
					MtlSumDiag = false;
					Console.WriteLine( "  mtlemu: {0} mtl {1}: {2}", Mesh.Name, nM, n );
					foreach( XbCluster c in Mesh.Materials[nM].Clusters ) {
						List<int[]> L = _KnownOrder( Mesh, c );
						if( L == null ) continue;
						foreach( int[] t in L ) Console.WriteLine( "  mtlemuv: {0} {1}", nM, string.Join( " ", t.Select( i => { Vec3 p = _VPos( Mesh, c.VB, i ); return p.X.ToString( "R" ) + "," + p.Y.ToString( "R" ) + "," + p.Z.ToString( "R" ); } ) ) );
					}
				}
				for( int nS = 0; nS < f.Segments.Count; nS++ ) foreach( ApeMaterial am in f.Segments[nS].Materials ) for( int k = (int)am.FirstIndex; k + 2 < am.FirstIndex + am.NumIndices; k += 3 )
					Console.WriteLine( "  mtlemua: {0} {1}", f.Segments[nS].Materials.IndexOf( am ), string.Join( " ", new[] { 0, 1, 2 }.Select( j => { Vec3 p = f.Segments[nS].Verts[(int)f.Segments[nS].Indices[k + j]].Pos; return p.X.ToString( "R" ) + "," + p.Y.ToString( "R" ) + "," + p.Z.ToString( "R" ); } ) ) );
				for( int nS = 0; nS < f.Segments.Count; nS++ ) {
					ApeSegment Seg = f.Segments[nS];
					for( int nM = 0; nM < Seg.Materials.Count; nM++ ) {
						ApeMaterial am = Seg.Materials[nM];
						float fX = 0, fY = 0, fZ = 0;
						int n = 0;
						for( int k = (int)am.FirstIndex; k < am.FirstIndex + am.NumIndices; k++ ) { Vec3 p = Seg.Verts[(int)Seg.Indices[k]].Pos; fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); n++; }
						if( n == 0 ) continue;
						float fI = (float)(1f / (float)n);
						Console.WriteLine( "  mtlemu: {0} ape seg {1} mtl {2}: {3} corners {4:R},{5:R},{6:R}", Mesh.Name, nS, nM, n, (float)(fX * fI), (float)(fY * fI), (float)(fZ * fI) );
					}
				}
			}
#endif
			_FinalOrder.Clear();
			// The bones back in the order the exporter wrote them (BoneOrder.cs: pasm's skeleton index array follows it)...
			int[] anWritten = BoneOrder.Solve( Mesh );
			if( anWritten != null ) {
				BoneOrder.Apply( f, anWritten );
			}
			return f;
		}

		// The rigid segments' positions for their spheres (SphereFit.cs) and, where pasm made the mesh's lightmap UVs, for those:
		// pasm makes them from segment 0's model-space positions (PasmLmUV.cs), so of the floats that give a vertex's bone-space
		// position the one that gives the master's UVs is taken, and held while the spheres are fitted.  Kept where every sphere
		// that came out right without it still does and more vertices give the master's UVs; else the positions of the fit
		// without it (--nolmuvfit: always)...
		static void _FitSpheresAndLightmapUVs( XbMesh Mesh, ApeFile f ) {
			if( !PasmLmUV.Fit || KeepLightMaps || Mesh.GameCube || _FitSegs.Count == 0 || !PasmLmUV.Has( Mesh ) ) {
				SphereFit.Fit( Mesh, _FitSegs );
				return;
			}
			Func<Vec3[][]> Snap = () => f.Segments.Select( g => g.Verts.Select( v => v.Pos ).ToArray() ).ToArray();
			Action<Vec3[][]> Put = a => { for( int s = 0; s < a.Length; s++ ) for( int i = 0; i < a[s].Length; i++ ) f.Segments[s].Verts[i].Pos = a[s][i]; };
			Vec3[][] Was = Snap();
			SphereFit.Fit( Mesh, _FitSegs );
			int nSph0 = SphereFit.RightSpheres( Mesh, _FitSegs );
			PasmLmUV.Pin( f, Mesh );
			int nLM0 = PasmLmUV.Right;
			PasmLmUV.Unpin();
			if( PasmLmUV.Wrong == 0 ) return;
			Vec3[][] Plain = Snap();
			Put( Was );
			int nLeft;
			int nMoved = PasmLmUV.FitPositions( f, Mesh, out nLeft );
			bool bKeep = false;
			int nSph = 0, nLM = 0;
			if( nMoved > 0 ) {
				PasmLmUV.Pin( f, Mesh );
				SphereFit.Allow = PasmLmUV.Allows;
				try {
					SphereFit.Fit( Mesh, _FitSegs );
				} finally {
					SphereFit.Allow = null;
					PasmLmUV.Unpin();
				}
				nSph = SphereFit.RightSpheres( Mesh, _FitSegs );
				PasmLmUV.Pin( f, Mesh );
				nLM = PasmLmUV.Right;
				PasmLmUV.Unpin();
				bKeep = nSph >= nSph0 && nLM > nLM0;
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_LMUVDIAG" ) != null ) Console.WriteLine( "  lmuvfit: {0}: spheres right {1} -> {2}, vertices with the master's lightmap UVs {3} -> {4} ({5} moved, {6} left): {7}", Mesh.Name, nSph0, nSph, nLM0, nLM, nMoved, nLeft, bKeep ? "kept" : "not kept" );
#endif
			if( bKeep ) { PasmLmUV.Fitted++; return; }
			PasmLmUV.FitLeft++;
			Put( Plain );
		}

		// An FLightInit_t back to an ApeLight_t (the inverse of KongToVisFile.cpp's light conversion for a world's lights, and
		// of MLMesh_Light.h's for an object mesh's: there LIGHT_SELF becomes LIGHT_ATTACHED and OBJ_DONT_LIGHT_TERRAIN becomes
		// NOLIGHT_TERRAIN, so the world rule gave every object light that lights terrain LIGHT_SELF, and it lit its own mesh:
		// Glitch's headlamp on his dome)...
		public static ApeLight Light( XbLight x, string sParentBone, bool bObject = false ) {
			{
				ApeLight l = new ApeLight();
				l.Name = x.Name;
				l.Type = (uint)(x.Type == 0 ? 2 : x.Type == 1 ? 1 : x.Type == 2 ? 0 : 3);	// FLightType_e -> ApeLightType_e
				l.Sphere = x.Influence;
				l.Dir = x.Orientation.Front;
				l.Color = new Vec3( x.Motif.R, x.Motif.G, x.Motif.B );
				l.MotifID = x.Motif.Motif;
				l.Intensity = x.Intensity;
				l.SpotInner = x.SpotInner;
				l.SpotOuter = x.SpotOuter;
				l.CoronaScale = x.CoronaScale;
				l.Orientation = x.Orientation;
				l.CoronaTex = x.CoronaTex;
				l.PerPixelTex = x.PerPixelTex;
				l.LightID = (ushort)x.LightID;
				l.ParentBone = sParentBone;
				uint nFlags = 0;
				if( bObject ) {
					if( (x.Flags & 0x08) != 0 ) nFlags |= 0x0002;		// LIGHT_ATTACHED -> LIGHT_SELF
					if( (x.Flags & 0x10) != 0 ) nFlags |= 0x0004;		// NOLIGHT_TERRAIN -> OBJ_DONT_LIGHT_TERRAIN
				} else if( (x.Flags & 0x10) == 0 ) {
					nFlags |= 0x0002;								// !NOLIGHT_TERRAIN -> LIGHT_SELF
				}
				if( (x.Flags & 0x40000000) != 0 ) nFlags |= 0x0400;		// DYNAMIC_ONLY
				if( (x.Flags & 0x40) != 0 ) nFlags |= 0x0008;			// PER_PIXEL
				if( (x.Flags & 0x80) != 0 ) nFlags |= 0x0800;			// MESH_MUST_BE_PER_PIXEL
				if( (x.Flags & 0x200) != 0 ) nFlags |= 0x0020;			// LIGHTMAP_LIGHT
				if( (x.Flags & 0x400) != 0 ) nFlags |= 0x0080;			// CORONA (shares its bit with UNIQUE_LIGHTMAP)
				if( (x.Flags & 0x800) != 0 ) nFlags |= 0x0100;			// CORONA_PROXFADE
				if( (x.Flags & 0x2000) != 0 ) nFlags |= 0x0200;			// CAST_SHADOWS
				l.Flags = nFlags;
				return l;
			}
		}

		// The mesh's segments (render triangles split by material, LOD, two-sidedness and collision settings, and its
		// collision-only triangles) added to f.  Returns the collision LOD...
		public static int DecompileSegments( XbMesh Mesh, ApeFile f ) {
			// Lightmapped: a world's when the world is; an object mesh's when pasm made it with lightmap UVs (each lit
			// material then has a placeholder "black" lightmap register: KongToMLMesh.cpp)...
			bool bLightMapped = KeepLightMaps ? WorldLightMapped : Mesh.Materials.Any( x => x.LightMaps.Count > 0 );

			// Collision: each collision triangle's settings by its VB corners; the LOD pasm built collision from (the one
			// whose render triangles are in it); for other LODs, each material's usual settings there...
			// (Keyed both by its VB indices and by its corner positions: a render triangle finds its collision by its
			// indices first, then by position, except a *nocoll material's, whose collision is none: a decal lying on a
			// colliding surface has the surface's corners...)
			Dictionary<string, long> CollByTri = new Dictionary<string, long>();
			foreach( XbCollTri Tri in Mesh.CollTris ) {
				foreach( string sKey in new[] { _IdxKey( Tri.VB, Tri.Idx ), _TriKey( Mesh, Tri.VB, Tri.Idx ) } ) {
					if( !CollByTri.ContainsKey( sKey ) ) {
						CollByTri[sKey] = ((long)Tri.Mask << 16) | (long)Tri.Type;
					}
				}
			}
			// (And by its corner positions in order: pasm's collision always winds the other way round from the render
			// triangle it came from (MLMesh_Coll.cpp swaps corners 1 and 2), so a render triangle wound the same way as a
			// collision triangle on its corners didn't make it as drawn: either collision-only art, or a strip triangle
			// NvTriStrip drew flipped from the art's winding, whose collision it did make (gowk_dgate0, gohg_fuel02: one
			// container in retail; the flip search below puts those right when it finds an order).)
			Dictionary<string, long> CollOriented = new Dictionary<string, long>();
			foreach( XbCollTri Tri in Mesh.CollTris ) {
				string sKey = _OrientKey( Mesh, Tri.VB, new[] { Tri.Idx[0], Tri.Idx[2], Tri.Idx[1] } );
				if( !CollOriented.ContainsKey( sKey ) ) CollOriented[sKey] = ((long)Tri.Mask << 16) | (long)Tri.Type;
			}
			HashSet<string> ClaimedByFlip = new HashSet<string>();		// (collision triangles a render triangle written the art's way round makes)
			// (More collision triangles on a render triangle's corners than render triangles wound against them: the art
			// had copies of the triangle, which pasm made collision from before NvTriStrip dropped the copies from what's
			// drawn (grzazomba00): the copies are written too, and the stripper drops them again.)
			Dictionary<string, int> CollCountByKey = new Dictionary<string, int>(), RenderCountByKey = new Dictionary<string, int>();
			foreach( XbCollTri Tri in Mesh.CollTris ) {
				string sKey = _OrientKey( Mesh, Tri.VB, new[] { Tri.Idx[0], Tri.Idx[2], Tri.Idx[1] } );
				int n;
				CollCountByKey[sKey] = (CollCountByKey.TryGetValue( sKey, out n ) ? n : 0) + 1;
			}
			foreach( XbMaterial x in Mesh.Materials ) {
				foreach( XbCluster c in x.Clusters ) {
					foreach( int[] t in Mesh.Triangles( c ) ) {
						string sKey = _OrientKey( Mesh, c.VB, t );
						int n;
						RenderCountByKey[sKey] = (RenderCountByKey.TryGetValue( sKey, out n ) ? n : 0) + 1;
					}
				}
			}
			HashSet<string> CopiesDone = new HashSet<string>();
			HashSet<string> RenderOriented = new HashSet<string>();
			foreach( XbMaterial x in Mesh.Materials ) {
				foreach( XbCluster c in x.Clusters ) {
					foreach( int[] t in Mesh.Triangles( c ) ) RenderOriented.Add( _OrientKey( Mesh, c.VB, t ) );
				}
			}
			// (Every collision setting on each key: two render triangles on the same corners in two materials (an overlay:
			// grmgdead02's grunt) each made their own collision triangle, and each takes the setting its material has
			// on its other triangles, where only one collision triangle is on their corners.)
			Dictionary<string, List<long>> CollValues = new Dictionary<string, List<long>>();
			foreach( XbCollTri Tri in Mesh.CollTris ) {
				long v = ((long)Tri.Mask << 16) | (long)Tri.Type;
				foreach( string sKey in new[] { _IdxKey( Tri.VB, Tri.Idx ), _TriKey( Mesh, Tri.VB, Tri.Idx ), _OrientKey( Mesh, Tri.VB, new[] { Tri.Idx[0], Tri.Idx[2], Tri.Idx[1] } ) } ) {
					List<long> L;
					if( !CollValues.TryGetValue( sKey, out L ) ) CollValues[sKey] = L = new List<long>();
					if( !L.Contains( v ) ) L.Add( v );
				}
			}
			Dictionary<XbMaterial, long> MtlUsualSingle = new Dictionary<XbMaterial, long>();
			foreach( XbMaterial x in Mesh.Materials ) {
				Dictionary<long, int> Counts = new Dictionary<long, int>();
				foreach( XbCluster c in x.Clusters ) {
					foreach( int[] t in Mesh.Triangles( c ) ) {
						List<long> L;
						if( CollValues.TryGetValue( _OrientKey( Mesh, c.VB, t ), out L ) && L.Count == 1 ) { int n; Counts[L[0]] = (Counts.TryGetValue( L[0], out n ) ? n : 0) + 1; }
					}
				}
				if( Counts.Count > 0 ) MtlUsualSingle[x] = Counts.OrderByDescending( kv => kv.Value ).First().Key;
			}
			Func<XbMaterial, int, int[], long, bool> FindColl = null;
			long nFound = 0;
			// (set when the collision on a triangle's corners is wound its own way: nFlipColl is that collision's settings)
			bool bFlipped = false;
			long nFlipColl = 0;
			// (the materials with a render triangle on each key; a material lying wholly on another's triangles has no
			// setting of its own to go by, and takes the one the others on the key don't)
			Dictionary<string, List<XbMaterial>> KeyMtls = new Dictionary<string, List<XbMaterial>>();
			foreach( XbMaterial x in Mesh.Materials ) {
				foreach( XbCluster c in x.Clusters ) {
					foreach( int[] t in Mesh.Triangles( c ) ) {
						foreach( string sKey in new[] { _OrientKey( Mesh, c.VB, t ), _IdxKey( c.VB, t ), _TriKey( Mesh, c.VB, t ) } ) {
							List<XbMaterial> L;
							if( !KeyMtls.TryGetValue( sKey, out L ) ) KeyMtls[sKey] = L = new List<XbMaterial>();
							if( !L.Contains( x ) ) L.Add( x );
						}
					}
				}
			}
			Func<XbMaterial, string, bool> Choose = ( Mtl, sKey ) => {
				List<long> L;
				long u;
				if( !CollValues.TryGetValue( sKey, out L ) || L.Count < 2 ) return true;
				if( MtlUsualSingle.TryGetValue( Mtl, out u ) && L.Contains( u ) ) {
					nFound = u;
					return true;
				}
				List<XbMaterial> Others;
				if( KeyMtls.TryGetValue( sKey, out Others ) ) {
					HashSet<long> Used = new HashSet<long>( Others.Where( o => o != Mtl && MtlUsualSingle.ContainsKey( o ) ).Select( o => MtlUsualSingle[o] ) );
					List<long> Left = L.Where( v => !Used.Contains( v ) ).ToList();
					if( Left.Count > 0 ) nFound = Left[0];
				}
				return true;
			};
			FindColl = ( Mtl, nVB, Tri, nUnused ) => {
				bFlipped = false;
				bool bNoColl = (Mtl.MtlFlags & 0x0001) != 0;
				string sOrient = _OrientKey( Mesh, nVB, Tri );
				if( !bNoColl && CollOriented.TryGetValue( sOrient, out nFound ) ) return Choose( Mtl, sOrient );
				string sReverse = _OrientKey( Mesh, nVB, new[] { Tri[0], Tri[2], Tri[1] } );
				if( CollOriented.ContainsKey( sReverse ) && !CollOriented.ContainsKey( sOrient ) ) {
					bFlipped = !bNoColl;
					nFlipColl = CollOriented[sReverse];
					return false;
				}
				string sIdx = _IdxKey( nVB, Tri );
				if( CollByTri.TryGetValue( sIdx, out nFound ) ) return Choose( Mtl, sIdx );
				string sTri = _TriKey( Mesh, nVB, Tri );
				return !bNoColl && CollByTri.TryGetValue( sTri, out nFound ) && Choose( Mtl, sTri );
			};
			HashSet<string> RenderKeys = new HashSet<string>();
			Dictionary<int, int> CollHitsByLOD = new Dictionary<int, int>();
			Dictionary<int, Dictionary<long, int>> CollByMtl = new Dictionary<int, Dictionary<long, int>>();
			for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) {
				foreach( XbCluster Cluster in Mesh.Materials[nMtl].Clusters ) {
					foreach( int[] Tri in Mesh.Triangles( Cluster ) ) {
						RenderKeys.Add( _TriKey( Mesh, Cluster.VB, Tri ) );
						RenderKeys.Add( _IdxKey( Cluster.VB, Tri ) );
						long nColl;
						if( FindColl( Mesh.Materials[nMtl], Cluster.VB, Tri, 0 ) ) {
							nColl = nFound;
							int n;
							CollHitsByLOD[Cluster.LOD] = (CollHitsByLOD.TryGetValue( Cluster.LOD, out n ) ? n : 0) + 1;
							Dictionary<long, int> Counts;
							if( !CollByMtl.TryGetValue( nMtl, out Counts ) ) {
								CollByMtl[nMtl] = Counts = new Dictionary<long, int>();
							}
							Counts[nColl] = (Counts.TryGetValue( nColl, out n ) ? n : 0) + 1;
						}
					}
				}
			}
			int nCollLOD = CollHitsByLOD.Count > 0 ? CollHitsByLOD.OrderByDescending( p => p.Value ).First().Key : 0;

			// Each material's collision setting where it says so: its triangles at the collision LOD in rigid segments,
			// none (-1) for one not in collision there that was big enough to be.  Collision is part of what pasm
			// compares to merge materials, and retail materials span LODs (LOD masks), so the art set it once for all
			// LODs: the other LODs (and skinned segments, which get no collision) take this one...
			Dictionary<int, long> MtlCollUsual = new Dictionary<int, long>();
			if( Mesh.CollTris.Count > 0 ) {
				for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) {
					Dictionary<long, int> Counts = new Dictionary<long, int>();
					foreach( XbCluster Cluster in Mesh.Materials[nMtl].Clusters.Where( c => c.LOD == nCollLOD && Mesh.Segs[c.Seg].BoneMtxCount <= 1 ) ) {
						foreach( int[] Tri in Mesh.Triangles( Cluster ) ) {
							long nColl;
							bool bHit = FindColl( Mesh.Materials[nMtl], Cluster.VB, Tri, 0 );
							nColl = nFound;
							if( !bHit ) {
								Vec3 p0 = Mesh.GetVertex( Cluster.VB, Tri[0] ).Pos, p1 = Mesh.GetVertex( Cluster.VB, Tri[1] ).Pos, p2 = Mesh.GetVertex( Cluster.VB, Tri[2] ).Pos;
								float ax = p0.X - p1.X, ay = p0.Y - p1.Y, az = p0.Z - p1.Z, bx = p0.X - p2.X, by = p0.Y - p2.Y, bz = p0.Z - p2.Z;
								float cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
								if( cx * cx + cy * cy + cz * cz < 0.00001f || _MaybeTooSmall( Mesh, Cluster.VB, Tri ) ) {
									continue;		// (Too small to collide: says nothing)
								}
								nColl = -1;
							}
							int n;
							Counts[nColl] = (Counts.TryGetValue( nColl, out n ) ? n : 0) + 1;
						}
					}
					if( Counts.Count > 0 ) {
						MtlCollUsual[nMtl] = Counts.OrderByDescending( p => p.Value ).First().Key;
					}
				}
			}

			// Vertices no drawn or collision triangle uses: pasm put the vertices of NO_DRAW geometry without collision
			// in the VB, but no triangles (MLMesh_PC.cpp skips NO_DRAW materials), so a mesh (grdsgun_001) or a segment
			// can be only that.  Each run of them goes to the segment whose bound sphere holds it, as a NO_DRAW,
			// collisionless material: triangles through the run in order, so pasm adds them back in that order...
			// (Object meshes only: a world's volume meshes went through pasm's clipping, whose leftovers aren't art.)
			Dictionary<int, List<KeyValuePair<int, List<int>>>> OrphansBySeg = KeepLightMaps ? new Dictionary<int, List<KeyValuePair<int, List<int>>>>() : _OrphanRuns( Mesh );

			// Two-sided materials: pasm doubled a whole material (two-sidedness is part of its identity), so a compiled
			// material was two-sided when every triangle of it, in every segment and LOD, pairs with a reversed copy
			// (and it has no strips: pasm never stripped a two-sided one).  A segment whose part of a one-sided
			// material happens to be all back-to-back faces stays as it is...
			Dictionary<int, bool> MtlTwoSided = new Dictionary<int, bool>();
			for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) {
				bool bAll = Mesh.Materials[nMtl].Clusters.Count > 0;
				foreach( var Group in Mesh.Materials[nMtl].Clusters.GroupBy( c => new { c.Seg, c.LOD } ) ) {
					if( Group.Any( c => c.StripCount > 0 ) ) {
						bAll = false;
						break;
					}
					List<ApeVert> Verts = new List<ApeVert>();
					List<uint[]> Tris = new List<uint[]>();
					Dictionary<long, int> Map = new Dictionary<long, int>();
					foreach( XbCluster c in Group ) {
						foreach( int[] t in Mesh.Triangles( c ) ) {
							uint[] an = new uint[3];
							for( int k = 0; k < 3; k++ ) {
								long nKey = ((long)c.VB << 32) | (uint)t[k];
								int n;
								if( !Map.TryGetValue( nKey, out n ) ) {
									XbMesh.Vertex x = Mesh.GetVertex( c.VB, t[k] );
									ApeVert v = new ApeVert();
									v.Pos = x.Pos;
									v.Norm = x.Norm;
									v.U[0] = x.U[0]; v.V[0] = x.V[0];
									Map[nKey] = n = Verts.Count;
									Verts.Add( v );
								}
								an[k] = (uint)n;
							}
							Tris.Add( an );
						}
					}
					bool[] abUnused;
					if( Tris.Count == 0 || _FoldTwoSided( Verts, Tris, out abUnused ).Count * 2 != Tris.Count ) {
						bAll = false;
						break;
					}
				}
				MtlTwoSided[nMtl] = bAll;
			}

			// Which compiled materials each decompiled material (less its indices and LOD) came from...
			Dictionary<string, List<int>> MaterialOwners = new Dictionary<string, List<int>>();

			// Vertices pasm kept apart that came out the same (in a VB without lightmap UVs): their art colors differed by
			// less than a step of 1/255 (pasm welds on the float colors, then truncates them to bytes).  Each copy after
			// the first gets a colour a fraction of a step up, so they stay apart and come out the same...
			Dictionary<long, float> ColorNudge = _ColorNudges( Mesh );

			// Segments: each compiled segment's clusters, by material and LOD...
			HashSet<long> PrevSegVerts = new HashSet<long>();		// (the VB vertices earlier segments use: SegMtlOrder)
			for( int s = 0; s < Mesh.Segs.Count; s++ ) {
				XbSeg Seg = Mesh.Segs[s];
				bool bRigid = Seg.BoneMtxCount <= 1;
				int nSegBone = Seg.BoneMtxIndex[0] < Mesh.Bones.Count ? Seg.BoneMtxIndex[0] : -1;
				ApeSegment Ape = new ApeSegment();
				Ape.Name = (bRigid && nSegBone >= 0) ? Mesh.Bones[nSegBone].Name : (Seg.BoneMtxCount == 0 ? Mesh.Name : "skin" + s);
				Ape.Skinned = (uint)(Mesh.Bones.Count > 0 ? 1 : 0);
				Dictionary<long, int> VertMap = new Dictionary<long, int>();
				HashSet<string> TrisSeen = new HashSet<string>();		// (the segment's drawn triangles' vertex sets)
				List<_Redo> Redos = new List<_Redo>();		// (its display lists whose order was searched: _SegmentSum)
				Dictionary<ApeMaterial, int> UnitMtl = new Dictionary<ApeMaterial, int>();		// (each drawn material written: its compiled material)
				Func<int, int, int> ApeVertex = ( nVB, nIdx ) => {
					long nKey = ((long)nVB << 32) | (uint)nIdx;
					int nVert;
					if( !VertMap.TryGetValue( nKey, out nVert ) ) {
						nVert = Ape.Verts.Count;
						VertMap[nKey] = nVert;
						ApeVert v = _Vert( Mesh, Mesh.GetVertex( nVB, nIdx ), Seg, bRigid, nSegBone, PrevSegVerts.Contains( nKey ) );
						float fNudge;
						if( ColorNudge.TryGetValue( nKey, out fNudge ) ) _NudgeColor( v, fNudge );
						Ape.Verts.Add( v );
					}
					return nVert;
				};

				for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) {
					XbMaterial Mtl = Mesh.Materials[nMtl];
					uint nLMFlags = _LightMapFlags( Mesh, Mtl, bLightMapped ), nExtra;
					bool bVertRad;
					bool bStoredVertRad = false;
					if( nLMFlags != 0 && VertRadOverride != null && VertRadOverride.TryGetValue( Mtl, out bVertRad ) ) { nLMFlags = bVertRad ? (MAT_VERT_RADIOSITY | MAT_DO_NOT_LM) : MAT_DO_NOT_LM; bStoredVertRad = true; }
					// (the two tests: all grey off the floor, or every triangle under it: not vertex radiosity; some under it: split)
					HashSet<string> UnderKeys = null;
					int[] anVrFloor = null;
					bool bRulePaint = false, bRuleVr = false;
					if( VrRule && KeepLightMaps && VrFloor != null && nLMFlags != 0 ) {
						int nPainted, nRuleTris;
						bool bVr = VrRuleOf( Mesh, Mtl, VrFloor.For( Mtl ), out nPainted, out nRuleTris );
						if( bStoredVertRad && nPainted == 0 ) bVr = (nLMFlags & MAT_VERT_RADIOSITY) != 0;
						bRuleVr = bVr; bRulePaint = nPainted > 0;
						if( bVr && nPainted > 0 ) { UnderKeys = new HashSet<string>(); anVrFloor = new[] { 2, 2, 2 }; }
						nLMFlags = bVr && nPainted == 0 ? (MAT_VERT_RADIOSITY | MAT_DO_NOT_LM) : MAT_DO_NOT_LM;
					} else if( VrTests && VrFloor != null && !bStoredVertRad && (nLMFlags & MAT_VERT_RADIOSITY) != 0 ) {
						bool bGrey; int nUnder, nVrTris;
						anVrFloor = VrFloor.For( Mtl );
						VrVerdict( Mesh, Mtl, anVrFloor, out bGrey, out nUnder, out nVrTris );
						if( bGrey || nUnder > 0 ) nLMFlags = MAT_DO_NOT_LM;
						if( !bGrey && nUnder > 0 && nUnder < nVrTris ) UnderKeys = new HashSet<string>();
					}
					if( ExtraMtlFlags != null && ExtraMtlFlags.TryGetValue( Mtl, out nExtra ) ) nLMFlags |= nExtra;
					Dictionary<long, int> MtlColl;
					long nMtlColl = CollByMtl.TryGetValue( nMtl, out MtlColl ) ? MtlColl.OrderByDescending( p => p.Value ).First().Key : -1;
					foreach( int nLOD in Mtl.Clusters.Where( c => c.Seg == s ).Select( c => c.LOD ).Distinct().OrderBy( n => n ) ) {
						// The triangles, as APE vertex indices, each with its collision settings (-1: none)...
						List<uint[]> Tris = new List<uint[]>();
						List<long> Colls = new List<long>();
						List<bool> Hits = new List<bool>();		// (in collision)
						List<uint[]> Copies = new List<uint[]>();	// (copies the stripper dropped: see CollCountByKey)
						List<int> CopyOf = new List<int>();
						List<bool> Flips = new List<bool>();		// (collision wound the triangle's own way: see FindColl)
						List<long> FlipColls = new List<long>();
						List<string> FlipKeys = new List<string>();	// (a flipped strip triangle's collision, for a GameCube master; else null)
						foreach( XbCluster Cluster in Mtl.Clusters.Where( c => c.Seg == s && c.LOD == nLOD ) ) {
							// Which of the VB's lightmap UV sets this material's lightmap uses (its ST index counts the
							// base UV sets too)...
							XbVB ClusterVB = Mesh.VBs[Cluster.VB];
							_nLMSet = (KeepLightMaps && Mtl.LightMaps.Count > 0 && ClusterVB.LMTCCount > 0)
								? Math.Max( 0, Math.Min( ClusterVB.LMTCCount - 1, (int)Mtl.LightMaps[0].STIndex - ClusterVB.TCCount ) ) : -1;
							int nInCluster = 0;
							foreach( int[] Tri in Mesh.Triangles( Cluster ) ) {
								uint[] anTri = new uint[3];
								for( int c = 0; c < 3; c++ ) {
									anTri[c] = (uint)ApeVertex( Cluster.VB, Tri[c] );
								}
								if( UnderKeys != null && Tri.Any( i => _UnderFloor( Mesh.GetVertex( Cluster.VB, i ).ARGB, anVrFloor ) ) ) {
									UnderKeys.Add( LmData.TriKey( Ape.Verts[(int)anTri[0]].Pos, Ape.Verts[(int)anTri[1]].Pos, Ape.Verts[(int)anTri[2]].Pos ) );
								}
								if( bRulePaint || bRuleVr ) {
									bool bPaint = Tri.Any( i => IsPainted( Mesh.GetVertex( Cluster.VB, i ).ARGB ) );
									for( int c = 0; c < 3 && (bPaint || bRuleVr); c++ ) VrCorners.Add( new KeyValuePair<ApeVert, uint>( Ape.Verts[(int)anTri[c]], bPaint ? Mesh.GetVertex( Cluster.VB, Tri[c] ).ARGB & 0x00ffffff : 0xff000000 ) );
								}
								Tris.Add( anTri );
								long nColl;
								bool bHit = FindColl( Mesh.Materials[nMtl], Cluster.VB, Tri, 0 );
								Hits.Add( bHit || bFlipped );
								Flips.Add( bFlipped );
								FlipColls.Add( nFlipColl );
								FlipKeys.Add( bFlipped && Mesh.GameCube && nInCluster >= Cluster.ListTriCount ? _OrientKey( Mesh, Cluster.VB, Tri ) : null );
								nInCluster++;
							nColl = nFound;
							if( !bHit ) {
									// Not in collision.  pasm only built it for the collision LOD of segments with fewer than two
									// bones a vertex (MLMesh_Coll.cpp), so elsewhere this says nothing: the material's usual
									// setting, else the default (collide with everything).  In a rigid segment at the collision
									// LOD it means the material had no collision (a mask of FCOLL_MASK_NONE)...
									// It also left out triangles with |cross|^2 under 0.00001 (too small to collide)...
									// (The size test is on the VB's positions, in the segment's bone space as pasm had them: a
									// scaled bone makes model-space sizes differ: grdhshady01's arms)...
									bool bCouldCollide = !bRigid || nLOD != nCollLOD || Mesh.CollTrees.Count == 0 || _VBCrossMag2( Mesh, Cluster.VB, Tri ) < 0.00001f || _MaybeTooSmall( Mesh, Cluster.VB, Tri );
									long nUsual;
									long nFallback = MtlCollUsual.TryGetValue( nMtl, out nUsual ) ? nUsual : (nMtlColl >= 0 ? nMtlColl : 0xffff0000L);
									// A *nocoll material (FMESH_MTLFLAG_NOCOLLIDE) has no collision anywhere, so its mask is
									// only compared when pasm merges materials; the model-space size test gave the masks that
									// rebuilt the same as retail (gf_shield02, the skies), so it stays for these...
									if( (Mtl.MtlFlags & 0x0001) != 0 ) {
										bCouldCollide = !bRigid || nLOD != nCollLOD || Mesh.CollTrees.Count == 0 || _CrossMag2( Ape.Verts, anTri ) < 0.00001f;
									}
									nColl = bCouldCollide ? nFallback : -1;
#if LMTOOLS
									if( bRigid && nLOD == nCollLOD && Mesh.CollTrees.Count > 0 && Environment.GetEnvironmentVariable( "UNPASM_SIZEDIAG" ) != null ) {
										// (the size test with the cross product's terms kept in double and rounded once, as x87 code may have it)...
										Vec3 q0 = Mesh.GetVertex( Cluster.VB, Tri[0] ).Pos, q1 = Mesh.GetVertex( Cluster.VB, Tri[1] ).Pos, q2 = Mesh.GetVertex( Cluster.VB, Tri[2] ).Pos;
										float ax = q0.X - q1.X, ay = q0.Y - q1.Y, az = q0.Z - q1.Z, bx = q0.X - q2.X, by = q0.Y - q2.Y, bz = q0.Z - q2.Z;
										double cx = (double)ay * bz - (double)az * by, cy = (double)az * bx - (double)ax * bz, cz = (double)ax * by - (double)ay * bx;
										float fD = (float)(cx * cx + cy * cy + cz * cz), fF = _VBCrossMag2( Mesh, Cluster.VB, Tri );
										if( (fD < 0.00001f) != (fF < 0.00001f) ) Console.WriteLine( "  sizediag: {0} seg {1} mtl {2} tri {3},{4},{5}: float {6:R} double {7:R} (no collision)", Mesh.Name, s, nMtl, Tri[0], Tri[1], Tri[2], fF, fD );
									}
									if( nColl == -1 && nFallback != -1 && Environment.GetEnvironmentVariable( "UNPASM_COLLDIAG" ) != null ) {
										Vec3 q0 = Mesh.GetVertex( Cluster.VB, Tri[0] ).Pos, q1 = Mesh.GetVertex( Cluster.VB, Tri[1] ).Pos, q2 = Mesh.GetVertex( Cluster.VB, Tri[2] ).Pos;
										Console.WriteLine( "  colldiag {0} seg {1} mtl {2}: |cross|^2 model {3:G4}; bone-space corners {4} {5} {6}", Mesh.Name, s, nMtl, _CrossMag2( Ape.Verts, anTri ), q0, q1, q2 );
									}
#endif
								}
								Colls.Add( nColl );
								if( bHit ) {
									string sCopyKey = _OrientKey( Mesh, Cluster.VB, Tri );
									int nColls, nRenders;
									if( CollCountByKey.TryGetValue( sCopyKey, out nColls ) && RenderCountByKey.TryGetValue( sCopyKey, out nRenders ) && nColls > nRenders && CopiesDone.Add( sCopyKey ) ) {
										for( int k = nRenders; k < nColls; k++ ) {
											Copies.Add( (uint[])anTri.Clone() );
											CopyOf.Add( Tris.Count - 1 );
											CopiesWritten++;
										}
									}
								}
							}
						}

						// pasm doubled the triangles of two-sided layers (a reversed copy each): fold each pair back
						// into one triangle on a two-sided material.  Two-sidedness is part of a material's identity
						// (KongDef.cpp), so pasm doubled all of a material or none of it, and never stripped a two-sided
						// one (MLMaterial.cpp): only a material whose every triangle pairs, with no strips, was two-sided.
						// Back-to-back faces the art modeled in a one-sided material stay as they are...
						bool[] abTwoSided;
						int[] anPartner;
						List<int> Kept = _FoldTwoSided( Ape.Verts, Tris, out abTwoSided, out anPartner );
						bool[] abApart = new bool[Tris.Count];		// (written in a material of their own: see _ReorderForStripper)
						_Redo Pend = null;
						bool bStrips = Mtl.Clusters.Any( c => c.Seg == s && c.LOD == nLOD && c.StripCount > 0 );
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNPASM_FOLDDIAG" ) != null && Kept.Count < Tris.Count ) {
							Console.WriteLine( "  fold: {0} mtl {1} ({2}) seg {3} LOD {4}: {5} tris, {6} pairs, strips {7}", Mesh.Name, nMtl, _Tex( Mtl.Layers[0] ), s, nLOD, Tris.Count, Tris.Count - Kept.Count, bStrips );
						}
#endif
						bool bForceFold = ForceFold != null && ForceFold.Contains( Mtl ) && Kept.Count < Tris.Count;
#if LMTOOLS
						if( !bForceFold && (bStrips || !MtlTwoSided[nMtl] || Kept.Count * 2 != Tris.Count) || Environment.GetEnvironmentVariable( "UNPASM_NOFOLD" ) != null || NoFoldAll || (NoFoldLM && Mtl.LightMaps.Count > 0) || (NoFold != null && NoFold.Contains( Mtl )) ) {
#else
						if( !bForceFold && (bStrips || !MtlTwoSided[nMtl] || Kept.Count * 2 != Tris.Count) || NoFoldAll || (NoFoldLM && Mtl.LightMaps.Count > 0) || (NoFold != null && NoFold.Contains( Mtl )) ) {
#endif
							Kept = Enumerable.Range( 0, Tris.Count ).ToList();
							abTwoSided = new bool[Tris.Count];

							// Triangle order: pasm runs a display list of 12+ triangles through NvTriStrip (not a two-sided
							// one), whose output order depends on the input's, so the art's order is lost.  For a segment's
							// material at a LOD in one cluster, with one collision setting, an input order (and corner
							// rotations) that NvTriStrip turns into the compiled one is searched for (StripOrder, NvStrip.cs)...
							List<XbCluster> Group = Mtl.Clusters.Where( c => c.Seg == s && c.LOD == nLOD ).ToList();
							// A strip triangle whose collision is wound its own way was the other way round in the art:
							// pasm made the collision from the art's winding, and NvTriStrip, which doesn't keep a face
							// wound against its strip neighbours, flipped what's drawn (gowk_dgate0, gohg_fuel02).  It's
							// written as the art had it, in collision, when an order is found that flips it back; else it
							// stays as drawn, out of collision, and its collision is written as collision-only...
#if LMTOOLS
							bool bOrder = Group.Count == 1 && Tris.Count >= 12 && Environment.GetEnvironmentVariable( "UNPASM_NOORDER" ) == null;
#else
							bool bOrder = Group.Count == 1 && Tris.Count >= 12;
#endif
							bool[] abFlip = Enumerable.Range( 0, Tris.Count ).Select( t => Flips[t] && Group.Count == 1 && t >= Group[0].ListTriCount ).ToArray();
#if LMTOOLS
							bool bAnyFlip = abFlip.Any( b => b ) && Environment.GetEnvironmentVariable( "UNPASM_NOFLIP" ) == null;
#else
							bool bAnyFlip = abFlip.Any( b => b );
#endif
							if( FlipKeys.Any( k => k != null ) ) {
								// (the GameCube's stripper flipped them; its order is not looked for, so they go out as the art had them)
								for( int t = 0; t < Tris.Count; t++ ) {
									if( FlipKeys[t] == null ) continue;
									Tris[t] = new[] { Tris[t][0], Tris[t][2], Tris[t][1] };
									Colls[t] = FlipColls[t];
									if( ClaimedByFlip.Add( FlipKeys[t] ) ) {
										// (and the copies the stripper dropped, as for the others)
										int nColls = Mesh.CollTris.Count( c => _OrientKey( Mesh, c.VB, c.Idx ) == FlipKeys[t] );
										for( int k = FlipKeys.Count( s2 => s2 == FlipKeys[t] ); k < nColls; k++ ) {
											Copies.Add( (uint[])Tris[t].Clone() );
											CopyOf.Add( t );
											CopiesWritten++;
										}
									}
									FlipsWritten++;
								}
							} else if( bOrder && bAnyFlip && Enumerable.Range( 0, Tris.Count ).Select( t => abFlip[t] ? FlipColls[t] : Colls[t] ).Distinct().Count() == 1 ) {
								List<int[]> VBTris = Mesh.Triangles( Group[0] );
								if( _ReorderForStripper( Mesh, Group[0], Tris, abFlip ) ) {
									for( int t = 0; t < abFlip.Length; t++ ) {
										if( !abFlip[t] ) continue;
										Colls[t] = FlipColls[t];
										ClaimedByFlip.Add( _OrientKey( Mesh, Group[0].VB, VBTris[t] ) );
										FlipsWritten++;
									}
								} else {
									FlipsLeft += abFlip.Count( b => b );
								}
							} else if( bOrder && Colls.Distinct().Count() == 1 ) {
								ApartTris.Clear();
								List<uint[]> Orig = Tris.Select( t => (uint[])t.Clone() ).ToList();
								if( _ReorderForStripper( Mesh, Group[0], Tris, null, Hits.ToArray() ) ) Pend = new _Redo { Cluster = Group[0], Orig = Orig, InColl = Hits.ToArray() };
								foreach( int t in ApartTris ) abApart[t] = true;
								ApartTris.Clear();
							}
						} else if( TurnFold && KeepLightMaps && Mtl.LightMaps.Count > 0 ) {
							// (folded, lightmapped, world: each kept back face gives its place to its front, the dropped partner,
							// with the front's vertices; the kept triangle's collision and place stay; see TurnFold.  The corners go in the
							// back's order with its first two swapped, as "#! apetris -turn" writes them, each the front's vertex at that
							// place: a cut piece of a front can start at another corner than its back's, and the swap is what baked right
							// (i3u); UNPASM_TURNFOLD_OWN=1 takes the front's own order instead...)
							bool[] abBack = _BackBlocks( Kept, anPartner );
#if LMTOOLS
							bool bOwn = Environment.GetEnvironmentVariable( "UNPASM_TURNFOLD_OWN" ) == "1";
#endif
							int nTurned = 0;
							for( int k = 0; k < Kept.Count; k++ ) {
								if( !abBack[k] ) continue;
								uint[] Back = Tris[Kept[k]], Front = Tris[anPartner[Kept[k]]];
								Func<uint, uint> At = n => {
									Vec3 p = Ape.Verts[(int)n].Pos;
									foreach( uint nF in Front ) {
										Vec3 q = Ape.Verts[(int)nF].Pos;
										if( q.X == p.X && q.Y == p.Y && q.Z == p.Z ) return nF;
									}
									string sAt = _CornerKey( Ape.Verts[(int)n] );
									foreach( uint nF in Front ) if( _CornerKey( Ape.Verts[(int)nF] ) == sAt ) return nF;
									return n;
								};
#if LMTOOLS
								Tris[Kept[k]] = bOwn ? Front : new[] { At( Back[1] ), At( Back[0] ), At( Back[2] ) };
#else
								Tris[Kept[k]] = new[] { At( Back[1] ), At( Back[0] ), At( Back[2] ) };
#endif
								nTurned++;
							}
							if( nTurned > 0 ) {
								TurnFoldCount++;
								TurnFoldTris += nTurned;
#if LMTOOLS
							}
							if( Environment.GetEnvironmentVariable( "UNPASM_FOLDDIAG" ) != null ) {
								Console.WriteLine( "  turnfold: {0} mtl {1} ({2}) seg {3} LOD {4}: {5} pairs, {6} fronts kept in their back's place", Mesh.Name, nMtl, _Tex( Mtl.Layers[0] ), s, nLOD, Kept.Count, nTurned );
#endif
							}
						}

						// The copies the stripper dropped, after the rest (not when folded two-sided)...
						if( Copies.Count > 0 && Kept.Count == Tris.Count ) {
							// (CopyPlace: each where its collision triangle stands in its packet, after the triangle whose collision is
							// stored just before it: pasm keeps a leaf packet's triangles in the art's order (grzazomba00, tree 11)...)
							Dictionary<int, long> ApeToVBc = null;
							Func<uint[], string> DrawnKey = null;
							Dictionary<string, int> CopySeen = new Dictionary<string, int>();
							if( CopyPlace ) {
								ApeToVBc = new Dictionary<int, long>();
								foreach( KeyValuePair<long, int> kv in VertMap ) ApeToVBc[kv.Value] = kv.Key;
								DrawnKey = t => {
									long[] an = t.Select( v => { long k; return ApeToVBc.TryGetValue( (int)v, out k ) ? k : -1L; } ).ToArray();
									if( an.Any( k => k < 0 ) || an.Select( k => k >> 32 ).Distinct().Count() != 1 ) return null;
									return _OrientKey( Mesh, (int)(an[0] >> 32), an.Select( k => (int)(k & 0xffffffff) ).ToArray() );
								};
							}
							for( int i = 0; i < Copies.Count; i++ ) {
								int nAt = -1;
								string sKey = CopyPlace ? DrawnKey( Copies[i] ) : null;
								if( sKey != null ) {
									int nSeen;
									CopySeen[sKey] = nSeen = (CopySeen.TryGetValue( sKey, out nSeen ) ? nSeen : 0) + 1;
									List<XbCollTri> C = Mesh.CollTris.Where( c => c.Seg == s && _OrientKey( Mesh, c.VB, new[] { c.Idx[0], c.Idx[2], c.Idx[1] } ) == sKey ).OrderBy( c => c.Order ).ToList();
									int nOwn = C.Count - Copies.Count( x => DrawnKey( x ) == sKey ) + nSeen - 1;		// (the originals take the first)
									if( nOwn >= 0 && nOwn < C.Count ) {
										XbCollTri cc = C[nOwn];
										XbCollTri Pred = Mesh.CollTris.FirstOrDefault( c => c.Order == cc.Order - 1 && c.Tree == cc.Tree && c.Node == cc.Node && c.Packet == cc.Packet );
										if( Pred != null ) {
											string sPred = _OrientKey( Mesh, Pred.VB, new[] { Pred.Idx[0], Pred.Idx[2], Pred.Idx[1] } );
											for( int k = 0; k < Kept.Count; k++ ) if( DrawnKey( Tris[Kept[k]] ) == sPred ) { nAt = k + 1; break; }
										}
										// (the one before it another material's: before the one after it, if that's this material's)
										XbCollTri Succ = nAt < 0 ? Mesh.CollTris.FirstOrDefault( c => c.Order == cc.Order + 1 && c.Tree == cc.Tree && c.Node == cc.Node && c.Packet == cc.Packet ) : null;
										if( Succ != null ) {
											string sSucc = _OrientKey( Mesh, Succ.VB, new[] { Succ.Idx[0], Succ.Idx[2], Succ.Idx[1] } );
											for( int k = 0; k < Kept.Count; k++ ) if( DrawnKey( Tris[Kept[k]] ) == sSucc ) { nAt = k; break; }
										}
									}
								}
#if LMTOOLS
								if( Environment.GetEnvironmentVariable( "UNPASM_COPYDIAG" ) != null ) Console.WriteLine( "  copyplace: {0} mtl {1} seg {2} LOD {3}: copy {4} of {5} faces: at {6}", Mesh.Name, nMtl, s, nLOD, sKey, Kept.Count, nAt );
#endif
								if( nAt >= 0 ) {
									Kept.Insert( nAt, Tris.Count );
									CopiesPlaced++;
								} else {
									Kept.Add( Tris.Count );
								}
								Tris.Add( Copies[i] );
								Colls.Add( Colls[CopyOf[i]] );
							}
							abTwoSided = abTwoSided.Concat( new bool[Copies.Count] ).ToArray();
							abApart = abApart.Concat( new bool[Copies.Count] ).ToArray();
							if( CopySeat && CopyPlace && DrawnKey != null && Colls.Distinct().Count() == 1 && !abApart.Any( b => b ) ) {
								_CopySeat( Mesh, s, nMtl, Ape.Verts, Tris, Kept, ApeToVBc );
							}
						}

						// One APE material for each two-sidedness and collision setting...
						foreach( var Group in Enumerable.Range( 0, Kept.Count ).GroupBy( k => new { Two = abTwoSided[k], Coll = Colls[Kept[k]], Apart = abApart[Kept[k]] } ).OrderBy( g => g.Key.Two ).ThenBy( g => g.Key.Coll ).ThenBy( g => g.Key.Apart ) ) {
							ApeMaterial m = _Material( Mesh, Mtl, nLOD );
							m.Flags |= nLMFlags;
							m.Commands.Flags |= (byte)nLMFlags;
							m.Layers[0].Commands.Flags |= (byte)nLMFlags;
							float[] afLight;
							if( ExtraMtlLight != null && ExtraMtlLight.TryGetValue( Mtl, out afLight ) ) {
								foreach( ApeCommands c in new[] { m.Commands, m.Layers[0].Commands } ) { c.LightR = afLight[0]; c.LightG = afLight[1]; c.LightB = afLight[2]; c.LightI = afLight[3]; }
							}
							if( Group.Key.Two ) {
								for( int i = 0; i < m.LayersUsed; i++ ) {
									m.Layers[i].TwoSided = 1;
								}
							}
							_SetColl( m, Group.Key.Coll );
							// Compiled materials that decompile the same were kept apart by something the compiled mesh
							// doesn't hold (pasm merges equal materials: KongMatProperties_t::Equals()); a collision ID
							// of 3+ keeps them apart and changes nothing else (only 1 and 2 do: MLSegment.cpp)...
							string sKey = _MaterialKey( m );
							List<int> Owners;
							if( !MaterialOwners.TryGetValue( sKey, out Owners ) ) {
								MaterialOwners[sKey] = Owners = new List<int>();
							}
							if( !Owners.Contains( nMtl ) ) {
								Owners.Add( nMtl );
							}
							int nRank = Owners.IndexOf( nMtl );
							if( nRank > 0 ) {
								m.Commands.CollID = (byte)(2 + nRank);
							}
							// (faces NvTriStrip would draw the other way round: a material of their own, CollID 250)
							if( Group.Key.Apart ) {
								m.Commands.CollID = 250;
							}
							m.FirstIndex = (uint)Ape.Indices.Count;
							foreach( int k in Group ) {
								uint[] anTri = Tris[Kept[k]];
								// A triangle repeating another's three vertices (retail keeps such repeats: gocff_asmbl's
								// 5, gowj_cage_2's 96) gets its own copies of them: pasm drops a triangle that repeats one
								// on the very same vertices, but welds identical vertices afterwards, so the art's separate
								// copies came out on shared indices...
								string sTriKey = string.Join( ",", anTri.OrderBy( i => i ) );
								if( !TrisSeen.Add( sTriKey ) ) {
									anTri = anTri.Select( i => { Ape.Verts.Add( _CopyVert( Ape.Verts[(int)i] ) ); return (uint)(Ape.Verts.Count - 1); } ).ToArray();
								}
								Ape.Indices.AddRange( anTri );
							}
							m.NumIndices = (uint)Ape.Indices.Count - m.FirstIndex;
							Ape.Materials.Add( m );
							UnitMtl[m] = nMtl;
							bool bRedo = Pend != null && m.NumIndices == Tris.Count * 3 && Enumerable.Range( 0, Tris.Count ).All( t => Ape.Indices[(int)m.FirstIndex + t * 3] == Tris[t][0] && Ape.Indices[(int)m.FirstIndex + t * 3 + 1] == Tris[t][1] && Ape.Indices[(int)m.FirstIndex + t * 3 + 2] == Tris[t][2] );
							// (a list written with copies of a repeated triangle's vertices, TrisSeen above: searched too, its copies kept
							// on the repeats when written again, _WriteRedo; gess_elifta's beams, 3 of 51...)
							if( !bRedo && RedoCopies && Pend != null && m.NumIndices == Tris.Count * 3 && Enumerable.Range( 0, Tris.Count * 3 ).All( k => Ape.Verts[(int)Ape.Indices[(int)m.FirstIndex + k]].Pos.Equals( Ape.Verts[(int)Tris[k / 3][k % 3]].Pos ) ) ) {
								Pend.Tris = Tris.Select( t => (uint[])t.Clone() ).ToList();
								Pend.Written = Enumerable.Range( 0, Tris.Count ).Select( t => new[] { Ape.Indices[(int)m.FirstIndex + t * 3], Ape.Indices[(int)m.FirstIndex + t * 3 + 1], Ape.Indices[(int)m.FirstIndex + t * 3 + 2] } ).ToList();
								bRedo = true;
							}
							if( bRedo ) {
								Pend.Mtl = m;
								Redos.Add( Pend );
							}
#if LMTOOLS
							if( Environment.GetEnvironmentVariable( "UNPASM_REDODIAG" ) != null ) {
								List<XbCluster> G2 = Mtl.Clusters.Where( c => c.Seg == s && c.LOD == nLOD ).ToList();
								Console.WriteLine( "  redodiag: {0} seg {1} mtl {2} LOD {3}: {4} tris (ape {5}), clusters {6} ({7}), collision kinds {8}, flips {9}, pend {10}, searched {11}",
									Mesh.Name, s, nMtl, nLOD, Tris.Count, m.NumIndices / 3, G2.Count, string.Join( " ", G2.Select( c => c.ListTriCount + "L/" + c.StripCount + "S" ) ), Colls.Distinct().Count(),
									FlipKeys.Count( k => k != null ), Pend != null, bRedo );
								if( Pend != null && !bRedo ) Console.WriteLine( "  redodiag:   kept {0} of {1}, triangles written otherwise: {2}", Kept.Count, Tris.Count,
									m.NumIndices == Tris.Count * 3 ? string.Join( " ", Enumerable.Range( 0, Tris.Count ).Where( t => Ape.Indices[(int)m.FirstIndex + t * 3] != Tris[t][0] || Ape.Indices[(int)m.FirstIndex + t * 3 + 1] != Tris[t][1] || Ape.Indices[(int)m.FirstIndex + t * 3 + 2] != Tris[t][2] ) ) : "(count differs)" );
							}
#endif
							if( UnderKeys != null && UnderKeys.Count > 0 ) VrSplits.Add( new VrSplit { Seg = Ape, Mtl = m, Under = UnderKeys, Floor = anVrFloor } );
						}
					}
				}

				// The drawn materials in the order the art's segment had them (SegMtlOrder)...
				if( SegMtlOrder && !_bPlain && (s > 0 || SegMtlOrderLOD) && !KeepLightMaps && !Mesh.GameCube && Ape.Materials.Count > 1 ) _SegMaterialOrder( Mesh, s, Ape, VertMap, UnitMtl, PrevSegVerts );

				// Collision-only triangles (no render triangle on the same corners): materials that aren't drawn
				// (APE_MAT_FLAGS_NO_DRAW), wound back the way the art had them (collision winds the other way)...
				_nLMSet = -1;
				// (By collision setting and their VB's UV count: pasm picks a VB format by the material's UV count, so
				// vertices of a VB with two UV sets need a two-UV shader: gomrestrk02's format 1 VB)
				// (A collision triangle with only a render triangle wound its own way on its corners is collision-only
				// too: pasm would have wound one made from it the other way.)
				Func<XbCollTri, bool> IsCollOnly = t => {
					if( RenderOriented.Contains( _OrientKey( Mesh, t.VB, new[] { t.Idx[0], t.Idx[2], t.Idx[1] } ) ) ) return false;
					if( ClaimedByFlip.Contains( _OrientKey( Mesh, t.VB, t.Idx ) ) ) return false;
					if( RenderOriented.Contains( _OrientKey( Mesh, t.VB, t.Idx ) ) ) return true;
					return !RenderKeys.Contains( _IdxKey( t.VB, t.Idx ) ) && !RenderKeys.Contains( _TriKey( Mesh, t.VB, t.Idx ) );
				};
				var CollOnly = Mesh.CollTris.Where( t => t.Seg == s && IsCollOnly( t ) )
					.GroupBy( t => new { Coll = ((long)t.Mask << 16) | (long)t.Type, TwoUV = Mesh.VBs[t.VB].TCCount >= 2 } );
				// (Where they go among the drawn materials: pasm numbers a VB's vertices material after material, so an undrawn
				// material's own vertices, those no drawn triangle uses, show its place: before the first drawn material whose
				// first vertices come after them.  gom_ctylsr1: its 4 undrawn triangles' vertices are the VB's 0..7, before both
				// drawn materials'; written last, the vertices and the collision indices came out in another order.  Each drawn
				// material's first own vertex, by VB...)
				Dictionary<int, long> ApeToVB = new Dictionary<int, long>();
				foreach( KeyValuePair<long, int> kv in VertMap ) ApeToVB[kv.Value] = kv.Key;
				HashSet<long> DrawnVerts = new HashSet<long>();
				List<ApeMaterial> DrawnMtls = new List<ApeMaterial>( Ape.Materials );
				List<Dictionary<int, int>> DrawnFirst = new List<Dictionary<int, int>>();		// (per drawn material: VB -> the lowest vertex it brings in)
				// (...not counting a vertex an undrawn triangle of the segment uses too, CollOnlyFirst: pasm's VB holds each vertex once,
				// so one the undrawn material shares with a drawn one comes in with whichever is written first, and a drawn material
				// written after the undrawn one has its lowest vertex among the undrawn one's.  grzzboss_00 seg 22: the undrawn
				// triangles' vertices are 3088..3137, mtl 6's 3138.. but it draws 3094, 3095, 3098, ... too; taken as starting at
				// 3094, the undrawn triangles were split in two parts, before and after it.  Each drawn vertex's first material,
				// VertOwner, says which of them an undrawn part placed before a material brings in itself...)
				HashSet<long> CollOnlyVerts = new HashSet<long>();
				if( CollOnlyFirst ) foreach( var g in CollOnly ) foreach( XbCollTri t in g ) foreach( int i in t.Idx ) CollOnlyVerts.Add( ((long)t.VB << 32) | (uint)i );
				Dictionary<long, int> VertOwner = new Dictionary<long, int>();
				for( int nDm = 0; nDm < DrawnMtls.Count; nDm++ ) {
					ApeMaterial dm = DrawnMtls[nDm];
					Dictionary<int, int> First = new Dictionary<int, int>(), FirstAll = new Dictionary<int, int>();
					for( int k = 0; k < (int)dm.NumIndices; k++ ) {
						long nKey;
						if( !ApeToVB.TryGetValue( (int)Ape.Indices[(int)dm.FirstIndex + k], out nKey ) || !DrawnVerts.Add( nKey ) ) continue;
						VertOwner[nKey] = nDm;
						int nVB = (int)(nKey >> 32), nIdx = (int)(nKey & 0xffffffff), nLow;
						if( !FirstAll.TryGetValue( nVB, out nLow ) || nIdx < nLow ) FirstAll[nVB] = nIdx;
						if( CollOnlyVerts.Contains( nKey ) ) continue;
						if( !First.TryGetValue( nVB, out nLow ) || nIdx < nLow ) First[nVB] = nIdx;
					}
					foreach( KeyValuePair<int, int> kv in FirstAll ) if( !First.ContainsKey( kv.Key ) ) First[kv.Key] = kv.Value;		// (one with only shared vertices: as before)
					DrawnFirst.Add( First );
				}
				// (each drawn material's triangles by their VB corners: where an undrawn group brings in no vertex of its own, its
				// packets' place among the drawn materials' in the leaves, CollOnlyPacketOrder)
				Dictionary<string, int> DrawnTriMtl = new Dictionary<string, int>();
				for( int k = 0; k < DrawnMtls.Count; k++ ) {
					for( int j = 0; j + 2 < (int)DrawnMtls[k].NumIndices; j += 3 ) {
						long[] an = new long[3];
						bool bAll = true;
						for( int c = 0; c < 3; c++ ) if( !ApeToVB.TryGetValue( (int)Ape.Indices[(int)DrawnMtls[k].FirstIndex + j + c], out an[c] ) ) bAll = false;
						if( !bAll ) continue;
						string sKey = string.Join( ",", an.OrderBy( n => n ) );
						int nHas;
						if( DrawnTriMtl.TryGetValue( sKey, out nHas ) ) { if( nHas != k ) DrawnTriMtl[sKey] = -1; } else DrawnTriMtl[sKey] = k;
					}
				}
				// (the vertices of undrawn groups written before: in already, as the drawn ones, CollOnlySharedIn.  gobc_stand1: the type
				// 17 group has 6 triangles on the type 9 group's vertices)
				HashSet<long> UndrawnIn = new HashSet<long>();
				Func<long, bool> KnownVert = nKey => DrawnVerts.Contains( nKey ) || (CollOnlySharedIn && UndrawnIn.Contains( nKey ));
				// (a part placed before drawn material p: a shared vertex of a material from p on is its own, CollOnlyFirst)
				int nPartPlace = -1;
				Func<long, bool> KnownAt = nKey => {
					int nOwner;
					if( CollOnlyFirst && nPartPlace >= 0 && VertOwner.TryGetValue( nKey, out nOwner ) && nOwner >= nPartPlace && !UndrawnIn.Contains( nKey ) ) return false;
					return KnownVert( nKey );
				};
				foreach( var Group in _CollOnlyGroupOrder( Mesh, s, CollOnly.OrderBy( g => g.Key.Coll ).ThenBy( g => g.Key.TwoUV ).ToList() ) ) {
					// (each triangle's place: by the lowest own vertex it brings in; one that brings none stays with the one before it)
					List<XbCollTri> GT = Group.ToList();
					int[] anPlace = new int[GT.Count];
					long[] anKey = new long[GT.Count];
					HashSet<long> OwnSeen = new HashSet<long>();
					int nPlacePrev = DrawnMtls.Count;
					long nKeyPrev = long.MaxValue;
					for( int t = 0; t < GT.Count; t++ ) {
						int nLow = int.MaxValue;
						foreach( int i in GT[t].Idx ) {
							long nKey = ((long)GT[t].VB << 32) | (uint)i;
							if( DrawnVerts.Contains( nKey ) || !OwnSeen.Add( nKey ) ) continue;
							if( i < nLow ) nLow = i;
						}
						if( nLow != int.MaxValue && CollOnlyPlace ) {
							nPlacePrev = DrawnMtls.Count;
							for( int k = 0; k < DrawnMtls.Count; k++ ) {
								int nF;
								if( DrawnFirst[k].TryGetValue( GT[t].VB, out nF ) && nF > nLow ) { nPlacePrev = k; break; }
							}
							nKeyPrev = nLow;
						}
						anPlace[t] = nPlacePrev;
						anKey[t] = nKeyPrev;
					}
					// (one place for the whole group: the vertices leave it free among the drawn materials of other VBs before it, or
					// anywhere where it has no vertex of its own; the leaves' packets choose)
					if( CollOnlyPacketOrder && anPlace.All( n => n == anPlace[0] ) ) {
						int nFree = 0;
						if( anKey.Any( k => k != long.MaxValue ) ) {
							for( int k = anPlace[0] - 1; k >= 0; k-- ) if( DrawnFirst[k].ContainsKey( GT[0].VB ) ) { nFree = k + 1; break; }
						}
						int nAt = _CollOnlyPacketPlace( Mesh, s, GT, DrawnTriMtl, DrawnMtls.Count, nFree, anPlace[0] );
						if( nAt >= 0 && nAt != anPlace[0] ) {
							for( int t = 0; t < GT.Count; t++ ) anPlace[t] = nAt;
							CollOnlyPacketPlaced++;
						}
					}
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_COLLONLYDIAG" ) != null ) {
						Console.WriteLine( "  collonly: {0} seg {1}: {2} triangles, VB {3}; drawn materials' first vertices: {4}; triangles (corners: place): {5}", Mesh.Name, s, GT.Count, GT[0].VB,
							string.Join( " ", DrawnFirst.Select( d => string.Join( "/", d.Select( kv => kv.Key + ":" + kv.Value ) ) ) ),
							string.Join( " ", Enumerable.Range( 0, Math.Min( GT.Count, 40 ) ).Select( t => string.Join( ",", GT[t].Idx.Select( i => i + (DrawnVerts.Contains( ((long)GT[t].VB << 32) | (uint)i ) ? "d" : "") ) ) + ":" + anPlace[t] ) ) );
					}
#endif
					int nPart = 0;
					foreach( int nPlace in anPlace.Distinct().OrderBy( n => n ).ToList() ) {
						ApeMaterial m = _NoDrawMaterial( nCollLOD );
						_SetColl( m, Group.Key.Coll );
						if( Group.Key.TwoUV ) {
							_TwoUVShader( m );
						}
						// (parts of one setting at two places were materials the art kept apart: a collision ID of 3+ does that and nothing else)
						if( nPart > 0 ) m.Commands.CollID = (byte)(2 + nPart);
						nPart++;
						m.FirstIndex = (uint)Ape.Indices.Count;
						List<int> Part = Enumerable.Range( 0, GT.Count ).Where( t => anPlace[t] == nPlace ).ToList();
						bool bInPacketOrder = false;
						// (in the order that brings their own vertices in as the VB has them: each time the first, in the collision
						// data's order, that brings in none or just the next ones, from its first corner on: 0, 2, 1 of the collision
						// triangle.  gobccage01: 591,590,588 was written before 588,590,589.  An order that does so already stays)
						if( CollOnlyPlace ) {
							nPartPlace = nPlace < DrawnMtls.Count ? nPlace : -1;
							List<int> Own = Part.SelectMany( t => GT[t].Idx ).Distinct().Where( i => !KnownAt( ((long)GT[Part[0]].VB << 32) | (uint)i ) ).OrderBy( i => i ).ToList();
							// (...and keeps each collision packet's triangles in the packet's order, which is the art's; without that where
							// no order does both)
							List<int> Sorted = null, Left = null;
							for( int nPass = 0; nPass < 2 && (Left == null || Left.Count > 0); nPass++ ) {
							bInPacketOrder = nPass == 0;
							HashSet<int> In = new HashSet<int>();
							Left = new List<int>( Part ); Sorted = new List<int>();
							int nNextOwn = 0;
							while( Left.Count > 0 ) {
								int nPick = -1;
								foreach( int t in Left ) {
									if( nPass == 0 && Left.Any( t2 => GT[t2].Tree == GT[t].Tree && GT[t2].Node == GT[t].Node && GT[t2].Packet == GT[t].Packet && GT[t2].Order < GT[t].Order ) ) continue;
									int n = nNextOwn;
									bool bOK = true;
									foreach( int i in new[] { GT[t].Idx[0], GT[t].Idx[2], GT[t].Idx[1] } ) {
										if( KnownAt( ((long)GT[t].VB << 32) | (uint)i ) || In.Contains( i ) ) continue;
										if( n >= Own.Count || Own[n] != i ) { bOK = false; break; }
										n++;
									}
									if( bOK ) { nPick = t; break; }
								}
								if( nPick < 0 ) break;
								foreach( int i in GT[nPick].Idx ) if( !KnownAt( ((long)GT[nPick].VB << 32) | (uint)i ) && In.Add( i ) ) nNextOwn++;
								Left.Remove( nPick );
								Sorted.Add( nPick );
							}
							}
							if( Left.Count == 0 ) {
								if( !Sorted.SequenceEqual( Part ) ) CollOnlySorted++;
								Part = Sorted;
							} else {
								bInPacketOrder = false;
							}
						}
						// (for the search by the segment's sum, NoDrawSegSum: each triangle's packet, where they stand in the packets' order)
						if( bInPacketOrder ) _NoDrawPackets[m] = Part.Select( t => ((long)GT[t].Tree << 40) | ((long)GT[t].Node << 16) | (uint)GT[t].Packet ).ToArray();
						foreach( int t in Part ) {
							XbCollTri Tri = GT[t];
							foreach( int i in Tri.Idx ) UndrawnIn.Add( ((long)Tri.VB << 32) | (uint)i );
							Ape.Indices.Add( (uint)ApeVertex( Tri.VB, Tri.Idx[0] ) );
							Ape.Indices.Add( (uint)ApeVertex( Tri.VB, Tri.Idx[2] ) );
							Ape.Indices.Add( (uint)ApeVertex( Tri.VB, Tri.Idx[1] ) );
						}
						m.NumIndices = (uint)Ape.Indices.Count - m.FirstIndex;
						if( nPlace < DrawnMtls.Count ) {
							Ape.Materials.Insert( Ape.Materials.IndexOf( DrawnMtls[nPlace] ), m );
							CollOnlyPlaced++;
						} else {
							Ape.Materials.Add( m );
						}
					}
				}

				// The geometry pasm kept only as vertices (NO_DRAW, no collision)...
				List<KeyValuePair<int, List<int>>> Runs;
				if( OrphansBySeg.TryGetValue( s, out Runs ) ) {
					_nLMSet = -1;
					List<ApeMaterial> SplicedInto = new List<ApeMaterial>();
					foreach( KeyValuePair<int, List<int>> Run in Runs ) {
						ApeMaterial m = _NoDrawMaterial( 0 );
						_SetColl( m, -1 );
						m.FirstIndex = (uint)Ape.Indices.Count;
						List<int> V = Run.Value.Select( i => ApeVertex( Run.Key, i ) ).ToList();
						// pasm picks a VB's format by the material's UV count, so vertices from a VB with two UV sets need a
						// two-UV shader (gomrestrk02, gowrspin01: format 1, none used)...
						if( Mesh.VBs[Run.Key].TCCount >= 2 ) {
							_TwoUVShader( m );
						}
						List<int[]> T = new List<int[]>();
						for( int k = 0; k + 2 < V.Count; k++ ) T.Add( new[] { V[k], V[k + 1], V[k + 2] } );
						// (The art's own triangles aren't known.  A run that is separate small triangles, three vertices each, comes
						// out of the line above as slivers joining one to the next: gocc_dtow01's five 4-unit triangles 250 units
						// round the tower became strips across Comm 3's yard, and pasm casts shadows with a placed object's undrawn
						// materials (a V of shadow retail's bake doesn't have).  So take the run three by three where that makes
						// edges under half as long; the vertices are still first used in the run's order...)
						if( V.Count >= 6 && V.Count % 3 == 0 ) {
							List<int[]> T3 = new List<int[]>();
							for( int k = 0; k + 2 < V.Count; k += 3 ) T3.Add( new[] { V[k], V[k + 1], V[k + 2] } );
							Func<List<int[]>, double> Longest = L => L.Max( t => Math.Max( _Dist2( Ape.Verts[t[0]].Pos, Ape.Verts[t[1]].Pos ), Math.Max( _Dist2( Ape.Verts[t[1]].Pos, Ape.Verts[t[2]].Pos ), _Dist2( Ape.Verts[t[2]].Pos, Ape.Verts[t[0]].Pos ) ) ) );
							// (only where every one of them passes pasm's zero-area test: one that doesn't would have its vertices added
							// later, by the partner triangles below, and the VB's order would change).  Four meshes change: gocc_dtow01
							// and gom_agun00 compile to the same bytes as before; gorm_ldcrt (24 bytes) and gwdmdetholo (10 bytes) compile
							// differently, every changed byte now retail's (their bound spheres: pasm grows them in triangle order)...
							if( !T3.Any( t => _ZeroAreaTri( Ape.Verts, t ) ) && Longest( T3 ) < 0.25 * Longest( T ) ) T = T3;		// (squared lengths: under half as long)
						}
						// (A run that is flat four-cornered faces, four vertices each with one normal: the exporter's two triangles a face,
						// 0 1 2 and 2 3 0.  grmrrata_00's 24 vertices are the six faces of a box kept in LOD 1, where pasm makes no
						// collision of it: as 22 slivers they gave the segment 66 corners for the 36 its average position was made of...)
						if( OrphanQuads && V.Count >= 4 && V.Count % 4 == 0 && T.Count == V.Count - 2 && V.Distinct().Count() == V.Count ) {
							List<int[]> T4 = new List<int[]>();
							bool bQuads = true;
							for( int k = 0; k + 3 < V.Count && bQuads; k += 4 ) {
								Vec3 N = Ape.Verts[V[k]].Norm, P = Ape.Verts[V[k]].Pos;
								for( int j = 1; j < 4 && bQuads; j++ ) {
									Vec3 Nj = Ape.Verts[V[k + j]].Norm, Pj = Ape.Verts[V[k + j]].Pos;
									if( _Dist2( N, Nj ) > 1e-6 ) bQuads = false;
									double fOff = (Pj.X - P.X) * (double)N.X + (Pj.Y - P.Y) * (double)N.Y + (Pj.Z - P.Z) * (double)N.Z;
									if( Math.Abs( fOff ) > 1e-3 ) bQuads = false;
								}
								int[] tA = { V[k], V[k + 1], V[k + 2] }, tB = { V[k + 2], V[k + 3], V[k] };
								if( _ZeroAreaTri( Ape.Verts, tA ) || _ZeroAreaTri( Ape.Verts, tB ) ) bQuads = false;
								T4.Add( tA ); T4.Add( tB );
							}
							if( bQuads ) { T = T4; OrphanQuadRuns++; }
#if LMTOOLS
							if( bQuads && Environment.GetEnvironmentVariable( "UNPASM_ORPHANDIAG" ) != null ) Console.WriteLine( "  orphandiag: {0} seg {1}: a run of {2} vertices as {3} four-cornered faces", Mesh.Name, s, V.Count, V.Count / 4 );
#endif
						}
						// pasm drops a triangle with an edge under 1e-4 as it loads the APE, before adding its vertices
						// (ApeToKongFormat.cpp IsZeroAreaTri()), so a vertex in none that passes (a run of one or two,
						// grdmrusty00's 1602-1603 and 1605) gets one of its own: with others of the run, else vertices
						// the segment has from that VB (they weld back into themselves)...
						HashSet<int> Covered = new HashSet<int>( T.Where( t => !_ZeroAreaTri( Ape.Verts, t ) ).SelectMany( t => t ) );
						List<int> Partners = V.Distinct().Concat( VertMap.Where( kv => (kv.Key >> 32) == Run.Key ).OrderBy( kv => kv.Key ).Select( kv => kv.Value ) ).Distinct().ToList();
						foreach( int v in V.Distinct().ToList() ) {
							if( Covered.Contains( v ) ) continue;
							int[] tFound = null;
							for( int a = 0; a < Partners.Count && tFound == null; a++ ) {
								for( int b = a + 1; b < Partners.Count && tFound == null; b++ ) {
									int[] t = { v, Partners[a], Partners[b] };
									if( Partners[a] != v && Partners[b] != v && !_ZeroAreaTri( Ape.Verts, t ) ) tFound = t;
								}
							}
							if( tFound != null ) {
								T.Add( tFound );
								Covered.UnionWith( tFound );
							} else {
								OrphansUncovered++;
							}
						}
						foreach( int[] t in T ) {
							Ape.Indices.Add( (uint)t[0] );
							Ape.Indices.Add( (uint)t[1] );
							Ape.Indices.Add( (uint)t[2] );
						}
						m.NumIndices = (uint)Ape.Indices.Count - m.FirstIndex;
						// (Where it goes: pasm numbers a VB's vertices material after material, so the run's own vertices show its
						// place, before the first material whose first own vertex of the VB comes after them.  grdlloadr00 seg 0:
						// the run 1040..1042 is between drawn material 1's 695..1039 and the undrawn 1043..; written last, it came
						// out at 1048..1050 and moved the collision materials' vertices by 3...)
						// (A run inside an undrawn material's own vertices, between those it brings in, was that material's own: triangles
						// of it too small to collide, which pasm left out of the collision but numbered as it met them.  grdmrusty00's
						// 749..754, between the collision-only material's 719..748 and 755..778; written as a material of its own they
						// came out after it, at 773..778.  Only where every triangle of the run is under pasm's size test, so the
						// material's collision gains nothing...)
						ApeMaterial Into;
						if( OrphanSplice && _OrphanSplice( Mesh, Ape, VertMap, Run.Key, Run.Value, m, T, out Into ) ) {
							OrphansSpliced++;
							if( !SplicedInto.Contains( Into ) ) SplicedInto.Add( Into );
							continue;
						}
						int nAt = OrphanPlace ? _OrphanPlace( Ape, VertMap, Run.Key, Run.Value.Min() ) : -1;
						if( nAt >= 0 ) {
							Ape.Materials.Insert( nAt, m );
							OrphansPlaced++;
						} else {
							Ape.Materials.Add( m );
						}
					}
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_ORPHANDIAG" ) != null ) Console.WriteLine( "  orphandiag: {0} seg {1}: {2} runs, spliced into {3} materials", Mesh.Name, s, Runs.Count, SplicedInto.Count );
#endif
					if( OrphanAscend ) foreach( ApeMaterial am in SplicedInto ) if( _OrphanAscend( Mesh, Ape, VertMap, am ) ) OrphansAscended++;
				}

#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null && Ape.Indices.Count > 0 ) {
					Vec3 Want = Mesh.Segs[s].Sphere.Pos;
					List<Vec3> Seq = new List<Vec3>();
					foreach( ApeMaterial m in _KongMtls( Ape ) ) _MtlCorners( Ape, m, Seq );
					float fR = IntelSse.Rcp( (float)Seq.Count );
					float fX = 0, fY = 0, fZ = 0;
					foreach( Vec3 p in Seq ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
					Console.WriteLine( "  segdiag: {0} seg {1}: {2} bones in mesh, {3} corners, {4} searched lists; sum {5:R},{6:R},{7:R} want {8:R},{9:R},{10:R} {11}", Mesh.Name, s, Mesh.Bones.Count, Ape.Indices.Count, Redos.Count,
						(float)(fX * fR), (float)(fY * fR), (float)(fZ * fR), Want.X, Want.Y, Want.Z, (float)(fX * fR) == Want.X && (float)(fY * fR) == Want.Y && (float)(fZ * fR) == Want.Z ? "RIGHT" : "not" );
					Vec3 Mn = Ape.Verts[(int)Ape.Indices[0]].Pos, Mx = Mn;
					foreach( uint i in Ape.Indices ) { Vec3 p = Ape.Verts[(int)i].Pos; Mn.X = Math.Min( Mn.X, p.X ); Mn.Y = Math.Min( Mn.Y, p.Y ); Mn.Z = Math.Min( Mn.Z, p.Z ); Mx.X = Math.Max( Mx.X, p.X ); Mx.Y = Math.Max( Mx.Y, p.Y ); Mx.Z = Math.Max( Mx.Z, p.Z ); }
					Console.WriteLine( "  segdiag:   box centre {0:R},{1:R},{2:R}; materials: {3}; mesh clusters of the segment: {4}", (float)((float)(Mn.X + Mx.X) * 0.5f), (float)((float)(Mn.Y + Mx.Y) * 0.5f), (float)((float)(Mn.Z + Mx.Z) * 0.5f),
						string.Join( " ", Ape.Materials.Select( m => m.NumIndices / 3 ) ), string.Join( " ", Mesh.Materials.SelectMany( m => m.Clusters ).Where( c => c.Seg == s ).Select( c => "L" + c.LOD + ":" + Mesh.Triangles( c ).Count ) ) );
				}
#endif
				// (NoDrawAlone: also a segment with no searched list, for its undrawn materials' orders: gomp04hil1a, collision only)
#if LMTOOLS
				if( _ResumeApe == null )
#endif
				if( SumOrder && !_bPlain && (Redos.Count > 0 || (NoDrawAlone && NoDrawSegSum)) && (Mesh.Bones.Count == 0 || BonedSegSum) && !KeepLightMaps && !Mesh.GameCube ) { Prof.In( "segsum" ); _SegmentSum( Mesh, s, Ape, Redos ); Prof.Out(); }
				if( SumNudge && !_bPlain && Mesh.Bones.Count > 0 && !KeepLightMaps && !Mesh.GameCube ) { Prof.In( "nudge" ); _NudgeSum( Mesh, s, Ape ); Prof.Out(); }
				if( Ape.Materials.Count > 0 && !KeepLightMaps && Mesh.Bones.Count > 0 && !Mesh.GameCube ) _FitSegs.Add( new KeyValuePair<int, ApeSegment>( s, Ape ) );
				if( SumOrder && MultiSum && Redos.Count > 0 && !KeepLightMaps && !Mesh.GameCube ) _SegCtxs.Add( new _SegCtx { Seg = s, Ape = Ape, Redos = Redos } );
				if( Ape.Materials.Count > 0 ) {
					f.Segments.Add( Ape );
				}
				foreach( long nKey in VertMap.Keys ) PrevSegVerts.Add( nKey );
			}
			return nCollLOD;
		}

		// The order of a segment's undrawn (collision-only) materials.  pasm makes the collision triangles material after material
		// and a leaf keeps them in that order (MLMesh_Coll.cpp), so a leaf's packets stand in the order of their first triangles: where
		// a leaf has packets of two undrawn materials alone, the one first in the leaf came first in the art (gobc_stand1: the packet of
		// collision type 9 before that of type 17 in every leaf).  Of the groups free to go, the first in the order given; where the
		// leaves disagree, the order given...
		public static bool CollOnlyPacketOrder = true;
		public static int CollOnlyPacketOrdered, CollOnlyPacketPlaced;
		public static bool CollOnlySharedIn = true;

		// An undrawn group's place among the drawn materials by the leaves' packets, within what its vertices leave free (nFree..nPlace;
		// gocff_lckr: the packet of mask 61441, VB 0, before VB 1's drawn packet).  After every drawn material whose packet comes before
		// one of it, before every one whose packet comes after; the latest such place, -1 where the leaves say nothing or disagree...
		static int _CollOnlyPacketPlace( XbMesh Mesh, int s, List<XbCollTri> GT, Dictionary<string, int> DrawnTriMtl, int nDrawn, int nFree, int nPlace ) {
			HashSet<XbCollTri> Own = new HashSet<XbCollTri>( GT );
			int nLo = nFree, nHi = nPlace;		// (its place k: before drawn material k, nDrawn = after all)
			bool bAny = false;
			foreach( var Leaf in Mesh.CollTris.Where( t => t.Seg == s ).GroupBy( t => ((long)t.Tree << 32) | (uint)t.Node ) ) {
				List<int> Seq = new List<int>();		// (each packet: -2 the group's, k a drawn material's alone, -1 other)
				foreach( var Packet in Leaf.GroupBy( t => t.Packet ).OrderBy( p => p.Key ) ) {
					int nK = -3;
					foreach( XbCollTri t in Packet ) {
						int n;
						if( Own.Contains( t ) ) n = -2;
						else if( !DrawnTriMtl.TryGetValue( string.Join( ",", t.Idx.Select( i => ((long)t.VB << 32) | (uint)i ).OrderBy( x => x ) ), out n ) || n < 0 ) n = -1;
						if( nK == -3 ) nK = n; else if( nK != n ) nK = -1;
					}
					Seq.Add( nK );
				}
				int nMine = Seq.IndexOf( -2 );
				if( nMine < 0 ) continue;
				for( int p = 0; p < Seq.Count; p++ ) {
					if( Seq[p] < 0 ) continue;
					bAny = true;
					if( p < nMine ) nLo = Math.Max( nLo, Seq[p] + 1 ); else nHi = Math.Min( nHi, Seq[p] );
				}
			}
			if( !bAny || nLo > nHi ) return -1;
			return nHi;
		}
		static List<T> _CollOnlyGroupOrder<T>( XbMesh Mesh, int s, List<T> Groups ) where T : IEnumerable<XbCollTri> {
			if( !CollOnlyPacketOrder || Groups.Count < 2 ) return Groups;
			Dictionary<XbCollTri, int> GroupOf = new Dictionary<XbCollTri, int>();
			for( int g = 0; g < Groups.Count; g++ ) foreach( XbCollTri t in Groups[g] ) GroupOf[t] = g;
			HashSet<long> Before = new HashSet<long>();
			foreach( var Leaf in Mesh.CollTris.Where( t => t.Seg == s ).GroupBy( t => ((long)t.Tree << 32) | (uint)t.Node ) ) {
				int nPrev = -1;
				foreach( var Packet in Leaf.GroupBy( t => t.Packet ).OrderBy( p => p.Key ) ) {
					// (a packet of one undrawn group alone; any other packet breaks the chain)
					int nG = -1;
					foreach( XbCollTri t in Packet ) {
						int n;
						if( !GroupOf.TryGetValue( t, out n ) ) { nG = -2; break; }
						if( nG == -1 ) nG = n; else if( nG != n ) { nG = -2; break; }
					}
					if( nG < 0 ) { nPrev = -1; continue; }
					if( nPrev >= 0 && nPrev != nG ) Before.Add( ((long)nPrev << 32) | (uint)nG );
					nPrev = nG;
				}
			}
			if( Before.Count == 0 ) return Groups;
			List<int> Left = Enumerable.Range( 0, Groups.Count ).ToList(), Order = new List<int>();
			while( Left.Count > 0 ) {
				int nPick = Left.FirstOrDefault( g => !Left.Any( o => o != g && Before.Contains( ((long)o << 32) | (uint)g ) ) );
				if( !Left.Contains( nPick ) || Left.Any( o => o != nPick && Before.Contains( ((long)o << 32) | (uint)nPick ) ) ) return Groups;		// (a cycle: the order given)
				Left.Remove( nPick );
				Order.Add( nPick );
			}
			if( Order.SequenceEqual( Enumerable.Range( 0, Groups.Count ) ) ) return Groups;
			CollOnlyPacketOrdered++;
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_SEGMTLDIAG" ) != null ) {
				Console.WriteLine( "  collonlyorder: {0} seg {1}: groups now {2}", Mesh.Name, s, string.Join( " ", Order ) );
			}
#endif
			return Order.Select( g => Groups[g] ).ToList();
		}

		// The order of a segment's materials.  pasm gives a compiled material its number when the art first has it (KongToMLMesh.cpp:
		// the segments in order, each one's materials in order, AllocateMLMaterial), so a later segment's materials need not stand
		// in the compiled order: one an earlier segment had already can stand anywhere among them.  What shows where it stood:
		// a VB's vertices are numbered segment after segment, material after material (MLMesh_PC.cpp DivideVertsByVB), so the
		// material that brings in a VB's lowest vertex not yet in came first of those in that VB (godt_pumpy's segment 2: material
		// 2's vertices are 89..100, material 0's 101..142); and the collision triangles are made in the same order and kept in it
		// (MLMesh_Coll.cpp), so in a leaf a packet's triangles are in the materials' order, and the packets in the order of their
		// first triangles (goditable00's segment 1: the packet of VB 0 before that of VB 1, materials 2 and 1).  Materials new in
		// this segment keep the compiled order.  Where the three do not agree nothing is changed...
		public static bool SegMtlOrder = true;
		public static bool CopySeat = true;			// (a list with a dropped copy: its faces put in their collision packets' order with the copy among them: --nocopyseat)
		public static int CopySeats, CopySeatsLeft;
#if LMTOOLS
		static HashSet<string> _CopySeated = new HashSet<string>();		// (for UNPASM_RESUMEAPE: the lists it must not put back)
#endif
		public static bool CopyPlace = true;		// (copies the stripper dropped placed by their collision packets: --nocopyplace)
		public static bool OrphanSplice = true;		// (a run of too-small triangles inside an undrawn material's vertices put in it: --noorphansplice)
		public static int OrphansSpliced, OrphansAscended;
		public static bool OrphanAscend = true;
		public static bool OrphanPartners = true;		// (a short run's partner vertices taken from the material it goes into: --noorphanpartners)		// (a material runs went into rewritten so its vertices come in in VB order: --noorphanascend)
		public static bool OrphanPlace = true;		// (a NO_DRAW run among the segment's materials by its vertices: --noorphanplace)
		public static bool SegMtlOrderLOD = true;		// (segment 0 too, and a material's later LOD parts free: --nosegmtlorderlod)
		public static int SegMtlOrdered, SegMtlOrderFailed;
		// (the exporter writes a segment's materials LOD after LOD: ProcessNode.cpp goes through the node's LOD meshes and makes each
		// one's materials in turn, so no material of a LOD stands before one of a lower LOD.  Where the vertices and the collision
		// data leave the place of a later LOD's part open (its material in another VB than the next material's first part:
		// grmrrata_00's wheels, shader 15 at LODs 0 and 1 then shader 11 at LODs 0 and 1, the art's 15 L0, 11 L0, 15 L1, 11 L1) the
		// segment's sum, which runs in that order, was off.  Only among materials of one order number, translucent or not: pasm
		// sorts the others apart (_KongMtls).  Only a segment whose order would break it is ordered again, and where no order
		// holds with it the materials are ordered as before:
		// --nosegmtllodmajor)...
		public static bool SegMtlLodMajor = true;
		public static bool SegMtlCollLod = true;
		static void _SegMaterialOrder( XbMesh Mesh, int s, ApeSegment Ape, Dictionary<long, int> VertMap, Dictionary<ApeMaterial, int> UnitMtl, HashSet<long> PrevSegVerts ) {
			List<ApeMaterial> U = Ape.Materials;
			int nCount = U.Count;
			if( U.Any( m => !UnitMtl.ContainsKey( m ) ) ) return;
			Dictionary<int, long> ApeToVB = new Dictionary<int, long>();
			foreach( KeyValuePair<long, int> kv in VertMap ) ApeToVB[kv.Value] = kv.Key;
			// (each material's VB vertices; its triangles by VB and corners)
			List<long>[] Verts = new List<long>[nCount];
			Dictionary<string, int> TriUnit = new Dictionary<string, int>();
			Dictionary<string, List<int>> TriUnits = new Dictionary<string, List<int>>();
			for( int u = 0; u < nCount; u++ ) {
				Verts[u] = new List<long>();
				HashSet<long> Seen = new HashSet<long>();
				int nFirst = (int)U[u].FirstIndex, nNum = (int)U[u].NumIndices;
				for( int k = 0; k + 2 < nNum; k += 3 ) {
					long[] an = new long[3];
					bool bAll = true;
					for( int c = 0; c < 3; c++ ) {
						if( !ApeToVB.TryGetValue( (int)Ape.Indices[nFirst + k + c], out an[c] ) ) { bAll = false; continue; }
						if( !PrevSegVerts.Contains( an[c] ) && Seen.Add( an[c] ) ) Verts[u].Add( an[c] );
					}
					if( !bAll ) continue;
					string sKey = string.Join( ",", an.OrderBy( n => n ) );
					int nHas;
					if( TriUnit.TryGetValue( sKey, out nHas ) ) { if( nHas != u ) TriUnit[sKey] = -1; } else TriUnit[sKey] = u;
				}
			}
			// (the collision data: a before b)
			// (SegMtlCollLod: a segment's collision is made of one LOD.  Where just one LOD draws every collision triangle the segment has, a
			// triangle other LODs draw too is that LOD's: grdggltchmp segment 2, all of LOD 2's; the two triangles of a small material in
			// every LOD stand before LOD 2's 34 in one packet, and stood for no material; --nosegmtlcolllod)
			bool bCollLod = false;		// (some triangle stands for a material by it)
			if( SegMtlCollLod && SegMtlOrderLOD ) {
				// (by the compiled lists: a vertex two LODs draw is one LOD's in VertMap)
				for( int u = 0; u < nCount; u++ ) foreach( XbCluster c in Mesh.Materials[UnitMtl[U[u]]].Clusters.Where( q => q.Seg == s && q.LOD == U[u].LODIndex ) ) foreach( int[] f in Mesh.Triangles( c ) ) {
					string sKey = string.Join( ",", f.Select( i => ((long)c.VB << 32) | (uint)i ).OrderBy( n2 => n2 ) );
					List<int> Us;
					if( !TriUnits.TryGetValue( sKey, out Us ) ) TriUnits[sKey] = Us = new List<int>();
					if( !Us.Contains( u ) ) Us.Add( u );
				}
				List<List<int>> CU = Mesh.CollTris.Where( q => q.Seg == s ).Select( q => { List<int> l; return TriUnits.TryGetValue( string.Join( ",", q.Idx.Select( i => ((long)q.VB << 32) | (uint)i ).OrderBy( n2 => n2 ) ), out l ) ? l : null; } ).Where( l => l != null ).ToList();
				var Lods = U.Select( m => m.LODIndex ).Distinct().Where( n => CU.All( l => l.Any( u => U[u].LODIndex == n ) ) ).ToList();
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_SEGMTLDIAG" ) != null ) Console.WriteLine( "  segmtlcolllod: {0} seg {1}: {2} of {3} collision triangles drawn; by LOD {4}", Mesh.Name, s, CU.Count, Mesh.CollTris.Count( q => q.Seg == s ), string.Join( " ", U.Select( m => m.LODIndex ).Distinct().Select( n => n + ":" + CU.Count( l => l.Any( u => U[u].LODIndex == n ) ) ) ) );
#endif
				if( CU.Count > 0 && Lods.Count == 1 ) {
					foreach( var kv in TriUnits ) {
						if( kv.Value.Count < 2 ) continue;
						List<int> Of = kv.Value.Where( u => U[u].LODIndex == Lods[0] ).ToList();
						if( Of.Count == 1 ) { TriUnit[kv.Key] = Of[0]; bCollLod = true; }
					}
				}
			}
			HashSet<long> Before = new HashSet<long>();
			Func<XbCollTri, int> UnitOf = t => {
				int n;
				return TriUnit.TryGetValue( string.Join( ",", t.Idx.Select( i => ((long)t.VB << 32) | (uint)i ).OrderBy( n2 => n2 ) ), out n ) ? n : -1;
			};
			foreach( var Leaf in Mesh.CollTris.Where( t => t.Seg == s ).GroupBy( t => ((long)t.Tree << 32) | (uint)t.Node ) ) {
				int nHeadPrev = -1;
				foreach( var Packet in Leaf.GroupBy( t => t.Packet ).OrderBy( g => g.Key ) ) {
					List<XbCollTri> T = Packet.OrderBy( t => t.Order ).ToList();
					int nHead = UnitOf( T[0] );
					if( nHeadPrev >= 0 && nHead >= 0 && nHeadPrev != nHead ) Before.Add( ((long)nHeadPrev << 32) | (uint)nHead );
					nHeadPrev = nHead;
					int nPrev = nHead;
					for( int k = 1; k < T.Count; k++ ) {
						int n = UnitOf( T[k] );
						if( nPrev >= 0 && n >= 0 && n != nPrev ) Before.Add( ((long)nPrev << 32) | (uint)n );
						nPrev = n;
					}
				}
			}
			// (the collision data orders only the units of one LOD: a face another LOD has too stands for neither; grdggltchmp)
			if( SegMtlOrderLOD ) Before.RemoveWhere( x => U[(int)(x >> 32)].LODIndex != U[(int)(x & 0xffffffff)].LODIndex );
			bool[] abNew = new bool[nCount];
			// (SegMtlOrderLOD: pasm's unit is the material at a LOD, and only a material's first unit got its number, so a later LOD's
			// part is free as in a later segment, segment 0 too: grmggrunt00 (0,L0) (1,L0) (0,L1) (2,L2) (2,L3); agent 1's census)
			for( int u = 0; u < nCount; u++ ) abNew[u] = Mesh.Materials[UnitMtl[U[u]]].Clusters.Min( c => c.Seg ) >= s && (!SegMtlOrderLOD || !Enumerable.Range( 0, u ).Any( o => UnitMtl[U[o]] == UnitMtl[U[u]] ));
			// (one at a time: of each VB the material with its lowest vertex not yet in; a material that brings none in after the one
			// it stood after; none before a new material of a lower number, a material the collision data has before it, or an
			// earlier part of its own compiled material; of several the one that stood first)
			// (SegMtlLodMajor: where the order that gives stands a material before one of a lower LOD, once more with that held)
			Func<int, int, bool> LodBefore = ( o, u ) => U[o].LODIndex < U[u].LODIndex && U[o].Commands.OrderNum == U[u].Commands.OrderNum
				&& s_TranslucentShaders.Contains( U[o].Commands.ShaderNum ) == s_TranslucentShaders.Contains( U[u].Commands.ShaderNum );
			// (every order that holds the same way, for SumChain.cs: of several that may come next the one that stood first is a choice)
			if( SumChain && Mesh.Segs[s].BoneMtxCount <= 1 ) {
				List<ApeMaterial> U0 = U.ToList();
				int[] anUnit = U.Select( m => UnitMtl[m] ).ToArray();
				_MtlPlaces[Ape] = () => {
				// (first those where the compiled materials come in one order in every LOD: the LODs' meshes are of one multi-material, and the exporter goes
				// through it for each.  grmttitan00 segment 18)
				List<List<int>> All = new List<List<int>>();
				List<int> At = new List<int>();
				bool bAlike = true;
				Func<int, int, bool> LodBefore0 = ( o, u ) => U0[o].LODIndex < U0[u].LODIndex && U0[o].Commands.OrderNum == U0[u].Commands.OrderNum && s_TranslucentShaders.Contains( U0[o].Commands.ShaderNum ) == s_TranslucentShaders.Contains( U0[u].Commands.ShaderNum );
				int nMost = ChainOrders;
				// (o before u here: does a LOD placed already have them the other way round?)
				Func<int, bool> Alike = u => {
					int nMu = anUnit[u];
					for( int i = 0; i < At.Count; i++ ) {
						if( U0[At[i]].LODIndex != U0[u].LODIndex ) continue;
						int nMo = anUnit[At[i]];
						for( int j = 0; j < At.Count; j++ ) for( int k = j + 1; k < At.Count; k++ ) if( U0[At[j]].LODIndex == U0[At[k]].LODIndex && U0[At[j]].LODIndex != U0[u].LODIndex && anUnit[At[j]] == nMu && anUnit[At[k]] == nMo ) return false;
					}
					return true;
				};
				HashSet<long> InN = new HashSet<long>();
				int nSteps = 0;
				Action Go = null;
				Go = () => {
					if( ++nSteps > 200000 || All.Count >= nMost ) return;
					if( At.Count == nCount ) { All.Add( At.ToList() ); return; }
					Dictionary<int, long> Low = new Dictionary<int, long>();
					List<int> L = Enumerable.Range( 0, nCount ).Where( u => !At.Contains( u ) ).ToList();
					foreach( int u in L ) foreach( long v in Verts[u] ) { long nLow; if( !InN.Contains( v ) && (!Low.TryGetValue( (int)(v >> 32), out nLow ) || v < nLow) ) Low[(int)(v >> 32)] = v; }
					foreach( int u in L ) {
						List<long> Own = Verts[u].Where( v => !InN.Contains( v ) ).ToList();
						if( Own.Count > 0 && Own.Min() != Low[(int)(Own[0] >> 32)] ) continue;
						if( L.Any( o => o != u && (Before.Contains( ((long)o << 32) | (uint)u ) || (o < u && anUnit[o] == anUnit[u]) || (abNew[u] && abNew[o] && anUnit[o] < anUnit[u]) || (SegMtlLodMajor && LodBefore0( o, u ))) ) ) continue;
						if( bAlike && !Alike( u ) ) continue;
						foreach( long v in Own ) InN.Add( v );
						At.Add( u );
						Go();
						At.RemoveAt( At.Count - 1 );
						foreach( long v in Own ) InN.Remove( v );
					}
				};
				Go();
				int nAlike = All.Count;
				_ComboNote( "{0} seg {1}: materials (compiled, LOD, new, order number, first vertices) {2}; collision before {3}", Mesh.Name, s, string.Join( " ", Enumerable.Range( 0, nCount ).Select( u => u + ":" + anUnit[u] + "/L" + U0[u].LODIndex + (abNew[u] ? "n" : "") + "/o" + U0[u].Commands.OrderNum + "/" + string.Join( "+", Verts[u].GroupBy( v => v >> 32 ).Select( g => g.Key + "." + (g.Min() & 0xffffffff) + ".." + (g.Max() & 0xffffffff) ) ) ) ), string.Join( " ", Before.Select( x => (x >> 32) + "<" + (x & 0xffffffff) ) ) );
				bAlike = false; nSteps = 0; nMost += ChainOrders / 4;
				Go();
				if( nAlike > 0 ) _MtlAlike[Ape] = nAlike;
				return All.Select( o => o.Select( u => U0[u] ).ToList() ).ToList();
				};
			}
			List<int> Left = null, Order = null, First = null;
			bool bLod = false;
			for( int nPass = 0; nPass < 2; nPass++ ) {
			bool bFailed = false;
			Left = Enumerable.Range( 0, nCount ).ToList(); Order = new List<int>();
			HashSet<long> In = new HashSet<long>();
			while( Left.Count > 0 ) {
				Dictionary<int, long> Low = new Dictionary<int, long>();
				foreach( int u in Left ) foreach( long v in Verts[u] ) {
					if( In.Contains( v ) ) continue;
					int nVB = (int)(v >> 32);
					long nLow;
					if( !Low.TryGetValue( nVB, out nLow ) || v < nLow ) Low[nVB] = v;
				}
				int nPick = -1;
				// (LOD after LOD among the materials pasm keeps in the art's order: AddMatToSeg puts a higher order number first
				// and the translucent ones last, whatever their LODs: grdrrata_00's segment 0, an *order 1 material at LODs 0 and 1 first)
				Func<int, bool> LodHeld = u => bLod && Left.Any( o => LodBefore( o, u ) );
				int nHead = Left.First( o => !LodHeld( o ) );
				// (nTry 1, only where SegMtlCollLod gave a triangle to a material: none can follow, as the one that stands first waits for one that brings no vertex in: such a one now)
				for( int nTry = 0; nTry < (bCollLod ? 2 : 1) && nPick < 0; nTry++ )
				foreach( int u in Left ) {
					if( LodHeld( u ) ) continue;
					List<long> Own = Verts[u].Where( v => !In.Contains( v ) ).ToList();
					if( Own.Count == 0 ) { if( u != nHead && nTry == 0 ) continue; }
					else if( Own.Min() != Low[(int)(Own[0] >> 32)] ) continue;
					bool bHeld = false;
					foreach( int o in Left ) {
						if( o == u ) continue;
						if( Before.Contains( ((long)o << 32) | (uint)u ) ) { bHeld = true; break; }
						if( o < u && UnitMtl[U[o]] == UnitMtl[U[u]] ) { bHeld = true; break; }
						if( abNew[u] && abNew[o] && UnitMtl[U[o]] < UnitMtl[U[u]] ) { bHeld = true; break; }
					}
					if( bHeld ) continue;
					nPick = u;
					break;
				}
				if( nPick < 0 ) {
					if( bLod ) { bFailed = true; break; }
					SegMtlOrderFailed++;
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_SEGMTLDIAG" ) != null ) {
						Console.WriteLine( "  segmtlorder: {0} seg {1}: no order after {2}; left (unit: compiled material, new, first own vertex): {3}; collision before: {4}", Mesh.Name, s, string.Join( " ", Order ),
							string.Join( " ", Left.Select( u => u + ":" + UnitMtl[U[u]] + (abNew[u] ? "n" : "") + ":" + string.Join( "/", Verts[u].Where( v => !In.Contains( v ) ).GroupBy( v => v >> 32 ).Select( g => g.Key + "." + (g.Min() & 0xffffffff) ) ) ) ),
							string.Join( " ", Before.Select( x => (x >> 32) + "<" + (x & 0xffffffff) ) ) );
					}
#endif
					return;
				}
				foreach( long v in Verts[nPick] ) In.Add( v );
				Left.Remove( nPick );
				Order.Add( nPick );
			}
			if( nPass == 1 ) { if( bFailed ) Order = First; break; }
			First = Order;
			if( !SegMtlLodMajor || !SegMtlOrderLOD || !Enumerable.Range( 0, nCount ).Any( i => Enumerable.Range( 0, i ).Any( j => LodBefore( Order[i], Order[j] ) ) ) ) break;
			bLod = true;
			}
			if( Order.SequenceEqual( Enumerable.Range( 0, nCount ) ) ) return;
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_SEGMTLDIAG" ) != null ) {
				Console.WriteLine( "  segmtlorder: {0} seg {1}: materials {2} now {3}", Mesh.Name, s, string.Join( " ", U.Select( m => UnitMtl[m] ) ), string.Join( " ", Order.Select( u => UnitMtl[U[u]] ) ) );
			}
#endif
			List<ApeMaterial> New = Order.Select( u => U[u] ).ToList();
			Ape.Materials.Clear();
			Ape.Materials.AddRange( New );
			SegMtlOrdered++;
		}

		// A display list whose triangle order was searched: its cluster, its triangles as they went into the search, and the
		// material they were written to...
		class _Redo {
			public XbCluster Cluster;
			public List<uint[]> Orig;
			public bool[] InColl;
			public ApeMaterial Mtl;
			public List<uint[]> Tris, Written;		// (where repeats were written on copies of their vertices: the order as written, and its indices)
		}
		public static bool RedoCopies = true;
		// Twin lists (TwinCarry, --notwincarry): display lists of one mesh with the same faces by local vertex number (each list's
		// vertices in index order), the same compiled list and strips, and the same collision packets, places and first corners,
		// are the same problem; the search, seeded by the list's size and place, solves one and not the other (grmppreda00 3418 and
		// 5010: one in o21, the other in o22).  A list the search leaves without an order right in strips, indices and collision
		// order is given its twin's (through the search again, so its first uses and sums are judged); one left before its twin
		// was solved is searched again from it after the mesh's segments (_TwinPass)...
		public static bool TwinCarry = true;
		public static int TwinCarried, TwinPassWritten;
		static Dictionary<string, List<int[]>> _TwinSolved = new Dictionary<string, List<int[]>>();
		static Dictionary<XbCluster, string> _TwinLeft = new Dictionary<XbCluster, string>();
		static bool _TwinOnly;
		static List<int> _TwinVerts( List<int[]> ListFaces, List<int[]> StripFaces ) {
			return ListFaces.Concat( StripFaces ).SelectMany( f => f ).Distinct().OrderBy( v => v ).ToList();
		}
		static string _TwinKey( List<int[]> ListFaces, List<int[]> StripFaces, XbCluster Cluster, Func<int[], int[]> Chain ) {
			List<int> V = _TwinVerts( ListFaces, StripFaces );
			Dictionary<int, int> Loc = new Dictionary<int, int>();
			for( int i = 0; i < V.Count; i++ ) Loc[V[i]] = i;
			List<int[]> FA = ListFaces.Concat( StripFaces ).ToList();
			Dictionary<int, int> PacketNo = new Dictionary<int, int>();
			List<int[]> Inf = FA.Select( f => Chain( f ) ).ToList();
			foreach( int[] x in Inf ) if( x != null && !PacketNo.ContainsKey( x[0] ) ) PacketNo[x[0]] = PacketNo.Count;
			System.Text.StringBuilder sb = new System.Text.StringBuilder();
			sb.Append( ListFaces.Count ).Append( '/' ).Append( string.Join( ",", Cluster.Strips.Select( st => st.TriCount ) ) ).Append( '/' );
			for( int t = 0; t < FA.Count; t++ ) {
				sb.Append( Loc[FA[t][0]] ).Append( ',' ).Append( Loc[FA[t][1]] ).Append( ',' ).Append( Loc[FA[t][2]] );
				int[] x = Inf[t];
				if( x == null ) sb.Append( "-" );
				else sb.Append( ':' ).Append( PacketNo[x[0]] ).Append( '.' ).Append( Inf.Count( y => y != null && y[0] == x[0] && y[1] < x[1] ) ).Append( '.' ).Append( Loc.ContainsKey( x[2] ) ? Loc[x[2]] : -1 );
				sb.Append( ' ' );
			}
			return sb.ToString();
		}
		// Lists of one shape (ShapeCarry, --noshapecarry): the same faces place for place whatever the vertices' numbers (named by their
		// first use in the compiled list), as a mesh's LODs that draw the same part again on vertices some of which are new
		// (godt_statue 0, 312, 624: one list three times, the first solved in 1 run, the others left).  The stripper sees no vertex
		// numbers, so one input order draws all of them; a list the search leaves is given the order one of its shape was solved with...
		public static bool ShapeCarry = true;
		public static int ShapeCarried, ShapeTried;
		static Dictionary<string, List<List<int[]>>> _ShapeSolved = new Dictionary<string, List<List<int[]>>>();
		static Dictionary<XbCluster, string> _ShapeLeft = new Dictionary<XbCluster, string>();
		// (SibStart: every list solved so far, its faces in the order found as the places of their corners; and by a list left how many of
		// them it was searched from)
		static Dictionary<XbCluster, List<string[]>> _SibSolved = new Dictionary<XbCluster, List<string[]>>();
		static Dictionary<XbCluster, int> _SibLeft = new Dictionary<XbCluster, int>();
		public const int SibMax = 4, SibMin = 12;
		static string _SibCorner( XbMesh Mesh, int nVB, int i ) {
			Vec3 p = _VPos( Mesh, nVB, i );
			return Math.Round( p.X * 200.0 ) + "." + Math.Round( p.Y * 200.0 ) + "." + Math.Round( p.Z * 200.0 );
		}
		static List<int[][]> _SibsOf( XbMesh Mesh, XbCluster Cluster, List<int[]> FA ) {
			Dictionary<int, string> At = FA.SelectMany( f => f ).Distinct().ToDictionary( i => i, i => _SibCorner( Mesh, Cluster.VB, i ) );
			List<int[][]> Out = new List<int[][]>();
			foreach( var q in _SibSolved ) {
				if( q.Key == Cluster ) continue;
				List<string[]> S = q.Value;
				Dictionary<string, List<int>> By = new Dictionary<string, List<int>>();
				for( int p = 0; p < S.Count; p++ ) for( int k = 0; k < 3; k++ ) {
					string s = S[p][k] + " " + S[p][(k + 1) % 3] + " " + S[p][(k + 2) % 3];
					List<int> L;
					if( !By.TryGetValue( s, out L ) ) By[s] = L = new List<int>();
					L.Add( p * 3 + k );
				}
				int[] anAt = Enumerable.Repeat( -1, FA.Count ).ToArray(), anRot = Enumerable.Repeat( -1, FA.Count ).ToArray();
				int nShared = 0;
				for( int t = 0; t < FA.Count; t++ ) {
					List<int> L;
					if( !By.TryGetValue( At[FA[t][0]] + " " + At[FA[t][1]] + " " + At[FA[t][2]], out L ) || L.Count == 0 ) continue;
					anAt[t] = L[0] / 3; anRot[t] = (3 - L[0] % 3) % 3;
					L.RemoveAt( 0 );
					nShared++;
				}
				if( nShared >= SibMin && nShared * 8 >= FA.Count ) Out.Add( new[] { anAt, anRot } );
			}
			return Out.OrderByDescending( S => S[0].Count( r => r >= 0 ) ).Take( SibMax ).ToList();
		}
		static Dictionary<int, int> _ShapeNames( IEnumerable<int[]> Faces ) {
			Dictionary<int, int> Name = new Dictionary<int, int>();
			foreach( int[] f in Faces ) foreach( int v in f ) if( !Name.ContainsKey( v ) ) Name[v] = Name.Count;
			return Name;
		}
		public static string ShapeKey( List<int[]> Faces, XbCluster Cluster ) {
			Dictionary<int, int> Name = _ShapeNames( Faces );
			return Cluster.ListTriCount + "/" + string.Join( ",", Cluster.Strips.Select( st => st.TriCount ) ) + "/" + string.Join( " ", Faces.Select( f => Name[f[0]] + "," + Name[f[1]] + "," + Name[f[2]] ) );
		}
		static List<int[]> _TwinLocal( List<int[]> P, List<int[]> ListFaces, List<int[]> StripFaces, XbCluster Cluster ) {
			List<int> V = _TwinVerts( ListFaces, StripFaces );
			Dictionary<int, int> Loc = new Dictionary<int, int>();
			for( int i = 0; i < V.Count; i++ ) Loc[V[i]] = i;
			return P.Select( f => f.Select( v => Loc[v] ).ToArray() ).ToList();
		}
		// (the order a twin was solved with, in this list's vertices; null where none)
		static List<int[]> _TwinOrder( string sKey, XbCluster Cluster, List<int[]> ListFaces, List<int[]> StripFaces ) {
			List<int[]> L;
			if( !_TwinSolved.TryGetValue( sKey, out L ) ) return null;
			List<int> V = _TwinVerts( ListFaces, StripFaces );
			if( L.Any( f => f.Any( i => i < 0 || i >= V.Count ) ) ) return null;
			return L.Select( f => f.Select( i => V[i] ).ToArray() ).ToList();
		}
		// (lists left before a twin of theirs was solved: searched again from the twin's order, written if it is right there, and
		// the segment's sum searched again if that loses it)...
		static void _TwinPass( XbMesh Mesh ) {
			foreach( _SegCtx x in _SegCtxs ) {
				foreach( _Redo r in x.Redos ) {
					string sKey;
					bool bTwin = _TwinLeft.TryGetValue( r.Cluster, out sKey ) && _TwinSolved.ContainsKey( sKey );
					bool bShape = !bTwin && _ShapeLeft.TryGetValue( r.Cluster, out sKey ) && _ShapeSolved.ContainsKey( sKey );
					int nSibs;
					bool bSib = !bTwin && !bShape && StripInvert.SibStart && _SibLeft.TryGetValue( r.Cluster, out nSibs ) && nSibs < _SibSolved.Count;
					if( bSib ) bSib = _SibsOf( Mesh, r.Cluster, Mesh.Triangles( r.Cluster ) ).Count > 0;
					if( !bTwin && !bShape && !bSib ) continue;
					int nNum = (int)r.Mtl.NumIndices;
					List<int[]> WasOrder;
					_FinalOrder.TryGetValue( r.Cluster, out WasOrder );
					bool bSegWas = _SegSumNow( Mesh, x.Seg, x.Ape );
					List<uint[]> T2 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
					int nCarried0 = TwinCarried + ShapeCarried + StripInvert.SibSolved;
					_TwinOnly = !bSib;
					bool bOK = _ReorderForStripper( Mesh, r.Cluster, T2, null, r.InColl );
					_TwinOnly = false;
					ApartTris.Clear();
					if( !bOK || TwinCarried + ShapeCarried + StripInvert.SibSolved == nCarried0 || T2.Count * 3 != nNum ) {
						if( WasOrder != null ) _FinalOrder[r.Cluster] = WasOrder; else _FinalOrder.Remove( r.Cluster );
						continue;
					}
					_WriteRedo( x.Ape.Indices, r, T2 );
					if( bSegWas && !_SegSumNow( Mesh, x.Seg, x.Ape ) && SumOrder && (Mesh.Bones.Count == 0 || BonedSegSum) ) _SegmentSum( Mesh, x.Seg, x.Ape, x.Redos );
					TwinPassWritten++;
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_TWINDIAG" ) != null ) Console.WriteLine( "  twin: {0} seg {1} list at {2}: written from its twin's order after the segments (segment sum {3} -> {4})", Mesh.Name, x.Seg, r.Cluster.ListStart, bSegWas, _SegSumNow( Mesh, x.Seg, x.Ape ) );
#endif
				}
			}
		}
		// A searched list's new order into the .ape: as it is, or where its repeated triangles were written on copies of their
		// vertices, each repeat in turn (in the new order) on the next of its written copies...
		static void _WriteRedo( List<uint> Idx, _Redo r, List<uint[]> T2 ) {
			int nFirst = (int)r.Mtl.FirstIndex;
			if( r.Written == null ) {
				for( int t = 0; t < T2.Count; t++ ) for( int k = 0; k < 3; k++ ) Idx[nFirst + t * 3 + k] = T2[t][k];
				return;
			}
			Dictionary<string, List<int>> ByKey = new Dictionary<string, List<int>>();
			for( int e = 0; e < r.Tris.Count; e++ ) {
				string sKey = string.Join( ",", r.Tris[e].OrderBy( i => i ) );
				List<int> L;
				if( !ByKey.TryGetValue( sKey, out L ) ) ByKey[sKey] = L = new List<int>();
				L.Add( e );
			}
			Dictionary<string, int> Used = new Dictionary<string, int>();
			for( int t = 0; t < T2.Count; t++ ) {
				string sKey = string.Join( ",", T2[t].OrderBy( i => i ) );
				List<int> L;
				int n;
				Used.TryGetValue( sKey, out n );
				if( !ByKey.TryGetValue( sKey, out L ) || n >= L.Count ) {
					for( int k = 0; k < 3; k++ ) Idx[nFirst + t * 3 + k] = T2[t][k];
					continue;
				}
				Used[sKey] = n + 1;
				int e2 = L[n];
				for( int k = 0; k < 3; k++ ) {
					int j = Array.IndexOf( r.Tris[e2], T2[t][k] );
					Idx[nFirst + t * 3 + k] = j >= 0 ? r.Written[e2][j] : T2[t][k];
				}
			}
		}
		static Func<List<int[]>, bool> _ExtraSum;
		static StripInvert.SumSpec _ExtraSpec, _SegCheckSpec;
		class _SegCtx { public int Seg; public ApeSegment Ape; public List<_Redo> Redos; }
		static List<_SegCtx> _SegCtxs = new List<_SegCtx>();
		public static int MultiSumSolved, MultiSumLeft;
		static bool s_bMaterialPass;
		// (whether an order of r's list keeps its segment's sphere centre, and whether the segment has it now; null: not to be asked)
		static Func<List<int[]>, bool> _SegCheck( XbMesh Mesh, int s, ApeSegment Ape, _Redo r, out bool bRightNow ) {
			bRightNow = false;
			Vec3 Want = Mesh.Segs[s].Sphere.Pos;
			List<ApeMaterial> KM = _KongMtls( Ape );
			int nAt = KM.IndexOf( r.Mtl );
			if( nAt < 0 ) return null;
			List<Vec3> All = new List<Vec3>(), Before = new List<Vec3>(), After = new List<Vec3>();
			foreach( ApeMaterial m in KM ) _MtlCorners( Ape, m, All );
			if( All.Count == 0 ) return null;
			float fR = IntelSse.Rcp( (float)All.Count );
			float fAX = 0, fAY = 0, fAZ = 0;
			foreach( Vec3 p in All ) { fAX = (float)(fAX + p.X); fAY = (float)(fAY + p.Y); fAZ = (float)(fAZ + p.Z); }
			bRightNow = (float)(fAX * fR) == Want.X && (float)(fAY * fR) == Want.Y && (float)(fAZ * fR) == Want.Z;
			for( int k = 0; k < nAt; k++ ) _MtlCorners( Ape, KM[k], Before );
			for( int k = nAt + 1; k < KM.Count; k++ ) _MtlCorners( Ape, KM[k], After );
			float fPX = 0, fPY = 0, fPZ = 0;
			foreach( Vec3 p in Before ) { fPX = (float)(fPX + p.X); fPY = (float)(fPY + p.Y); fPZ = (float)(fPZ + p.Z); }
			Dictionary<int, Vec3> Pos = new Dictionary<int, Vec3>();
			XbCluster c = r.Cluster;
			List<int[]> VBT = Mesh.Triangles( c );
			if( VBT.Count != r.Orig.Count ) return null;
			// (the model-space positions the .ape holds now, a VB vertex's from the triangles as they went into the search)
			for( int t = 0; t < VBT.Count; t++ ) for( int k = 0; k < 3; k++ ) Pos[VBT[t][k]] = Ape.Verts[(int)r.Orig[t][k]].Pos;
			Vec3[] aAfter = After.ToArray();
			_SegCheckSpec = new StripInvert.SumSpec { PosOf = i => { Vec3 p; if( Pos.TryGetValue( i, out p ) ) return p; return null; }, SX = fPX, SY = fPY, SZ = fPZ, After = aAfter, Mul = fR, Want = Want, What = "seg" };
			return Order => {
				float fX = fPX, fY = fPY, fZ = fPZ;
				foreach( int[] f in Order ) {
					foreach( int i in f ) {
						Vec3 p;
						if( !Pos.TryGetValue( i, out p ) ) return false;
						fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z);
					}
				}
				for( int k = 0; k < aAfter.Length; k++ ) { fX = (float)(fX + aAfter[k].X); fY = (float)(fY + aAfter[k].Y); fZ = (float)(fZ + aAfter[k].Z); }
				return (float)(fX * fR) == Want.X && (float)(fY * fR) == Want.Y && (float)(fZ * fR) == Want.Z;
			};
		}
		// A material of several display lists whose sum the orders found do not give: each of its searched lists again, now that
		// the others' orders are known, held to the material's sum and to its segment's where the segment has it...
		public static bool MtlSumSegKeep = true;		// (--nomtlsumsegkeep)
		// (a segment's sum as pasm takes it from the .ape as it stands: its Kong materials' corners, two-sided copies after)...
		static bool _SegSumRight( XbMesh Mesh, int s, ApeSegment Ape ) {
			List<Vec3> All = new List<Vec3>();
			foreach( ApeMaterial m in _KongMtls( Ape ) ) _MtlCorners( Ape, m, All );
			if( All.Count == 0 ) return true;
			float fR = IntelSse.Rcp( (float)All.Count ), fX = 0, fY = 0, fZ = 0;
			foreach( Vec3 p in All ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
			Vec3 W = Mesh.Segs[s].Sphere.Pos;
			return (float)(fX * fR) == W.X && (float)(fY * fR) == W.Y && (float)(fZ * fR) == W.Z;
		}
		// (signed float steps per axis from the segment's wanted centre to its sum as the .ape stands)...
		static long[] _SegSumSteps( XbMesh Mesh, int s, ApeSegment Ape ) {
			List<Vec3> All = new List<Vec3>();
			foreach( ApeMaterial m in _KongMtls( Ape ) ) _MtlCorners( Ape, m, All );
			if( All.Count == 0 ) return new long[3];
			float fR = IntelSse.Rcp( (float)All.Count ), fX = 0, fY = 0, fZ = 0;
			foreach( Vec3 p in All ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
			Vec3 W = Mesh.Segs[s].Sphere.Pos;
			return new[] { _FStepsL( (float)(fX * fR), W.X ), _FStepsL( (float)(fY * fR), W.Y ), _FStepsL( (float)(fZ * fR), W.Z ) };
		}
		// (whether the segment's wanted centre is its box's as the .ape stands, to about 100 float steps of the box's size: the
		// positions may still move by steps (SphereFit), so not to the bit)...
		static bool _SegBoxLike( XbMesh Mesh, int s, ApeSegment Ape ) {
			if( Ape.Indices.Count == 0 ) return false;
			Vec3 Min = Ape.Verts[(int)Ape.Indices[0]].Pos, Max = Min;
			foreach( uint i in Ape.Indices ) {
				Vec3 p = Ape.Verts[(int)i].Pos;
				Min.X = Math.Min( Min.X, p.X ); Min.Y = Math.Min( Min.Y, p.Y ); Min.Z = Math.Min( Min.Z, p.Z );
				Max.X = Math.Max( Max.X, p.X ); Max.Y = Math.Max( Max.Y, p.Y ); Max.Z = Math.Max( Max.Z, p.Z );
			}
			Vec3 W = Mesh.Segs[s].Sphere.Pos;
			float fSize = Math.Max( Math.Max( Math.Max( Math.Abs( Min.X ), Math.Abs( Max.X ) ), Math.Max( Math.Abs( Min.Y ), Math.Abs( Max.Y ) ) ), Math.Max( Math.Abs( Min.Z ), Math.Abs( Max.Z ) ) );
			float fTol = fSize * 1e-5f;
			return Math.Abs( (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)) - W.X ) <= fTol && Math.Abs( (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)) - W.Y ) <= fTol && Math.Abs( (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f)) - W.Z ) <= fTol;
		}
		static long _FStepsL( float fGot, float fWant ) {
			long a = FBits.Of( fGot ), b = FBits.Of( fWant );
			if( a < 0 ) a = int.MinValue - a;
			if( b < 0 ) b = int.MinValue - b;
			return a - b;
		}
		static bool _NotFurther( long[] an, long[] an0 ) {
			for( int j = 0; j < 3; j++ ) if( Math.Abs( an[j] ) > Math.Abs( an0[j] ) ) return false;
			return true;
		}
		static void _MaterialSumPass( XbMesh Mesh ) {
			foreach( XbMaterial m in Mesh.Materials ) {
				if( m.Clusters.Count < 2 || _MtlSumRight( Mesh, m, null, null ) != 0 ) continue;
				bool bDone = false;
				foreach( _SegCtx x in _SegCtxs ) {
					foreach( _Redo r in x.Redos ) {
						if( bDone || !m.Clusters.Contains( r.Cluster ) ) continue;
						if( r.Mtl.Layers.Count > 0 && r.Mtl.Layers[0].TwoSided != 0 ) continue;
						int nFirst = (int)r.Mtl.FirstIndex, nNum = (int)r.Mtl.NumIndices;
						bool bNow;
						Func<List<int[]>, bool> Check = _SegCheck( Mesh, x.Seg, x.Ape, r, out bNow );
						if( Check == null ) continue;
						List<int[]> WasOrder;
						_FinalOrder.TryGetValue( r.Cluster, out WasOrder );
						// (a segment without its sum yet (SphereFit may still move its positions to it) is held not to get further off
						// on any axis: gormlftpoly segment 16, x 12 steps off here and put right by SphereFit, was taken 205 steps
						// off in z by its list's order for material 1, out of the positions' reach)...
						// (not a segment whose centre is its box's: its corners' sum is nowhere near the centre and means nothing.  godt_mcart
						// material 0 was put right by segment 1's list, a box segment; held, it was left: r29 mtl avgpos:2)...
						long[] anSeg0 = !bNow && MtlSumSegKeep && !_SegBoxLike( Mesh, x.Seg, x.Ape ) ? _SegSumSteps( Mesh, x.Seg, x.Ape ) : null;
						Func<List<int[]>, bool> NotFar = null;
						if( anSeg0 != null ) {
							StripInvert.SumSpec Sp = _SegCheckSpec;
							NotFar = O => {
								float fX = Sp.SX, fY = Sp.SY, fZ = Sp.SZ;
								foreach( int[] f in O ) foreach( int i in f ) { Vec3? q = Sp.PosOf( i ); if( q == null ) return false; fX = (float)(fX + q.Value.X); fY = (float)(fY + q.Value.Y); fZ = (float)(fZ + q.Value.Z); }
								foreach( Vec3 q in Sp.After ) { fX = (float)(fX + q.X); fY = (float)(fY + q.Y); fZ = (float)(fZ + q.Z); }
								return _NotFurther( new[] { _FStepsL( (float)(fX * Sp.Mul), Sp.Want.X ), _FStepsL( (float)(fY * Sp.Mul), Sp.Want.Y ), _FStepsL( (float)(fZ * Sp.Mul), Sp.Want.Z ) }, anSeg0 );
							};
						}
						_ExtraSum = bNow ? Check : ( NotFar ?? ( Order => true ) );
						_ExtraSpec = bNow ? _SegCheckSpec : null;
						// (no spec: what the answer hangs on besides, for ListCache.cs)
						if( !bNow ) {
							_Fnv h = new _Fnv { H = 7 };
							if( NotFar != null ) { foreach( long n in anSeg0 ) h.Add( (ulong)n ); _AddSpec( ref h, _SegCheckSpec, r.Orig.Count > 0 ? Mesh.Triangles( r.Cluster ).SelectMany( f => f ).Distinct().OrderBy( v => v ).ToArray() : new int[0] ); }
							_ExtraKey = h.H | 1;
						}
						List<uint[]> T2 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
						s_bMaterialPass = true;
						bool bOK = _ReorderForStripper( Mesh, r.Cluster, T2, null, r.InColl );
						s_bMaterialPass = false;
						_ExtraSum = null; _ExtraSpec = null; _ExtraKey = 0;
						ApartTris.Clear();
						// (an order the search hands back is not always one it held to the segment's sum: kept only if the segment that
						// had its sum still has it, as written.  gormlftpoly material 1 from segment 16's list: the material right, the
						// segment 12 / 1 / 205 steps off; the restored known orders (_PutFinal) let the pass see the material wrong)...
						List<uint> WasIdx = null;
						bool bSegKept = true;
						if( bOK && T2.Count * 3 == nNum && _MtlSumRight( Mesh, m, null, null ) == 1 ) {
							WasIdx = x.Ape.Indices.GetRange( nFirst, nNum );
							_WriteRedo( x.Ape.Indices, r, T2 );
							if( bNow && MtlSumSegKeep && !_SegSumRight( Mesh, x.Seg, x.Ape ) ) bSegKept = false;
							if( anSeg0 != null && !_NotFurther( _SegSumSteps( Mesh, x.Seg, x.Ape ), anSeg0 ) ) bSegKept = false;
						}
						if( WasIdx != null && bSegKept ) {
							bDone = true;
#if LMTOOLS
							if( Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null ) Console.WriteLine( "  mtlsum: {0} material {1}: put right by the list of segment {2} searched again", Mesh.Name, Mesh.Materials.IndexOf( m ), x.Seg );
#endif
						} else {
							if( WasIdx != null ) {
								for( int k = 0; k < nNum; k++ ) x.Ape.Indices[nFirst + k] = WasIdx[k];
#if LMTOOLS
								if( Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null ) Console.WriteLine( "  mtlsum: {0} material {1}: the order found loses segment {2}'s sum: not kept", Mesh.Name, Mesh.Materials.IndexOf( m ), x.Seg );
#endif
							}
							if( WasOrder != null ) _FinalOrder[r.Cluster] = WasOrder;
							else _FinalOrder.Remove( r.Cluster );
						}
					}
				}
				if( bDone ) MultiSumSolved++; else MultiSumLeft++;
			}
		}
		// The legal orders of a display list near one found: the strips, the first uses (StripOrder.Perfect, so only while that
		// list's own search runs) and the collision data's order and first corners all kept.  A walk from the order found, by
		// random near swaps, short moves and turns, each kept only while legal; seeded, so the same every run.  Of the orders it
		// passes, the first of each distinct Key (a sum) is handed back, up to nKeep...
		public static int WalkSteps = 6000, WalkKeep = 256;
// (a VB's vertices' positions, read once a mesh)
		static XbMesh _VPosMesh;
		static Vec3[][] _VPosAt;
		internal static Vec3 _VPos( XbMesh Mesh, int nVB, int i ) {
			if( _VPosMesh != Mesh ) { _VPosMesh = Mesh; _VPosAt = new Vec3[Mesh.VBs.Count][]; }
			Vec3[] a = _VPosAt[nVB];
			if( a == null ) _VPosAt[nVB] = a = Enumerable.Range( 0, (int)Mesh.VBs[nVB].VtxCount ).Select( v => Mesh.GetVertex( nVB, v ).Pos ).ToArray();
			return a[i];
		}
		// (an order a walk gives must also have the stripper write the compiled strips' indices: Perfect asks for the faces and first uses
		// alone, and a strip's first face turned can draw the same faces with a swap less: grdzzobby00's list at 2511, a fan of 8, came out
		// of the material's joint pass 2 indices short.  The walks go on over such orders as before; only what they give is held to it;
		// --nowalkindices)
		public static bool WalkIndices = true;
		public static int WalkIdxBad;
		static bool _WalkIdxOK( List<int[]> O ) {
			if( !WalkIndices || StripOrder.IndicesRight( O ) ) return true;
			WalkIdxBad++;
			return false;
		}
		static List<List<int[]>> _LegalWalk( XbMesh Mesh, XbCluster c, List<int[]> O0, int nSeed, Func<List<int[]>, ulong> Key, Func<List<int[]>, bool> Keep, int nKeep, out string sNote, Func<List<int[]>, int[]> Steps = null ) {
			Random Rng = new Random( nSeed );
			List<int[]> Cur = O0.Select( f => (int[])f.Clone() ).ToList();
			int N = Cur.Count;
			HashSet<ulong> Keys = new HashSet<ulong> { Key( Cur ) }, KeptKeys = new HashSet<ulong> { Key( Cur ) }, Orders = new HashSet<ulong> { _OrderHash( Cur ) };
			List<List<int[]>> Out = new List<List<int[]>>();
			Prof.In( "legalwalk" );
			int nTried = 0, nLegal = 0, nSwap = 0, nMove = 0, nTurn = 0, nKept = 0;
			int[] anOrdersAt = new int[4], anKeysAt = new int[4], anLo = { int.MaxValue, int.MaxValue, int.MaxValue }, anHi = { int.MinValue, int.MinValue, int.MinValue }, anHit = new int[4];
			for( int nStep = 0; nStep < WalkSteps && N > 1; nStep++ ) {
				if( (nStep + 1) % (WalkSteps / 4) == 0 && (nStep + 1) / (WalkSteps / 4) <= 4 ) { anOrdersAt[(nStep + 1) / (WalkSteps / 4) - 1] = Orders.Count; anKeysAt[(nStep + 1) / (WalkSteps / 4) - 1] = Keys.Count; }
				List<int[]> O = new List<int[]>( Cur );
				int nKind = Rng.Next( 3 ), a = Rng.Next( N );
				if( nKind == 0 ) {
					int b = a + 1 + Rng.Next( 8 );
					if( b >= N ) continue;
					int[] t = O[a]; O[a] = O[b]; O[b] = t;
				} else if( nKind == 1 ) {
					int b = a + Rng.Next( 33 ) - 16;
					if( b < 0 || b >= N || b == a ) continue;
					int[] t = O[a]; O.RemoveAt( a ); O.Insert( b, t );
				} else {
					int r = 1 + Rng.Next( 2 );
					int[] t = O[a];
					O[a] = new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] };
				}
				nTried++;
				Prof.In( "l.coll" );
				bool bCollOK = _SegCollOrderOk( Mesh, c, O );
				Prof.Out();
				if( !bCollOK || !StripOrder.Perfect( O ) ) continue;
				nLegal++;
				if( nKind == 0 ) nSwap++; else if( nKind == 1 ) nMove++; else nTurn++;
				Cur = O;
				Orders.Add( _OrderHash( O ) );
				if( Steps != null ) {
					// (diagnostic: how far this order's own sum lands from the one wanted, per axis in steps)
					int[] an = Steps( O );
					for( int j = 0; j < 3; j++ ) { anLo[j] = Math.Min( anLo[j], an[j] ); anHi[j] = Math.Max( anHi[j], an[j] ); if( an[j] == 0 ) anHit[j]++; }
					if( an[0] == 0 && an[1] == 0 && an[2] == 0 ) anHit[3]++;
				}
				ulong nKey = Key( O );
				Keys.Add( nKey );
				if( Out.Count < nKeep && (Keep == null || Keep( O )) && !KeptKeys.Contains( nKey ) && _WalkIdxOK( O ) && KeptKeys.Add( nKey ) ) { Out.Add( O.Select( f => (int[])f.Clone() ).ToList() ); nKept++; }
			}
			StripOrder.Perfect( O0 );
			Prof.Out();
			s_nWalkLegal = nLegal;
			sNote = string.Format( "{0} faces ({1} list, {2} strips), {3} tried, {4} legal ({5} swaps {6} moves {7} turns), distinct orders {8} (by quarters {9}), distinct sums {10} (by quarters {11}), kept {12}",
				N, c.ListTriCount, c.Strips.Count, nTried, nLegal, nSwap, nMove, nTurn, Orders.Count, string.Join( "/", anOrdersAt ), Keys.Count, string.Join( "/", anKeysAt ), nKept )
				+ (Steps != null && nLegal > 0 ? string.Format( "; own sum's steps from the one wanted x {0}..{1} y {2}..{3} z {4}..{5}, legal orders right x {6} y {7} z {8} all {9}", anLo[0], anHi[0], anLo[1], anHi[1], anLo[2], anHi[2], anHit[0], anHit[1], anHit[2], anHit[3] ) : "");
			return Out;
		}
		// A legal order of a list whose sums land where wanted (Dist 0): a walk from O0 by the same near changes as _LegalWalk,
		// each legal change taken when it brings the sums no further off (Dist: their steps, summed), else one in TargetUphill;
		// seeded, at most TargetSteps changes tried...
		public static bool TargetWalk = true;
		public static int TargetSteps = 20000, TargetUphill = 20;
		static List<int[]> _TargetWalk( XbMesh Mesh, XbCluster c, List<int[]> O0, int nSeed, Func<List<int[]>, long> Dist, out string sNote ) {
			Random Rng = new Random( nSeed );
			List<int[]> Cur = O0.Select( f => (int[])f.Clone() ).ToList();
			int N = Cur.Count;
			Prof.In( "targetwalk" );
			long nCur = Dist( Cur ), nBest = nCur;
			int nLegal = 0;
			List<int[]> Hit = nCur == 0 ? Cur : null;
			for( int nStep = 0; nStep < TargetSteps && N > 1 && Hit == null; nStep++ ) {
				List<int[]> O = new List<int[]>( Cur );
				int nKind = Rng.Next( 3 ), a = Rng.Next( N );
				if( nKind == 0 ) {
					int b = a + 1 + Rng.Next( 8 );
					if( b >= N ) continue;
					int[] t = O[a]; O[a] = O[b]; O[b] = t;
				} else if( nKind == 1 ) {
					int b = a + Rng.Next( 33 ) - 16;
					if( b < 0 || b >= N || b == a ) continue;
					int[] t = O[a]; O.RemoveAt( a ); O.Insert( b, t );
				} else {
					int r = 1 + Rng.Next( 2 );
					int[] t = O[a];
					O[a] = new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] };
				}
				long nD = Dist( O );
				bool bUp = nD > nCur;
				if( bUp && Rng.Next( TargetUphill ) != 0 ) continue;
				if( !_SegCollOrderOk( Mesh, c, O ) || !StripOrder.Perfect( O ) ) continue;
				nLegal++;
				Cur = O;
				nCur = nD;
				if( nD < nBest ) nBest = nD;
				if( nD == 0 && _WalkIdxOK( O ) ) Hit = O;
			}
			Prof.Out( "targetwalk" );
			StripOrder.Perfect( O0 );
			sNote = string.Format( "target walk: {0} legal changes, nearest {1}{2}", nLegal, nBest, Hit != null ? ", found" : "" );
			return Hit;
		}
		static long _StepDist( int[] an ) { long n = 0; foreach( int v in an ) n += Math.Min( 1L << 30, Math.Abs( (long)v ) ); return n; }
		static Func<List<int[]>, int[]> _SpecSteps( StripInvert.SumSpec Sp ) {
			if( Sp == null ) return null;
			return O => {
				float fX = Sp.SX, fY = Sp.SY, fZ = Sp.SZ;
				foreach( int[] f in O ) foreach( int i in f ) { Vec3? p = Sp.PosOf( i ); if( p == null ) return new[] { 1 << 30, 1 << 30, 1 << 30 }; fX = (float)(fX + p.Value.X); fY = (float)(fY + p.Value.Y); fZ = (float)(fZ + p.Value.Z); }
				foreach( Vec3 p in Sp.After ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
				return new[] { _FSteps( (float)(fX * Sp.Mul ), Sp.Want.X, 0 ), _FSteps( (float)(fY * Sp.Mul ), Sp.Want.Y, 1 ), _FSteps( (float)(fZ * Sp.Mul ), Sp.Want.Z, 2 ) };
			};
		}
		// (signed float steps from want to got: their bits as ordered integers)
		// (near zero, against the positions' size, a step is that of s_afStepFloor[j]: a coordinate about the origin counts its
		// steps at the size its sum's rounding has, not the tiny ones of its own value...)
		static float[] s_afStepFloor = { 0f, 0f, 0f };
		static void _SetStepFloor( IEnumerable<Vec3> P ) {
			float[] a = { 0f, 0f, 0f };
			foreach( Vec3 p in P ) { a[0] = Math.Max( a[0], Math.Abs( p.X ) ); a[1] = Math.Max( a[1], Math.Abs( p.Y ) ); a[2] = Math.Max( a[2], Math.Abs( p.Z ) ); }
			for( int j = 0; j < 3; j++ ) s_afStepFloor[j] = a[j] / 16f;
		}
		static int _FSteps( float fGot, float fWant, int j ) {
			float fF = s_afStepFloor[j];
			if( fF > 0 && Math.Abs( fWant ) < fF ) {
				if( fGot == fWant ) return 0;
				double fUlp = _Ulp( fF ), fD = Math.Round( ((double)fGot - fWant) / fUlp );
				if( fD == 0 ) fD = fGot > fWant ? 1 : -1;
				return (int)Math.Max( int.MinValue + 1, Math.Min( int.MaxValue, fD ) );
			}
			return _FSteps( fGot, fWant );
		}
		static int _FSteps( float fGot, float fWant ) {
			int a = FBits.Of( fGot ), b = FBits.Of( fWant );
			if( a < 0 ) a = int.MinValue - a;
			if( b < 0 ) b = int.MinValue - b;
			return (int)Math.Max( int.MinValue + 1, Math.Min( int.MaxValue, (long)a - b ) );
		}
		static ulong _OrderHash( List<int[]> O ) {
			ulong h = 1469598103934665603UL;
			foreach( int[] f in O ) foreach( int v in f ) { h ^= (ulong)(uint)v; h *= 1099511628211UL; }
			return h;
		}
		static ulong _SumKey( float fX, float fY, float fZ ) {
			return ((ulong)(uint)FBits.Of( fX ) * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)FBits.Of( fY ) << 21) ^ (ulong)(uint)FBits.Of( fZ ) * 1099511628211UL;
		}
		// A material whose sum a list's legal order gives only by losing that list's segment's sum (gom_dspns02 material 1: 3
		// orders of its list in segment 0 give it, every one loses the segment): each such order written, then the segment's
		// lists walked together for its sum again, each held to its own material's (_SegWalkJoint, this material now among
		// them).  Kept only if the material, the segment and every material that had its sum have them...
		public static bool MtlSegJoint = true;		// (--nomtlsegjoint)
		public static int MtlSegJointTries = 6, MtlSegJointSolved;
		static bool _MtlSegJoint( XbMesh Mesh, XbMaterial m, Dictionary<XbCluster, _Redo> RedoOf, Dictionary<XbCluster, _SegCtx> CtxOf, out string sNote ) {
			sNote = "";
			List<string> Notes = new List<string>();
			foreach( XbCluster c in m.Clusters ) {
				_Redo r;
				if( !RedoOf.TryGetValue( c, out r ) ) continue;
				_SegCtx x = CtxOf[c];
				if( !_SegSumNow( Mesh, x.Seg, x.Ape ) ) continue;
				int nNum = (int)r.Mtl.NumIndices;
				// (the list's legal orders that give the material, the others as they stand: the list's own search held to the
				// material's sum, each order it meets collected until MtlSegJointTries)
				List<List<int[]>> Found = new List<List<int[]>>();
				HashSet<ulong> Seen = new HashSet<ulong>();
				List<int[]> WasOrder;
				_FinalOrder.TryGetValue( c, out WasOrder );
				_ExtraSum = Order => {
					if( Order.Count * 3 != nNum || !StripOrder.Perfect( Order ) || !_SegCollOrderOk( Mesh, c, Order ) || _MtlSumRight( Mesh, m, c, Order ) != 1 ) return false;
					if( Seen.Add( _OrderHash( Order ) ) ) Found.Add( Order.Select( f => (int[])f.Clone() ).ToList() );
					return Found.Count >= MtlSegJointTries;
				};
				_ExtraSpec = null;
				List<uint[]> T0 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
				s_bMaterialPass = true;
				_ReorderForStripper( Mesh, c, T0, null, r.InColl );
				s_bMaterialPass = false;
				_ExtraSum = null;
				ApartTris.Clear();
				_PutFinal( c, WasOrder );
				Notes.Add( "s" + x.Seg + " list at " + c.ListStart + ": " + Found.Count + " orders give the material" );
				if( Found.Count == 0 ) continue;
				// (the materials that have their sums now, all of them: none may lose it)
				List<XbMaterial> Had = Mesh.Materials.Where( mm => mm != m && mm.Clusters.Count > 0 && _MtlSumRight( Mesh, mm, null, null ) == 1 ).ToList();
				List<Vec3> All = new List<Vec3>();
				foreach( ApeMaterial am in x.Ape.Materials ) _MtlCorners( x.Ape, am, All );
				float fR = IntelSse.Rcp( (float)All.Count );
				Vec3 Want = Mesh.Segs[x.Seg].Sphere.Pos;
				for( int o = 0; o < Found.Count; o++ ) {
					List<uint> WasIdx = new List<uint>( x.Ape.Indices );
					Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>();
					foreach( _Redo r2 in x.Redos ) { List<int[]> L; _FinalOrder.TryGetValue( r2.Cluster, out L ); WasFinal[r2.Cluster] = L; }
					List<uint[]> T2 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
					_ForceOrder = Found[o];
					bool bOK = _ReorderForStripper( Mesh, c, T2, null, r.InColl );
					_ForceOrder = null;
					ApartTris.Clear();
					string sWhy;
					if( bOK && T2.Count * 3 == nNum ) {
						_WriteRedo( x.Ape.Indices, r, T2 );
						_FinalOrder[c] = Found[o];
						if( _MtlSumRight( Mesh, m, null, null ) != 1 ) sWhy = "material not right as written";
						else if( !_SegWalkJoint( Mesh, x.Seg, x.Ape, x.Redos, fR, Want, () => _SegSumNow( Mesh, x.Seg, x.Ape ) ) ) sWhy = "segment walk left";
						else if( _MtlSumRight( Mesh, m, null, null ) != 1 ) sWhy = "material lost by the segment walk";
						else if( Had.Any( mm => _MtlSumRight( Mesh, mm, null, null ) != 1 ) ) sWhy = "another material lost";
						else if( !_SegSumNow( Mesh, x.Seg, x.Ape ) ) sWhy = "segment not right";
						else {
							Notes.Add( "order " + o + ": material and segment " + x.Seg + " right" );
							sNote = string.Join( "; ", Notes );
							MtlSegJointSolved++;
							return true;
						}
					} else sWhy = "not written";
					Notes.Add( "order " + o + ": " + sWhy );
					for( int i = 0; i < WasIdx.Count; i++ ) x.Ape.Indices[i] = WasIdx[i];
					foreach( var kv in WasFinal ) { if( kv.Value != null ) _FinalOrder[kv.Key] = kv.Value; else _FinalOrder.Remove( kv.Key ); }
				}
			}
			sNote = string.Join( "; ", Notes );
			return false;
		}
		// (a segment's sphere centre against its corners' sum as the .ape holds them now: as _SegmentSum's Right)
		static bool _SegSumNow( XbMesh Mesh, int s, ApeSegment Ape ) {
			List<Vec3> Seq = new List<Vec3>();
			foreach( ApeMaterial m in _KongMtls( Ape ) ) _MtlCorners( Ape, m, Seq );
			if( Seq.Count == 0 ) return false;
			float fR = IntelSse.Rcp( (float)Seq.Count ), fX = 0, fY = 0, fZ = 0;
			foreach( Vec3 p in Seq ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
			Vec3 Want = Mesh.Segs[s].Sphere.Pos;
			return (float)(fX * fR) == Want.X && (float)(fY * fR) == Want.Y && (float)(fZ * fR) == Want.Z;
		}
		// A material of several display lists whose sum no one list's other order gives (gom_dspns02 material 1, gormbridge 1,
		// grdlloadr00 0, ...): pasm adds every corner of its DL containers one after the other (MLMaterial::CalculateBoundingSphere,
		// each add a float), so each list's order moves the rounding of all that follow.  Each searched list's legal orders near
		// the one found are gathered (_LegalWalk, one of each distinct end sum; those that keep the list's segment's sum where the
		// segment has it), and the lists are gone through together, list after list, keeping each distinct running sum once (at
		// most MtlJointStates).  Written only if the material then comes out right and no segment's sum is lost...
		public static bool MtlJoint = true;
#if LMTOOLS
		static bool _JointDiag = Environment.GetEnvironmentVariable( "UNPASM_JOINTDIAG" ) != null;
#else
		static bool _JointDiag = false;
#endif
		public static int MtlJointStates = 20000, MtlJointSolved, MtlJointLeft, MtlJointLegs = 0, MtlJointLegMul = 4;
		static int s_nWalkLegal;
		static bool s_bCollectOnly;
		static void _MaterialJointPass( XbMesh Mesh ) {
			foreach( XbMaterial m in Mesh.Materials ) {
				if( m.Clusters.Count < 2 || _MtlSumRight( Mesh, m, null, null ) != 0 ) continue;
				Dictionary<XbCluster, List<List<int[]>>> Opts = new Dictionary<XbCluster, List<List<int[]>>>();
				Dictionary<XbCluster, _Redo> RedoOf = new Dictionary<XbCluster, _Redo>();
				Dictionary<XbCluster, _SegCtx> CtxOf = new Dictionary<XbCluster, _SegCtx>();
				bool bKnown = true;
				foreach( XbCluster c in m.Clusters ) {
					List<int[]> L = _KnownOrder( Mesh, c );
					if( L == null ) { bKnown = false; break; }
					Opts[c] = new List<List<int[]>> { L };
				}
				if( !bKnown ) continue;
				// (the running sum before each list, as the lists stand: each list's walk keys its orders by its own end sum from there)
				Dictionary<XbCluster, float[]> Start = new Dictionary<XbCluster, float[]>();
				Dictionary<XbCluster, Vec3[]> AfterOf = new Dictionary<XbCluster, Vec3[]>();
				for( int k = 0; k < m.Clusters.Count; k++ ) {
					List<Vec3> A = new List<Vec3>();
					for( int k2 = k + 1; k2 < m.Clusters.Count; k2++ ) foreach( int[] f in Opts[m.Clusters[k2]][0] ) foreach( int i in f ) A.Add( _VPos( Mesh, m.Clusters[k2].VB, i ) );
					AfterOf[m.Clusters[k]] = A.ToArray();
				}
				int nAll = 0;
				foreach( XbCluster c in m.Clusters ) nAll += Opts[c][0].Count * 3;
				_SetStepFloor( m.Clusters.SelectMany( c => Opts[c][0].SelectMany( f => f ).Select( i => _VPos( Mesh, c.VB, i ) ) ) );
				float fInvAll = (float)(1f / (float)nAll);
				{
					float fX = 0, fY = 0, fZ = 0;
					foreach( XbCluster c in m.Clusters ) {
						Start[c] = new[] { fX, fY, fZ };
						foreach( int[] f in Opts[c][0] ) foreach( int i in f ) { Vec3 p = _VPos( Mesh, c.VB, i ); fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
					}
				}
				List<string> Notes = new List<string>();
				Dictionary<XbCluster, List<int[]>> TargetOf = new Dictionary<XbCluster, List<int[]>>();
				// (legs: where the lists' orders together give no sum, each list that has legal changes is walked again, longer and on
				// another seed, and the lists gone through again with the orders of both; MtlJointLegs, --nomtljointlegs.  grdsslosh00
				// material 0, 21 lists: found from one state of its lists (b136), missed from another (o23: nearest 0 0 1 steps)...)
				HashSet<XbCluster> Free = new HashSet<XbCluster>();
				int[] anFound = null;
				List<float[]> States = null;
				int nCapped = 0, nCount = 0, nLegs = 0;
				float fInv = 0;
				Vec3 Avg = m.AveragePos;
				for( int nLeg = 0; nLeg <= MtlJointLegs && anFound == null && (nLeg == 0 || Free.Count > 0); nLeg++ ) {
					int nLegNow = nLeg;
					nLegs = nLeg;
					HashSet<XbCluster> LegDone = new HashSet<XbCluster>();
					foreach( _SegCtx x in _SegCtxs ) {
						foreach( _Redo r in x.Redos ) {
							if( !m.Clusters.Contains( r.Cluster ) || !LegDone.Add( r.Cluster ) ) continue;
							if( nLegNow > 0 && !Free.Contains( r.Cluster ) ) continue;
							if( r.Mtl.Layers.Count > 0 && r.Mtl.Layers[0].TwoSided != 0 ) continue;
							XbCluster c = r.Cluster;
							int nNum = (int)r.Mtl.NumIndices;
							bool bNow;
							Func<List<int[]>, bool> Check = _SegCheck( Mesh, x.Seg, x.Ape, r, out bNow );
							Func<List<int[]>, int[]> SegSteps = Check != null ? _SpecSteps( _SegCheckSpec ) : null;
							List<List<int[]>> Cands = Opts[c];
							float[] afS = Start[c];
							Func<List<int[]>, ulong> Key = O => {
								float fX = afS[0], fY = afS[1], fZ = afS[2];
								foreach( int[] f in O ) foreach( int i in f ) { Vec3 p = _VPos( Mesh, c.VB, i ); fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
								return _SumKey( fX, fY, fZ );
							};
							List<int[]> WasOrder;
							_FinalOrder.TryGetValue( c, out WasOrder );
							bool bWalked = false;
							string sNote = "no legal order met";
							Vec3[] aAfter = AfterOf[c];
							Vec3 AvgM = m.AveragePos;
							Func<List<int[]>, int[]> Steps = O => {
								float fX = afS[0], fY = afS[1], fZ = afS[2];
								foreach( int[] f in O ) foreach( int i in f ) { Vec3 p = _VPos( Mesh, c.VB, i ); fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
								foreach( Vec3 p in aAfter ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
								return new[] { _FSteps( (float)(fX * fInvAll), AvgM.X, 0 ), _FSteps( (float)(fY * fInvAll), AvgM.Y, 1 ), _FSteps( (float)(fZ * fInvAll), AvgM.Z, 2 ) };
							};
							_ExtraSum = Order => {
								if( bWalked ) return StripOrder.Perfect( Order );
								if( Order.Count * 3 != nNum || !StripOrder.Perfect( Order ) || !_SegCollOrderOk( Mesh, c, Order ) ) return false;
								bWalked = true;
								// (from the order the list has now where it is legal, else from this one)
								List<int[]> From = Cands[0].Count == Order.Count && _SegCollOrderOk( Mesh, c, Cands[0] ) && StripOrder.Perfect( Cands[0] ) ? Cands[0] : Order;
								if( From != Cands[0] && nLegNow == 0 ) Cands.Add( Order.Select( f => (int[])f.Clone() ).ToList() );
								if( nLegNow == 0 ) Cands.AddRange( _LegalWalk( Mesh, c, From, c.ListStart * 7919 + nNum, Key, bNow && Check != null ? Check : null, WalkKeep, out sNote, _JointDiag ? Steps : null ) );
								else {
									// (a later leg: a longer walk on another seed, its orders of end sums not met before added)
									int nWasSteps = WalkSteps;
									WalkSteps = nWasSteps * MtlJointLegMul;
									List<List<int[]>> More = _LegalWalk( Mesh, c, From, c.ListStart * 7919 + nNum + nLegNow * 15485863, Key, bNow && Check != null ? Check : null, WalkKeep, out sNote, _JointDiag ? Steps : null );
									WalkSteps = nWasSteps;
									HashSet<ulong> Had = new HashSet<ulong>( Cands.Select( O => Key( O ) ) );
									foreach( List<int[]> O in More ) if( Had.Add( Key( O ) ) ) Cands.Add( O );
									sNote = "leg " + nLegNow + ": " + sNote;
									return true;
								}
								if( s_nWalkLegal > 0 ) Free.Add( c );
								// (and one order of this list alone, the others as they are, held to the material's sum and the segment's where it has it)
								if( TargetWalk ) {
									string sT;
									List<int[]> T = _TargetWalk( Mesh, c, From, c.ListStart * 104729 + nNum, O => _StepDist( Steps( O ) ) + (bNow && SegSteps != null ? _StepDist( SegSteps( O ) ) : 0), out sT );
									if( T != null ) TargetOf[c] = T;
									sNote += "; " + sT;
								}
								return true;
							};
							_ExtraSpec = null;
							List<uint[]> T2 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
							s_bMaterialPass = true; s_bCollectOnly = true;
							// (the walks start from the order the list has where that is legal: asked first, without the list's whole
							// search, which only came back to it: the same orders, most of this pass's time gone)
							if( Cands[0].Count * 3 == nNum ) {
								_SolveInput = Cands[0]; StripOrder.OpenOnly = true;
								_ReorderForStripper( Mesh, c, T2, null, r.InColl );
								_SolveInput = null; StripOrder.OpenOnly = false;
								T2 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
							}
							if( !bWalked ) _ReorderForStripper( Mesh, c, T2, null, r.InColl );
							s_bMaterialPass = false; s_bCollectOnly = false;
							_ExtraSum = null;
							ApartTris.Clear();
							if( WasOrder != null ) _FinalOrder[c] = WasOrder; else _FinalOrder.Remove( c );
							RedoOf[c] = r;
							CtxOf[c] = x;
							Notes.Add( "s" + x.Seg + " list at " + c.ListStart + (bNow ? " (segment right)" : "") + ": " + sNote );
						}
					}
					// (the lists together: every distinct running sum after each list, from the orders of that list)
					nCount = 0;
					foreach( XbCluster c in m.Clusters ) nCount += Opts[c][0].Count * 3;
					fInv = (float)(1f / (float)nCount);
					States = new List<float[]> { new float[] { 0f, 0f, 0f } };
					List<List<int[]>> Back = new List<List<int[]>>();
					nCapped = 0;
					for( int k = 0; k < m.Clusters.Count; k++ ) {
						XbCluster c = m.Clusters[k];
						Vec3[][] aPos = Opts[c].Select( O => O.SelectMany( f => f ).Select( i => _VPos( Mesh, c.VB, i ) ).ToArray() ).ToArray();
						HashSet<ulong> At = new HashSet<ulong>();
						List<float[]> Next = new List<float[]>();
						List<int[]> NextBack = new List<int[]>();
						for( int st = 0; st < States.Count; st++ ) {
							for( int o = 0; o < aPos.Length; o++ ) {
								float fX = States[st][0], fY = States[st][1], fZ = States[st][2];
								foreach( Vec3 p in aPos[o] ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
								if( !At.Add( _SumKey( fX, fY, fZ ) ) ) continue;
								if( Next.Count >= MtlJointStates ) { nCapped++; continue; }
								Next.Add( new[] { fX, fY, fZ } );
								NextBack.Add( new[] { st, o } );
							}
						}
						Back.Add( NextBack );
						States = Next;
					}
					anFound = null;
					for( int st = 0; st < States.Count && anFound == null; st++ ) {
						if( (float)(States[st][0] * fInv) == Avg.X && (float)(States[st][1] * fInv) == Avg.Y && (float)(States[st][2] * fInv) == Avg.Z ) {
							anFound = new int[m.Clusters.Count];
							int cur = st;
							for( int k = m.Clusters.Count - 1; k >= 0; k-- ) { anFound[k] = Back[k][cur][1]; cur = Back[k][cur][0]; }
						}
					}
				}
				// (none: a list's own order found by the target walk, the first)
				if( anFound == null ) {
					foreach( XbCluster c in m.Clusters ) {
						List<int[]> T;
						if( !TargetOf.TryGetValue( c, out T ) ) continue;
						anFound = new int[m.Clusters.Count];
						anFound[m.Clusters.IndexOf( c )] = Opts[c].Count;
						Opts[c].Add( T );
						break;
					}
				}
				bool bDone = false;
				string sWhy = anFound == null ? "no sum" : "";
				if( anFound != null ) {
					// (written out: each list whose order changes, through the stripper's own path with that order forced)
					Dictionary<_SegCtx, List<uint>> WasIdx = new Dictionary<_SegCtx, List<uint>>();
					Dictionary<_SegCtx, bool> SegWas = new Dictionary<_SegCtx, bool>();
					Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>();
					bool bAll = true;
					for( int k = 0; k < m.Clusters.Count && bAll; k++ ) {
						if( anFound[k] == 0 ) continue;
						XbCluster c = m.Clusters[k];
						_Redo r;
						if( !RedoOf.TryGetValue( c, out r ) ) { bAll = false; break; }
						_SegCtx x = CtxOf[c];
						if( !WasIdx.ContainsKey( x ) ) { WasIdx[x] = new List<uint>( x.Ape.Indices ); SegWas[x] = _SegSumNow( Mesh, x.Seg, x.Ape ); }
						List<int[]> WasO;
						_FinalOrder.TryGetValue( c, out WasO );
						WasFinal[c] = WasO;
						int nNum = (int)r.Mtl.NumIndices;
						List<uint[]> T2 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
						_ForceOrder = Opts[c][anFound[k]];
						bool bOK = _ReorderForStripper( Mesh, c, T2, null, r.InColl );
						_ForceOrder = null;
						ApartTris.Clear();
						if( !bOK || T2.Count * 3 != nNum ) { bAll = false; sWhy = "not written"; break; }
						_WriteRedo( x.Ape.Indices, r, T2 );
						_FinalOrder[c] = Opts[c][anFound[k]];
					}
					if( bAll && _MtlSumRight( Mesh, m, null, null ) != 1 ) { bAll = false; sWhy = "written, sum not right"; }
					if( bAll ) foreach( var kv in SegWas ) if( kv.Value && !_SegSumNow( Mesh, kv.Key.Seg, kv.Key.Ape ) ) { bAll = false; sWhy = "a segment's sum lost (seg " + kv.Key.Seg + ")"; }
					if( bAll ) bDone = true;
					else {
						foreach( var kv in WasIdx ) for( int i = 0; i < kv.Value.Count; i++ ) kv.Key.Ape.Indices[i] = kv.Value[i];
						foreach( var kv in WasFinal ) { if( kv.Value != null ) _FinalOrder[kv.Key] = kv.Value; else _FinalOrder.Remove( kv.Key ); }
					}
				}
				string sSegJoint = "";
				if( !bDone && MtlSegJoint ) bDone = _MtlSegJoint( Mesh, m, RedoOf, CtxOf, out sSegJoint );
				if( bDone ) MtlJointSolved++; else MtlJointLeft++;
#if LMTOOLS
				if( (Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null || Environment.GetEnvironmentVariable( "UNPASM_MTLDIAG" ) != null || Environment.GetEnvironmentVariable( "UNPASM_JOINTDIAG" ) != null) && sSegJoint != "" ) Console.WriteLine( "  mtlsegjoint: {0} material {1}: {2}", Mesh.Name, Mesh.Materials.IndexOf( m ), sSegJoint );
				if( Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null || Environment.GetEnvironmentVariable( "UNPASM_MTLDIAG" ) != null || Environment.GetEnvironmentVariable( "UNPASM_JOINTDIAG" ) != null ) {
					Console.WriteLine( "  mtljoint: {0} material {1}: {2} lists, orders each {3}, {4} sums at the end{5}{7}: {6}", Mesh.Name, Mesh.Materials.IndexOf( m ), m.Clusters.Count,
						string.Join( " ", m.Clusters.Select( c => Opts[c].Count ) ), States.Count, nCapped > 0 ? " (" + nCapped + " over the cap)" : "", bDone ? (anFound == null ? "put right with its segment walked again" : "put right (" + string.Join( " ", anFound ) + ")") : "left, " + sWhy, nLegs > 0 ? ", " + nLegs + " more legs" : "" );
					foreach( string s in Notes ) Console.WriteLine( "  mtljoint:   {0}", s );
					// (how far the sums at the end are from the stored average, per axis in its own steps: the nearest)
					if( !bDone && States.Count > 0 ) {
						long[] anBest = { long.MaxValue, long.MaxValue, long.MaxValue };
						float[] afW = { Avg.X, Avg.Y, Avg.Z };
						foreach( float[] a in States ) for( int j = 0; j < 3; j++ ) {
							long d = Math.Abs( (long)FBits.Of( (float)(a[j] * fInv) ) - FBits.Of( afW[j] ) );
							if( d < anBest[j] ) anBest[j] = d;
						}
						Console.WriteLine( "  mtljoint:   nearest per axis (steps): {0} {1} {2}", anBest[0], anBest[1], anBest[2] );
					}
				}
#endif
			}
		}

		// (a display list's corners in the art's order where that is known: as found for the stripper, or the compiled list's
		// own where pasm did not strip it; null where it is not)
		static Dictionary<XbCluster, List<int[]>> _FinalOrder = new Dictionary<XbCluster, List<int[]>>();
		static void _PutFinal( XbCluster c, List<int[]> L ) { if( !FinalRestore ) return; if( L != null ) _FinalOrder[c] = L; else _FinalOrder.Remove( c ); }
		public static bool FinalRestore = true;		// (a list's known order put back after a segment search not kept: --nofinalrestore)
		public static bool MultiSum = true;
		static bool MtlSumDiag;
		static List<int[]> _KnownOrder( XbMesh Mesh, XbCluster c ) {
			List<int[]> L;
			if( _FinalOrder.TryGetValue( c, out L ) ) return L;
			if( c.StripCount == 0 && c.ListTriCount < 12 ) return Mesh.Triangles( c );
			return null;
		}
		// (a material of several display lists: does the sum of their corners, list after list, give its stored average position;
		// 1 yes, 0 no, 2 the box's centre, -1 a list's order not known)
		static int _MtlSumRight( XbMesh Mesh, XbMaterial m, XbCluster cOf, List<int[]> OrderOf ) {
			float fX = 0, fY = 0, fZ = 0;
			int nCount = 0;
			bool bFirst = true;
			Vec3 Min = new Vec3( 0, 0, 0 ), Max = Min;
			foreach( XbCluster c in m.Clusters ) {
				List<int[]> L = c == cOf ? OrderOf : _KnownOrder( Mesh, c );
				if( L == null ) return -1;
				foreach( int[] f in L ) foreach( int i in f ) {
					Vec3 p = _VPos( Mesh, c.VB, i );
					fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z);
					if( bFirst ) { Min = Max = p; bFirst = false; }
					Min.X = Math.Min( Min.X, p.X ); Min.Y = Math.Min( Min.Y, p.Y ); Min.Z = Math.Min( Min.Z, p.Z );
					Max.X = Math.Max( Max.X, p.X ); Max.Y = Math.Max( Max.Y, p.Y ); Max.Z = Math.Max( Max.Z, p.Z );
					nCount++;
				}
			}
			if( nCount == 0 ) return -1;
			Vec3 Avg = m.AveragePos;
			float fInv = (float)(1f / (float)nCount);
#if LMTOOLS
			if( MtlSumDiag ) Console.WriteLine( "  mtlsumdiag: {0} corners: {1:R},{2:R},{3:R} want {4:R},{5:R},{6:R}", nCount, (float)(fX * fInv), (float)(fY * fInv), (float)(fZ * fInv), Avg.X, Avg.Y, Avg.Z );
#endif
			if( (float)(fX * fInv) == Avg.X && (float)(fY * fInv) == Avg.Y && (float)(fZ * fInv) == Avg.Z ) return 1;
			if( Avg.X == (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)) && Avg.Y == (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)) && Avg.Z == (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f)) ) return 2;
			return 0;
		}
		public static int SegSumSolved, SegSumLeft;

		// The segment's sphere centre is a sum too: pasm adds every corner of every triangle of the segment's materials, in
		// their order, and multiplies by rcpss( count ) (ApeToKongFormat.cpp ComputeSegBoundingSphereFromKongTris; CFVec3's
		// /= is a multiply by fmath_Inv), unless the box's sphere is the smaller.  Where the segment as written doesn't give
		// the compiled centre, one of its searched display lists has another order than the art's: each in turn is searched
		// again for an order that gives the segment's sum too (and its material's, as before), and kept if the segment then
		// comes out right.  First for meshes without bones only (model space is the VB's); with bones since 12/18, from the
		// positions the .ape holds (d_chunk01, godm_brid01: the same sum)...
		// (a material's corners as pasm's segment sum meets them: its triangles in order, then, for a two-sided material, the
		// back faces pasm makes of them, each from its second corner: v1, v0, v2.  ApeToKongFormat.cpp, "Create backfaces")
		// (the segment's materials in pasm's order: KongDef.cpp AddMatToSeg puts each opaque one before the first that is
		// translucent or of a lower order number, each translucent one before the first translucent one of a lower order number,
		// else last: the sum walks that list, not the .ape's.  grmzcorro00 segments 16 and 20: a translucent *order material
		// before an opaque one; KongSegOrder, --nokongsegorder)...
		public static bool KongSegOrder = true;
		static readonly HashSet<int> s_TranslucentShaders = new HashSet<int> { 2, 5, 8, 16, 18, 20, 21, 22, 23, 29, 30, 31 };	// (KongDef.cpp _IsTranslucent)
		public static List<ApeMaterial> KongMtls( ApeSegment Ape ) { return _KongMtls( Ape ); }
		static List<ApeMaterial> _KongMtls( ApeSegment Ape ) {
			if( !KongSegOrder ) return Ape.Materials;
			List<ApeMaterial> L = new List<ApeMaterial>();
			foreach( ApeMaterial m in Ape.Materials ) {
				bool bT = s_TranslucentShaders.Contains( m.Commands.ShaderNum );
				int nAt = L.Count;
				for( int j = 0; j < L.Count; j++ ) {
					bool bTT = s_TranslucentShaders.Contains( L[j].Commands.ShaderNum );
					if( bT ? (bTT && m.Commands.OrderNum > L[j].Commands.OrderNum) : (bTT || m.Commands.OrderNum > L[j].Commands.OrderNum) ) { nAt = j; break; }
				}
				L.Insert( nAt, m );
			}
			return L;
		}
		static void _MtlCorners( ApeSegment Ape, ApeMaterial m, List<Vec3> Out ) {
			int nFirst = (int)m.FirstIndex, nNum = (int)m.NumIndices;
			for( int k = 0; k < nNum; k++ ) Out.Add( Ape.Verts[(int)Ape.Indices[nFirst + k]].Pos );
			if( !TwoSidedSegSum || m.Layers.Count == 0 || m.Layers[0].TwoSided == 0 ) return;
			for( int k = 0; k + 2 < nNum; k += 3 ) {
				Out.Add( Ape.Verts[(int)Ape.Indices[nFirst + k + 1]].Pos );
				Out.Add( Ape.Verts[(int)Ape.Indices[nFirst + k]].Pos );
				Out.Add( Ape.Verts[(int)Ape.Indices[nFirst + k + 2]].Pos );
			}
		}
		public static bool TwoSidedSegSum = true;
		public static bool CollOnlyPlace = true;
		public static bool OrphanQuads = true;		// (a run of vertices pasm kept without triangles that is flat four-cornered faces written as the exporter's two triangles a face: --noorphanquads...)
		public static int OrphanQuadRuns;
		public static bool CollOnlyFirst = true;		// (a drawn material's first vertex for an undrawn group's place: not one the group shares; --nocollonlyfirst...)
		public static int CollOnlyPlaced, CollOnlySorted;
		// A rigid segment's sphere centre is the sum of its corners' model-space positions, of which the mesh holds the bone-space
		// ones: several model floats give one bone-space float, and the sum of those found is a float step or two off.  Where
		// no order gives the centre and the sum is that near, vertices are moved a float step at a time, each still giving its
		// bone-space position, until the sum does (the box's sides stay)...
		static List<KeyValuePair<int, ApeSegment>> _FitSegs = new List<KeyValuePair<int, ApeSegment>>();
		public static bool SumNudge = true;
		public static int SumNudged, SumNudgeLeft;
		static void _NudgeSum( XbMesh Mesh, int s, ApeSegment Ape ) {
			XbSeg Seg = Mesh.Segs[s];
			if( Ape.Indices.Count == 0 || Seg.BoneMtxCount > 1 || Seg.BoneMtxIndex[0] >= Mesh.Bones.Count ) return;
			Mtx43 M2B = Mesh.Bones[Seg.BoneMtxIndex[0]].ModelToBone;
			List<int> Seq = new List<int>();
			foreach( ApeMaterial m in _KongMtls( Ape ) ) {
				int nFirst = (int)m.FirstIndex, nNum = (int)m.NumIndices;
				for( int k = 0; k < nNum; k++ ) Seq.Add( (int)Ape.Indices[nFirst + k] );
				if( !TwoSidedSegSum || m.Layers.Count == 0 || m.Layers[0].TwoSided == 0 ) continue;
				for( int k = 0; k + 2 < nNum; k += 3 ) { Seq.Add( (int)Ape.Indices[nFirst + k + 1] ); Seq.Add( (int)Ape.Indices[nFirst + k] ); Seq.Add( (int)Ape.Indices[nFirst + k + 2] ); }
			}
			if( Seq.Count == 0 ) return;
			float fR = IntelSse.Rcp( (float)Seq.Count );
			Vec3 W = Seg.Sphere.Pos;
			float[] afWant = { W.X, W.Y, W.Z };
			int[] anUsed = Seq.Distinct().ToArray();
			float[][] P = new float[Ape.Verts.Count][];
			foreach( int i in anUsed ) P[i] = new[] { Ape.Verts[i].Pos.X, Ape.Verts[i].Pos.Y, Ape.Verts[i].Pos.Z };
			int[] anSeq = Seq.ToArray();
			Func<int, float> Centre = j => { float f = 0; for( int k = 0; k < anSeq.Length; k++ ) f = (float)(f + P[anSeq[k]][j]); return (float)(f * fR); };
			float[] afC = { Centre( 0 ), Centre( 1 ), Centre( 2 ) };
			if( afC[0] == afWant[0] && afC[1] == afWant[1] && afC[2] == afWant[2] ) return;
			// (the box's centre, or not near: not this)
			float[] afMin = { float.MaxValue, float.MaxValue, float.MaxValue }, afMax = { float.MinValue, float.MinValue, float.MinValue };
			foreach( int i in anUsed ) for( int j = 0; j < 3; j++ ) { afMin[j] = Math.Min( afMin[j], P[i][j] ); afMax[j] = Math.Max( afMax[j], P[i][j] ); }
			bool bBox = true;
			for( int j = 0; j < 3; j++ ) {
				if( afWant[j] != (float)(afMin[j] + (float)((float)(afMax[j] - afMin[j]) * 0.5f)) ) bBox = false;
				if( Math.Abs( (double)afC[j] - afWant[j] ) > 64 * _Ulp( Math.Max( Math.Abs( afMin[j] ), Math.Abs( afMax[j] ) ) ) ) return;
			}
			if( bBox ) return;
			Vec3[] aBone = new Vec3[Ape.Verts.Count];
			foreach( int i in anUsed ) aBone[i] = _PasmToBone( M2B, Ape.Verts[i].Pos );
			Random Rng = new Random( 12345 + s );
			for( int j = 0; j < 3; j++ ) {
				int[] anFree = anUsed.Where( i => P[i][j] != afMin[j] && P[i][j] != afMax[j] ).ToArray();
				if( anFree.Length == 0 ) continue;
				for( int nTry = 0; nTry < 40000 && afC[j] != afWant[j]; nTry++ ) {
					int i = anFree[Rng.Next( anFree.Length )];
					float fOld = P[i][j], fNew = _StepFloat( fOld, afC[j] < afWant[j] ? 1 : -1 );
					if( fNew <= afMin[j] || fNew >= afMax[j] ) continue;
					P[i][j] = fNew;
					Vec3 b = _PasmToBone( M2B, new Vec3( P[i][0], P[i][1], P[i][2] ) );
					if( b.X != aBone[i].X || b.Y != aBone[i].Y || b.Z != aBone[i].Z ) { P[i][j] = fOld; continue; }
					float fC = Centre( j );
					if( Math.Abs( (double)fC - afWant[j] ) > Math.Abs( (double)afC[j] - afWant[j] ) ) { P[i][j] = fOld; continue; }
					afC[j] = fC;
				}
			}
			// (...and where one axis alone cannot move, a bone turned against the model's axes: a vertex to another of the
			// positions within two steps on each axis that give its bone-space position, kept while the three centres together
			// come no further off.  godm_tank01's segment 0: no single step held)
			if( afC[0] != afWant[0] || afC[1] != afWant[1] || afC[2] != afWant[2] ) {
				double[] afUlp = { _Ulp( afWant[0] ), _Ulp( afWant[1] ), _Ulp( afWant[2] ) };
				Func<double> Err = () => Math.Abs( (double)afC[0] - afWant[0] ) / afUlp[0] + Math.Abs( (double)afC[1] - afWant[1] ) / afUlp[1] + Math.Abs( (double)afC[2] - afWant[2] ) / afUlp[2];
				int[] anFree = anUsed.Where( i => P[i][0] != afMin[0] && P[i][0] != afMax[0] && P[i][1] != afMin[1] && P[i][1] != afMax[1] && P[i][2] != afMin[2] && P[i][2] != afMax[2] ).ToArray();
				float[][][] Alt = new float[Ape.Verts.Count][][];
				double fE = Err();
				for( int nTry = 0; nTry < 30000 && fE != 0 && anFree.Length > 0; nTry++ ) {
					int i = anFree[Rng.Next( anFree.Length )];
					if( Alt[i] == null ) {
						List<float[]> L = new List<float[]>();
						for( int dx = -2; dx <= 2; dx++ ) for( int dy = -2; dy <= 2; dy++ ) for( int dz = -2; dz <= 2; dz++ ) {
							float[] q = { _StepFloat( P[i][0], dx ), _StepFloat( P[i][1], dy ), _StepFloat( P[i][2], dz ) };
							if( q[0] <= afMin[0] || q[0] >= afMax[0] || q[1] <= afMin[1] || q[1] >= afMax[1] || q[2] <= afMin[2] || q[2] >= afMax[2] ) continue;
							Vec3 b = _PasmToBone( M2B, new Vec3( q[0], q[1], q[2] ) );
							if( b.X == aBone[i].X && b.Y == aBone[i].Y && b.Z == aBone[i].Z ) L.Add( q );
						}
						Alt[i] = L.ToArray();
					}
					if( Alt[i].Length < 2 ) continue;
					float[] Old = P[i], New = Alt[i][Rng.Next( Alt[i].Length )];
					if( New[0] == Old[0] && New[1] == Old[1] && New[2] == Old[2] ) continue;
					float[] afOldC = (float[])afC.Clone();
					P[i] = New;
					for( int j = 0; j < 3; j++ ) if( New[j] != Old[j] ) afC[j] = Centre( j );
					double fNewE = Err();
					if( fNewE > fE ) { P[i] = Old; afC = afOldC; continue; }
					fE = fNewE;
				}
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null ) Console.WriteLine( "  nudge: {0} seg {1}: {2} corners, {3} vertices; centre {4:R},{5:R},{6:R} want {7:R},{8:R},{9:R}", Mesh.Name, s, anSeq.Length, anUsed.Length, afC[0], afC[1], afC[2], afWant[0], afWant[1], afWant[2] );
#endif
			if( afC[0] != afWant[0] || afC[1] != afWant[1] || afC[2] != afWant[2] ) { SumNudgeLeft++; return; }
			foreach( int i in anUsed ) Ape.Verts[i].Pos = new Vec3( P[i][0], P[i][1], P[i][2] );
			SumNudged++;
		}

		// An undrawn material's order for the segment's sum, from the order it has: unpasm wrote the triangles packet after
		// packet as the collision tree gives them, the art had them as the modeller's tool did, which runs through the packets
		// (gomp04hil1a: a ring of quads over four packets, two quads' second triangles written after the ring).  First each
		// triangle that shares an edge with one before it and stands apart from it moved up to follow it (every choice of
		// these while they are few), then any one triangle moved, then any two (up to 64 triangles)...
		public static bool NoDrawMoves = true;
		public static int NoDrawMoved;
		public static long NoDrawDraws = 3000000, NoDrawWork = 400000000;
		static int[] _NoDrawMove( ApeSegment Ape, uint[][] T, long[] anPacket, float fPX, float fPY, float fPZ, List<Vec3> After, float fR, Vec3 Want ) {
			int n = T.Length;
			Vec3[][] P = T.Select( f => f.Select( i => Ape.Verts[(int)i].Pos ).ToArray() ).ToArray();
			Func<int[], bool> Sum = O => {
				float fX = fPX, fY = fPY, fZ = fPZ;
				for( int k = 0; k < O.Length; k++ ) {
					Vec3[] q = P[O[k]];
					fX = (float)(fX + q[0].X); fY = (float)(fY + q[0].Y); fZ = (float)(fZ + q[0].Z);
					fX = (float)(fX + q[1].X); fY = (float)(fY + q[1].Y); fZ = (float)(fZ + q[1].Z);
					fX = (float)(fX + q[2].X); fY = (float)(fY + q[2].Y); fZ = (float)(fZ + q[2].Z);
				}
				foreach( Vec3 p in After ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
				return (float)(fX * fR) == Want.X && (float)(fY * fR) == Want.Y && (float)(fZ * fR) == Want.Z;
			};
			// (does an order keep each packet's triangles in the packet's order?  The triangles are numbered in it)
			// (...and bring the vertices in as the order given does?  The collision data's vertices are numbered by it:
			// gomp04hil1a and gomp01hil3a came out with other collision indices from orders that did not, r65s)
			List<uint> Seq = new List<uint>();
			{
				HashSet<uint> Sn = new HashSet<uint>();
				foreach( uint[] f in T ) foreach( uint i in f ) if( Sn.Add( i ) ) Seq.Add( i );
			}
			HashSet<uint> SeenK = new HashSet<uint>();
			Func<int[], bool> Keeps = O => {
				SeenK.Clear();
				int nNext = 0;
				foreach( int t in O ) foreach( uint i in T[t] ) if( SeenK.Add( i ) ) { if( Seq[nNext] != i ) return false; nNext++; }
				if( anPacket == null ) return true;
				Dictionary<long, int> Last = new Dictionary<long, int>();
				foreach( int t in O ) {
					int nWas;
					if( Last.TryGetValue( anPacket[t], out nWas ) && nWas > t ) return false;
					Last[anPacket[t]] = t;
				}
				return true;
			};
			Func<int[], int, int, int[]> Move = ( O, nFrom, nTo ) => {
				// (the triangle at nFrom to stand at nTo)
				List<int> L = new List<int>( O );
				int t = L[nFrom];
				L.RemoveAt( nFrom );
				L.Insert( nTo, t );
				return L.ToArray();
			};
			int[] Id = Enumerable.Range( 0, n ).ToArray();
			// The triangles that follow a neighbour late: t shares an edge with an earlier u and does not stand right after it...
			Func<int, int, bool> Edge = ( a, b ) => T[a].Count( i => T[b].Contains( i ) ) >= 2;
			List<int[]> Late = new List<int[]>();
			for( int t = 2; t < n; t++ ) {
				if( Edge( t, t - 1 ) ) continue;
				for( int u = 0; u < t - 1; u++ ) {
					// (u's quad is not whole yet: the triangle after u is not its neighbour)
					if( Edge( t, u ) && !Edge( u, u + 1 ) && (u == 0 || !Edge( u, u - 1 )) ) { Late.Add( new[] { t, u } ); break; }
				}
			}
			List<int[]> Starts = new List<int[]> { Id };
			if( Late.Count > 0 && Late.Count <= 14 ) {
				for( int nMask = 1; nMask < (1 << Late.Count); nMask++ ) {
					List<int> L = new List<int>( Id );
					for( int k = 0; k < Late.Count; k++ ) {
						if( (nMask & (1 << k)) == 0 ) continue;
						L.Remove( Late[k][0] );
						L.Insert( L.IndexOf( Late[k][1] ) + 1, Late[k][0] );
					}
					int[] O = L.ToArray();
					if( !Keeps( O ) ) continue;
					if( Sum( O ) ) { NoDrawMoved++; return O; }
					if( nMask == (1 << Late.Count) - 1 ) Starts.Add( O );
				}
			}
			foreach( int[] S in Starts ) {
				for( int a = 0; a < n; a++ ) {
					for( int b = 0; b < n; b++ ) {
						if( a == b ) continue;
						int[] O = Move( S, a, b );
						if( !Keeps( O ) ) continue;
						if( Sum( O ) ) { NoDrawMoved++; return O; }
					}
				}
			}
			// (then the packets run together at random, each kept in its order: how long a run stays on a packet varies.  The
			// sums of such orders are few, a ring's coordinates cancel, so a draw has a fair chance)
			if( anPacket != null ) {
				List<long> Ids = anPacket.Distinct().ToList();
				int[][] aQ = Ids.Select( id => Enumerable.Range( 0, n ).Where( t => anPacket[t] == id ).ToArray() ).ToArray();
				if( aQ.Length >= 2 && aQ.Length <= 64 ) {
					Random Rng = new Random( n * 7919 + aQ.Length );
					int[] anAt = new int[aQ.Length], O = new int[n], anCan = new int[aQ.Length];
					Dictionary<uint, int> SeqAt = new Dictionary<uint, int>();
					for( int k = 0; k < Seq.Count; k++ ) SeqAt[Seq[k]] = k;
					// (what a triangle brings in, in its corners' order, when nIn vertices are in: -1 if not the next ones)
					Func<int, int, int> Brings = ( t, nIn ) => {
						int nNew = nIn;
						foreach( uint i in T[t] ) { int nPos = SeqAt[i]; if( nPos < nNew ) continue; if( nPos != nNew ) return -1; nNew++; }
						return nNew;
					};
					long nDraws = Math.Min( NoDrawDraws, NoDrawWork / n );
					for( long nDraw = 0; nDraw < nDraws; nDraw++ ) {
						double fStay = new[] { 0.0, 0.5, 0.8, 0.9, 0.97 }[nDraw % 5];
						Array.Clear( anAt, 0, anAt.Length );
						int q = -1, nIn = 0;
						bool bWhole = true;
						for( int k = 0; k < n; k++ ) {
							if( q < 0 || anAt[q] >= aQ[q].Length || Brings( aQ[q][anAt[q]], nIn ) < 0 || Rng.NextDouble() >= fStay ) {
								// (another packet whose next triangle brings the next vertices in, or none)
								int nCan = 0;
								for( int j = 0; j < aQ.Length; j++ ) if( anAt[j] < aQ[j].Length && Brings( aQ[j][anAt[j]], nIn ) >= 0 ) anCan[nCan++] = j;
								if( nCan == 0 ) { bWhole = false; break; }
								q = anCan[Rng.Next( nCan )];
							}
							nIn = Brings( aQ[q][anAt[q]], nIn );
							O[k] = aQ[q][anAt[q]++];
						}
						if( bWhole && Sum( O ) ) { NoDrawMoved++; return (int[])O.Clone(); }
					}
				}
			}
			if( n > 64 ) return null;
			foreach( int[] S in Starts ) {
				for( int a = 0; a < n; a++ ) {
					for( int b = 0; b < n; b++ ) {
						if( a == b ) continue;
						int[] O1 = Move( S, a, b );
						if( !Keeps( O1 ) ) continue;
						for( int c = 0; c < n; c++ ) {
							for( int d = 0; d < n; d++ ) {
								if( c == d ) continue;
								int[] O = Move( O1, c, d );
								if( !Keeps( O ) ) continue;
								if( Sum( O ) ) { NoDrawMoved++; return O; }
							}
						}
					}
				}
			}
			return null;
		}

		// (an order of a list against the collision data: each face's collision triangle in turn, its first corner, and the order
		// within each packet; as mesh-a3-mtlnear's _CollOrderOk...)
		public static bool _SegCollOrderOk( XbMesh Mesh, XbCluster Cl, List<int[]> N ) {
			_CollFaces C = _CollOf( Mesh, Cl );
			int nStamp = ++C.Stamp;
			foreach( int[] f in N ) {
				_CollFace F;
				if( !C.ByFace.TryGetValue( _RotKeyN( f[0], f[1], f[2] ), out F ) ) continue;
				if( F.Stamp != nStamp ) { F.Stamp = nStamp; F.Next = 0; }
				if( F.Next >= F.T.Length ) continue;
				int[] a = F.T[F.Next++];		// (its packet's number, its place there, its first corner)
				if( f[0] != a[2] ) return false;
				if( C.LastAt[a[0]] == nStamp && a[1] < C.Last[a[0]] ) return false;
				C.LastAt[a[0]] = nStamp;
				C.Last[a[0]] = a[1];
			}
			return true;
		}
		// (a list's faces' collision triangles, by the face turned to its least corner)
		class _CollFace { public int[][] T; public int Next, Stamp; }
		class _CollFaces { public Dictionary<ulong, _CollFace> ByFace = new Dictionary<ulong, _CollFace>(); public int[] Last, LastAt; public int Stamp; }
		static Dictionary<XbCluster, _CollFaces> _CollOfList = new Dictionary<XbCluster, _CollFaces>();
		static XbMesh _CollOfMesh;
		static ulong _RotKeyN( int a, int b, int c ) {
			if( b < a && b < c ) return ((ulong)(uint)b << 42) | ((ulong)(uint)c << 21) | (ulong)(uint)a;
			if( c < a && c < b ) return ((ulong)(uint)c << 42) | ((ulong)(uint)a << 21) | (ulong)(uint)b;
			return ((ulong)(uint)a << 42) | ((ulong)(uint)b << 21) | (ulong)(uint)c;
		}
		static _CollFaces _CollOf( XbMesh Mesh, XbCluster Cl ) {
			if( _CollOfMesh != Mesh ) { _CollOfMesh = Mesh; _CollOfList.Clear(); }
			_CollFaces C;
			if( _CollOfList.TryGetValue( Cl, out C ) ) return C;
			_CollOfList[Cl] = C = new _CollFaces();
			Dictionary<string, List<XbCollTri>> ByFace = _CollByFace( Mesh, Cl.VB );
			Dictionary<int, int> Packets = new Dictionary<int, int>();
			foreach( int[] f in Mesh.Triangles( Cl ) ) {
				ulong nKey = _RotKeyN( f[0], f[1], f[2] );
				List<XbCollTri> L;
				if( C.ByFace.ContainsKey( nKey ) || !ByFace.TryGetValue( _RotKey( f[0], f[1], f[2] ), out L ) ) continue;
				if( SegColl && L.Any( t => t.Seg != Cl.Seg ) ) L = L.Where( t => t.Seg == Cl.Seg ).ToList();
				C.ByFace[nKey] = new _CollFace { T = L.Select( t => {
					int nPacket = (t.Tree << 24) | (t.Node << 8) | t.Packet, n;
					if( !Packets.TryGetValue( nPacket, out n ) ) Packets[nPacket] = n = Packets.Count;
					return new[] { n, t.Order, t.Idx[0] };
				} ).ToArray() };
			}
			C.Last = new int[Packets.Count]; C.LastAt = new int[Packets.Count];
			return C;
		}
		static void _SegmentSum( XbMesh Mesh, int s, ApeSegment Ape, List<_Redo> Redos ) {
			if( Ape.Indices.Count == 0 ) return;
			Vec3 Want = Mesh.Segs[s].Sphere.Pos;
			List<Vec3> All = new List<Vec3>();
			foreach( ApeMaterial m in _KongMtls( Ape ) ) _MtlCorners( Ape, m, All );
			if( All.Count == 0 ) return;
			float fR = IntelSse.Rcp( (float)All.Count );
			Func<bool> Right = () => {
				float fX = 0, fY = 0, fZ = 0;
				List<Vec3> Seq = new List<Vec3>();
				foreach( ApeMaterial m in _KongMtls( Ape ) ) _MtlCorners( Ape, m, Seq );
				foreach( Vec3 p in Seq ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
				return (float)(fX * fR) == Want.X && (float)(fY * fR) == Want.Y && (float)(fZ * fR) == Want.Z;
			};
			if( Right() ) return;
			// (the box's centre: nothing to find)
			Vec3 Min = Ape.Verts[(int)Ape.Indices[0]].Pos, Max = Min;
			foreach( uint i in Ape.Indices ) {
				Vec3 p = Ape.Verts[(int)i].Pos;
				Min.X = Math.Min( Min.X, p.X ); Min.Y = Math.Min( Min.Y, p.Y ); Min.Z = Math.Min( Min.Z, p.Z );
				Max.X = Math.Max( Max.X, p.X ); Max.Y = Math.Max( Max.Y, p.Y ); Max.Z = Math.Max( Max.Z, p.Z );
			}
			if( Want.X == (float)((float)(Min.X + Max.X) * 0.5f) && Want.Y == (float)((float)(Min.Y + Max.Y) * 0.5f) && Want.Z == (float)((float)(Min.Z + Max.Z) * 0.5f) ) return;
			// (as pasm has it: Min + (Max - Min) * 0.5, utils.h utils_GetBoundingSphereFromMinMax; the line above misses it by a
			// last digit in places, and every list of such a segment was searched again for nothing: gocc_gate00, gorm_glow01)
			if( Want.X == (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)) && Want.Y == (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)) && Want.Z == (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f)) ) return;
			// (the box's centre but for a float step or two: a box of positions the mesh no longer has exactly, a rigid segment's
			// model-space ones; and a sum further off than an order can move it: neither is for the searches below, which
			// would only find an order that gives the centre by chance)
			if( SegSumGuard ) {
				float fSX = 0, fSY = 0, fSZ = 0;
				foreach( Vec3 p in All ) { fSX = (float)(fSX + p.X); fSY = (float)(fSY + p.Y); fSZ = (float)(fSZ + p.Z); }
				double[] afSum = { (float)(fSX * fR), (float)(fSY * fR), (float)(fSZ * fR) }, afWant = { Want.X, Want.Y, Want.Z };
				double[] afBoxC = { (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)), (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)), (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f)) };
				double[] afScale = { _Ulp( Math.Max( Math.Abs( Min.X ), Math.Abs( Max.X ) ) ), _Ulp( Math.Max( Math.Abs( Min.Y ), Math.Abs( Max.Y ) ) ), _Ulp( Math.Max( Math.Abs( Min.Z ), Math.Abs( Max.Z ) ) ) };
				double fEBox = 0, fESum = 0;
				for( int j = 0; j < 3; j++ ) {
					fEBox = Math.Max( fEBox, Math.Abs( afWant[j] - afBoxC[j] ) / afScale[j] );
					fESum = Math.Max( fESum, Math.Abs( afWant[j] - afSum[j] ) / afScale[j] );
				}
				// (a mesh without bones has its positions exactly: a centre that is not the box's to the bit is a sum, however near
				// the box's it lies: gomp04hil1a, a hill about the origin, 2.9e-07 against 0)
				if( (fEBox <= 6 && fEBox <= fESum && (Mesh.Bones.Count > 0 || !SegSumExactBox)) || fESum > 512 ) {
					SegSumLeft++;
					return;
				}
			}
			// (for the lists together, below: each list's other orders that are right in all but the segment's sum)
			List<_Redo> CandRedo = new List<_Redo>();
			List<List<List<int[]>>> CandOrders = new List<List<List<int[]>>>();
			List<Dictionary<int, Vec3>> CandPos = new List<Dictionary<int, Vec3>>();
			foreach( _Redo r in Redos ) {
				int nFirst = (int)r.Mtl.FirstIndex, nNum = (int)r.Mtl.NumIndices;
				List<ApeMaterial> KM = _KongMtls( Ape );
				int nAt = KM.IndexOf( r.Mtl );
				if( nAt < 0 || (TwoSidedSegSum && r.Mtl.Layers.Count > 0 && r.Mtl.Layers[0].TwoSided != 0) ) continue;
				List<List<int[]>> Cands = new List<List<int[]>>();
				HashSet<string> CandSeen = new HashSet<string>();
				float fPX = 0, fPY = 0, fPZ = 0;
				List<Vec3> Before = new List<Vec3>();
				for( int k = 0; k < nAt; k++ ) _MtlCorners( Ape, KM[k], Before );
				foreach( Vec3 p in Before ) { fPX = (float)(fPX + p.X); fPY = (float)(fPY + p.Y); fPZ = (float)(fPZ + p.Z); }
				List<Vec3> After = new List<Vec3>();
				for( int k = nAt + 1; k < KM.Count; k++ ) _MtlCorners( Ape, KM[k], After );
				Dictionary<int, Vec3> Pos = new Dictionary<int, Vec3>();
				XbCluster c = r.Cluster;
				if( Mesh.Bones.Count > 0 ) {
					// (a mesh with bones: the sum is of the model-space positions the .ape holds, a VB vertex's from the triangles as
					// they went into the search, which are the cluster's one for one)
					List<int[]> VBT = Mesh.Triangles( c );
					if( VBT.Count != r.Orig.Count ) continue;
					for( int t = 0; t < VBT.Count; t++ ) for( int k = 0; k < 3; k++ ) Pos[VBT[t][k]] = Ape.Verts[(int)r.Orig[t][k]].Pos;
				}
				_ExtraSpec = new StripInvert.SumSpec { PosOf = i => { Vec3 p; if( !Pos.TryGetValue( i, out p ) ) Pos[i] = p = _VPos( Mesh, c.VB, i ); return p; }, SX = fPX, SY = fPY, SZ = fPZ, After = After.ToArray(), Mul = fR, Want = Want, What = "seg" };
				bool bNearDone = false;
				_ExtraSum = Order => {
					float fX = fPX, fY = fPY, fZ = fPZ;
					foreach( int[] f in Order ) {
						foreach( int i in f ) {
							Vec3 p;
							if( !Pos.TryGetValue( i, out p ) ) Pos[i] = p = _VPos( Mesh, c.VB, i );
							fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z);
						}
					}
					foreach( Vec3 p in After ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
					bool bRight = (float)(fX * fR) == Want.X && (float)(fY * fR) == Want.Y && (float)(fZ * fR) == Want.Z;
#if LMTOOLS
					if( !bRight && !bNearDone && Environment.GetEnvironmentVariable( "UNPASM_SEGNEAR" ) != null && Order.Count * 3 == nNum && StripOrder.Perfect( Order ) ) {
						// (diagnostic: every single swap, move and turn of this legal order: how many give the segment's sum, and of
						// those how many keep the collision data's order and first corners, and the strips...)
						bNearDone = true;
						Func<List<int[]>, bool> Gives = O => {
							float gX = fPX, gY = fPY, gZ = fPZ;
							foreach( int[] f in O ) foreach( int i in f ) { Vec3 p = Pos.ContainsKey( i ) ? Pos[i] : _VPos( Mesh, c.VB, i ); gX = (float)(gX + p.X); gY = (float)(gY + p.Y); gZ = (float)(gZ + p.Z); }
							foreach( Vec3 p in After ) { gX = (float)(gX + p.X); gY = (float)(gY + p.Y); gZ = (float)(gZ + p.Z); }
							return (float)(gX * fR) == Want.X && (float)(gY * fR) == Want.Y && (float)(gZ * fR) == Want.Z;
						};
						List<int[]> Base = Order.Select( f => (int[])f.Clone() ).ToList();
						int nN = Base.Count, nSum = 0, nColl = 0, nStrip = 0;
						List<string> Ok = new List<string>();
						Action<List<int[]>, string> Test = ( O, sWhat ) => {
							if( !Gives( O ) ) return;
							nSum++;
							if( !_SegCollOrderOk( Mesh, c, O ) ) return;
							nColl++;
							if( !StripOrder.Perfect( O ) ) return;
							nStrip++;
							// (and the material's own average, where the material is this one list)
							string sMtl = "";
							XbMaterial Mm = Mesh.Materials.FirstOrDefault( mm => mm.Clusters.Contains( c ) );
							if( Mm != null && Mm.Clusters.Count == 1 ) {
								float hX = 0, hY = 0, hZ = 0, fInv = (float)(1f / (float)(O.Count * 3));
								foreach( int[] f in O ) foreach( int i in f ) { Vec3 p = _VPos( Mesh, c.VB, i ); hX = (float)(hX + p.X); hY = (float)(hY + p.Y); hZ = (float)(hZ + p.Z); }
								sMtl = (float)(hX * fInv) == Mm.AveragePos.X && (float)(hY * fInv) == Mm.AveragePos.Y && (float)(hZ * fInv) == Mm.AveragePos.Z ? " (material's average right)" : " (material's average lost)";
							}
							if( Ok.Count < 8 ) Ok.Add( sWhat + sMtl );
						};
						for( int a = 0; a < nN; a++ ) for( int b = 0; b < nN; b++ ) {
							if( a == b ) continue;
							if( a < b ) { List<int[]> O = new List<int[]>( Base ); int[] t = O[a]; O[a] = O[b]; O[b] = t; Test( O, "swap " + a + "," + b ); }
							if( b != a + 1 ) { List<int[]> O = new List<int[]>( Base ); int[] t = O[a]; O.RemoveAt( a ); O.Insert( b, t ); Test( O, "move " + a + "->" + b ); }
						}
						for( int a = 0; a < nN; a++ ) for( int r2 = 1; r2 < 3; r2++ ) { List<int[]> O = new List<int[]>( Base ); int[] t = O[a]; O[a] = new[] { t[r2], t[(r2 + 1) % 3], t[(r2 + 2) % 3] }; Test( O, "turn " + a + "/" + r2 ); }
						Console.WriteLine( "  segnear: {0} seg {1} list at {2} ({3} faces): single changes giving the sum {4}, in collision order {5}, strips too {6}{7}", Mesh.Name, s, c.ListStart, nN, nSum, nColl, nStrip, Ok.Count > 0 ? ": " + string.Join( " ", Ok ) : "" );
						StripOrder.Perfect( Order );
					}
#endif
					if( !bRight && JointSegSum && Cands.Count < JointCands && Order.Count * 3 == nNum && StripOrder.Perfect( Order ) && CandSeen.Add( string.Join( ";", Order.Select( f => f[0] + "," + f[1] + "," + f[2] ) ) ) ) {
						Cands.Add( Order.Select( f => (int[])f.Clone() ).ToList() );
					}
					return bRight;
				};
				List<uint[]> T2 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
				// (the search sets the list's known order to what it finds: put back unless that is written, or the materials' sums
				// are taken later from an order the .ape does not hold: gomp04hil1b mtl 2, whose sum then looked lost)
				List<int[]> WasFinal;
				_FinalOrder.TryGetValue( c, out WasFinal );
				_SolveCands = Cands;
				bool bOK = _ReorderForStripper( Mesh, c, T2, null, r.InColl );
				_SolveCands = null;
				_ExtraSum = null; _ExtraSpec = null;
				ApartTris.Clear();
				if( Cands.Count > 0 ) { CandRedo.Add( r ); CandOrders.Add( Cands ); CandPos.Add( Pos ); }
				if( !bOK || T2.Count * 3 != nNum ) { _PutFinal( c, WasFinal ); continue; }
				List<uint> Was = Ape.Indices.GetRange( nFirst, nNum );
				_WriteRedo( Ape.Indices, r, T2 );
				if( Right() ) {
					SegSumSolved++;
					return;
				}
				for( int k = 0; k < nNum; k++ ) Ape.Indices[nFirst + k] = Was[k];
				_PutFinal( c, WasFinal );
			}
			// An undrawn material's triangles: their order is known only by the vertices they bring in, so every order that
			// brings its vertices in as now, while they are few (gomrescrt01..09: 12 collision-only triangles, the sum their order's)...
			if( NoDrawSegSum ) {
				List<ApeMaterial> KM = _KongMtls( Ape );
				for( int nAt = 0; nAt < KM.Count; nAt++ ) {
					ApeMaterial m = KM[nAt];
					int nFirst = (int)m.FirstIndex, nTris = (int)m.NumIndices / 3;
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) == "2" ) {
						long[] anPk;
						_NoDrawPackets.TryGetValue( m, out anPk );
						List<long> Ids = anPk == null ? new List<long>() : anPk.Distinct().ToList();
						Console.WriteLine( "  segdiag: material {0} flags {5:x}: {1} triangles, two-sided {2}, packets {3}: {4}", nAt, nTris, m.Layers.Count > 0 ? m.Layers[0].TwoSided : -1, Ids.Count,
							string.Join( " ", Enumerable.Range( 0, nTris ).Select( t => (anPk == null || anPk.Length != nTris ? "?" : Ids.IndexOf( anPk[t] ).ToString()) + ":" + Ape.Indices[nFirst + t * 3] + "," + Ape.Indices[nFirst + t * 3 + 1] + "," + Ape.Indices[nFirst + t * 3 + 2] ) ), m.Flags );
					}
#endif
					if( (m.Flags & 0x01) == 0 || nTris < 2 || (nTris > 48 && !NoDrawMoves) || (m.Layers.Count > 0 && m.Layers[0].TwoSided != 0) ) continue;
					float fPX = 0, fPY = 0, fPZ = 0;
					List<Vec3> Before = new List<Vec3>(), After = new List<Vec3>();
					for( int k = 0; k < nAt; k++ ) _MtlCorners( Ape, KM[k], Before );
					for( int k = nAt + 1; k < KM.Count; k++ ) _MtlCorners( Ape, KM[k], After );
					foreach( Vec3 p in Before ) { fPX = (float)(fPX + p.X); fPY = (float)(fPY + p.Y); fPZ = (float)(fPZ + p.Z); }
					HashSet<uint> Seen0 = new HashSet<uint>();
					for( int k = 0; k < nAt; k++ ) for( int i = 0; i < (int)KM[k].NumIndices; i++ ) Seen0.Add( Ape.Indices[(int)KM[k].FirstIndex + i] );
					uint[][] T = Enumerable.Range( 0, nTris ).Select( t => new[] { Ape.Indices[nFirst + t * 3], Ape.Indices[nFirst + t * 3 + 1], Ape.Indices[nFirst + t * 3 + 2] } ).ToArray();
					// (the vertices in the order they come in now)
					List<uint> Seq = new List<uint>();
					{
						HashSet<uint> Sn = new HashSet<uint>( Seen0 );
						foreach( uint[] f in T ) foreach( uint i in f ) if( Sn.Add( i ) ) Seq.Add( i );
					}
					Dictionary<uint, int> SeqAt = new Dictionary<uint, int>();
					for( int k = 0; k < Seq.Count; k++ ) SeqAt[Seq[k]] = k;
					bool[] abUsed = new bool[nTris];
					int[] anOrd = new int[nTris];
					int[] anFound = null;
					// (a packet's triangles stay in the packet's order: gomrescrt01 to 06 had the sum from an order that was not the collision data's)
					long[] anPacket;
					if( !_NoDrawPackets.TryGetValue( m, out anPacket ) || anPacket.Length != nTris ) anPacket = null;
					long nLeaves = 0;
					Action<int, int, float, float, float> Rec = null;
					Rec = ( n, nIn, fX, fY, fZ ) => {
						if( anFound != null || nLeaves > 400000 ) return;
						if( n == nTris ) {
							nLeaves++;
							foreach( Vec3 p in After ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
							if( (float)(fX * fR) == Want.X && (float)(fY * fR) == Want.Y && (float)(fZ * fR) == Want.Z ) anFound = (int[])anOrd.Clone();
							return;
						}
						for( int t = 0; t < nTris && anFound == null; t++ ) {
							if( abUsed[t] ) continue;
							int nNew = nIn;
							bool bOK = true;
							if( anPacket != null ) for( int t2 = 0; t2 < t && bOK; t2++ ) if( !abUsed[t2] && anPacket[t2] == anPacket[t] ) bOK = false;
							if( !bOK ) continue;
							foreach( uint i in T[t] ) {
								int nPos;
								if( !SeqAt.TryGetValue( i, out nPos ) || nPos < nNew ) continue;
								if( nPos != nNew ) { bOK = false; break; }
								nNew++;
							}
							if( !bOK ) continue;
							float x = fX, y = fY, z = fZ;
							foreach( uint i in T[t] ) { Vec3 p = Ape.Verts[(int)i].Pos; x = (float)(x + p.X); y = (float)(y + p.Y); z = (float)(z + p.Z); }
							abUsed[t] = true;
							anOrd[n] = t;
							Rec( n + 1, nNew, x, y, z );
							abUsed[t] = false;
						}
					};
					if( nTris <= 48 ) Rec( 0, 0, fPX, fPY, fPZ );
					// (more triangles, or none of those orders: the order as it stands with one triangle moved, then two, each
					// packet's triangles kept in the packet's order: _NoDrawMove)
					if( anFound == null && NoDrawMoves ) anFound = _NoDrawMove( Ape, T, anPacket, fPX, fPY, fPZ, After, fR, Want );
#if LMTOOLS
					if( anFound != null && Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) == "2" ) Console.WriteLine( "  segdiag: order found: {0}", string.Join( " ", anFound ) );
#endif
					if( anFound == null ) continue;
					List<uint> WasN = Ape.Indices.GetRange( nFirst, nTris * 3 );
					for( int t = 0; t < nTris; t++ ) for( int k = 0; k < 3; k++ ) Ape.Indices[nFirst + t * 3 + k] = T[anFound[t]][k];
					if( Right() ) {
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null ) Console.WriteLine( "  segdiag: {0} seg {1}: put right by the order of an undrawn material's {2} triangles ({3} orders tried)", Mesh.Name, s, nTris, nLeaves );
#endif
						SegSumSolved++;
						return;
					}
					for( int k = 0; k < nTris * 3; k++ ) Ape.Indices[nFirst + k] = WasN[k];
				}
			}
			// No one list's other order gives it: the lists together.  Each searched list's orders found above (right in strips,
			// first uses, the collision data's order and its own material's sum), one of each, every way while they are few...
			if( JointSegSum && CandRedo.Count >= 2 ) {
				List<ApeMaterial> KM = _KongMtls( Ape );
				int nM = KM.Count;
				List<Vec3[]>[] Opt = new List<Vec3[]>[nM];
				int[] anRedo = new int[nM];
				for( int k = 0; k < nM; k++ ) {
					List<Vec3> Seq = new List<Vec3>();
					_MtlCorners( Ape, KM[k], Seq );
					Opt[k] = new List<Vec3[]> { Seq.ToArray() };
					anRedo[k] = -1;
				}
				for( int j = 0; j < CandRedo.Count; j++ ) {
					int nAt = KM.IndexOf( CandRedo[j].Mtl );
					if( anRedo[nAt] >= 0 ) continue;
					anRedo[nAt] = j;
					XbCluster c = CandRedo[j].Cluster;
					foreach( List<int[]> Order in CandOrders[j] ) {
						Vec3[] a = new Vec3[Order.Count * 3];
						int n = 0;
						foreach( int[] f in Order ) foreach( int i in f ) { Vec3 p; if( !CandPos[j].TryGetValue( i, out p ) ) p = _VPos( Mesh, c.VB, i ); a[n++] = p; }
						Opt[nAt].Add( a );
					}
				}
				// (few enough to go through them all: the longest list of orders loses its last ones)
				for( ; ; ) {
					double fProd = 1;
					int nMost = 0;
					for( int k = 0; k < nM; k++ ) { fProd *= Opt[k].Count; if( Opt[k].Count > Opt[nMost].Count ) nMost = k; }
					if( fProd <= JointCombos ) break;
					Opt[nMost].RemoveAt( Opt[nMost].Count - 1 );
				}
				int[] anPick = new int[nM], anFound = null;
				Action<int, float, float, float> Rec = null;
				Rec = ( k, fX, fY, fZ ) => {
					if( anFound != null ) return;
					if( k == nM ) {
						if( (float)(fX * fR) == Want.X && (float)(fY * fR) == Want.Y && (float)(fZ * fR) == Want.Z ) anFound = (int[])anPick.Clone();
						return;
					}
					for( int o = 0; o < Opt[k].Count && anFound == null; o++ ) {
						float x = fX, y = fY, z = fZ;
						foreach( Vec3 p in Opt[k][o] ) { x = (float)(x + p.X); y = (float)(y + p.Y); z = (float)(z + p.Z); }
						anPick[k] = o;
						Rec( k + 1, x, y, z );
					}
				};
				Rec( 0, 0f, 0f, 0f );
				if( anFound != null ) {
					List<uint> WasAll = new List<uint>( Ape.Indices );
					Dictionary<XbCluster, List<int[]>> WasFinals = new Dictionary<XbCluster, List<int[]>>();
					foreach( _Redo r in CandRedo ) { List<int[]> L; _FinalOrder.TryGetValue( r.Cluster, out L ); WasFinals[r.Cluster] = L; }
					bool bAll = true;
					for( int k = 0; k < nM && bAll; k++ ) {
						if( anFound[k] == 0 ) continue;
						_Redo r = CandRedo[anRedo[k]];
						int nFirst = (int)r.Mtl.FirstIndex, nNum = (int)r.Mtl.NumIndices;
						List<uint[]> T2 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
						_ForceOrder = CandOrders[anRedo[k]][anFound[k] - 1];
						bool bOK = _ReorderForStripper( Mesh, r.Cluster, T2, null, r.InColl );
						_ForceOrder = null;
						ApartTris.Clear();
						if( !bOK || T2.Count * 3 != nNum ) { bAll = false; break; }
						_WriteRedo( Ape.Indices, r, T2 );
					}
					if( bAll && Right() ) {
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null ) Console.WriteLine( "  segdiag: {0} seg {1}: put right by {2} lists together ({3})", Mesh.Name, s, anFound.Count( n => n > 0 ), string.Join( " ", Opt.Select( o => o.Count ) ) );
#endif
						SegSumSolved++;
						SegSumJoint++;
						return;
					}
					for( int k = 0; k < WasAll.Count; k++ ) Ape.Indices[k] = WasAll[k];
					foreach( var kv in WasFinals ) _PutFinal( kv.Key, kv.Value );
				}
			}
			// (still left: the lists' legal orders walked, all together: _SegWalkJoint)
			Prof.In( "segwalk" );
			bool bWalkOK = SegWalk && _SegWalkJoint( Mesh, s, Ape, Redos, fR, Want, Right );
			Prof.Out();
			if( bWalkOK ) { SegSumSolved++; SegWalkSolved++; return; }
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null ) Console.WriteLine( "  segdiag: {0} seg {1}: left; other orders of its lists: {2}", Mesh.Name, s, string.Join( " ", CandOrders.Select( o => o.Count ) ) );
#endif
			SegSumLeft++;
		}
		// A segment's sum that neither one list's order nor the orders the searches met together give (gowr4hall01, wewk_arch):
		// each searched list's legal orders near the one it has (_LegalWalk: one of each distinct running sum of the segment, of
		// those that keep the list's own material's sum where the material has it), and the segment's materials gone through
		// together in their order, keeping each distinct running sum once (at most MtlJointStates).  Written only if the
		// segment then comes out right and no material's sum is lost...
		public static bool SegWalk = false;		// (off: r27 put 3 segments right and lost their materials; --segwalk)
		public static int SegWalkSolved;
		static bool _SegWalkJoint( XbMesh Mesh, int s, ApeSegment Ape, List<_Redo> Redos, float fR, Vec3 Want, Func<bool> Right ) {
			int nM = Ape.Materials.Count;
			List<Vec3[]>[] Opt = new List<Vec3[]>[nM];
			List<List<int[]>>[] OptOrder = new List<List<int[]>>[nM];
			_Redo[] aRedo = new _Redo[nM];
			float[][] afStart = new float[nM][];
			{
				float fX = 0, fY = 0, fZ = 0;
				for( int k = 0; k < nM; k++ ) {
					List<Vec3> Seq = new List<Vec3>();
					_MtlCorners( Ape, Ape.Materials[k], Seq );
					Opt[k] = new List<Vec3[]> { Seq.ToArray() };
					OptOrder[k] = new List<List<int[]>> { null };
					afStart[k] = new[] { fX, fY, fZ };
					foreach( Vec3 p in Seq ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
				}
			}
			_SetStepFloor( Opt.SelectMany( o => o[0] ) );
			List<string> Notes = new List<string>();
			List<int[]> TargetOf2 = null;
			int nTargetAt = -1;
			foreach( _Redo r in Redos ) {
				int nAt = Ape.Materials.IndexOf( r.Mtl );
				if( nAt < 0 || aRedo[nAt] != null || (TwoSidedSegSum && r.Mtl.Layers.Count > 0 && r.Mtl.Layers[0].TwoSided != 0) ) continue;
				XbCluster c = r.Cluster;
				int nNum = (int)r.Mtl.NumIndices;
				Dictionary<int, Vec3> Pos = new Dictionary<int, Vec3>();
				List<int[]> VBT = Mesh.Triangles( c );
				if( Mesh.Bones.Count > 0 ) {
					if( VBT.Count != r.Orig.Count ) continue;
					for( int t = 0; t < VBT.Count; t++ ) for( int k = 0; k < 3; k++ ) Pos[VBT[t][k]] = Ape.Verts[(int)r.Orig[t][k]].Pos;
				} else {
					foreach( int[] f in VBT ) foreach( int i in f ) if( !Pos.ContainsKey( i ) ) Pos[i] = _VPos( Mesh, c.VB, i );
				}
				float[] afS = afStart[nAt];
				List<Vec3> SegAfter = new List<Vec3>();
				for( int k = nAt + 1; k < nM; k++ ) SegAfter.AddRange( Opt[k][0] );
				Func<List<int[]>, int[]> Steps = O => {
					float fX = afS[0], fY = afS[1], fZ = afS[2];
					foreach( int[] f in O ) foreach( int i in f ) { Vec3 p; if( !Pos.TryGetValue( i, out p ) ) return new[] { 0x7fffffff, 0x7fffffff, 0x7fffffff }; fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
					foreach( Vec3 p in SegAfter ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
					return new[] { _FSteps( (float)(fX * fR), Want.X, 0 ), _FSteps( (float)(fY * fR), Want.Y, 1 ), _FSteps( (float)(fZ * fR), Want.Z, 2 ) };
				};
				Func<List<int[]>, ulong> Key = O => {
					float fX = afS[0], fY = afS[1], fZ = afS[2];
					foreach( int[] f in O ) foreach( int i in f ) { Vec3 p; if( !Pos.TryGetValue( i, out p ) ) return 0; fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
					return _SumKey( fX, fY, fZ );
				};
				XbMaterial MtlOf = Mesh.Materials.FirstOrDefault( m => m.Clusters.Contains( c ) );
				Func<List<int[]>, bool> Keep = null;
				// (a list whose material's sum our arithmetic does not give now is not touched: pasm may have it right from this
				// order by a rule not modelled here, and r27 lost gowr4hall01's, gomp04hil1b's and goss_tier's so)
				int nMtlNow = MtlOf == null ? -1 : _MtlSumRight( Mesh, MtlOf, null, null );
				if( nMtlNow != 1 && nMtlNow != 2 ) { Notes.Add( "mtl " + nAt + " list at " + c.ListStart + ": not walked, its material's sum not given now (" + nMtlNow + ")" ); continue; }
				if( nMtlNow == 1 ) Keep = O => _MtlSumRight( Mesh, MtlOf, c, O ) == 1;
#if LMTOOLS
				if( _JointDiag ) { MtlSumDiag = true; int nW = MtlOf == null ? -9 : _MtlSumRight( Mesh, MtlOf, null, null ); MtlSumDiag = false; Console.WriteLine( "  segwalk:   mtl {0}: material {1} of {2} lists, its sum now {3}, known order {4}", nAt, MtlOf == null ? -1 : Mesh.Materials.IndexOf( MtlOf ), MtlOf == null ? 0 : MtlOf.Clusters.Count, nW, _KnownOrder( Mesh, c ) == null ? "none" : "yes" ); }
#endif
				List<List<int[]>> Found = new List<List<int[]>>();
				List<int[]> TFound = null;
				List<int[]> WasOrder;
				_FinalOrder.TryGetValue( c, out WasOrder );
				bool bWalked = false;
				string sNote = "no legal order met";
				_ExtraSum = Order => {
					if( bWalked ) return StripOrder.Perfect( Order );
					if( Order.Count * 3 != nNum || !StripOrder.Perfect( Order ) || !_SegCollOrderOk( Mesh, c, Order ) ) return false;
					bWalked = true;
					List<int[]> Now = _KnownOrder( Mesh, c );
					List<int[]> From = Now != null && Now.Count == Order.Count && _SegCollOrderOk( Mesh, c, Now ) && StripOrder.Perfect( Now ) ? Now : Order;
					if( From != Now && (Keep == null || Keep( Order )) ) Found.Add( Order.Select( f => (int[])f.Clone() ).ToList() );
					Found.AddRange( _LegalWalk( Mesh, c, From, c.ListStart * 7919 + nNum, Key, Keep, WalkKeep, out sNote, _JointDiag ? Steps : null ) );
					if( TargetWalk ) {
						string sT;
						TFound = _TargetWalk( Mesh, c, From, c.ListStart * 104729 + nNum, O => _StepDist( Steps( O ) ) + (Keep != null && !Keep( O ) ? 1L << 20 : 0), out sT );
						sNote += "; " + sT;
					}
					return true;
				};
				_ExtraSpec = null;
				List<uint[]> T2 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
				s_bCollectOnly = true;
				_ReorderForStripper( Mesh, c, T2, null, r.InColl );
				s_bCollectOnly = false;
				_ExtraSum = null;
				ApartTris.Clear();
				if( WasOrder != null ) _FinalOrder[c] = WasOrder; else _FinalOrder.Remove( c );
				if( TFound != null && TargetOf2 == null ) { TargetOf2 = TFound; nTargetAt = nAt; }
				Notes.Add( "mtl " + nAt + " list at " + c.ListStart + (Keep != null ? " (material right)" : "") + ": " + sNote );
				aRedo[nAt] = r;
				foreach( List<int[]> O in Found ) {
					Vec3[] a = new Vec3[O.Count * 3];
					int n = 0;
					bool bOK = true;
					foreach( int[] f in O ) foreach( int i in f ) { Vec3 p; if( !Pos.TryGetValue( i, out p ) ) bOK = false; a[n++] = p; }
					if( !bOK ) continue;
					Opt[nAt].Add( a );
					OptOrder[nAt].Add( O );
				}
			}
			// (the materials together, in the segment's order: every distinct running sum)
			List<float[]> States = new List<float[]> { new float[] { 0f, 0f, 0f } };
			List<List<int[]>> Back = new List<List<int[]>>();
			int nCapped = 0;
			for( int k = 0; k < nM; k++ ) {
				HashSet<ulong> At = new HashSet<ulong>();
				List<float[]> Next = new List<float[]>();
				List<int[]> NextBack = new List<int[]>();
				for( int st = 0; st < States.Count; st++ ) {
					for( int o = 0; o < Opt[k].Count; o++ ) {
						float fX = States[st][0], fY = States[st][1], fZ = States[st][2];
						foreach( Vec3 p in Opt[k][o] ) { fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
						if( !At.Add( _SumKey( fX, fY, fZ ) ) ) continue;
						if( Next.Count >= MtlJointStates ) { nCapped++; continue; }
						Next.Add( new[] { fX, fY, fZ } );
						NextBack.Add( new[] { st, o } );
					}
				}
				Back.Add( NextBack );
				States = Next;
			}
			int[] anFound = null;
			for( int st = 0; st < States.Count && anFound == null; st++ ) {
				if( (float)(States[st][0] * fR) == Want.X && (float)(States[st][1] * fR) == Want.Y && (float)(States[st][2] * fR) == Want.Z ) {
					anFound = new int[nM];
					int cur = st;
					for( int k = nM - 1; k >= 0; k-- ) { anFound[k] = Back[k][cur][1]; cur = Back[k][cur][0]; }
				}
			}
			if( anFound == null && TargetOf2 != null ) {
				anFound = new int[nM];
				anFound[nTargetAt] = OptOrder[nTargetAt].Count;
				OptOrder[nTargetAt].Add( TargetOf2 );
			}
			bool bDone = false;
			string sWhy = anFound == null ? "no sum" : "";
			if( anFound != null ) {
				List<uint> WasAll = new List<uint>( Ape.Indices );
				Dictionary<XbMaterial, bool> MtlWas = new Dictionary<XbMaterial, bool>();
				Dictionary<XbCluster, List<int[]>> WasFinal = new Dictionary<XbCluster, List<int[]>>();
				bool bAll = true;
				for( int k = 0; k < nM && bAll; k++ ) {
					if( anFound[k] == 0 ) continue;
					_Redo r = aRedo[k];
					XbCluster c = r.Cluster;
					XbMaterial MtlOf = Mesh.Materials.FirstOrDefault( m => m.Clusters.Contains( c ) );
					if( MtlOf != null && !MtlWas.ContainsKey( MtlOf ) ) MtlWas[MtlOf] = _MtlSumRight( Mesh, MtlOf, null, null ) == 1;
					List<int[]> WasO;
					_FinalOrder.TryGetValue( c, out WasO );
					WasFinal[c] = WasO;
					List<uint[]> T2 = r.Orig.Select( t => (uint[])t.Clone() ).ToList();
					_ForceOrder = OptOrder[k][anFound[k]];
					bool bOK = _ReorderForStripper( Mesh, c, T2, null, r.InColl );
					_ForceOrder = null;
					ApartTris.Clear();
					if( !bOK || T2.Count * 3 != (int)r.Mtl.NumIndices ) { bAll = false; sWhy = "not written"; break; }
					_WriteRedo( Ape.Indices, r, T2 );
				}
				if( bAll && !Right() ) { bAll = false; sWhy = "written, sum not right"; }
				if( bAll ) foreach( var kv in MtlWas ) if( kv.Value && _MtlSumRight( Mesh, kv.Key, null, null ) != 1 ) { bAll = false; sWhy = "a material's sum lost (" + Mesh.Materials.IndexOf( kv.Key ) + ")"; }
				if( bAll ) bDone = true;
				else {
					for( int k = 0; k < WasAll.Count; k++ ) Ape.Indices[k] = WasAll[k];
					foreach( var kv in WasFinal ) { if( kv.Value != null ) _FinalOrder[kv.Key] = kv.Value; else _FinalOrder.Remove( kv.Key ); }
				}
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_SEGDIAG" ) != null || Environment.GetEnvironmentVariable( "UNPASM_JOINTDIAG" ) != null ) {
				Console.WriteLine( "  segwalk: {0} seg {1}: {2} materials, orders each {3}, {4} sums at the end{5}: {6}", Mesh.Name, s, nM, string.Join( " ", Opt.Select( o => o.Count ) ), States.Count,
					nCapped > 0 ? " (" + nCapped + " over the cap)" : "", bDone ? "put right (" + string.Join( " ", anFound ) + ")" : "left, " + sWhy );
				foreach( string sN in Notes ) Console.WriteLine( "  segwalk:   {0}", sN );
				if( !bDone && States.Count > 0 ) {
					long[] anBest = { long.MaxValue, long.MaxValue, long.MaxValue };
					float[] afW = { Want.X, Want.Y, Want.Z };
					foreach( float[] a in States ) for( int j = 0; j < 3; j++ ) {
						long d = Math.Abs( (long)FBits.Of( (float)(a[j] * fR) ) - FBits.Of( afW[j] ) );
						if( d < anBest[j] ) anBest[j] = d;
					}
					Console.WriteLine( "  segwalk:   nearest per axis (steps): {0} {1} {2}", anBest[0], anBest[1], anBest[2] );
				}
			}
#endif
			return bDone;
		}

		public static bool JointSegSum = true, NoDrawSegSum = true, SampleSum = true, SegSumGuard = true, SegSumExactBox = true, NoDrawAlone = true;
		static Dictionary<ApeMaterial, long[]> _NoDrawPackets = new Dictionary<ApeMaterial, long[]>();
		public static int JointCands = 64, JointCombos = 300000, SegSumJoint;
		static List<int[]> _ForceOrder;

		// pasm's bone-space transform of a rigid segment's positions (MLSegment.h TransformVerts(): CFMtx44::MultPoint
		// in x87, the sum in double rounded to float once; checked bit for bit on rebuilt meshes: `posemu`)...
		// (the order of the three additions, since 12/19: x as ((b + c) + a) + d, y and z as ((a + c) + b) + d, as for the
		// normals (PasmNormal.Order 122).  Against what pasm made of o18's sources (`lmtools posemu3 o18\APE raw_r18`): 402,614
		// of 402,668 rigid vertices, where ((a + b) + c) + d gave 402,573 and none it gave is lost.  The order shows where the
		// terms cancel to a component near zero: the crowd's quads (gobccrwd_*) had vertices no model-space float gave.
		// PosOrder = false: the old order)
		public static bool PosOrder = Environment.GetEnvironmentVariable( "UNPASM_POSORDER" ) != "0";
		public static Vec3 PasmToBone( Mtx43 m, Vec3 p ) { return _PasmToBone( m, p ); }
		public static void MtlCorners( ApeSegment Ape, ApeMaterial m, List<Vec3> Out ) { _MtlCorners( Ape, m, Out ); }
		static Vec3 _PasmToBone( Mtx43 m, Vec3 p ) {
			if( PosOrder ) return new Vec3( (float)((((double)m.Up.X * p.Y + (double)m.Front.X * p.Z) + (double)m.Right.X * p.X) + m.Pos.X),
							 (float)((((double)m.Right.Y * p.X + (double)m.Front.Y * p.Z) + (double)m.Up.Y * p.Y) + m.Pos.Y),
							 (float)((((double)m.Right.Z * p.X + (double)m.Front.Z * p.Z) + (double)m.Up.Z * p.Y) + m.Pos.Z) );
			return new Vec3( (float)((double)m.Right.X * p.X + (double)m.Up.X * p.Y + (double)m.Front.X * p.Z + m.Pos.X),
							 (float)((double)m.Right.Y * p.X + (double)m.Up.Y * p.Y + (double)m.Front.Y * p.Z + m.Pos.Y),
							 (float)((double)m.Right.Z * p.X + (double)m.Up.Z * p.Y + (double)m.Front.Z * p.Z + m.Pos.Z) );
		}

#if LMTOOLS
		public static float StepFloat( float f, int n ) { return _StepFloat( f, n ); }
		public static Vec3 ExactModelPos( Mtx43 BoneToModel, Mtx43 ModelToBone, Vec3 pBone ) { return _ExactModelPos( BoneToModel, ModelToBone, pBone ); }

#endif
		static float _StepFloat( float f, int n ) {
			if( n == 0 ) return f;
			int i = FBits.Of( f );
			if( f == 0 ) i = 0;
			// Ordered integer view (negatives reversed) stepped n places...
			long o = i >= 0 ? i : (long)int.MinValue - i;
			o += n;
			int r = (int)(o >= 0 ? o : (long)int.MinValue - o);
			return FBits.To( r );
		}

		public static int ExactMisses, ExactWide, OrphansUncovered, OrphansPlaced;

		// pasm's test for a triangle it drops as it loads: any edge's squared length under 1e-8...
		static bool _ZeroAreaTri( List<ApeVert> Verts, int[] t ) {
			for( int k = 0; k < 3; k++ ) {
				Vec3 p = Verts[t[k]].Pos, q = Verts[t[(k + 1) % 3]].Pos;
				float dx = p.X - q.X, dy = p.Y - q.Y, dz = p.Z - q.Z;
				if( dx * dx + dy * dy + dz * dz < 0.00000001f ) return true;
			}
			return false;
		}

		// The spacing of floats at f...
		static double _Ulp( float f ) {
			float a = Math.Abs( f );
			if( a < 1e-30f ) return 1.4e-45;
			return (double)_StepFloat( a, 1 ) - a;
		}

		// A model-space position pasm turns back into exactly the compiled bone-space one: pasm welds bone-space
		// vertices that are bit for bit equal across segments (copies on different bones), so a float's difference
		// splits them (gorm_gen's 588 shared vertices).  The plain transform first, then a few float steps around it...
		// (bRounded: a GameCube master's position, rounded as it was compiled, which need not have come from any: no search)...
		public static bool ExactSolve = true;		// (the model position solved from the bone one in doubles, searched around: --noexactsolve)
		public static int ExactSolved;

		// p with m's 3x3 times p plus m's position = b, in doubles, rounded to floats; false where the matrix is singular...
		static bool _SolveModelPos( Mtx43 m, Vec3 b, out Vec3 p ) {
			double[,] A = { { m.Right.X, m.Up.X, m.Front.X }, { m.Right.Y, m.Up.Y, m.Front.Y }, { m.Right.Z, m.Up.Z, m.Front.Z } };
			double[] y = { (double)b.X - m.Pos.X, (double)b.Y - m.Pos.Y, (double)b.Z - m.Pos.Z };
			Func<double[,], double> Det = a => a[0, 0] * (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1]) - a[0, 1] * (a[1, 0] * a[2, 2] - a[1, 2] * a[2, 0]) + a[0, 2] * (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]);
			double fDet = Det( A );
			p = new Vec3( 0, 0, 0 );
			if( Math.Abs( fDet ) < 1e-30 ) return false;
			double[] r = new double[3];
			for( int c = 0; c < 3; c++ ) {
				double[,] a = (double[,])A.Clone();
				for( int i = 0; i < 3; i++ ) a[i, c] = y[i];
				r[c] = Det( a ) / fDet;
			}
			p = new Vec3( (float)r[0], (float)r[1], (float)r[2] );
			return true;
		}

		static Vec3 _ExactModelPos( Mtx43 BoneToModel, Mtx43 ModelToBone, Vec3 pBone, bool bRounded = false ) {
			Vec3 p = _Xform( BoneToModel, pBone );
			Func<Vec3, bool> Hit = q => { Vec3 b = _PasmToBone( ModelToBone, q ); return b.X == pBone.X && b.Y == pBone.Y && b.Z == pBone.Z; };
			if( Hit( p ) ) return p;
			// Correct by the bone-space error mapped back (the matrices are near inverses), a few times...
			Vec3 pStart = p;
			for( int nIter = 0; nIter < 4; nIter++ ) {
				Vec3 b = _PasmToBone( ModelToBone, p );
				double ex = (double)pBone.X - b.X, ey = (double)pBone.Y - b.Y, ez = (double)pBone.Z - b.Z;
				p = new Vec3( (float)(p.X + BoneToModel.Right.X * ex + BoneToModel.Up.X * ey + BoneToModel.Front.X * ez),
							  (float)(p.Y + BoneToModel.Right.Y * ex + BoneToModel.Up.Y * ey + BoneToModel.Front.Y * ez),
							  (float)(p.Z + BoneToModel.Right.Z * ex + BoneToModel.Up.Z * ey + BoneToModel.Front.Z * ez) );
				if( Hit( p ) ) return p;
			}
			Vec3 pCorrected = p;
			p = pStart;
			for( int nRange = 1; nRange <= 4; nRange++ ) {
				for( int dx = -nRange; dx <= nRange; dx++ ) {
					for( int dy = -nRange; dy <= nRange; dy++ ) {
						for( int dz = -nRange; dz <= nRange; dz++ ) {
							if( Math.Max( Math.Abs( dx ), Math.Max( Math.Abs( dy ), Math.Abs( dz ) ) ) != nRange ) continue;
							Vec3 q = new Vec3( _StepFloat( p.X, dx ), _StepFloat( p.Y, dy ), _StepFloat( p.Z, dz ) );
							if( Hit( q ) ) return q;
						}
					}
				}
			}
			if( bRounded ) {
				return pStart;
			}
			// Where a model coordinate is much smaller than the others, its float steps are finer than a bone-space
			// step mapped back, and the art's position can be many of them away: around the corrected position, each
			// axis as far as two bone-space steps reach on it (in its own steps), nearest first...
			{
				Vec3 c = pCorrected;
				float[] afModel = { c.X, c.Y, c.Z }, afBone = { pBone.X, pBone.Y, pBone.Z };
				double[,] B2M = { { BoneToModel.Right.X, BoneToModel.Up.X, BoneToModel.Front.X }, { BoneToModel.Right.Y, BoneToModel.Up.Y, BoneToModel.Front.Y }, { BoneToModel.Right.Z, BoneToModel.Up.Z, BoneToModel.Front.Z } };
				int[] anRadius = new int[3];
				for( int j = 0; j < 3; j++ ) {
					double fReach = 0;
					for( int i = 0; i < 3; i++ ) fReach += Math.Abs( B2M[j, i] ) * _Ulp( afBone[i] );
					anRadius[j] = (int)Math.Min( 4096, Math.Ceiling( 2 * fReach / _Ulp( afModel[j] ) ) + 1 );
				}
				while( (2L * anRadius[0] + 1) * (2L * anRadius[1] + 1) * (2L * anRadius[2] + 1) > 200000 ) {
					int j = anRadius[0] >= anRadius[1] && anRadius[0] >= anRadius[2] ? 0 : (anRadius[1] >= anRadius[2] ? 1 : 2);
					anRadius[j] = anRadius[j] * 3 / 4;
				}
				Prof.In( "exact" );
				List<int[]> Steps = new List<int[]>();
				for( int dx = -anRadius[0]; dx <= anRadius[0]; dx++ ) {
					for( int dy = -anRadius[1]; dy <= anRadius[1]; dy++ ) {
						for( int dz = -anRadius[2]; dz <= anRadius[2]; dz++ ) Steps.Add( new[] { dx, dy, dz } );
					}
				}
				foreach( int[] d in Steps.OrderBy( d => (double)d[0] * d[0] / ((double)anRadius[0] * anRadius[0]) + (double)d[1] * d[1] / ((double)anRadius[1] * anRadius[1]) + (double)d[2] * d[2] / ((double)anRadius[2] * anRadius[2]) ) ) {
					Vec3 q = new Vec3( _StepFloat( c.X, d[0] ), _StepFloat( c.Y, d[1] ), _StepFloat( c.Z, d[2] ) );
					if( Hit( q ) ) {
						ExactWide++;
						Prof.Out( "exact" );
						return q;
					}
				}
				// Model coordinates far finer than the rest (gorrlvlone's 0.0036 and -0.0001 beside 107): along them the
				// bone-space position moves almost continuously, so for each small step of the coarsest, the steps of the
				// two finer ones that put all three bone coordinates on their floats (a polygon: three pairs of
				// half-planes) are worked out, then tried...
				Vec3 qFound;
				if( _ExactFineSearch( ModelToBone, afModel, afBone, Hit, out qFound ) ) {
					ExactWide++;
					Prof.Out( "exact" );
					return qFound;
				}
			}
			Prof.Out( "exact" );
			// The model-to-bone system solved in doubles (Cramer's rule on the float matrix), then a few float steps
			// around it: where a model coordinate is far finer than its bone-space reach (gomc_pipd00: y -2.6e-6 beside
			// x -5e-6 and z -2.05, its 1.1e-7 share of bone z the only fine knob there), the plain transform and the
			// corrections can stop hundreds of its steps away...
			if( ExactSolve ) {
				Vec3 q0;
				if( _SolveModelPos( ModelToBone, pBone, out q0 ) ) {
					for( int nRange = 0; nRange <= 6; nRange++ ) {
						for( int dx = -nRange; dx <= nRange; dx++ ) {
							for( int dy = -nRange; dy <= nRange; dy++ ) {
								for( int dz = -nRange; dz <= nRange; dz++ ) {
									if( Math.Max( Math.Abs( dx ), Math.Max( Math.Abs( dy ), Math.Abs( dz ) ) ) != nRange ) continue;
									Vec3 q = new Vec3( _StepFloat( q0.X, dx ), _StepFloat( q0.Y, dy ), _StepFloat( q0.Z, dz ) );
									if( Hit( q ) ) {
										ExactSolved++;
										return q;
									}
								}
							}
						}
					}
				}
			}
			ExactMisses++;
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_EXACTDIAG" ) != null ) {
				Vec3 b = _PasmToBone( ModelToBone, p );
				Func<float, float, long> Ulps = ( x, y ) => { long ix = FBits.Of( x ), iy = FBits.Of( y ); if( ix < 0 ) ix = int.MinValue - ix; if( iy < 0 ) iy = int.MinValue - iy; return ix - iy; };
				Console.WriteLine( "  exact miss: bone {0:R},{1:R},{2:R} model {3:R},{4:R},{5:R} lands {6},{7},{8} steps off; bone pos {9:R},{10:R},{11:R}",
					pBone.X, pBone.Y, pBone.Z, p.X, p.Y, p.Z, Ulps( b.X, pBone.X ), Ulps( b.Y, pBone.Y ), Ulps( b.Z, pBone.Z ), BoneToModel.Pos.X, BoneToModel.Pos.Y, BoneToModel.Pos.Z );
				Console.WriteLine( "  exact miss m2b: {0:R} {1:R} {2:R} {3:R} {4:R} {5:R} {6:R} {7:R} {8:R} {9:R} {10:R} {11:R}", ModelToBone.Right.X, ModelToBone.Right.Y, ModelToBone.Right.Z, ModelToBone.Up.X, ModelToBone.Up.Y, ModelToBone.Up.Z, ModelToBone.Front.X, ModelToBone.Front.Y, ModelToBone.Front.Z, ModelToBone.Pos.X, ModelToBone.Pos.Y, ModelToBone.Pos.Z );
			}
#endif
			return p;
		}

		// Tris (APE vertex indices, in Triangles( Cluster )'s order) put in an order, with corner rotations, that NvTriStrip
		// turns into the cluster's compiled order; left as they are when none is found...
		// (abFlip: triangles to go in the other way round from how they're drawn, which the stripper must flip back; true
		// when an order is found)
		public static int FlipsWritten, FlipsLeft, FacesKeptApart, CopiesWritten, CopiesPlaced;
		// (set by _ReorderForStripper: the triangles of Tris, in its order, to write in a material of their own)
		static List<int> ApartTris = new List<int>();
		// (off: the triangle order as before 12/17, from the strips and the VB's numbering alone)
		public static bool CollOrder = true;
		// (off: no order looked for by the material's average position)
		public static bool SumOrder = true;
		static XbMesh _CollByFaceMesh;
		static Dictionary<int, Dictionary<string, List<XbCollTri>>> _CollByFaceVB;
		internal static string _RotKey( int a, int b, int c ) {
			if( b < a && b < c ) return b + "," + c + "," + a;
			if( c < a && c < b ) return c + "," + a + "," + b;
			return a + "," + b + "," + c;
		}
		// A VB's collision triangles by the triangle each was made from (its corners 0, 2, 1: MLMesh_Coll.cpp), in stored order...
		internal static Dictionary<string, List<XbCollTri>> _CollByFace( XbMesh Mesh, int nVB ) {
			if( _CollByFaceMesh != Mesh ) {
				_CollByFaceMesh = Mesh;
				_CollByFaceVB = new Dictionary<int, Dictionary<string, List<XbCollTri>>>();
				foreach( XbCollTri Tri in Mesh.CollTris ) {
					Dictionary<string, List<XbCollTri>> D;
					if( !_CollByFaceVB.TryGetValue( Tri.VB, out D ) ) _CollByFaceVB[Tri.VB] = D = new Dictionary<string, List<XbCollTri>>();
					string sKey = _RotKey( Tri.Idx[0], Tri.Idx[2], Tri.Idx[1] );
					List<XbCollTri> L;
					if( !D.TryGetValue( sKey, out L ) ) D[sKey] = L = new List<XbCollTri>();
					L.Add( Tri );
				}
			}
			Dictionary<string, List<XbCollTri>> R;
			return _CollByFaceVB.TryGetValue( nVB, out R ) ? R : new Dictionary<string, List<XbCollTri>>();
		}

		// (StripInvert on; the list's first own vertex from the VB's other lists)
		public static bool Invert = true, InvertLo = true, SegColl = true, BonedSegSum = true;
		public static bool InvertLoCover = true;		// (a lower-ending list taken as numbered first only when the lists ending that low use every vertex up to it: --noinvertlocover)

		// A list that ends lower and draws vertices this one draws too, all of them up to its end, can stand on either side of it.  By the
		// place of its segment, LOD and material it comes after, and this list brought them in: grdggltchmp's list at 4389 (vertices 2718 to
		// 2737) and the one at 4449 (2718 to 2725) of the next material.  Seven meshes have such lists; --noloplace...
		public static bool LoPlace = true;
		public static bool _ComesAfter( XbMesh Mesh, XbCluster Cluster, XbCluster c2, int nTop2 ) {
			if( !LoPlace || c2.Seg != Cluster.Seg || Mesh.Triangles( Cluster ).Min( f => f.Min() ) > nTop2 ) return false;
			if( c2.LOD != Cluster.LOD ) return c2.LOD > Cluster.LOD;
			return Mesh.Materials.FindIndex( m => m.Clusters.Contains( c2 ) ) > Mesh.Materials.FindIndex( m => m.Clusters.Contains( Cluster ) );
		}
		// Whether pasm can have numbered the VB's vertices up to nTop before this cluster's: the other lists of its VB that end
		// at or below nTop must use every vertex up to it, since pasm numbers by first use.  A list that only reuses vertices a
		// bigger list brought in (gocc_rckt01: material 1's 26 of material 0's 0..63, up to 51) ends lower without coming first...
		public static bool _NumberedBelow( XbMesh Mesh, XbCluster Cluster, int nTop ) {
			HashSet<int> Used = new HashSet<int>();
			foreach( XbMaterial m in Mesh.Materials ) {
				foreach( XbCluster c in m.Clusters ) {
					if( c == Cluster || c.VB != Cluster.VB ) continue;
					List<int[]> T = Mesh.Triangles( c ).ToList();
					if( T.Count == 0 || T.Max( f => f.Max() ) > nTop ) continue;
					foreach( int[] f in T ) foreach( int v in f ) Used.Add( v );
				}
			}
			for( int v = 0; v <= nTop; v++ ) if( !Used.Contains( v ) ) return false;
			return true;
		}
		public static bool FlipInvert = true;
		public static int FlipsByInvert;
		// (StripInvert's order R of the faces as drawn, with the faces to flip as Base has them, the art's way: each one's
		// first corners tried until the stripper draws the compiled strips from it; null if none does)
		static List<int[]> _FlipInto( List<int[]> R, List<int[]> Base, bool[] abFlip, List<int[]> ListFaces, List<int[]> StripFaces ) {
			Dictionary<string, int[]> Art = new Dictionary<string, int[]>();
			for( int t = 0; t < Base.Count; t++ ) if( abFlip[t] ) Art[string.Join( ",", Base[t].OrderBy( i => i ) )] = Base[t];
			List<int> At = new List<int>();
			List<int[]> P = R.Select( f => (int[])f.Clone() ).ToList();
			for( int i = 0; i < P.Count; i++ ) {
				int[] a;
				if( !Art.TryGetValue( string.Join( ",", P[i].OrderBy( v => v ) ), out a ) ) continue;
				At.Add( i );
			}
			if( At.Count == 0 || At.Count > 7 ) return null;
			// (rotation k of the art's face: k 0 starts at the corner the drawn face starts at)
			Func<int, int, int[]> Turn = ( i, k ) => {
				int[] a = Art[string.Join( ",", R[i].OrderBy( v => v ) )];
				int n = Array.IndexOf( a, R[i][0] );
				return new[] { a[(n + k) % 3], a[(n + k + 1) % 3], a[(n + k + 2) % 3] };
			};
			int nCombos = 1;
			for( int j = 0; j < At.Count; j++ ) nCombos *= 3;
			for( int c = 0; c < nCombos; c++ ) {
				int x = c;
				for( int j = 0; j < At.Count; j++ ) { P[At[j]] = Turn( At[j], x % 3 ); x /= 3; }
				if( StripOrder.DrawsAs( P, ListFaces, StripFaces ) ) return P;
			}
			return null;
		}
		// (FirstUseClimb's best order after a short climb, for the annealing to start from: asked once a list)
		static XbMesh _FirstUseOf;
		static Dictionary<XbCluster, List<int[]>> _FirstUseKept = new Dictionary<XbCluster, List<int[]>>();
		public static List<int[]> _FirstUseBest( XbMesh Mesh, XbCluster Cluster ) {
			if( _FirstUseOf != Mesh ) { _FirstUseOf = Mesh; _FirstUseKept.Clear(); }
			List<int[]> P;
			if( _FirstUseKept.TryGetValue( Cluster, out P ) ) return P;
			P = FirstUseClimb.Solve( Mesh, Cluster, 4000, 1, long.MaxValue ) ?? FirstUseClimb.BestOrder;
			_FirstUseKept[Cluster] = P;
			return P;
		}
		// A display list with a copy the stripper dropped (the art had a face twice: the collision data has it twice, the display
		// list once).  The order search works on the drawn faces, and the copy is seated afterwards (CopyPlace); the stripper
		// had it among the others all along, so an order right for the drawn faces alone can leave the faces around the copy in
		// another order than the art's, which shows only in their collision packet (grzazomba00 tree 11 node 5: retail E F G E' I,
		// ours E G F I E', G from another corner).  Here the written list, copy and all, is what the stripper gets: a face that
		// stands before the one its packet has before it, or starts at another corner than its collision triangle, is moved or
		// turned, one face at a time and then two, wherever NvTriStrip still makes of the list the strips and list faces it
		// makes now, index for index (those compiled right), and the corners' sum stays the float it is...
		static void _CopySeat( XbMesh Mesh, int nSeg, int nMtl, List<ApeVert> Verts, List<uint[]> Tris, List<int> Kept, Dictionary<int, long> ApeToVB ) {
			int n = Kept.Count;
			if( n < 12 || n > 400 ) return;
			// (the vertices as pasm tells them apart: equal in everything, one)
			Dictionary<string, int> Ident = new Dictionary<string, int>();
			Func<uint, int> Id = nV => {
				ApeVert v = Verts[(int)nV];
				string k = string.Join( " ", new[] { v.Pos.X, v.Pos.Y, v.Pos.Z, v.Norm.X, v.Norm.Y, v.Norm.Z, v.R, v.G, v.B, v.A, v.U[0], v.V[0], v.U[1], v.V[1], v.U[2], v.V[2], v.NumWeights, v.BoneIndex[0], v.BoneIndex[1], v.Weight[0], v.Weight[1] }.Select( x => FBits.Of( x ).ToString( "x" ) ) );
				int nId;
				if( !Ident.TryGetValue( k, out nId ) ) Ident[k] = nId = Ident.Count;
				return nId;
			};
			List<uint[]> W = Kept.Select( k => (uint[])Tris[k].Clone() ).ToList();
			Func<List<uint[]>, string> Strips = L => {
				// (numbered as pasm numbers them, by first use; told apart afterwards by what they are)
				Dictionary<int, int> First = new Dictionary<int, int>();
				List<int> Back = new List<int>();
				int[] anIn = new int[L.Count * 3];
				for( int i = 0; i < L.Count; i++ ) for( int c = 0; c < 3; c++ ) { int v = Id( L[i][c] ), nAt; if( !First.TryGetValue( v, out nAt ) ) { First[v] = nAt = Back.Count; Back.Add( v ); } anIn[i * 3 + c] = nAt; }
				List<List<int>> IS;
				List<int[]> LF;
				NvStrip.GenerateIndices( anIn, 24, 12, out IS, out LF );
				return string.Join( ";", IS.Select( x => string.Join( ",", x.Select( v => Back[v] ) ) ) ) + "|" + string.Join( ";", LF.Select( f => Back[f[0]] + "," + Back[f[1]] + "," + Back[f[2]] ) );
			};
			Func<List<uint[]>, string> SumOf = L => {
				float fX = 0, fY = 0, fZ = 0;
				foreach( uint[] f in L ) foreach( uint v in f ) { Vec3 p = Verts[(int)v].Pos; fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); }
				return FBits.Of( fX ).ToString( "x" ) + FBits.Of( fY ).ToString( "x" ) + FBits.Of( fZ ).ToString( "x" );
			};
			// (each face's collision triangle: its packet, its place there, its first corner; the faces of one key take them in turn)
			Func<uint[], int[]> VBOf = t => {
				int[] an = new int[4];
				for( int c = 0; c < 3; c++ ) { long k; if( !ApeToVB.TryGetValue( (int)t[c], out k ) ) return null; an[c] = (int)(k & 0xffffffff); an[3] = (int)(k >> 32); }
				return an;
			};
			Dictionary<string, List<XbCollTri>> ByKey = new Dictionary<string, List<XbCollTri>>();
			foreach( XbCollTri c in Mesh.CollTris.Where( c => c.Seg == nSeg ).OrderBy( c => c.Order ) ) {
				string sKey = _OrientKey( Mesh, c.VB, new[] { c.Idx[0], c.Idx[2], c.Idx[1] } );
				List<XbCollTri> L;
				if( !ByKey.TryGetValue( sKey, out L ) ) ByKey[sKey] = L = new List<XbCollTri>();
				L.Add( c );
			}
			// (how far a list is from the packets: faces before their packet's earlier one, and faces from another corner)
			Func<List<uint[]>, int[]> Off = L => {
				Dictionary<string, int> Seen = new Dictionary<string, int>();
				Dictionary<int, int> Last = new Dictionary<int, int>();
				int nOrder = 0, nTurn = 0;
				foreach( uint[] f in L ) {
					int[] an = VBOf( f );
					if( an == null ) continue;
					string sKey = _OrientKey( Mesh, an[3], new[] { an[0], an[1], an[2] } );
					List<XbCollTri> C;
					if( !ByKey.TryGetValue( sKey, out C ) ) continue;
					int nSeen;
					Seen.TryGetValue( sKey, out nSeen );
					Seen[sKey] = nSeen + 1;
					if( nSeen >= C.Count ) continue;
					XbCollTri c = C[nSeen];
					int nPacket = (c.Tree << 24) | (c.Node << 8) | c.Packet, nLast;
					if( Last.TryGetValue( nPacket, out nLast ) && nLast > c.Order ) nOrder++;
					if( !Last.TryGetValue( nPacket, out nLast ) || c.Order > nLast ) Last[nPacket] = c.Order;
					if( c.Idx[0] != an[0] ) nTurn++;
				}
				return new[] { nOrder, nTurn };
			};
			int[] anOff = Off( W );
			if( anOff[0] + anOff[1] == 0 ) return;
			string sWant = Strips( W ), sSum = SumOf( W );
			int nBefore = anOff[0] + anOff[1], nTries = 0;
			// (every order of the packets' runs laid among each other, each packet's faces in its order from their collision corners, the
			// vertices still first used in the order the list as written brings them in: pasm numbers them so)
			List<List<uint[]>> Found = _CopySeatWalk( Mesh, W, VBOf, ByKey, Strips, sWant, ref nTries );
			if( Found.Count > 1 ) _CopySeatOrders.Add( new _SeatOrders { Seg = nSeg, Mtl = nMtl, L = Found, VB = Found.Select( L => L.Select( f => VBOf( f ) ).ToList() ).ToList() } );
			if( Found.Count > 0 ) { W = Found.FirstOrDefault( L => SumOf( L ) == sSum ) ?? Found[0]; anOff = Off( W ); }
			int nAfter = anOff[0] + anOff[1];
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_COPYDIAG" ) == "2" ) {
				foreach( List<uint[]> L in new[] { Kept.Select( k => Tris[k] ).ToList(), W } ) {
					Dictionary<string, int> Seen = new Dictionary<string, int>();
					Console.WriteLine( "  copyseat list: " + string.Join( " ", L.Select( ( f, i ) => {
						int[] an = VBOf( f );
						if( an == null ) return i + ":?";
						string sKey = _OrientKey( Mesh, an[3], new[] { an[0], an[1], an[2] } );
						List<XbCollTri> C;
						int nSeen;
						Seen.TryGetValue( sKey, out nSeen ); Seen[sKey] = nSeen + 1;
						if( !ByKey.TryGetValue( sKey, out C ) || nSeen >= C.Count ) return i + ":(" + an[0] + "," + an[1] + "," + an[2] + ")-";
						return i + ":(" + an[0] + "," + an[1] + "," + an[2] + ")t" + C[nSeen].Tree + "n" + C[nSeen].Node + "p" + C[nSeen].Packet + "#" + C[nSeen].Order + (C[nSeen].Idx[0] != an[0] ? "*" + C[nSeen].Idx[0] : "");
					} ) ) );
				}
			}
			if( Environment.GetEnvironmentVariable( "UNPASM_COPYDIAG" ) != null ) Console.WriteLine( "  copyseat: {0} mtl {1} seg {2}: {3} faces, off their packets {4} -> {5} ({6} lists tried; strips {7}, corners' sum {8})", Mesh.Name, nMtl, nSeg, n, nBefore, nAfter, nTries, Strips( W ) == sWant ? "the same" : "NOT the same", SumOf( W ) == sSum ? "the same float" : "another float" );
#endif
			if( nAfter >= nBefore ) return;
			if( nAfter == 0 ) CopySeats++; else CopySeatsLeft++;
			for( int i = 0; i < n; i++ ) Tris[Kept[i]] = W[i];
			if( Found.Count > 1 ) _CopySeatOrders[_CopySeatOrders.Count - 1].Now = W;
#if LMTOOLS
			foreach( uint[] t in W ) _CopySeated.Add( nSeg + ":" + string.Join( ",", t.OrderBy( i => i ) ) );
#endif
		}

		// (the orders _CopySeat found for a list, all alike in strips, first uses and collision packets: once the segment is written the one
		// that gives its sphere's centre and leaves the material's average position right is taken)
		class _SeatOrders { public int Seg, Mtl; public List<List<uint[]>> L; public List<List<int[]>> VB; public List<uint[]> Now; }
		static List<_SeatOrders> _CopySeatOrders = new List<_SeatOrders>();
		static void _CopySeatSums( XbMesh Mesh, List<_SegCtx> Ctxs ) {
			foreach( _SeatOrders o in _CopySeatOrders ) {
				_SegCtx x = Ctxs.FirstOrDefault( q => q.Seg == o.Seg );
				if( x == null || o.Now == null ) continue;
				Func<uint, Vec3> P = v => x.Ape.Verts[(int)v].Pos;
				ApeMaterial m = x.Ape.Materials.FirstOrDefault( q => q.NumIndices == o.Now.Count * 3 && Enumerable.Range( 0, (int)q.NumIndices ).All( k => P( x.Ape.Indices[(int)q.FirstIndex + k] ).Equals( P( o.Now[k / 3][k % 3] ) ) ) );
				if( m == null ) continue;
				uint[] anWas = Enumerable.Range( 0, (int)m.NumIndices ).Select( k => x.Ape.Indices[(int)m.FirstIndex + k] ).ToArray();
				// (the material's average, the copy among the corners as pasm sums them)
				XbMaterial M = Mesh.Materials[o.Mtl];
				XbCluster cOwn = M.Clusters.FirstOrDefault( c => c.Seg == o.Seg && Mesh.Triangles( c ).Count < o.Now.Count && Mesh.Triangles( c ).All( t => o.VB[0].Any( f => f.Take( 3 ).OrderBy( i => i ).SequenceEqual( t.OrderBy( i => i ) ) ) ) );
				bool bMtlBox = _MtlSumRight( Mesh, M, null, null ) == 2;		// (the box's centre: no order's doing)
				Func<List<int[]>, bool> MtlOK = VB => {
					if( bMtlBox ) return true;
					if( cOwn == null ) return false;
					float fX = 0, fY = 0, fZ = 0;
					int nC = 0;
					foreach( XbCluster c in M.Clusters ) {
						List<int[]> L = c == cOwn ? VB : _KnownOrder( Mesh, c );
						if( L == null ) return false;
						foreach( int[] f in L ) for( int k = 0; k < 3; k++ ) { Vec3 p = _VPos( Mesh, c.VB, f[k] ); fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z); nC++; }
					}
					float fI = (float)(1f / (float)nC);
					return (float)(fX * fI) == M.AveragePos.X && (float)(fY * fI) == M.AveragePos.Y && (float)(fZ * fI) == M.AveragePos.Z;
				};
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_COPYDIAG" ) != null ) Console.WriteLine( "  copyseat mtl {0}: own list {1}; lists {2}", o.Mtl, cOwn == null ? "not found" : "at " + cOwn.ListStart, string.Join( " ", M.Clusters.Select( c => "s" + c.Seg + ":" + Mesh.Triangles( c ).Count + (_KnownOrder( Mesh, c ) == null ? "?" : "") ) ) );
#endif
				int nSeg = 0, nBoth = 0, nMtlOK = 0, nTake = -1, nTakeSeg = -1;
				for( int n = 0; n < o.L.Count; n++ ) {
					bool bM = MtlOK( o.VB[n] );
					if( bM ) nMtlOK++;
					_PutSeat( x.Ape, m, anWas, o.Now, o.L[n] );
					if( _SphereOff( Mesh, x ) ) continue;
					nSeg++;
					if( nTakeSeg < 0 ) nTakeSeg = n;
					if( !bM ) continue;
					nBoth++;
					if( nTake < 0 ) nTake = n;
				}
				if( nTake < 0 && nMtlOK == 0 ) nTake = nTakeSeg;
				_PutSeat( x.Ape, m, anWas, o.Now, nTake < 0 ? o.Now : o.L[nTake] );
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_COPYDIAG" ) != null ) Console.WriteLine( "  copyseat sums: {0} mtl {1} seg {2}: of {3} orders {4} give the segment's centre, {5} the material's average, {6} both; {7}", Mesh.Name, o.Mtl, o.Seg, o.L.Count, nSeg, nMtlOK, nBoth, nTake < 0 ? "left" : "order " + nTake + " written" );
#endif
			}
			_CopySeatOrders.Clear();
		}
		static void _PutSeat( ApeSegment Ape, ApeMaterial m, uint[] anWas, List<uint[]> Now, List<uint[]> To ) {
			bool[] abUsed = new bool[Now.Count];
			for( int i = 0; i < To.Count; i++ ) {
				for( int j = 0; j < Now.Count; j++ ) {
					if( abUsed[j] ) continue;
					int r = Array.IndexOf( Now[j], To[i][0] );
					if( r < 0 || Now[j][(r + 1) % 3] != To[i][1] || Now[j][(r + 2) % 3] != To[i][2] ) continue;
					abUsed[j] = true;
					for( int k = 0; k < 3; k++ ) Ape.Indices[(int)m.FirstIndex + i * 3 + k] = anWas[j * 3 + (r + k) % 3];
					break;
				}
			}
		}

		public static int CopySeatSteps = 4000000, CopySeatAsks = 200000, CopySeatKeep = 4096;
		static List<List<uint[]>> _CopySeatWalk( XbMesh Mesh, List<uint[]> W, Func<uint[], int[]> VBOf, Dictionary<string, List<XbCollTri>> ByKey,
				Func<List<uint[]>, string> Strips, string sWant, ref int nTries ) {
			List<List<uint[]>> Found = new List<List<uint[]>>();
			int n = W.Count;
			// (each packet's faces in its order; those with no collision triangle keep the order among themselves they have)
			Dictionary<string, int> Seen = new Dictionary<string, int>();
			SortedDictionary<int, List<KeyValuePair<int, uint[]>>> Runs = new SortedDictionary<int, List<KeyValuePair<int, uint[]>>>();
			Dictionary<int, int> FirstAt = new Dictionary<int, int>();		// (a vertex's place in the order the list brings them in)
			Dictionary<uint, int> VB = new Dictionary<uint, int>();
			for( int i = 0; i < n; i++ ) {
				uint[] f = W[i];
				int[] an = VBOf( f );
				if( an == null ) return Found;
				for( int c = 0; c < 3; c++ ) { VB[f[c]] = an[c]; if( !FirstAt.ContainsKey( an[c] ) ) FirstAt[an[c]] = FirstAt.Count; }
				string sKey = _OrientKey( Mesh, an[3], new[] { an[0], an[1], an[2] } );
				List<XbCollTri> C;
				int nSeen;
				Seen.TryGetValue( sKey, out nSeen ); Seen[sKey] = nSeen + 1;
				int nRun = -1, nAt = i;
				if( ByKey.TryGetValue( sKey, out C ) && nSeen < C.Count ) {
					XbCollTri c = C[nSeen];
					nRun = (c.Tree << 24) | (c.Node << 8) | c.Packet; nAt = c.Order;
					int k = Array.IndexOf( an, c.Idx[0], 0, 3 );
					if( k > 0 ) f = new[] { f[k], f[(k + 1) % 3], f[(k + 2) % 3] };
				}
				List<KeyValuePair<int, uint[]>> R;
				if( !Runs.TryGetValue( nRun, out R ) ) Runs[nRun] = R = new List<KeyValuePair<int, uint[]>>();
				R.Add( new KeyValuePair<int, uint[]>( nAt, f ) );
			}
			uint[][][] aR = Runs.Values.Select( r => r.OrderBy( x => x.Key ).Select( x => x.Value ).ToArray() ).ToArray();
			int[] anAt = new int[aR.Length];
			uint[][] Cur = new uint[n][];
			int nSteps = 0, nAsks = 0;
			Action<int, int> Walk = null;
			Walk = ( nDepth, nNext ) => {
				if( nSteps++ > CopySeatSteps || nAsks > CopySeatAsks || Found.Count >= CopySeatKeep ) return;
				if( nDepth == n ) {
					nAsks++;
					List<uint[]> L = Cur.ToList();
					if( Strips( L ) == sWant ) Found.Add( L );
					return;
				}
				for( int r = 0; r < aR.Length; r++ ) {
					if( anAt[r] >= aR[r].Length ) continue;
					uint[] f = aR[r][anAt[r]];
					int nN = nNext;
					bool bOK = true;
					for( int c = 0; c < 3; c++ ) { int v = FirstAt[VB[f[c]]]; if( v == nN ) nN++; else if( v > nN ) { bOK = false; break; } }
					if( !bOK ) continue;
					Cur[nDepth] = f;
					anAt[r]++;
					Walk( nDepth + 1, nN );
					anAt[r]--;
				}
			};
			Walk( 0, 0 );
			nTries += nAsks;
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_COPYDIAG" ) != null ) Console.WriteLine( "  copyseat walk: {0} faces, packets of {1}: {2} steps, {3} orders asked, {4} with the same strips", n, string.Join( " ", aR.Select( r => r.Length ) ), nSteps, nAsks, Found.Count );
#endif
			return Found;
		}

		// A list no search has solved: FirstUseClimb.cs, a short climb and then a long one, asked once a list...
		public static bool FirstUseClimbOn = true;		// (--nofirstuseclimb)
		public static int[] ClimbTries = { 4000, 150000 };
		public static int ClimbRepeats = 24;
		public static int Climbed, ClimbLeft;
		static XbMesh _ClimbOf;
		static Dictionary<XbCluster, List<int[]>> _ClimbKnown = new Dictionary<XbCluster, List<int[]>>();
		static List<int[]> _ClimbFromFirstUses( XbMesh Mesh, XbCluster Cluster, bool bStartOnly = false ) {
			if( _ClimbOf != Mesh ) { _ClimbOf = Mesh; _ClimbKnown.Clear(); }
			List<int[]> P;
			if( _ClimbKnown.TryGetValue( Cluster, out P ) ) return P;
#if LMTOOLS
			// (UNPASM_ORDERS=<folder>[;...]: orders found before, <mesh>_<list>_<faces>*.ord as "a,b,c a,b,c ...": taken where the stripper gives the list and strips)
			string sFolders = Environment.GetEnvironmentVariable( "UNPASM_ORDERS" );
			if( sFolders != null ) {
				List<int[]> VBTris = Mesh.Triangles( Cluster );
				foreach( string sFile in sFolders.Split( ';' ).SelectMany( d => System.IO.Directory.GetFiles( d, Mesh.Name + "_" + Cluster.ListStart + "_" + VBTris.Count + "*.ord" ) ).OrderBy( x => x, StringComparer.Ordinal ) ) {
					List<int[]> O = System.IO.File.ReadAllText( sFile ).Split( new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries ).Select( x => x.Split( ',' ).Select( int.Parse ).ToArray() ).ToList();
					bool bRight = O.Count == VBTris.Count && _ListRight( Mesh, Cluster, O, VBTris );
					Console.WriteLine( "  order file: {0} list at {1}: {2}: {3}", Mesh.Name, Cluster.ListStart, System.IO.Path.GetFileName( sFile ), bRight ? "taken" : "not right" );
					if( bRight ) { Climbed++; return _ClimbKnown[Cluster] = O; }
				}
			}
#endif
			if( bStartOnly ) {
				P = FirstUseClimb.Solve( Mesh, Cluster, 0, 1, long.MaxValue );
				if( P == null ) return null;
			}
			for( int i = 0; i < ClimbTries.Length && P == null; i++ ) P = FirstUseClimb.Solve( Mesh, Cluster, ClimbTries[i], 1, long.MaxValue );
			_ClimbKnown[Cluster] = P;
			if( P != null ) Climbed++; else ClimbLeft++;
#if LMTOOLS
			Console.WriteLine( "  firstuseclimb: {0} seg {1} list at {2}: {3} faces, {4} strips: {5} -> {6} of {7} neighbours, {8} orders asked: {9} {10}", Mesh.Name, Cluster.Seg, Cluster.ListStart, Mesh.Triangles( Cluster ).Count, Cluster.Strips.Count, FirstUseClimb.Start, FirstUseClimb.Best, FirstUseClimb.Full, FirstUseClimb.Asked, P != null ? "solved" : "left", FirstUseClimb.Note );
#endif
			return P;
		}
		// (do an order's strips and list come out index for index, its faces in their collision packets' order)
		public static bool _ListRight( XbMesh Mesh, XbCluster Cluster, List<int[]> P, List<int[]> VBTris ) {
			if( !_SegCollOrderOk( Mesh, Cluster, P ) ) return false;
			ushort[] anIB = Mesh.IBs[Cluster.IB];
			List<int[]> T = Cluster.Strips.Select( st => Enumerable.Range( st.Start, st.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList();
			ListRun R = ListRun.Open( VBTris.ToArray(), Cluster.ListTriCount, T );
			if( !R.Do( P, false ) ) return true;		// (not a list the climb can run)
			if( R.Sim.OutList.Count != Cluster.ListTriCount || R.Sim.OutStrips.Count != T.Count ) return false;
			for( int i = 0; i < Cluster.ListTriCount; i++ ) if( !P[R.Sim.OutList[i]].SequenceEqual( VBTris[i] ) ) return false;
			for( int q = 0; q < T.Count; q++ ) if( !R.Sim.OutStrips[q].SequenceEqual( T[q] ) ) return false;
			return true;
		}
		static bool _ReorderForStripper( XbMesh Mesh, XbCluster Cluster, List<uint[]> Tris, bool[] abFlip = null, bool[] abInColl = null ) {
			List<int[]> VBTris = Mesh.Triangles( Cluster );
			if( VBTris.Count != Tris.Count ) return false;
			if( _bPlain ) { _PlainLists.Add( new _PlainList { C = Cluster, Tris = Tris.Select( t => (uint[])t.Clone() ).ToList() } ); return false; }
			if( abFlip == null ) abFlip = new bool[Tris.Count];
#if LMTOOLS
			// (UNPASM_ONLYCLUSTER=<list start>[,...]: only those display lists are searched: to try one list alone)
			{
				string sOnlyC = Environment.GetEnvironmentVariable( "UNPASM_ONLYCLUSTER" );
				if( sOnlyC != null && !sOnlyC.Split( ',' ).Contains( Cluster.ListStart.ToString() ) ) return false;
			}
#endif
			List<int[]> ListFaces = VBTris.Take( Cluster.ListTriCount ).ToList(), StripFaces = VBTris.Skip( Cluster.ListTriCount ).ToList();
			// (each face as it goes in: the art's winding)
			List<int[]> Base = Enumerable.Range( 0, VBTris.Count ).Select( t => abFlip[t] ? new[] { VBTris[t][0], VBTris[t][2], VBTris[t][1] } : VBTris[t] ).ToList();
			List<uint[]> ApeBase = Enumerable.Range( 0, Tris.Count ).Select( t => abFlip[t] ? new[] { Tris[t][0], Tris[t][2], Tris[t][1] } : Tris[t] ).ToList();
			int nBudget = Math.Max( 100, Math.Min( 1500, 40000 / Tris.Count ) );
			// (a flipped face is worth a longer search: without it the material splits; UNPASM_FLIPBUDGET overrides)
			if( abFlip.Any( b => b ) ) {
#if LMTOOLS
				int nFlipBudget;
				nBudget = int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_FLIPBUDGET" ), out nFlipBudget ) ? nFlipBudget : Math.Max( nBudget, 3000 );
#else
				nBudget = Math.Max( nBudget, 3000 );
#endif
			}
#if LMTOOLS
			int nAlready0 = StripOrder.Already, nVB0 = StripOrder.FromVB, nFULeft0 = StripOrder.FULeft, nFUSolved0 = StripOrder.FUSolved;
#endif
			// (a GameCube master's strips are of a longer vertex cache and leave runs of 5 and more to a strip: no order makes
			// the Xbox's stripper give them, so none is searched for, and the order in its buffer is not pasm's)
			if( Mesh.GameCube && !abFlip.Any( b => b ) ) nBudget = 0;
			StripOrder.FirstUseWanted = !KeepLightMaps && !Mesh.GameCube;
			// (a face's collision triangle, as StripOrder wants it: its packet, its place there, its first corner; a new one for each pass over the faces)
			bool bColl = StripOrder.FirstUseWanted && CollOrder && Mesh.CollTris.Count > 0;
			Func<Func<int[], int[]>> MakeChain = () => {
				Dictionary<string, List<XbCollTri>> ByFace = _CollByFace( Mesh, Cluster.VB );
				Dictionary<string, int> Next = new Dictionary<string, int>();
				return f => {
					string sKey = _RotKey( f[0], f[1], f[2] );
					List<XbCollTri> L;
					if( !ByFace.TryGetValue( sKey, out L ) ) return null;
					// (its own segment's: pasm merges the equal vertices of segments of the same shape, and their faces then lie on the
					// same VB vertices, each with a collision triangle in its own segment's tree: gorm_gen)
					if( SegColl && L.Any( t => t.Seg != Cluster.Seg ) ) L = L.Where( t => t.Seg == Cluster.Seg ).ToList();
					int n;
					Next.TryGetValue( sKey, out n );
					if( n >= L.Count ) return null;
					Next[sKey] = n + 1;
					return new[] { (L[n].Tree << 24) | (L[n].Node << 8) | L[n].Packet, L[n].Order, L[n].Idx[0] };
				};
			};
			// (whether an order gives the material's stored average position: for a material of this one display list, where
			// the position is the corners' sum and not the box's centre: MLMaterial::CalculateBoundingSphere)
			Func<List<int[]>, bool> Sum = null;
			StripInvert.SumSpec OwnSpec = null;
			XbMaterial MtlOf = Mesh.Materials.FirstOrDefault( m => m.Clusters.Contains( Cluster ) );
			if( StripOrder.FirstUseWanted && SumOrder && MtlOf != null && MtlOf.Clusters.Count == 1 && !abFlip.Any( b => b ) ) {
				Dictionary<int, Vec3> Pos = new Dictionary<int, Vec3>();
				foreach( int[] f in VBTris ) foreach( int i in f ) if( !Pos.ContainsKey( i ) ) Pos[i] = _VPos( Mesh, Cluster.VB, i );
				Vec3 Min = Pos.Values.First(), Max = Min;
				foreach( Vec3 p in Pos.Values ) {
					Min.X = Math.Min( Min.X, p.X ); Min.Y = Math.Min( Min.Y, p.Y ); Min.Z = Math.Min( Min.Z, p.Z );
					Max.X = Math.Max( Max.X, p.X ); Max.Y = Math.Max( Max.Y, p.Y ); Max.Z = Math.Max( Max.Z, p.Z );
				}
				Vec3 Avg = MtlOf.AveragePos;
				bool bBox = Avg.X == (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)) && Avg.Y == (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)) && Avg.Z == (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f));
				float fInv = (float)(1f / (float)(VBTris.Count * 3));
				if( !bBox ) OwnSpec = new StripInvert.SumSpec { PosOf = i => { Vec3 p; if( Pos.TryGetValue( i, out p ) ) return p; return null; }, Mul = fInv, Want = Avg, What = "mtl" };
				if( !bBox ) Sum = Order => {
					float fX = 0, fY = 0, fZ = 0;
					foreach( int[] f in Order ) {
						foreach( int i in f ) {
							Vec3 p = Pos[i];
							fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z);
						}
					}
					return (float)(fX * fInv) == Avg.X && (float)(fY * fInv) == Avg.Y && (float)(fZ * fInv) == Avg.Z;
				};
			}
			// (...and for a material of several display lists, MultiSum: pasm sums them list after list.  The lists searched
			// before this one have their orders; one searched later has not, and then this one is not held to the sum: the last
			// searched is.  gowz_mngate, grmtgun_001, gorrelecorb: each list right by its segment's sum, the material's not)
			// (only in _MaterialSumPass: held to it in its first search, a list that cannot give it came back in another order
			// than before and lost its segment's sum: grmtgun_001)
			if( MultiSum && s_bMaterialPass && StripOrder.FirstUseWanted && SumOrder && MtlOf != null && MtlOf.Clusters.Count > 1 && !abFlip.Any( b => b ) ) {
				List<Vec3> Before = new List<Vec3>(), After = new List<Vec3>();
				bool bKnown = true, bPast = false;
				foreach( XbCluster c in MtlOf.Clusters ) {
					if( c == Cluster ) { bPast = true; continue; }
					List<int[]> L = _KnownOrder( Mesh, c );
					if( L == null ) { bKnown = false; break; }
					foreach( int[] f in L ) foreach( int i in f ) (bPast ? After : Before).Add( _VPos( Mesh, c.VB, i ) );
				}
				if( bKnown && bPast ) {
					Dictionary<int, Vec3> Pos = new Dictionary<int, Vec3>();
					foreach( int[] f in VBTris ) foreach( int i in f ) if( !Pos.ContainsKey( i ) ) Pos[i] = _VPos( Mesh, Cluster.VB, i );
					Vec3 Min = Pos.Values.First(), Max = Min;
					foreach( Vec3 p in Pos.Values.Concat( Before ).Concat( After ) ) {
						Min.X = Math.Min( Min.X, p.X ); Min.Y = Math.Min( Min.Y, p.Y ); Min.Z = Math.Min( Min.Z, p.Z );
						Max.X = Math.Max( Max.X, p.X ); Max.Y = Math.Max( Max.Y, p.Y ); Max.Z = Math.Max( Max.Z, p.Z );
					}
					Vec3 Avg = MtlOf.AveragePos;
					bool bBox = Avg.X == (float)(Min.X + (float)((float)(Max.X - Min.X) * 0.5f)) && Avg.Y == (float)(Min.Y + (float)((float)(Max.Y - Min.Y) * 0.5f)) && Avg.Z == (float)(Min.Z + (float)((float)(Max.Z - Min.Z) * 0.5f));
					float fInv = (float)(1f / (float)(VBTris.Count * 3 + Before.Count + After.Count));
					float fBX = 0, fBY = 0, fBZ = 0;
					foreach( Vec3 p in Before ) { fBX = (float)(fBX + p.X); fBY = (float)(fBY + p.Y); fBZ = (float)(fBZ + p.Z); }
					Vec3[] aAfter = After.ToArray();
					if( !bBox ) OwnSpec = new StripInvert.SumSpec { PosOf = i => { Vec3 p; if( Pos.TryGetValue( i, out p ) ) return p; return null; }, SX = fBX, SY = fBY, SZ = fBZ, After = aAfter, Mul = fInv, Want = Avg, What = "mtls" };
					if( !bBox ) Sum = Order => {
						float fX = fBX, fY = fBY, fZ = fBZ;
						foreach( int[] f in Order ) {
							foreach( int i in f ) {
								Vec3 p = Pos[i];
								fX = (float)(fX + p.X); fY = (float)(fY + p.Y); fZ = (float)(fZ + p.Z);
							}
						}
						for( int k = 0; k < aAfter.Length; k++ ) { fX = (float)(fX + aAfter[k].X); fY = (float)(fY + aAfter[k].Y); fZ = (float)(fZ + aAfter[k].Z); }
						return (float)(fX * fInv) == Avg.X && (float)(fY * fInv) == Avg.Y && (float)(fZ * fInv) == Avg.Z;
					};
				}
			}
			if( _ExtraSum != null ) {
				// (and the segment's: _SegmentSum; _MaterialJointPass's collector alone)
				Func<List<int[]>, bool> Own = Sum, Extra = _ExtraSum;
				Sum = s_bCollectOnly ? Extra : (Order => (Own == null || Own( Order )) && Extra( Order ));
			}
			// (for StripInvert: the compiled strips' indices; and the first vertex this list brought into its VB: pasm numbered a VB's
			// vertices list after list, so it is past every vertex of the lists that end lower)
			{
				ushort[] anIB = Mesh.IBs[Cluster.IB];
				StripOrder.TargetStrips = Cluster.Strips.Select( st => Enumerable.Range( st.Start, st.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList();
				int nTop = VBTris.Max( f => f.Max() ), nLoOther = -1;
				foreach( XbMaterial m2 in Mesh.Materials ) {
					foreach( XbCluster c2 in m2.Clusters ) {
						if( c2 == Cluster || c2.VB != Cluster.VB ) continue;
						int nTop2 = Mesh.Triangles( c2 ).Max( f => f.Max() );
						if( nTop2 < nTop && nTop2 + 1 > nLoOther && !_ComesAfter( Mesh, Cluster, c2, nTop2 ) && (!InvertLoCover || _NumberedBelow( Mesh, Cluster, nTop2 )) ) nLoOther = nTop2 + 1;
					}
				}
				StripOrder.LoOverride = InvertLo ? nLoOther : -1;
				StripOrder.UseInvert = Invert && !Mesh.GameCube;
				StripOrder.SiblingInfo = SiblingColl && StripOrder.FirstUseWanted && CollOrder && !abFlip.Any( b => b ) ? () => _SiblingInfo( Mesh, Cluster, ListFaces, StripFaces ) : (Func<int[][]>)null;
#if LMTOOLS
				StripInvert.Diag = Environment.GetEnvironmentVariable( "UNPASM_INVDIAG" ) == "2" || Environment.GetEnvironmentVariable( "UNPASM_INVDIAG" ) == "3";
				StripInvert.Diag2 = Environment.GetEnvironmentVariable( "UNPASM_INVDIAG" ) == "3";
#endif
			}
			// (_ForceOrder: an order found before, only to be written out: _SegmentSum)
			StripInvert.QuickSum = SampleSum ? Sum : null;
			// (_SegmentSum's sum looks out for orders right but for it while it has too few)
			StripInvert.QuickExtra = () => _SolveCands != null && JointSegSum && _SolveCands.Count < JointCands;
			StripInvert.QuickExtraAt = s_bCollectOnly ? -1 : OwnSpec != null ? 1 : 0;
			StripInvert.Specs = null;
			StripInvert.PosOf = i => i >= 0 && i < Mesh.VBs[Cluster.VB].VtxCount ? (Vec3?)_VPos( Mesh, Cluster.VB, i ) : null;
			StripInvert.FirstUseStart = () => _FirstUseBest( Mesh, Cluster );
			if( SampleSum && Sum != null ) {
				StripInvert.Specs = new List<StripInvert.SumSpec>();
				if( OwnSpec != null ) StripInvert.Specs.Add( OwnSpec );
				if( _ExtraSum != null && _ExtraSpec != null ) StripInvert.Specs.Add( _ExtraSpec );
			}
			bool bClimbed = false;
			bool bAsked = _ForceOrder == null && _SolveInput == null && !_TwinOnly;		// (an order is looked for, not only written out)
			int nSeedAdd = 0;
#if LMTOOLS
			int.TryParse( Environment.GetEnvironmentVariable( "UNPASM_SEEDADD" ), out nSeedAdd );
#endif
			List<int[]> WasForce = _ForceOrder;
			if( _ForceOrder == null && _SolveInput == null && !abFlip.Any( b => b ) ) _ForceOrder = _GivenOrder( Mesh, Cluster, VBTris );
#if LMTOOLS
			// (UNPASM_TRYORDERS before the resumed file's order: a list solved alone put into a mesh whose other lists are kept)
			if( _ForceOrder == null && _SolveInput == null && !abFlip.Any( b => b ) ) _ForceOrder = _TryOrders( Mesh, Cluster, ListFaces, StripFaces, bColl ? MakeChain : null, Sum );
			if( _ForceOrder == null && _SolveInput == null && !abFlip.Any( b => b ) ) _ForceOrder = _ResumeOrder( Mesh, Cluster, Tris, VBTris );
#endif
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_USEORDERTEST" ) != null && _SolveInput == null && !s_bCollectOnly && !abFlip.Any( b => b ) && StripFaces.Count > 0 ) {
				string sNote; List<int[]> U = _UseOrder( Mesh, Cluster, ListFaces, StripFaces, bColl ? MakeChain : null, Sum, out sNote );
				if( U == null && _ForceOrder != null && Environment.GetEnvironmentVariable( "UNPASM_USEORDERTEST" ) == "2" ) {
					int nW = 0; string sWas = "";
					foreach( List<int[]> O in UseOrder.Orders( ListFaces.Concat( StripFaces ).ToList(), v => _VPos( Mesh, Cluster.VB, v ), StripOrder.LoOverride, f => { List<int[]> TT = ListFaces.Concat( StripFaces ).ToList(); _CollFace q; return _CollOf( Mesh, Cluster ).ByFace.TryGetValue( _RotKeyN( TT[f][0], TT[f][1], TT[f][2] ), out q ) && q.T.Length == 1 ? q.T[0] : null; } ) ) {
						string sW = string.Join( " ", O.Select( t => _RotKey( t[0], t[1], t[2] ) ) ); if( sW == sWas ) continue; sWas = sW; nW++;
						List<int> D = Enumerable.Range( 0, O.Count ).Where( i => _RotKey( O[i][0], O[i][1], O[i][2] ) != _RotKey( _ForceOrder[i][0], _ForceOrder[i][1], _ForceOrder[i][2] ) ).ToList();
						Console.WriteLine( "    walk {0}: {1} of {2} faces elsewhere, first at {3}", nW, D.Count, O.Count, D.Count > 0 ? D[0] + ": " + string.Join( " ", Enumerable.Range( Math.Max( 0, D[0] - 2 ), Math.Min( 6, O.Count - Math.Max( 0, D[0] - 2 ) ) ).Select( i => string.Join( ",", O[i] ) ) ) + "   known " + string.Join( " ", Enumerable.Range( Math.Max( 0, D[0] - 2 ), Math.Min( 6, O.Count - Math.Max( 0, D[0] - 2 ) ) ).Select( i => string.Join( ",", _ForceOrder[i] ) ) ) : "-" );
					}
				}
				Console.WriteLine( "  useorder: {0} list at {1} ({2} faces, {3}): {4} {5}", Mesh.Name, Cluster.ListStart, Tris.Count, bColl ? "collision" : "no collision", U != null ? "FOUND" : "left", sNote );
			}
#endif
			// (a list of many faces twice: the first uses' order and the repeats as one block asked before the searches, which spend half an hour on gowj_cage_2's 80.
			// The next most of any list of the 1,289 meshes is 16, and that mesh's too)
			List<int[]> Start = null;
			if( FirstUseClimbOn && bAsked && _ForceOrder == null && StripOrder.FirstUseWanted && !abFlip.Any( b => b ) && !s_bCollectOnly && VBTris.Count - VBTris.Select( f => _RotKeyN( f[0], f[1], f[2] ) ).Distinct().Count() >= ClimbRepeats ) {
				Start = _ClimbFromFirstUses( Mesh, Cluster, true );
				if( Start != null && !_SegCollOrderOk( Mesh, Cluster, Start ) ) Start = null;
				bClimbed = Start != null;
			}
			// (TwinCarry: the list's twin key, and an order a twin list of this mesh was solved with, in this list's vertices)
			string sTwin = TwinCarry && bColl && Start == null && _ForceOrder == null && !abFlip.Any( b => b ) ? _TwinKey( ListFaces, StripFaces, Cluster, MakeChain() ) : null;
			StripInvert.Sibs = null;
			if( StripInvert.SibStart && _ForceOrder == null && _SolveInput == null && !_TwinOnly && !abFlip.Any( b => b ) && _SibSolved.Count > 0 ) {
				StripInvert.Sibs = _SibsOf( Mesh, Cluster, ListFaces.Concat( StripFaces ).ToList() );
				if( StripInvert.Sibs.Count == 0 ) StripInvert.Sibs = null;
			}
			ulong nProf0 = Prof.Now();
			Prof.In( "solve" );
			List<int[]> P = _ForceOrder != null ? _ForceOrder : Start != null ? Start : _TwinOnly ? null : !abFlip.Any( b => b ) && _SolveInput == null
				? _SolveKept( Mesh, Cluster, VBTris, ListFaces, StripFaces, nBudget, Tris.Count * 7919 + Cluster.ListStart + nSeedAdd * 104729, bColl ? MakeChain : null, Sum )
				: StripOrder.Solve( ListFaces, StripFaces, nBudget, Tris.Count * 7919 + Cluster.ListStart + nSeedAdd * 104729, abFlip.Any( b => b ) ? Base : _SolveInput, bColl ? MakeChain : null, Sum );
			Prof.Out();
#if LMTOOLS
			if( Prof.On && _ForceOrder == null && !StripOrder.OpenOnly ) Console.WriteLine( "  proflist: {0}\t{1}\t{2}\t{3}\t{4:F0}\t{5}\t{6}\t{7}\t{8}", Mesh.Name, Cluster.ListStart, Tris.Count, Prof.Path(), Prof.Ms( nProf0 ), P == null ? "none" : StripOrder.Perfect( P ) ? "right" : "part", Sum == null ? "-" : P != null && Sum( P ) ? "sum" : "nosum", _ExtraSum != null ? "x" : "-", StripOrder.InvertNote );
#endif
			_ForceOrder = WasForce;
			// (nothing found it: the order read off the vertices' numbers, UseOrder.cs)
			if( P == null && UseOrder.On && WasForce == null && _SolveInput == null && !s_bCollectOnly && !_TwinOnly && !Mesh.GameCube && StripFaces.Count > 0 && !abFlip.Any( b => b ) ) {
				string sNote;
				P = _UseOrder( Mesh, Cluster, ListFaces, StripFaces, bColl ? MakeChain : null, Sum, out sNote );
				if( P != null ) UseOrdersFound++;
				_ComboNote( "{0} list at {1} ({2} faces) not solved: by its vertices' numbers: {3}", Mesh.Name, Cluster.ListStart, Tris.Count, sNote );
			}
			// (left by the searches, or right without its collision data only: climbed from its first uses)
			if( FirstUseClimbOn && bAsked && StripOrder.FirstUseWanted && !abFlip.Any( b => b ) && !s_bCollectOnly && (P == null || !_ListRight( Mesh, Cluster, P, VBTris )) ) {
				List<int[]> C = _ClimbFromFirstUses( Mesh, Cluster );
				if( C != null && _SegCollOrderOk( Mesh, Cluster, C ) ) { P = C; bClimbed = true; }
			}
			if( sTwin != null && _SolveInput == null ) {
				Func<List<int[]>, bool> GoodOrder = O => O != null && StripOrder.Perfect( O ) && StripOrder.IndicesRight( O ) && _SegCollOrderOk( Mesh, Cluster, O );
				bool bGoodP = !_TwinOnly && GoodOrder( P );
				if( !bGoodP ) {
					List<int[]> C = _TwinOrder( sTwin, Cluster, ListFaces, StripFaces );
					if( C != null ) {
						List<int[]> P2 = StripOrder.Solve( ListFaces, StripFaces, nBudget, Tris.Count * 7919 + Cluster.ListStart + nSeedAdd * 104729, C, MakeChain, Sum );
						if( GoodOrder( P2 ) ) { P = P2; bGoodP = true; TwinCarried++; }
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNPASM_TWINDIAG" ) != null ) Console.WriteLine( "  twin: {0} cluster at {1}: a twin's order {2}", Mesh.Name, Cluster.ListStart, bGoodP ? "taken" : "not right here" );
#endif
					}
				}
				if( bGoodP ) {
					if( !_TwinSolved.ContainsKey( sTwin ) ) _TwinSolved[sTwin] = _TwinLocal( P, ListFaces, StripFaces, Cluster );
					_TwinLeft.Remove( Cluster );
				} else _TwinLeft[Cluster] = sTwin;
			}
			if( ShapeCarry && Start == null && _ForceOrder == null && _SolveInput == null && !abFlip.Any( b => b ) ) {
				List<int[]> FA = ListFaces.Concat( StripFaces ).ToList();
				string sShape = ShapeKey( FA, Cluster );
				Func<List<int[]>, bool> Good = O => O != null && StripOrder.Perfect( O ) && StripOrder.IndicesRight( O ) && _SegCollOrderOk( Mesh, Cluster, O );
				bool bGood = Good( P );
				List<List<int[]>> K;
				if( !bGood && _ShapeSolved.TryGetValue( sShape, out K ) ) {
					Dictionary<int, int> At = _ShapeNames( FA ).ToDictionary( q => q.Value, q => q.Key );
					foreach( List<int[]> L in K ) {
						ShapeTried++;
						List<int[]> C = L.Select( f => f.Select( i => At[i] ).ToArray() ).ToList();
						List<int[]> P2 = StripOrder.Solve( ListFaces, StripFaces, nBudget, Tris.Count * 7919 + Cluster.ListStart + nSeedAdd * 104729, C, bColl ? MakeChain : null, Sum );
						bGood = Good( P2 );
#if LMTOOLS
						if( Environment.GetEnvironmentVariable( "UNPASM_TWINDIAG" ) != null ) Console.WriteLine( "  shape: {0} cluster at {1}: the order of a list of its shape: as it is strips {2}, indices {3}, collision {4}; searched from it: {5}", Mesh.Name, Cluster.ListStart, StripOrder.Perfect( C ), StripOrder.IndicesRight( C ), _SegCollOrderOk( Mesh, Cluster, C ), P2 == null ? "none" : bGood ? "taken" : "not right" );
#endif
						if( bGood ) { P = P2; ShapeCarried++; break; }
					}
				}
				if( bGood ) {
					Dictionary<int, int> Name = _ShapeNames( FA );
					if( !_ShapeSolved.TryGetValue( sShape, out K ) ) _ShapeSolved[sShape] = K = new List<List<int[]>>();
					if( !_SibSolved.ContainsKey( Cluster ) ) _SibSolved.Add( Cluster, P.Select( f => f.Select( i => _SibCorner( Mesh, Cluster.VB, i ) ).ToArray() ).ToList() );
					_SibLeft.Remove( Cluster );
					if( K.Count < 4 ) K.Add( P.Select( f => f.Select( i => Name[i] ).ToArray() ).ToList() );
					_ShapeLeft.Remove( Cluster );
				} else { _ShapeLeft[Cluster] = sShape; _SibLeft[Cluster] = _SibSolved.Count; }
			}
			// (faces to flip and no order found from them: StripInvert's order of the faces as drawn, with each of those
			// turned back the art's way, kept if the stripper then draws the compiled strips; a flipped face's own winding
			// matters only where a strip starts on it, so its first corner is tried as found, then the others)...
			if( P == null && _ForceOrder == null && FlipInvert && abFlip.Any( b => b ) ) {
				// (the faces as they went in, the art's way: StripInvert's first uses are of the corners in that order)
				List<int[]> ArtList = Base.Take( ListFaces.Count ).ToList(), ArtStrip = Base.Skip( ListFaces.Count ).ToList();
				StripOrder.DrawnList = ListFaces; StripOrder.DrawnStrip = StripFaces;
				List<int[]> R = StripOrder.Solve( ArtList, ArtStrip, nBudget, Tris.Count * 7919 + Cluster.ListStart + nSeedAdd * 104729, null, bColl ? MakeChain : null, null );
				StripOrder.DrawnList = null; StripOrder.DrawnStrip = null;
				if( R != null && StripOrder.DrawsAs( R, ListFaces, StripFaces ) ) P = R;
				else if( R != null ) P = _FlipInto( R, Base, abFlip, ListFaces, StripFaces );
				if( P != null ) FlipsByInvert++;
			}
			StripOrder.TargetStrips = null;
			StripOrder.SiblingInfo = null;
			StripOrder.LoOverride = -1;
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_INVDIAG" ) != null && StripOrder.InvertNote.Length > 0 ) Console.WriteLine( "  invert: {0} cluster at {1} ({2} tris, {3} list, {4} strips): {5}", Mesh.Name, Cluster.ListStart, Tris.Count, Cluster.ListTriCount, Cluster.Strips.Count, StripOrder.InvertNote );
#endif
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_ORDERDIAG" ) != null ) {
				Console.WriteLine( "  order: {0} cluster at {1} ({2} tris, {3} list): {4}", Mesh.Name, Cluster.ListStart, Tris.Count, Cluster.ListTriCount,
					(P == null ? "not solved, best " + StripOrder.LastPrefix : StripOrder.Already > nAlready0 ? "already right" : StripOrder.FromVB > nVB0 ? "the VB's order" : "searched") + (StripOrder.FULeft > nFULeft0 ? " (" + StripOrder.LastPrefix + ")" : StripOrder.FUSolved > nFUSolved0 ? " (first uses in index order)" : "") );
			}
			if( P == null && abFlip.Any( b => b ) && Environment.GetEnvironmentVariable( "UNPASM_FLIPDIAG" ) != null ) {
				Console.WriteLine( "  flip: {0} cluster at {1}: {2} tris ({3} list), {4} to flip, not solved in {5}: best prefix {6}", Mesh.Name, Cluster.ListStart, Tris.Count, Cluster.ListTriCount, abFlip.Count( b => b ), nBudget, StripOrder.LastPrefix );
			}
#endif
			// The art's own order and first corners where the collision data shows them (StripOrder.Refine): object meshes only...
			bool bSolved = P != null;
			// No order found: the compiled order goes in, and pasm strips it its own way; a face a strip would draw the
			// other way round (one wound against its neighbours) goes in reversed, if it's out of collision, so it comes
			// out drawn as compiled (grmppreda00)...
#if LMTOOLS
			if( P == null && !abFlip.Any( b => b ) && abInColl != null && Environment.GetEnvironmentVariable( "UNPASM_NOWINDINGFIX" ) == null ) {
#else
			if( P == null && !abFlip.Any( b => b ) && abInColl != null ) {
#endif
				P = StripOrder.FixWinding( ListFaces, StripFaces, Base, abInColl.Select( b => !b ).ToArray() );
				// ...and those that can't be put right so (a strip draws a face its neighbours' way round whichever
				// way it goes in) are taken out into a material of their own (CollID 3+: kept apart, nothing else
				// changes), whose list of under 12 isn't stripped, so they draw as written...
				if( P == null ) {
					List<int> Apart = StripOrder.FacesApart( ListFaces, StripFaces, Base );
					if( Apart != null ) {
						ApartTris.Clear();
						ApartTris.AddRange( Apart );
						FacesKeptApart += Apart.Count;
					}
				}
			}
			if( P == null ) return false;
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_PDUMP" ) != null ) Console.WriteLine( "  pdump: {0} cluster at {1}: {2}", Mesh.Name, Cluster.ListStart, string.Join( " ", P.Select( f => string.Join( ",", f ) ) ) );
#endif
			if( bSolved && !abFlip.Any( b => b ) ) _FinalOrder[Cluster] = P;
			// Each face of the order back to its triangle (the first unused one on those corners it's a rotation of, as it
			// went in: back-to-back faces share corners) and rotation...
			Dictionary<string, List<int>> BySet = new Dictionary<string, List<int>>();
			for( int t = 0; t < Base.Count; t++ ) {
				string sKey = string.Join( ",", Base[t].OrderBy( i => i ) );
				List<int> L;
				if( !BySet.TryGetValue( sKey, out L ) ) BySet[sKey] = L = new List<int>();
				L.Add( t );
			}
			bool[] abUsed = new bool[Base.Count];
			List<uint[]> New = new List<uint[]>();
			foreach( int[] f in P ) {
				List<int> L;
				if( !BySet.TryGetValue( string.Join( ",", f.OrderBy( i => i ) ), out L ) ) return false;
				int t = -1, r = -1;
				bool bReversed = false;
				// (a rotation of the face as it went in; else, after a winding fix, of it reversed)
				for( int nPass = 0; nPass < 2 && t < 0; nPass++ ) {
					foreach( int k in L ) {
						if( abUsed[k] ) continue;
						int[] v = nPass == 0 ? Base[k] : new[] { Base[k][0], Base[k][2], Base[k][1] };
						r = (v[0] == f[0] && v[1] == f[1]) ? 0 : (v[1] == f[0] && v[2] == f[1]) ? 1 : (v[2] == f[0] && v[0] == f[1]) ? 2 : -1;
						if( r >= 0 ) { t = k; bReversed = nPass == 1; break; }
					}
				}
				if( t < 0 || (bReversed && bSolved) ) return false;
				abUsed[t] = true;
				uint[] a = bReversed ? new[] { ApeBase[t][0], ApeBase[t][2], ApeBase[t][1] } : ApeBase[t];
				New.Add( new[] { a[r], a[(r + 1) % 3], a[(r + 2) % 3] } );
			}
#if LMTOOLS
			if( bClimbed ) foreach( uint[] t in New ) _CopySeated.Add( Cluster.Seg + ":" + string.Join( ",", t.OrderBy( i => i ) ) );		// (UNPASM_RESUMEAPE does not put the earlier order back)
#endif
			Tris.Clear();
			Tris.AddRange( New );
			return bSolved;
		}

		// Whether segment s's vertex at bone-space p has an exact model-space position (true for a segment that isn't
		// rigid: nothing to tell)...
		static bool _ExactFor( XbMesh Mesh, int s, Vec3 p ) {
			XbSeg Seg = Mesh.Segs[s];
			if( Mesh.GameCube || Seg.BoneMtxCount > 1 || Seg.BoneMtxIndex[0] >= Mesh.Bones.Count ) return true;
			XbBone b = Mesh.Bones[Seg.BoneMtxIndex[0]];
			int nMisses = ExactMisses, nWide = ExactWide;
			_ExactModelPos( b.BoneToModel, b.ModelToBone, p );
			bool bHit = ExactMisses == nMisses;
			ExactMisses = nMisses;
			ExactWide = nWide;
			return bHit;
		}

		static bool _ExactFineSearch( Mtx43 ModelToBone, float[] afModel, float[] afBone, Func<Vec3, bool> Hit, out Vec3 qFound ) {
			qFound = new Vec3( 0, 0, 0 );
			double[,] M2B = { { ModelToBone.Right.X, ModelToBone.Up.X, ModelToBone.Front.X }, { ModelToBone.Right.Y, ModelToBone.Up.Y, ModelToBone.Front.Y }, { ModelToBone.Right.Z, ModelToBone.Up.Z, ModelToBone.Front.Z } };
			int nCoarse = 0;
			for( int j = 1; j < 3; j++ ) if( _Ulp( afModel[j] ) > _Ulp( afModel[nCoarse] ) ) nCoarse = j;
			int n1 = (nCoarse + 1) % 3, n2 = (nCoarse + 2) % 3;
			double fUlp1 = _Ulp( afModel[n1] ), fUlp2 = _Ulp( afModel[n2] );
			int nTried = 0;
			for( int nR = 0; nR <= 4; nR++ ) {
				for( int dc = -nR; dc <= nR; dc += (nR == 0 ? 1 : 2 * nR) ) {
					float[] q0 = (float[])afModel.Clone();
					q0[nCoarse] = _StepFloat( afModel[nCoarse], dc );
					Vec3 b0 = _PasmToBone( ModelToBone, new Vec3( q0[0], q0[1], q0[2] ) );
					double[] afB0 = { b0.X, b0.Y, b0.Z };
					// Constraints lo_i <= g1_i k1 + g2_i k2 <= hi_i (two float steps of slack, the check is exact)...
					double[] g1 = new double[3], g2 = new double[3], lo = new double[3], hi = new double[3];
					for( int i = 0; i < 3; i++ ) {
						g1[i] = M2B[i, n1] * fUlp1;
						g2[i] = M2B[i, n2] * fUlp2;
						double fSlack = _Ulp( afBone[i] ) * 1.5;
						lo[i] = afBone[i] - afB0[i] - fSlack;
						hi[i] = afBone[i] - afB0[i] + fSlack;
					}
					// The polygon's corners: every pair of the six lines, kept when inside all...
					List<double[]> Corners = new List<double[]>();
					for( int a = 0; a < 6; a++ ) {
						for( int b = a + 1; b < 6; b++ ) {
							int ia = a / 2, ib = b / 2;
							if( ia == ib ) continue;
							double ra = (a % 2 == 0) ? lo[ia] : hi[ia], rb = (b % 2 == 0) ? lo[ib] : hi[ib];
							double fDet = g1[ia] * g2[ib] - g2[ia] * g1[ib];
							if( Math.Abs( fDet ) < 1e-300 ) continue;
							double k1 = (ra * g2[ib] - g2[ia] * rb) / fDet, k2 = (g1[ia] * rb - ra * g1[ib]) / fDet;
							bool bIn = true;
							for( int i = 0; i < 3 && bIn; i++ ) {
								double v = g1[i] * k1 + g2[i] * k2, fTol = (hi[i] - lo[i]) * 1e-6;
								if( v < lo[i] - fTol || v > hi[i] + fTol ) bIn = false;
							}
							if( bIn ) Corners.Add( new[] { k1, k2 } );
						}
					}
					if( Corners.Count == 0 ) continue;
					long k1Lo = (long)Math.Floor( Corners.Min( c => c[0] ) ), k1Hi = (long)Math.Ceiling( Corners.Max( c => c[0] ) );
					if( k1Hi - k1Lo > 400000 || Math.Abs( k1Lo ) > 1e8 ) continue;
					for( long k1 = k1Lo; k1 <= k1Hi; k1++ ) {
						// k2's interval at this k1...
						double k2Lo = double.MinValue, k2Hi = double.MaxValue;
						for( int i = 0; i < 3; i++ ) {
							if( Math.Abs( g2[i] ) < 1e-300 ) continue;
							double e1 = (lo[i] - g1[i] * k1) / g2[i], e2 = (hi[i] - g1[i] * k1) / g2[i];
							k2Lo = Math.Max( k2Lo, Math.Min( e1, e2 ) );
							k2Hi = Math.Min( k2Hi, Math.Max( e1, e2 ) );
						}
						if( k2Lo > k2Hi || Math.Abs( k2Lo ) > 1e8 ) continue;
						for( long k2 = (long)Math.Floor( k2Lo ); k2 <= (long)Math.Ceiling( k2Hi ) && k2 - (long)Math.Floor( k2Lo ) < 64; k2++ ) {
							float[] q1 = (float[])q0.Clone();
							q1[n1] = _StepFloat( afModel[n1], (int)k1 );
							q1[n2] = _StepFloat( afModel[n2], (int)k2 );
							Vec3 q = new Vec3( q1[0], q1[1], q1[2] );
							if( ++nTried > 2000000 ) return false;
							if( Hit( q ) ) {
								qFound = q;
								return true;
							}
						}
					}
				}
			}
			return false;
		}

		// A stand-in NO_DRAW material with two UV sets (two layers, both "black")...
		static void _TwoUVShader( ApeMaterial m ) {
			m.LayersUsed = 2;
			m.Commands.ShaderNum = APE_oBASE_LERP_tLAYER;
			for( int k = 0; k < 2; k++ ) {
				m.Layers[k].Commands.ShaderNum = APE_oBASE_LERP_tLAYER;
				m.Layers[k].Commands.Flags = m.Layers[0].Commands.Flags;
				m.Layers[k].Textured = 1;
				m.Layers[k].Texnames[ApeLayer.TEXTURE_DIFFUSE] = "black";
			}
		}

		// Each VB vertex (key vb << 32 | index) that repeats an earlier one of its VB exactly, in a VB without lightmap
		// UVs: the fraction of a colour step its copy gets (k / (copies + 1) for the k-th copy)...
		public static int ColorNudges;
		static Dictionary<long, float> _ColorNudges( XbMesh Mesh ) {
			Dictionary<long, float> Nudges = new Dictionary<long, float>();
			for( int nVB = 0; nVB < Mesh.VBs.Count; nVB++ ) {
				if( Mesh.VBs[nVB].LMTCCount > 0 ) continue;
				Dictionary<string, List<int>> Seen = new Dictionary<string, List<int>>();
				for( int i = 0; i < Mesh.VBs[nVB].VtxCount; i++ ) {
					XbMesh.Vertex x = Mesh.GetVertex( nVB, i );
					System.Text.StringBuilder sb = new System.Text.StringBuilder();
					foreach( float f in new[] { x.Pos.X, x.Pos.Y, x.Pos.Z, x.Norm.X, x.Norm.Y, x.Norm.Z } ) sb.Append( FBits.Of( f ) ).Append( ',' );
					sb.Append( x.ARGB );
					for( int t = 0; t < x.U.Length; t++ ) sb.Append( ',' ).Append( FBits.Of( x.U[t] ) ).Append( ',' ).Append( FBits.Of( x.V[t] ) );
					List<int> L;
					if( !Seen.TryGetValue( sb.ToString(), out L ) ) Seen[sb.ToString()] = L = new List<int>();
					L.Add( i );
				}
				foreach( List<int> L in Seen.Values.Where( l => l.Count > 1 ) ) {
					for( int k = 1; k < L.Count; k++ ) {
						Nudges[((long)nVB << 32) | (uint)L[k]] = (float)k / L.Count;
						ColorNudges++;
					}
				}
			}
			return Nudges;
		}

		// A fraction of a 1/255 step up on the first channel under 255 (blue, green, red, alpha), which pasm's
		// (u8)(f * 255) truncates back to the same byte; all four at 255, blue goes just past 1...
		static void _NudgeColor( ApeVert v, float fFraction ) {
			Func<float, float> Up = f => (float)((Math.Round( f * 255.0 ) + fFraction) / 255.0);
			if( Math.Round( v.B * 255.0 ) < 255 ) v.B = Up( v.B );
			else if( Math.Round( v.G * 255.0 ) < 255 ) v.G = Up( v.G );
			else if( Math.Round( v.R * 255.0 ) < 255 ) v.R = Up( v.R );
			else if( Math.Round( v.A * 255.0 ) < 255 ) v.A = Up( v.A );
			else v.B = Up( v.B );
		}

		static ApeVert _CopyVert( ApeVert x ) {
			ApeVert v = new ApeVert();
			v.Pos = x.Pos; v.Norm = x.Norm; v.R = x.R; v.G = x.G; v.B = x.B; v.A = x.A;
			v.U = (float[])x.U.Clone(); v.V = (float[])x.V.Clone();
			v.NumWeights = x.NumWeights;
			v.BoneIndex = (float[])x.BoneIndex.Clone(); v.Weight = (float[])x.Weight.Clone();
			return v;
		}

		// An APE material as pasm would compare it: everything but its indices and LOD...
		static string _MaterialKey( ApeMaterial m ) {
			// (Automatic layer IDs, 128+, too: pasm numbers them after merging, so they don't keep materials apart)
			uint nFirst = m.FirstIndex, nCount = m.NumIndices;
			ushort nLOD = m.LODIndex;
			byte[] anIDs = m.Layers.Select( l => l.Commands.ID ).ToArray();
			m.FirstIndex = 0; m.NumIndices = 0; m.LODIndex = 0;
			foreach( ApeLayer l in m.Layers ) {
				if( l.Commands.ID != 255 && l.Commands.ID >= 128 ) l.Commands.ID = 128;
			}
			BinWriter W = new BinWriter();
			m.Write( W );
			m.FirstIndex = nFirst; m.NumIndices = nCount; m.LODIndex = nLOD;
			for( int i = 0; i < anIDs.Length; i++ ) m.Layers[i].Commands.ID = anIDs[i];
			return Convert.ToBase64String( W.ToArray() );
		}

		// Might this triangle have been too small to collide, as far as a GameCube master's rounded positions tell?  (Corners up
		// to half a step off each way, so edges up to a step...)
		static bool _MaybeTooSmall( XbMesh Mesh, int nVB, int[] anTri ) {
			float fStep = Mesh.GameCube ? Mesh.VBs[nVB].PosStep : 0;
			if( fStep == 0 ) {
				return false;
			}
			Vec3 a = Mesh.GetVertex( nVB, anTri[0] ).Pos, b = Mesh.GetVertex( nVB, anTri[1] ).Pos, c = Mesh.GetVertex( nVB, anTri[2] ).Pos;
			double fAB = Math.Sqrt( Math.Pow( a.X - b.X, 2 ) + Math.Pow( a.Y - b.Y, 2 ) + Math.Pow( a.Z - b.Z, 2 ) );
			double fAC = Math.Sqrt( Math.Pow( a.X - c.X, 2 ) + Math.Pow( a.Y - c.Y, 2 ) + Math.Pow( a.Z - c.Z, 2 ) );
			return Math.Sqrt( _VBCrossMag2( Mesh, nVB, anTri ) ) - Math.Sqrt( 3 ) * fStep * (fAB + fAC) < Math.Sqrt( 0.00001 );
		}

		// |cross|^2 of a triangle on its VB positions (pasm's collision size test, MLMesh_Coll.cpp)...
		static float _VBCrossMag2( XbMesh Mesh, int nVB, int[] anIdx ) {
			Vec3 p0 = Mesh.GetVertex( nVB, anIdx[0] ).Pos, p1 = Mesh.GetVertex( nVB, anIdx[1] ).Pos, p2 = Mesh.GetVertex( nVB, anIdx[2] ).Pos;
			float ax = p0.X - p1.X, ay = p0.Y - p1.Y, az = p0.Z - p1.Z, bx = p0.X - p2.X, by = p0.Y - p2.Y, bz = p0.Z - p2.Z;
			float cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
			return cx * cx + cy * cy + cz * cz;
		}

		static double _Dist2( Vec3 p, Vec3 q ) {
			double x = p.X - q.X, y = p.Y - q.Y, z = p.Z - q.Z;
			return x * x + y * y + z * z;
		}

		// Runs of VB vertices that no drawn or collision triangle uses, by the segment each belongs in (VB, indices):
		// the segment whose bound sphere holds the run, its vertices taken into model space as that segment's would
		// be (a rigid segment's are in its bone's space); one segment, that one...
		// The place among the segment's materials for a NO_DRAW run whose lowest vertex of VB nVB is nLow: before the first
		// material that brings in a vertex of that VB, as its first, above nLow; -1 for the end...
		static int _OrphanPlace( ApeSegment Ape, Dictionary<long, int> VertMap, int nVB, int nLow ) {
			Dictionary<int, long> ApeToVB = new Dictionary<int, long>();
			foreach( KeyValuePair<long, int> kv in VertMap ) ApeToVB[kv.Value] = kv.Key;
			HashSet<long> Seen = new HashSet<long>();
			for( int k = 0; k < Ape.Materials.Count; k++ ) {
				ApeMaterial am = Ape.Materials[k];
				int nFirst = int.MaxValue;
				for( int j = 0; j < (int)am.NumIndices; j++ ) {
					long nKey;
					if( !ApeToVB.TryGetValue( (int)Ape.Indices[(int)am.FirstIndex + j], out nKey ) || !Seen.Add( nKey ) ) continue;
					if( (int)(nKey >> 32) == nVB && (int)(nKey & 0xffffffff) < nFirst ) nFirst = (int)(nKey & 0xffffffff);
				}
				if( nFirst != int.MaxValue && nFirst > nLow ) return k;
			}
			return -1;
		}

		// Puts a run's triangles (written last, as m) into the undrawn material whose own vertices of that VB go on both sides of
		// the run, before its first triangle bringing in a vertex above the run; false (nothing changed) where there is none...
		static bool _OrphanSplice( XbMesh Mesh, ApeSegment Ape, Dictionary<long, int> VertMap, int nVB, List<int> Run, ApeMaterial m, List<int[]> T, out ApeMaterial Into ) {
			Into = null;
			if( T.Count == 0 ) return false;
			int nLow = Run.Min(), nHigh = Run.Max();
			Dictionary<int, long> ApeToVB = new Dictionary<int, long>();
			foreach( KeyValuePair<long, int> kv in VertMap ) ApeToVB[kv.Value] = kv.Key;
			// (every triangle of the run under the size test, in the VB's space and the APE's)...
			Func<int[], bool> Small = t => {
				long k0, k1, k2;
				if( !ApeToVB.TryGetValue( t[0], out k0 ) || !ApeToVB.TryGetValue( t[1], out k1 ) || !ApeToVB.TryGetValue( t[2], out k2 ) ) return false;
				if( (int)(k0 >> 32) != nVB || (int)(k1 >> 32) != nVB || (int)(k2 >> 32) != nVB ) return false;
				int[] v = { (int)(k0 & 0xffffffff), (int)(k1 & 0xffffffff), (int)(k2 & 0xffffffff) };
				return _VBCrossMag2( Mesh, nVB, v ) < 0.00001f && _CrossMag2( Ape.Verts, new[] { (uint)t[0], (uint)t[1], (uint)t[2] } ) < 0.00001f;
			};
			bool bAllSmall = T.All( Small );
			// (a run of one or two, given partner vertices from elsewhere in the segment, may instead take them from the
			// material it goes into, the next below it in the VB, when the material is rewritten in VB order after: grdmrusty00's
			// 1602..1603 and 1605...)
			if( !bAllSmall && !(OrphanAscend && OrphanPartners && Run.Count < 3) ) return false;
			HashSet<int> RunApe = new HashSet<int>( Run.Select( i => VertMap[((long)nVB << 32) | (uint)i] ) );
			for( int k = 0; k < Ape.Materials.Count; k++ ) {
				ApeMaterial am = Ape.Materials[k];
				if( am == m || (am.Flags & 0x01) == 0 || am.LODIndex != m.LODIndex ) continue;
				bool bBelow = false, bAbove = false;
				int nAt = -1;
				HashSet<long> Seen = new HashSet<long>();
				for( int j = 0; j + 2 < (int)am.NumIndices; j += 3 ) {
					bool bNewAbove = false;
					for( int c = 0; c < 3; c++ ) {
						long nKey;
						if( !ApeToVB.TryGetValue( (int)Ape.Indices[(int)am.FirstIndex + j + c], out nKey ) || (int)(nKey >> 32) != nVB ) continue;
						int i = (int)(nKey & 0xffffffff);
						if( i >= nLow && i <= nHigh ) { bBelow = bAbove = false; nAt = -2; break; }
						if( !Seen.Add( nKey ) ) continue;
						if( i < nLow ) bBelow = true; else bNewAbove = true;
					}
					if( nAt == -2 ) break;
					if( bNewAbove && !bAbove ) { bAbove = true; nAt = j; }
				}
				if( !bBelow || !bAbove || nAt < 0 ) continue;
				if( !bAllSmall ) {
					List<int[]> TUse = T.Where( t => t.All( RunApe.Contains ) && Small( t ) ).ToList();
					HashSet<int> Covered = new HashSet<int>( TUse.SelectMany( t => t ) );
					List<int> Own = new List<int>();
					for( int j = 0; j < (int)am.NumIndices; j++ ) {
						int a = (int)Ape.Indices[(int)am.FirstIndex + j];
						long nKey;
						if( ApeToVB.TryGetValue( a, out nKey ) && (int)(nKey >> 32) == nVB && (int)(nKey & 0xffffffff) < nLow && !Own.Contains( a ) ) Own.Add( a );
					}
					Own = Own.OrderByDescending( a => ApeToVB[a] ).ToList();
					List<int> Pool = RunApe.OrderBy( a => ApeToVB[a] ).Concat( Own ).ToList();
					bool bAll = true;
					foreach( int v in RunApe.OrderBy( a => ApeToVB[a] ) ) {
						if( Covered.Contains( v ) ) continue;
						int[] tFound = null;
						for( int a = 0; a < Pool.Count && tFound == null; a++ ) {
							for( int c = a + 1; c < Pool.Count && tFound == null; c++ ) {
								int[] t = { v, Pool[a], Pool[c] };
								if( Pool[a] != v && Pool[c] != v && !_ZeroAreaTri( Ape.Verts, t ) && Small( t ) ) tFound = t;
							}
						}
						if( tFound == null ) { bAll = false; break; }
						TUse.Add( tFound );
						Covered.UnionWith( tFound );
					}
					if( !bAll ) continue;
					// (the run's triangles, still the last indices, replaced)...
					Ape.Indices.RemoveRange( (int)m.FirstIndex, (int)m.NumIndices );
					foreach( int[] t in TUse ) foreach( int a in t ) Ape.Indices.Add( (uint)a );
					m.NumIndices = (uint)(TUse.Count * 3);
				}
				// Move the run's indices (the last ones) into am at nAt...
				int nCount = (int)m.NumIndices, nPos = (int)am.FirstIndex + nAt;
				List<uint> Moved = Ape.Indices.GetRange( (int)m.FirstIndex, nCount );
				Ape.Indices.RemoveRange( (int)m.FirstIndex, nCount );
				Ape.Indices.InsertRange( nPos, Moved );
				foreach( ApeMaterial o in Ape.Materials ) {
					if( o != am && o.FirstIndex >= nPos ) o.FirstIndex += (uint)nCount;
				}
				am.NumIndices += (uint)nCount;
				Into = am;
				return true;
			}
			return false;
		}

		// An undrawn material that orphan runs went into, its triangles rewritten so its vertices come in as the VB has them,
		// in order: where the material's own vertices of one VB are one unbroken range, its triangles under pasm's size test
		// (left out of the collision: the art's small faces, which the runs' triangles only stand in for) are made again, three
		// vertices each in VB order, and each other triangle goes in, in its order, once the VB reaches its last new vertex.
		// grdmrusty00's 1592..1606: two collision triangles, each with two corners an earlier small face brought in (1592, 1593
		// before the run 1594..1599).  False (nothing changed) where it can't be done...
		static bool _OrphanAscend( XbMesh Mesh, ApeSegment Ape, Dictionary<long, int> VertMap, ApeMaterial am ) {
			Dictionary<int, long> ApeToVB = new Dictionary<int, long>();
			foreach( KeyValuePair<long, int> kv in VertMap ) ApeToVB[kv.Value] = kv.Key;
			Dictionary<int, int> VBToApe = new Dictionary<int, int>();
			int nVB = -1;
			List<int[]> Real = new List<int[]>();
			HashSet<int> All = new HashSet<int>();
			for( int j = 0; j + 2 < (int)am.NumIndices; j += 3 ) {
				int[] t = new int[3];
				for( int c = 0; c < 3; c++ ) {
					long nKey;
					int a = (int)Ape.Indices[(int)am.FirstIndex + j + c];
					if( !ApeToVB.TryGetValue( a, out nKey ) ) return false;
					if( nVB < 0 ) nVB = (int)(nKey >> 32);
					if( (int)(nKey >> 32) != nVB ) return false;
					t[c] = (int)(nKey & 0xffffffff);
					VBToApe[t[c]] = a;
					All.Add( t[c] );
				}
				bool bSmall = _VBCrossMag2( Mesh, nVB, t ) < 0.00001f && _CrossMag2( Ape.Verts, new[] { (uint)VBToApe[t[0]], (uint)VBToApe[t[1]], (uint)VBToApe[t[2]] } ) < 0.00001f;
				if( !bSmall ) Real.Add( t );
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_ORPHANDIAG" ) != null ) Console.WriteLine( "  orphandiag: ascend VB {0}, {1} triangles, {2} real, vertices {3}", nVB, am.NumIndices / 3, Real.Count, string.Join( " ", All.OrderBy( v => v ) ) );
#endif
			if( Real.Count == 0 || Real.Count * 3 == (int)am.NumIndices ) return false;
			// (the material's own vertices in VB order: the next one in is the lowest not in yet)...
			List<int> Order = All.OrderBy( v => v ).ToList();
			int nHi = Order.Count - 1;
			Func<int[], bool> Fits = f => {
				int[] a = f.Select( v => VBToApe[v] ).ToArray();
				return !_ZeroAreaTri( Ape.Verts, a ) && _VBCrossMag2( Mesh, nVB, f ) < 0.00001f && _CrossMag2( Ape.Verts, a.Select( x => (uint)x ).ToArray() ) < 0.00001f;
			};
			List<int[]> Out = new List<int[]>();
			HashSet<int> In = new HashSet<int>();
			int nReal = 0, nPos = 0;
			while( nPos <= nHi || nReal < Real.Count ) {
				while( nPos <= nHi && In.Contains( Order[nPos] ) ) nPos++;
				if( nPos > nHi && nReal >= Real.Count ) break;
				// the next triangle in, when what it brings in is next in the VB, in its corner order...
				if( nReal < Real.Count ) {
					List<int> New = Real[nReal].Where( v => !In.Contains( v ) ).Distinct().ToList();
					bool bNext = true;
					for( int k = 0; k < New.Count; k++ ) if( nPos + k > nHi || !New.Contains( Order[nPos + k] ) ) bNext = false;
					if( bNext ) {
						Out.Add( Real[nReal++] );
						foreach( int v in New ) In.Add( v );
						continue;
					}
				}
				if( nPos > nHi ) {
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_ORPHANDIAG" ) != null ) Console.WriteLine( "  orphandiag: VB used up at triangle {0} ({1})", nReal, string.Join( ",", Real[nReal] ) );
#endif
					return false;
				}
				// ...else a small face: the next three (or fewer, with vertices already in)...
				int[] f = null;
				for( int nNew = Math.Min( 3, nHi - nPos + 1 ); nNew >= 1 && f == null; nNew-- ) {
					List<int> Want = Enumerable.Range( nPos, nNew ).Select( k => Order[k] ).ToList();
					if( Want.Any( v => In.Contains( v ) ) ) continue;
					if( nNew == 3 ) { if( Fits( Want.ToArray() ) ) f = Want.ToArray(); continue; }
					List<int> Old = In.OrderByDescending( v => v ).ToList();
					for( int a = 0; a < Old.Count && f == null; a++ ) {
						if( nNew == 2 ) { int[] g = { Want[0], Want[1], Old[a] }; if( Fits( g ) ) f = g; continue; }
						for( int c = a + 1; c < Old.Count && f == null; c++ ) { int[] g = { Want[0], Old[a], Old[c] }; if( Fits( g ) ) f = g; }
					}
				}
				if( f == null ) {
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_ORPHANDIAG" ) != null ) Console.WriteLine( "  orphandiag: no small face at VB {0} (next triangle {1})", Order[nPos], nReal < Real.Count ? string.Join( ",", Real[nReal] ) : "-" );
#endif
					return false;
				}
				Out.Add( f );
				foreach( int v in f ) In.Add( v );
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_ORPHANDIAG" ) != null ) {
				List<string> Was = new List<string>();
				for( int j = 0; j + 2 < (int)am.NumIndices; j += 3 ) Was.Add( string.Join( ",", Enumerable.Range( 0, 3 ).Select( c => ApeToVB[(int)Ape.Indices[(int)am.FirstIndex + j + c]] & 0xffffffff ) ) );
				Console.WriteLine( "  orphandiag: was {0}", string.Join( " ", Was ) );
				Console.WriteLine( "  orphandiag: now {0}", string.Join( " ", Out.Select( t => string.Join( ",", t ) ) ) );
			}
#endif
			// Write it back in place of the material's triangles...
			List<uint> Idx = Out.SelectMany( t => t.Select( v => (uint)VBToApe[v] ) ).ToList();
			int nOld = (int)am.NumIndices, nStart = (int)am.FirstIndex;
			Ape.Indices.RemoveRange( nStart, nOld );
			Ape.Indices.InsertRange( nStart, Idx );
			foreach( ApeMaterial o in Ape.Materials ) {
				if( o != am && o.FirstIndex > nStart ) o.FirstIndex = (uint)((int)o.FirstIndex + Idx.Count - nOld);
			}
			am.NumIndices = (uint)Idx.Count;
			return true;
		}

#if LMTOOLS
		public static Dictionary<int, List<KeyValuePair<int, List<int>>>> OrphanRunsOf( XbMesh Mesh ) { return _OrphanRuns( Mesh ); }
#endif

		static Dictionary<int, List<KeyValuePair<int, List<int>>>> _OrphanRuns( XbMesh Mesh ) {
			Dictionary<int, List<KeyValuePair<int, List<int>>>> Out = new Dictionary<int, List<KeyValuePair<int, List<int>>>>();
			Dictionary<int, HashSet<int>> Used = new Dictionary<int, HashSet<int>>();
			HashSet<int> SegsUsed = new HashSet<int>( Mesh.Materials.SelectMany( m => m.Clusters ).Select( c => c.Seg ).Concat( Mesh.CollTris.Select( t => t.Seg ) ) );
			Action<int, int> Use = ( nVB, i ) => {
				HashSet<int> u;
				if( !Used.TryGetValue( nVB, out u ) ) Used[nVB] = u = new HashSet<int>();
				u.Add( i );
			};
			foreach( XbMaterial m in Mesh.Materials ) {
				foreach( XbCluster c in m.Clusters ) {
					foreach( int[] t in Mesh.Triangles( c ) ) foreach( int i in t ) Use( c.VB, i );
				}
			}
			foreach( XbCollTri t in Mesh.CollTris ) foreach( int i in t.Idx ) Use( t.VB, i );
			// The segments using each VB vertex: pasm numbers a VB's vertices as its segments' triangle containers add
			// them, so the vertices next to an orphan run are its own segment's...
			Dictionary<long, HashSet<int>> VertSegs = new Dictionary<long, HashSet<int>>();
			Action<int, int, int> UseBy = ( nVB, i, s ) => {
				HashSet<int> h;
				long nKey = ((long)nVB << 32) | (uint)i;
				if( !VertSegs.TryGetValue( nKey, out h ) ) VertSegs[nKey] = h = new HashSet<int>();
				h.Add( s );
			};
			foreach( XbMaterial m in Mesh.Materials ) {
				foreach( XbCluster c in m.Clusters ) {
					foreach( int[] t in Mesh.Triangles( c ) ) foreach( int i in t ) UseBy( c.VB, i, c.Seg );
				}
			}
			foreach( XbCollTri t in Mesh.CollTris ) foreach( int i in t.Idx ) UseBy( t.VB, i, t.Seg );
#if LMTOOLS
			bool bDiag = Environment.GetEnvironmentVariable( "UNPASM_ORPHANDIAG" ) != null;
#endif
			for( int nVB = 0; nVB < Mesh.VBs.Count; nVB++ ) {
				HashSet<int> u;
				Used.TryGetValue( nVB, out u );
				List<int> Orphans = Enumerable.Range( 0, Mesh.VBs[nVB].VtxCount ).Where( i => u == null || !u.Contains( i ) ).ToList();
				// Contiguous runs...
				List<List<int>> Runs = new List<List<int>>();
				foreach( int i in Orphans ) {
					if( Runs.Count == 0 || Runs[Runs.Count - 1].Last() != i - 1 ) Runs.Add( new List<int>() );
					Runs[Runs.Count - 1].Add( i );
				}
				foreach( List<int> Run in Runs ) {
					// Each vertex to a segment: the one it's least outside of (to 1 mm), then one with no triangles (it
					// exists for this geometry), then the smallest sphere; consecutive vertices of one segment a run...
					int nRunSeg = -1;
					List<int> Piece = null;
					HashSet<int> Neighbours = new HashSet<int>(), h;
					if( VertSegs.TryGetValue( ((long)nVB << 32) | (uint)(Run.First() - 1), out h ) ) Neighbours.UnionWith( h );
					if( VertSegs.TryGetValue( ((long)nVB << 32) | (uint)(Run.Last() + 1), out h ) ) Neighbours.UnionWith( h );
					foreach( int i in Run ) {
						int nBest = 0;
						double fBestOut = double.MaxValue;
						// (a neighbour's segment, when the vertex is as far inside its sphere as any: rounded to 1 mm, 0 inside)
						int nNear = -1;
						double fNearOut = double.MaxValue;
						for( int s = 0; s < Mesh.Segs.Count; s++ ) {
							XbSeg Seg = Mesh.Segs[s];
							bool bRigid = Seg.BoneMtxCount <= 1;
							int nSegBone = Seg.BoneMtxIndex[0] < Mesh.Bones.Count ? Seg.BoneMtxIndex[0] : -1;
							Vec3 p = _VPos( Mesh, nVB, i );
							if( bRigid && nSegBone >= 0 ) p = _Xform( Mesh.Bones[nSegBone].BoneToModel, p );
							double dx = p.X - Seg.Sphere.Pos.X, dy = p.Y - Seg.Sphere.Pos.Y, dz = p.Z - Seg.Sphere.Pos.Z;
							double fOut = Math.Round( Math.Max( 0, Math.Sqrt( dx * dx + dy * dy + dz * dz ) - Seg.Sphere.Radius ), 3 );
							bool bBetter = fOut < fBestOut
								|| (fOut == fBestOut && SegsUsed.Contains( nBest ) && !SegsUsed.Contains( s ))
								|| (fOut == fBestOut && SegsUsed.Contains( nBest ) == SegsUsed.Contains( s ) && Seg.Sphere.Radius < Mesh.Segs[nBest].Sphere.Radius);
							if( bBetter ) {
								fBestOut = fOut;
								nBest = s;
							}
							if( Neighbours.Contains( s ) && fOut < fNearOut ) {
								fNearOut = fOut;
								nNear = s;
							}
						}
						// (Neither this nor the exactness below overrides a segment with no triangles, which exists for this
						// geometry: gom_agun00's copies on Box01-03 are split among them below.)
						bool bChosenEmpty = !SegsUsed.Contains( nBest );
						if( !bChosenEmpty && nNear >= 0 && fNearOut <= fBestOut && nNear != nBest ) {
#if LMTOOLS
							if( bDiag ) Console.WriteLine( "  orphan {0}/{1}: neighbours' segment {2} rather than {3}", nVB, i, nNear, nBest );
#endif
							nBest = nNear;
						}
						// A rigid segment's bone that can't give the vertex an exact model-space position isn't the one pasm
						// put it in (that tells for positions near the bone's origin, where few bones can): then the first
						// neighbour's segment, or segment whose sphere holds it, that can...
						if( !bChosenEmpty && !_ExactFor( Mesh, nBest, _VPos( Mesh, nVB, i ) ) ) {
							Vec3 pVB = _VPos( Mesh, nVB, i );
							Func<int, bool> Inside = s => {
								XbSeg Seg = Mesh.Segs[s];
								if( Seg.BoneMtxCount > 1 || Seg.BoneMtxIndex[0] >= Mesh.Bones.Count ) return false;
								Vec3 p = _Xform( Mesh.Bones[Seg.BoneMtxIndex[0]].BoneToModel, pVB );
								double dx = p.X - Seg.Sphere.Pos.X, dy = p.Y - Seg.Sphere.Pos.Y, dz = p.Z - Seg.Sphere.Pos.Z;
								return Math.Sqrt( dx * dx + dy * dy + dz * dz ) <= Seg.Sphere.Radius + 0.001;
							};
							foreach( int s in Neighbours.OrderBy( s => s ).Concat( Enumerable.Range( 0, Mesh.Segs.Count ).Where( Inside ) ) ) {
								if( s != nBest && _ExactFor( Mesh, s, pVB ) ) {
#if LMTOOLS
									if( bDiag ) Console.WriteLine( "  orphan {0}/{1}: segment {2}, whose bone places it exactly, rather than {3}", nVB, i, s, nBest );
#endif
									nBest = s;
									break;
								}
							}
						}
						if( nBest != nRunSeg ) {
							nRunSeg = nBest;
							Piece = new List<int>();
							List<KeyValuePair<int, List<int>>> List;
							if( !Out.TryGetValue( nBest, out List ) ) Out[nBest] = List = new List<KeyValuePair<int, List<int>>>();
							List.Add( new KeyValuePair<int, List<int>>( nVB, Piece ) );
						}
						Piece.Add( i );
					}
					// Copies of one object on bones in one place (gom_agun00's Box01-03): segments with no triangles and
					// the same sphere as the run's.  pasm wrote them segment by segment, so a run that is that many
					// identical blocks gives one block to each, in segment order...
#if LMTOOLS
					if( bDiag ) {
						Console.WriteLine( "  orphan positions: " + string.Join( " ", Run.Take( 24 ).Select( i => { Vec3 p = _VPos( Mesh, nVB, i ); return string.Format( "({0:F3},{1:F3},{2:F3})", p.X, p.Y, p.Z ); } ) ) );
						foreach( int s in Enumerable.Range( 0, Mesh.Segs.Count ).Where( s => !SegsUsed.Contains( s ) ) ) {
							Console.WriteLine( "  empty seg {0}: sphere {1:F4} at {2:F4},{3:F4},{4:F4}", s, Mesh.Segs[s].Sphere.Radius, Mesh.Segs[s].Sphere.Pos.X, Mesh.Segs[s].Sphere.Pos.Y, Mesh.Segs[s].Sphere.Pos.Z );
						}
					}
#endif
					if( Piece != null && Piece.Count == Run.Count && !SegsUsed.Contains( nRunSeg ) ) {
						XbSeg First = Mesh.Segs[nRunSeg];
						List<int> Twins = Enumerable.Range( 0, Mesh.Segs.Count ).Where( s => !SegsUsed.Contains( s )
							&& Math.Abs( Mesh.Segs[s].Sphere.Radius - First.Sphere.Radius ) < 0.0001f
							&& Math.Sqrt( _Dist2( Mesh.Segs[s].Sphere.Pos, First.Sphere.Pos ) ) < 0.01 * First.Sphere.Radius ).ToList();
						int nBlock = Twins.Count > 1 && Run.Count % Twins.Count == 0 ? Run.Count / Twins.Count : 0;
						bool bCopies = nBlock > 0 && Enumerable.Range( 1, Twins.Count - 1 ).All( b => Enumerable.Range( 0, nBlock ).All( k =>
							_Dist2( Mesh.GetVertex( nVB, Run[k] ).Pos, Mesh.GetVertex( nVB, Run[b * nBlock + k] ).Pos ) < 1e-8 ) );
						if( bCopies ) {
							Out[nRunSeg].RemoveAll( p => p.Value == Piece );
							if( Out[nRunSeg].Count == 0 ) Out.Remove( nRunSeg );
							for( int b = 0; b < Twins.Count; b++ ) {
								List<KeyValuePair<int, List<int>>> List;
								if( !Out.TryGetValue( Twins[b], out List ) ) Out[Twins[b]] = List = new List<KeyValuePair<int, List<int>>>();
								List.Add( new KeyValuePair<int, List<int>>( nVB, Run.GetRange( b * nBlock, nBlock ) ) );
							}
						}
					}
#if LMTOOLS
					if( bDiag ) Console.WriteLine( "  orphans {0} VB {1} {2}-{3}: segs {4}", Mesh.Name, nVB, Run.First(), Run.Last(),
						string.Join( " ", Out.Where( p => p.Value.Any( k => k.Key == nVB && k.Value.Count > 0 && k.Value[0] >= Run.First() && k.Value[0] <= Run.Last() ) ).Select( p => p.Key + "(" + p.Value.Where( k => k.Key == nVB && k.Value[0] >= Run.First() && k.Value[0] <= Run.Last() ).Sum( k => k.Value.Count ) + ")" ) ) );
#endif
				}
			}
			return Out;
		}

		// The mesh's .aid: LOD switches, shadow LOD bias, collision LOD, part lists...
		static string _MeshAid( XbMesh Mesh, int nCollLOD ) {
			StringBuilder Aid = new StringBuilder();
			if( Mesh.LODCount > 1 ) {
				// Without switch_LOD pasm sets LOD i at d + 2*i*i*d, d being 1.8 times the bound radius
				// (MLMesh::CalculateMeshLODSwitches()); those need no line.  Anything else came from the .aid, whose
				// values can't hold a '.' (CAidFile::DoesStringContainInvalidChars()), so whole numbers...
				// The table can hold more distances than LODCount (grdrrata_00: 3 LODs, 80,120,200; pasm's
				// SetLODSwitchDistance() keeps any slot below 8), so take every slot up to the last that isn't -1...
				float fDiameter = Mesh.BoundSphere.Radius * 1.8f;
				int nLast = Mesh.LODCount - 1;
				for( int i = Mesh.LODCount; i < 8; i++ ) {
					if( Mesh.LODDistance[i] != -1.0f ) {
						nLast = i;
					}
				}
				bool bDefault = true;
				for( int i = 1; i <= nLast; i++ ) {
					float fAuto = fDiameter + (2.0f * i * i * fDiameter);
					if( Math.Abs( Mesh.LODDistance[i] - fAuto ) > Math.Max( 0.001f, fAuto * 0.0001f ) ) {
						bDefault = false;
					}
				}
				if( !bDefault ) {
					List<string> Switches = new List<string>();
					bool bRounded = false;
					for( int i = 1; i <= nLast; i++ ) {
						double fRound = Math.Round( Mesh.LODDistance[i] );
						bRounded |= Math.Abs( Mesh.LODDistance[i] - fRound ) > 0.001;
						Switches.Add( ((long)fRound).ToString( CultureInfo.InvariantCulture ) );
					}
					if( bRounded ) {
						Aid.AppendLine( "# unpasm: switch distances rounded (an .aid can't hold fractions); compiled: " +
							string.Join( " ", Enumerable.Range( 1, nLast ).Select( i => Mesh.LODDistance[i].ToString( "R", CultureInfo.InvariantCulture ) ) ) );
					}
					Aid.AppendLine( "switch_LOD=" + string.Join( ",", Switches ) );
				}
			}
			if( Mesh.ShadowLODBias != 0 ) {
				Aid.AppendLine( "shadow_LOD_bias=" + Mesh.ShadowLODBias );
			}
			if( nCollLOD != 0 ) {
				Aid.AppendLine( "collision_LOD=" + nCollLOD );
			}
			foreach( int nPart in Mesh.Bones.Select( b => b.PartID ).Where( p => p != 0 ).Distinct().OrderBy( p => p ) ) {
				Aid.AppendLine( "partlist" + nPart + "=" + string.Join( ",", Mesh.Bones.Where( b => b.PartID == nPart ).Select( b => b.Name ) ) );
			}
			return Aid.ToString();
		}

		static string _CornerKey( ApeVert v ) {
			return string.Format( "{0},{1},{2},{3},{4}", Math.Round( v.Pos.X * 1000 ), Math.Round( v.Pos.Y * 1000 ), Math.Round( v.Pos.Z * 1000 ),
				Math.Round( v.U[0] * 4096 ), Math.Round( v.V[0] * 4096 ) );
		}

		static float _CrossMag2( List<ApeVert> Verts, uint[] anTri ) {
			Vec3 p0 = Verts[(int)anTri[0]].Pos, p1 = Verts[(int)anTri[1]].Pos, p2 = Verts[(int)anTri[2]].Pos;
			float ax = p0.X - p1.X, ay = p0.Y - p1.Y, az = p0.Z - p1.Z, bx = p0.X - p2.X, by = p0.Y - p2.Y, bz = p0.Z - p2.Z;
			float cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
			return cx * cx + cy * cy + cz * cz;
		}

		// A triangle as its VB indices (sorted)...
		static string _IdxKey( int nVB, int[] anIdx ) {
			int a = anIdx[0], b = anIdx[1], c = anIdx[2], t;
			if( a > b ) { t = a; a = b; b = t; }
			if( b > c ) { t = b; b = c; c = t; }
			if( a > b ) { t = a; a = b; b = t; }
			return "i" + nVB + ":" + a + "," + b + "," + c;
		}

		// A triangle as its three corner positions (exact, sorted) in its VB: pasm's collision triangles name each
		// corner by a position index (MLMesh_Coll.cpp GetAbstrPosIdx()), which can be another vertex at the same
		// spot than the render triangle uses (one with another normal or UV), so corners match by position...
		static string _TriKey( XbMesh Mesh, int nVB, int[] anIdx ) {
			string[] a = new string[3];
			for( int k = 0; k < 3; k++ ) {
				Vec3 p = Mesh.GetVertex( nVB, anIdx[k] ).Pos;
				a[k] = FBits.Of( p.X ).ToString( "x8" ) + FBits.Of( p.Y ).ToString( "x8" ) + FBits.Of( p.Z ).ToString( "x8" );
			}
			Array.Sort( a, StringComparer.Ordinal );
			return Mesh.BufferOf( nVB ) + ":" + a[0] + "," + a[1] + "," + a[2];
		}

		// A triangle as its corner positions (exact) in order, from the least: the same for each rotation, not the
		// reverse...
		static string _OrientKey( XbMesh Mesh, int nVB, int[] anIdx ) {
			string[] a = new string[3];
			for( int k = 0; k < 3; k++ ) {
				Vec3 p = Mesh.GetVertex( nVB, anIdx[k] ).Pos;
				a[k] = FBits.Of( p.X ).ToString( "x8" ) + FBits.Of( p.Y ).ToString( "x8" ) + FBits.Of( p.Z ).ToString( "x8" );
			}
			int n0 = 0;
			for( int k = 1; k < 3; k++ ) if( string.CompareOrdinal( a[k], a[n0] ) < 0 ) n0 = k;
			return "o" + Mesh.BufferOf( nVB ) + ":" + a[n0] + "," + a[(n0 + 1) % 3] + "," + a[(n0 + 2) % 3];
		}

		// A material's collision settings: -1 none (FCOLL_MASK_NONE, left out of collision), else nCollMask << 16 |
		// nCollType ((surface type << 3) + react type)...
		static void _SetColl( ApeMaterial m, long nColl ) {
			ushort nMask = (ushort)(nColl < 0 ? 0 : nColl >> 16);
			ushort nSurface = (ushort)(nColl < 0 ? 0 : (nColl & 0xffff) >> 3), nReact = (ushort)(nColl < 0 ? 0 : nColl & 7);
			m.Commands.CollMask = nMask;
			m.Commands.SurfaceType = nSurface;
			m.Commands.ReactType = nReact;
			m.Layers[0].Commands.CollMask = nMask;
			m.Layers[0].Commands.SurfaceType = nSurface;
			m.Layers[0].Commands.ReactType = nReact;
		}

		// A material for collision-only triangles: not drawn, textured "black" as the art's were...
		static ApeMaterial _NoDrawMaterial( int nLOD ) {
			ApeMaterial m = new ApeMaterial();
			for( int i = 0; i < 4; i++ ) {
				m.Layers.Add( new ApeLayer() );
			}
			m.LayersUsed = 1;
			m.LODIndex = (ushort)nLOD;
			m.Flags = 0x01;					// APE_MAT_FLAGS_NO_DRAW
			m.Commands.Flags = 0x01;
			m.Commands.ShaderNum = APE_oBASE;
			m.Layers[0].Textured = 1;
			m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] = "black";
			m.Layers[0].Commands.ShaderNum = APE_oBASE;
			m.Layers[0].Commands.Flags = 0x01;
			// The exporter's tint for a material without *tint is white (MatStringParser.cpp), and the art's undrawn
			// materials have it.  No compiled material holds it, but pasm's lightmapper multiplies its bounce shot by
			// the tint of the material under the hottest texel (Radiosity.cpp FindHighestEnergy()), and a placed
			// object's undrawn triangles are in its lightmap (LightMapGen.cpp AddVolumeKongMesh()): black shot nothing...
			// (not in a world's volumes: pasm leaves their undrawn triangles out of the lighting, LMG_StaticallyLightMaterial(), so it
			// reads no tint there, and the .wld stays as it was)
			if( !KeepLightMaps ) m.Commands.Tint = m.Layers[0].Commands.Tint = new Vec3( 1, 1, 1 );
			return m;
		}

		// Each triangle whose reverse (the same corners, positions and UVs, the other way round) came before it is
		// dropped, and that earlier triangle marked two-sided.  Returns the kept triangles' indices in Tris.  pasm made
		// each back face with the front's normals negated: when a pair found by positions and UVs isn't that exactly
		// (bExact), every exact reverse is paired first, over all the triangles, then the rest by positions and UVs,
		// and that's taken if it pairs more exactly.  Two coincident two-sided triangles with slightly different
		// normals (godm_crys2d) otherwise paired front with front...
		public static bool FoldRepeats = true;
		static List<int> _FoldTwoSided( List<ApeVert> Verts, List<uint[]> Tris, out bool[] abTwoSided, bool bExact = true ) {
			int[] anPartner;
			return _FoldTwoSided( Verts, Tris, out abTwoSided, out anPartner, bExact );
		}

		// (anPartner: for each kept triangle that was folded, the index in Tris of the later one dropped for it, else -1)
		static List<int> _FoldTwoSided( List<ApeVert> Verts, List<uint[]> Tris, out bool[] abTwoSided, out int[] anPartner, bool bExact = true ) {
			int nInexact;
			List<int> Kept = _FoldTwoSided( Verts, Tris, out abTwoSided, false, out nInexact, out anPartner );
			if( bExact && nInexact > 0 ) {
				bool[] abTwo2;
				int nInexact2;
				int[] anPartner2;
				List<int> Kept2 = _FoldTwoSided( Verts, Tris, out abTwo2, true, out nInexact2, out anPartner2 );
				if( Kept2.Count == Kept.Count && nInexact2 < nInexact ) {
					abTwoSided = abTwo2;
					anPartner = anPartner2;
					return Kept2;
				}
			}
			return Kept;
		}

		static List<int> _FoldTwoSided( List<ApeVert> Verts, List<uint[]> Tris, out bool[] abTwoSided, bool bExactFirst, out int nInexact, out int[] anPartner ) {
			bool[] abDropped = new bool[Tris.Count], abTwo = new bool[Tris.Count];
			int[] anPair = Enumerable.Repeat( -1, Tris.Count ).ToArray();
			nInexact = 0;
			// Exact reverses...
			Dictionary<string, Queue<int>> OpenExact = new Dictionary<string, Queue<int>>();
			for( int nTri = 0; bExactFirst && nTri < Tris.Count; nTri++ ) {
				uint[] Tri = Tris[nTri];
				string[] e = new string[3], r = new string[3];
				for( int k = 0; k < 3; k++ ) {
					string sCorner = _CornerKey( Verts[(int)Tri[k]] );
					e[k] = sCorner + _NormKey( Verts[(int)Tri[k]], 1 );
					r[k] = sCorner + _NormKey( Verts[(int)Tri[k]], -1 );
				}
				Queue<int> Q;
				if( OpenExact.TryGetValue( _RotKey( r[0], r[2], r[1] ), out Q ) && Q.Count > 0 ) {
					int nEarlier = Q.Dequeue();
					abTwo[nEarlier] = true;
					anPair[nEarlier] = nTri;
					abDropped[nTri] = true;
					continue;
				}
				string sExact = _RotKey( e[0], e[1], e[2] );
				if( !OpenExact.TryGetValue( sExact, out Q ) ) OpenExact[sExact] = Q = new Queue<int>();
				Q.Enqueue( nTri );
			}
			// The rest by positions and UVs...
			// (a triangle the art has twice waits twice, FoldRepeats: gess_beamsa's tess_pnl_32, 84 triangles, 42 pairs)
			Dictionary<string, Queue<int>> Open = new Dictionary<string, Queue<int>>();
			for( int nTri = 0; nTri < Tris.Count; nTri++ ) {
				if( abDropped[nTri] || abTwo[nTri] ) continue;
				uint[] Tri = Tris[nTri];
				string[] a = { _CornerKey( Verts[(int)Tri[0]] ), _CornerKey( Verts[(int)Tri[1]] ), _CornerKey( Verts[(int)Tri[2]] ) };
				string sKey = _RotKey( a[0], a[1], a[2] ), sReverse = _RotKey( a[0], a[2], a[1] );
				Queue<int> Q;
				if( Open.TryGetValue( sReverse, out Q ) && Q.Count > 0 ) {
					// Its pair: the earlier one stands for both...
					int nEarlier = Q.Dequeue();
					abTwo[nEarlier] = true;
					anPair[nEarlier] = nTri;
					abDropped[nTri] = true;
					if( !_ExactReverse( Verts, Tris[nEarlier], Tri ) ) nInexact++;
					continue;
				}
				if( !Open.TryGetValue( sKey, out Q ) ) Open[sKey] = Q = new Queue<int>();
				if( Q.Count == 0 || FoldRepeats ) Q.Enqueue( nTri );
			}
			List<int> Kept = Enumerable.Range( 0, Tris.Count ).Where( n => !abDropped[n] ).ToList();
			abTwoSided = Kept.Select( n => abTwo[n] ).ToArray();
			anPartner = anPair;
			return Kept;
		}

		// Which kept triangles are back faces (see TurnFold): the pairs' later halves, ranked by place, run in blocks of one rank
		// after another; a world volume material is, for each of pasm's materials merged in it, fronts facing the light (their
		// backs in the second container's tail) then backs facing the light (their fronts in its head).  So a block whose
		// partners end just before the previous block's partners begin is that previous block's material's backs.  Where all
		// of a material's fronts face one way the order can't tell fronts from backs, and they stay as kept...
		static bool[] _BackBlocks( List<int> Kept, int[] anPartner ) {
			bool[] abBack = new bool[Kept.Count];
			List<int> Later = Kept.Select( k => anPartner[k] ).Where( p => p >= 0 ).OrderBy( p => p ).ToList();
			Dictionary<int, int> Rank = new Dictionary<int, int>();
			for( int i = 0; i < Later.Count; i++ ) Rank[Later[i]] = i;
			// (blocks: runs of kept triangles whose partners' ranks go up one at a time)
			List<int[]> Blocks = new List<int[]>();		// (first kept place, last kept place, first rank, last rank)
			for( int k = 0; k < Kept.Count; k++ ) {
				int p = anPartner[Kept[k]];
				if( p < 0 ) continue;
				int r = Rank[p];
				int[] b = Blocks.Count > 0 ? Blocks[Blocks.Count - 1] : null;
				if( b != null && b[1] == k - 1 && b[3] == r - 1 ) {
					b[1] = k;
					b[3] = r;
				} else {
					Blocks.Add( new[] { k, k, r, r } );
				}
			}
			for( int i = 1; i < Blocks.Count; i++ ) {
				if( Blocks[i][3] + 1 != Blocks[i - 1][2] ) continue;
				for( int k = Blocks[i][0]; k <= Blocks[i][1]; k++ ) abBack[k] = true;
			}
			return abBack;
		}

		// Whether triangle b is a's reverse with every corner's normal exactly a's negated...
		static bool _ExactReverse( List<ApeVert> Verts, uint[] a, uint[] b ) {
			string[] e = new string[3], r = new string[3];
			for( int k = 0; k < 3; k++ ) {
				e[k] = _CornerKey( Verts[(int)a[k]] ) + _NormKey( Verts[(int)a[k]], 1 );
				r[k] = _CornerKey( Verts[(int)b[k]] ) + _NormKey( Verts[(int)b[k]], -1 );
			}
			return _RotKey( e[0], e[1], e[2] ) == _RotKey( r[0], r[2], r[1] );
		}

		// A corner's normal to the bit, times fSign (zeros as +0, so -0 and 0 match)...
		static string _NormKey( ApeVert v, float fSign ) {
			Func<float, int> Bits = f => { f *= fSign; return f == 0 ? 0 : FBits.Of( f ); };
			return "|" + Bits( v.Norm.X ) + "," + Bits( v.Norm.Y ) + "," + Bits( v.Norm.Z );
		}

		// A triangle's corners as one key, the same for each rotation of them (not for the reverse order)...
		static string _RotKey( string a, string b, string c ) {
			string s0 = a + "|" + b + "|" + c, s1 = b + "|" + c + "|" + a, s2 = c + "|" + a + "|" + b;
			string sMin = string.CompareOrdinal( s1, s0 ) < 0 ? s1 : s0;
			return string.CompareOrdinal( s2, sMin ) < 0 ? s2 : sMin;
		}

		// The mesh's box is the lowest and highest of the art's model-space positions (ComputeMeshBoundingBoxFromKongTris), and
		// several model-space floats can give one bone-space position: a coordinate a few float steps from the box's side is
		// put on it where the position still compiles to the same bone-space one (godmlite, godtlamp_01, gorm_force4: the
		// box one step off in one coordinate and nothing else)...
		public static bool BoxSnap = true;
		public static int BoxSnapped;
		static float[] _afBoxCur;		// (the box of the positions as found, min x y z then max; null: no side to put right)
		static bool[] _abBoxFix;		// (the sides where it is not the mesh's)
		static float[] _afBoxWant;		// (where each such side belongs)
		// (the same by segment, for a segment whose sphere is its box's: utils_GetBoundingSphereFromMinMax, centre Min + (Max - Min) * 0.5)
		static Dictionary<int, float[]> _SegBoxCur = new Dictionary<int, float[]>(), _SegBoxWant = new Dictionary<int, float[]>();
		static Dictionary<int, bool[]> _SegBoxFix = new Dictionary<int, bool[]>();
		public static bool SegBoxSnap = true;
		public static int SegBoxFixed;
		class _BoxVert { public Vec3 Bone, Model; public Mtx43 M2B; }
		static bool _HitsWith( _BoxVert v, int j, float f ) {
			float[] aq = { v.Model.X, v.Model.Y, v.Model.Z };
			aq[j] = f;
			Vec3 b = _PasmToBone( v.M2B, new Vec3( aq[0], aq[1], aq[2] ) );
			return b.X == v.Bone.X && b.Y == v.Bone.Y && b.Z == v.Bone.Z;
		}
		// Before a mesh's segments: the box its rigid vertices' positions give as they are found, against the mesh's...
		static void _BoxSides( XbMesh Mesh ) {
			_afBoxCur = null;
			_SegBoxCur.Clear(); _SegBoxWant.Clear(); _SegBoxFix.Clear();
			if( !BoxSnap || Mesh.GameCube || Mesh.Bones.Count == 0 ) return;
			int nMisses = ExactMisses, nWide = ExactWide;
			float[] af = { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue };
			HashSet<long> Done = new HashSet<long>();
			Dictionary<int, List<_BoxVert>> BySeg = new Dictionary<int, List<_BoxVert>>();
			Action<int, int, int> Use = ( nSeg, nVB, i ) => {
				if( !Done.Add( ((long)nSeg << 40) | ((long)nVB << 32) | (uint)i ) ) return;
				XbSeg Seg = Mesh.Segs[nSeg];
				Vec3 p = _VPos( Mesh, nVB, i );
				int nSegBone = Seg.BoneMtxIndex[0] < Mesh.Bones.Count ? Seg.BoneMtxIndex[0] : -1;
				if( Seg.BoneMtxCount <= 1 && nSegBone >= 0 ) {
					Vec3 pBone = p;
					p = _ExactModelPos( Mesh.Bones[nSegBone].BoneToModel, Mesh.Bones[nSegBone].ModelToBone, p );
					List<_BoxVert> L;
					if( !BySeg.TryGetValue( nSeg, out L ) ) BySeg[nSeg] = L = new List<_BoxVert>();
					L.Add( new _BoxVert { Bone = pBone, Model = p, M2B = Mesh.Bones[nSegBone].ModelToBone } );
				}
				af[0] = Math.Min( af[0], p.X ); af[1] = Math.Min( af[1], p.Y ); af[2] = Math.Min( af[2], p.Z );
				af[3] = Math.Max( af[3], p.X ); af[4] = Math.Max( af[4], p.Y ); af[5] = Math.Max( af[5], p.Z );
			};
			foreach( XbMaterial m in Mesh.Materials ) foreach( XbCluster c in m.Clusters ) foreach( int[] t in Mesh.Triangles( c ) ) foreach( int i in t ) Use( c.Seg, c.VB, i );
			foreach( XbCollTri t in Mesh.CollTris ) foreach( int i in t.Idx ) Use( t.Seg, t.VB, i );
			ExactMisses = nMisses; ExactWide = nWide;
			float[] afBox = { Mesh.BoxMin.X, Mesh.BoxMin.Y, Mesh.BoxMin.Z, Mesh.BoxMax.X, Mesh.BoxMax.Y, Mesh.BoxMax.Z };
			bool[] ab = new bool[6];
			bool bAny = false;
			for( int k = 0; k < 6; k++ ) {
				if( af[k] == afBox[k] ) continue;
				// (a few float steps off only: more is another matter, a level of detail's vertices or a dropped triangle's)
				for( int n = -8; n <= 8; n++ ) if( _StepFloat( af[k], n ) == afBox[k] ) ab[k] = bAny = true;
			}
			if( bAny ) {
				_afBoxCur = af;
				_abBoxFix = ab;
				_afBoxWant = afBox;
			}
			// The segments: one whose sphere's centre is a float step or two from its box's has the box's sphere, of the art's
			// positions; the sides a step or two away that give the centre, and that its vertices can be put on...
			if( !SegBoxSnap ) return;
			foreach( KeyValuePair<int, List<_BoxVert>> kv in BySeg ) {
				List<_BoxVert> V = kv.Value;
				float[] c = { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue };
				foreach( _BoxVert v in V ) {
					c[0] = Math.Min( c[0], v.Model.X ); c[1] = Math.Min( c[1], v.Model.Y ); c[2] = Math.Min( c[2], v.Model.Z );
					c[3] = Math.Max( c[3], v.Model.X ); c[4] = Math.Max( c[4], v.Model.Y ); c[5] = Math.Max( c[5], v.Model.Z );
				}
				Vec3 W = Mesh.Segs[kv.Key].Sphere.Pos;
				float[] afW = { W.X, W.Y, W.Z }, afT = (float[])c.Clone();
				bool[] abFix = new bool[6];
				bool bNear = true, bOff = false, bFound = true;
				for( int j = 0; j < 3 && bNear; j++ ) {
					float fC = (float)(c[j] + (float)((float)(c[j + 3] - c[j]) * 0.5f));
					if( fC == afW[j] ) continue;
					bOff = true;
					if( Math.Abs( (double)fC - afW[j] ) > 6 * _Ulp( Math.Max( Math.Abs( c[j] ), Math.Abs( c[j + 3] ) ) ) ) bNear = false;
				}
				if( !bNear || !bOff ) continue;
				for( int j = 0; j < 3 && bFound; j++ ) {
					if( (float)(c[j] + (float)((float)(c[j + 3] - c[j]) * 0.5f)) == afW[j] ) continue;
					int nBest = int.MaxValue;
					for( int dLo = -4; dLo <= 4; dLo++ ) {
						for( int dHi = -4; dHi <= 4; dHi++ ) {
							if( Math.Abs( dLo ) + Math.Abs( dHi ) >= nBest ) continue;
							float fLo = _StepFloat( c[j], dLo ), fHi = _StepFloat( c[j + 3], dHi );
							if( (float)(fLo + (float)((float)(fHi - fLo) * 0.5f)) != afW[j] ) continue;
							// (can the vertices be there: those that made the side, and those the side passes)
							bool bCan = true;
							if( dLo != 0 ) {
								List<_BoxVert> At = V.Where( v => { float f = j == 0 ? v.Model.X : j == 1 ? v.Model.Y : v.Model.Z; return dLo > 0 ? f < fLo : f == c[j]; } ).ToList();
								bCan = dLo > 0 ? At.All( v => _HitsWith( v, j, fLo ) ) : At.Any( v => _HitsWith( v, j, fLo ) );
							}
							if( bCan && dHi != 0 ) {
								List<_BoxVert> At = V.Where( v => { float f = j == 0 ? v.Model.X : j == 1 ? v.Model.Y : v.Model.Z; return dHi < 0 ? f > fHi : f == c[j + 3]; } ).ToList();
								bCan = dHi < 0 ? At.All( v => _HitsWith( v, j, fHi ) ) : At.Any( v => _HitsWith( v, j, fHi ) );
							}
							if( !bCan ) continue;
							nBest = Math.Abs( dLo ) + Math.Abs( dHi );
							afT[j] = fLo; afT[j + 3] = fHi;
							abFix[j] = dLo != 0; abFix[j + 3] = dHi != 0;
						}
					}
					if( nBest == int.MaxValue ) bFound = false;
				}
				if( !bFound ) continue;
				_SegBoxCur[kv.Key] = c; _SegBoxWant[kv.Key] = afT; _SegBoxFix[kv.Key] = abFix;
				SegBoxFixed++;
			}
		}
		static Vec3 _SnapToBox( XbMesh Mesh, Mtx43 ModelToBone, Vec3 pBone, Vec3 p, int nSeg ) {
			float[] af = { p.X, p.Y, p.Z };
			for( int nPass = 0; nPass < 2; nPass++ ) {
				float[] afCur = nPass == 0 ? _afBoxCur : null, afWant = nPass == 0 ? _afBoxWant : null;
				bool[] abFix = nPass == 0 ? _abBoxFix : null;
				if( nPass == 1 && (!_SegBoxCur.TryGetValue( nSeg, out afCur ) || !_SegBoxWant.TryGetValue( nSeg, out afWant ) || !_SegBoxFix.TryGetValue( nSeg, out abFix )) ) continue;
				if( afCur == null ) continue;
				for( int k = 0; k < 6; k++ ) {
					int j = k % 3;
					// (the vertices that made the side, and any beyond where it belongs)
					if( !abFix[k] || af[j] == afWant[k] || !(af[j] == afCur[k] || (k < 3 ? af[j] < afWant[k] : af[j] > afWant[k])) ) continue;
					float[] aq = (float[])af.Clone();
					aq[j] = afWant[k];
					Vec3 b = _PasmToBone( ModelToBone, new Vec3( aq[0], aq[1], aq[2] ) );
					if( b.X == pBone.X && b.Y == pBone.Y && b.Z == pBone.Z ) { af = aq; BoxSnapped++; }
				}
			}
			return new Vec3( af[0], af[1], af[2] );
		}

		// (off: the normals as before 12/18, the plain rotation)
		public static bool ExactNormals = true;
		static XbMesh _NormRowsMesh;
		static int _nNormRowsBone;
		static float[][] _aNormRows;

		// (bWelded: an earlier segment uses this VB vertex too, PasmNormal.ZeroSign)
		static ApeVert _Vert( XbMesh Mesh, XbMesh.Vertex x, XbSeg Seg, bool bRigid, int nSegBone, bool bWelded = false ) {
			ApeVert v = new ApeVert();
			if( bRigid && nSegBone >= 0 ) {
				Mtx43 m = Mesh.Bones[nSegBone].BoneToModel;
				v.Pos = _bPlain ? _Xform( m, x.Pos ) : _ExactModelPos( m, Mesh.Bones[nSegBone].ModelToBone, x.Pos, Mesh.GameCube );
				if( !_bPlain && BoxSnap && !Mesh.GameCube ) v.Pos = _SnapToBox( Mesh, Mesh.Bones[nSegBone].ModelToBone, x.Pos, v.Pos, Mesh.Segs.IndexOf( Seg ) );
				v.Norm = _Rotate( m, x.Norm );
				// Unit again: the Max exporter normalized every normal (DoExport.cpp FNormalize), and a bone matrix with a
				// little scale in it lengthens it here, which pasm keeps (gocff_asmbl's 1.000122: vertices it then
				// welded, triangles it then dropped).  Only when measurably off, so exact ones stay bit for bit...
				double fLen = Math.Sqrt( v.Norm.X * v.Norm.X + v.Norm.Y * v.Norm.Y + v.Norm.Z * v.Norm.Z );
				if( fLen > 0 && Math.Abs( fLen - 1.0 ) > 1e-5 ) {
					v.Norm = new Vec3( (float)(v.Norm.X / fLen), (float)(v.Norm.Y / fLen), (float)(v.Norm.Z / fLen) );
				}
				// ...and the one pasm brings back to exactly the compiled normal, where there is one (PasmNormal.cs: its
				// rsqrtss steps sit right where a unit normal lands, so the last bit decides 1.00000 or 1.00024 long)...
				if( ExactNormals && !_bPlain && !Mesh.GameCube && fLen > 0 ) {
					if( _NormRowsMesh != Mesh || _nNormRowsBone != nSegBone ) {
						_NormRowsMesh = Mesh; _nNormRowsBone = nSegBone;
						_aNormRows = PasmNormal.Rows( m );
					}
					bool bFound;
					Prof.In( "normal" );
					v.Norm = PasmNormal.ModelNormal( _aNormRows, x.Norm, v.Norm, out bFound, bWelded );
					Prof.Out( "normal" );
					// (the unit one that compiles to the same bits as the one found: the compiled normal's, but for a normal found
					// with another sign of zero, PasmNormal.ZeroSign)
					if( bFound && PasmNormal.PreferUnit ) v.Norm = PasmNormal.NearUnit( _aNormRows, PasmNormal.Compile( _aNormRows, v.Norm ), v.Norm );
				}
			} else {
				v.Pos = x.Pos;
				v.Norm = x.Norm;
			}
			v.A = (x.ARGB >> 24) / 255.0f;
			v.R = ((x.ARGB >> 16) & 0xff) / 255.0f;
			v.G = ((x.ARGB >> 8) & 0xff) / 255.0f;
			v.B = (x.ARGB & 0xff) / 255.0f;
			for( int t = 0; t < 4; t++ ) {
				v.U[t] = x.U[t];
				v.V[t] = x.V[t];
			}
			if( _nLMSet >= 0 && _nLMSet < x.LMU.Length ) {
				v.U[LIGHTMAP_UV_SET] = x.LMU[_nLMSet];
				v.V[LIGHTMAP_UV_SET] = x.LMV[_nLMSet];
			}

			// Weights: rigid, one bone; skinned, the segment's bones with the last weight 1 - the rest...
			if( Mesh.Bones.Count > 0 ) {
				if( bRigid ) {
					v.NumWeights = 1;
					v.BoneIndex[0] = Math.Max( 0, nSegBone );
					v.Weight[0] = 1;
				} else {
					int nCount = Seg.BoneMtxCount;
					float fSum = 0;
					int n = 0;
					for( int w = 0; w < nCount; w++ ) {
						float fW = w < nCount - 1 ? (w < x.Weights.Length ? x.Weights[w] : 0) : 1.0f - fSum;
						if( w < nCount - 1 ) {
							fSum += fW;
						}
						if( fW > 0.0001f ) {
							v.BoneIndex[n] = Seg.BoneMtxIndex[w];
							v.Weight[n] = fW;
							n++;
						}
					}
					v.NumWeights = n;
				}
			}
			return v;
		}
	}
}
