//////////////////////////////////////////////////////////////////////////////////////
// Textures.cs - step 1: every texture of the master as a TGA (and its .aid), retail's lightmaps too.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/01/26 Claude      Created for the shipping build from the development unpasm's Program.cs (textures).
// 12/25/26 Claude      lmtexel.csv's alpha for a mask's top-left texel (MaskTexel.cs).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class Textures {
		static Dictionary<string, string> _LayoutOf( string sTree ) {
			Dictionary<string, string> Layout = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			string sRoot = Path.GetFullPath( sTree ).TrimEnd( '\\', '/' );
			foreach( string sFile in Directory.EnumerateFiles( sRoot, "*", SearchOption.AllDirectories ) ) {
				string sBase = Path.GetFileNameWithoutExtension( sFile );
				string sDir = Path.GetDirectoryName( sFile );
				string sRel = sDir.Length > sRoot.Length ? sDir.Substring( sRoot.Length + 1 ) : "";
				// Prefer a .tga's folder over a .png/.jpg/.aid of the same name...
				if( !Layout.ContainsKey( sBase ) || Path.GetExtension( sFile ).Equals( ".tga", StringComparison.OrdinalIgnoreCase ) ) {
					Layout[sBase] = sRel;
				}
			}
			return Layout;
		}

		// sArtRoot: the art's TGA tree (--art), or null: the master alone.
		// sLightMapOut: a folder OUTSIDE the output for retail's own lightmaps (--retail-lightmaps), or null: not written.
		// They must not go into the output's LightMaps\: the 2003 pasm crashed four minutes into a whole build with them
		// there (12/02, MSVCR70.dll 0x13bc) and got through with the folder empty; pasm writes its own bakes there under
		// the same names...
		public static int Run( string sMst, string sOut, string sArtRoot, string sLightMapOut ) {
			Dictionary<string, string> Layout = null;
			if( sArtRoot != null ) {
				sArtRoot = Path.GetFullPath( sArtRoot ).TrimEnd( '\\', '/' );
				Layout = _LayoutOf( sArtRoot );
			}
			// (the two folders pasm's bakes go to, empty)
			Directory.CreateDirectory( Path.Combine( sOut, "LightMaps" ) );
			Directory.CreateDirectory( Path.Combine( sOut, "VIS" ) );
			if( sLightMapOut != null ) Directory.CreateDirectory( sLightMapOut );
			int nWritten = 0, nLightMaps = 0, nFailed = 0, nPlaced = 0, nAids = 0;
			// (textures a material uses as its detail map that pasm did not halve; what became of each texture's
			// top-left texel against the art's)
			List<string> NotHalved = new List<string>(), TexelLines = new List<string>(), ArtBumps = new List<string>(), HeightBumps = new List<string>(), NotNormalMaps = new List<string>();
			int[] anTexel = new int[5];
			int nArtBlocks = 0, nMaskCleared = 0;
			SortedDictionary<string, int> LeftOut = new SortedDictionary<string, int>( StringComparer.OrdinalIgnoreCase );	// (lightmaps not written, by level)
			Dictionary<string, int> Formats = new Dictionary<string, int>(), AidKeys = new Dictionary<string, int>();
			using( Mst Master = new Mst( sMst ) ) {
				// How materials use each texture (detail maps were halved by pasm; bump maps are its normal maps)...
				Dictionary<string, TextureAid.Usage> Usages = TextureAid.Usages( Master );
				// The textures compiled materials use as transparency masks (Z masks: pasm's lightmapper passes a ray through
				// them by their top-left texel)...
				HashSet<string> MaskTex = _MaskTextures( Master );
				int nTexTotal = Master.Entries.Count( e => e.Ext == "tga" && (sLightMapOut != null || !Master.IsLightMap( e.Base )) );
				foreach( MstEntry Entry in Master.Entries ) {
					if( Entry.Ext != "tga" ) {
						continue;
					}
					if( sLightMapOut == null && Master.IsLightMap( Entry.Base ) ) {
						string sLevel = Entry.Base.Substring( 3 );
						int nOf;
						LeftOut[sLevel] = (LeftOut.TryGetValue( sLevel, out nOf ) ? nOf : 0) + 1;
						continue;
					}
					if( (nWritten & 15) == 0 ) Program.Progress( nWritten, nTexTotal, "{0} of {1} textures", nWritten, nTexTotal );
					XbTex Tex;
					uint nMasterTexel = 0;		// (the top-left texel as the master has it, before anything from the art)
					string sAid, sArtFile = null;
					bool bBump = false;
					byte[] aData;
					try {
						aData = Master.Read( Entry );
						Tex = XbTex.Decode( aData );
						Tex.GcFormat = Master.GcFormat( Entry );
						TextureAid.Usage nUsage;
						if( !Usages.TryGetValue( Entry.Base, out nUsage ) ) {
							nUsage = TextureAid.Usage.Normal;
						}
						if( GcMaster.IsSteps( Tex ) ) {
							nUsage = TextureAid.Usage.Bump;		// (whether or not a material uses it)
						}
						if( nUsage == TextureAid.Usage.Detail && !TextureAid.WasHalved( Tex ) ) {
							nUsage = TextureAid.Usage.Normal;
							NotHalved.Add( Entry.Base );
						}
						// (a colour texture some material has in its bump slot: tewj_met07, tewj_tile02, tewt_tile02 and tewz_scrws
						// are DXT3 pictures, compiled as textures in the art, no normal map pasm made; a height map worked out of
						// them was 70-98 levels off)...
						if( nUsage == TextureAid.Usage.Bump && !(Tex.GcFormat.HasValue ? GcMaster.IsSteps( Tex ) : BumpHeight.IsNormalMap( Tex )) ) {
							nUsage = TextureAid.Usage.Normal;
							NotNormalMaps.Add( Entry.Base );
						}
						// (the art's own top-left texel, where the art tree has the same image: _ArtTexel)
						string sArt = null, sArtRel;
						if( sArtRoot != null && !Master.IsLightMap( Entry.Base ) && Layout.TryGetValue( Entry.Base, out sArtRel ) ) {
							sArt = Path.Combine( sArtRoot, sArtRel, Entry.Base + ".tga" );
						}
						sArtFile = sArt;
						bBump = nUsage == TextureAid.Usage.Bump;
						string sName = Entry.Base;
						sAid = TextureAid.Make( aData, Tex, nUsage, Master.IsLightMap( Entry.Base ), sArtRoot == null || Master.IsLightMap( Entry.Base ) ? (Action<XbTex>)null : T => {
							uint nWas = T.ARGB.Length > 0 ? T.ARGB[0] : 0;
							nMasterTexel = nWas;
							int r = _ArtTexel( T, sArt );
							// (an art texel that lets less light through pasm's lightmapper than the master's is not taken: the
							// master's is what retail's bake shows; temhsmoke01's art texel 1/0/1 at alpha 0 made City 1 and 2's
							// smoke black to light, 11/19)
							if( r == 0 && _TexelBlocksMore( T.ARGB[0], nWas ) ) {
								TexelLines.Add( string.Format( "kept      {0,-16} A R G B {1}, the art's {2} would block light", sName, _Argb( nWas ), _Argb( T.ARGB[0] ) ) );
								T.ARGB[0] = nWas;
								nArtBlocks++;
								r = 1;
							}
							anTexel[r]++;
							if( r == 0 ) {
								TexelLines.Add( string.Format( "taken     {0,-16} A R G B {1} -> {2}", sName, _Argb( nWas ), _Argb( T.ARGB[0] ) ) );
							} else if( r >= 3 && T.HasAlpha ) {
								TexelLines.Add( string.Format( "{0} {1,-16} A R G B {2} kept", r == 3 ? "unread   " : "other art", sName, _Argb( nWas ) ) );
							}
						} );
					} catch( FormatException e ) {
						Console.Error.WriteLine( "unpasm: {0}: {1}", Entry.Name, e.Message );
						nFailed++;
						continue;
					}
					// (the mask rules, _MaskRules: a clear corner written with no colour, lmtexel.csv's colours and alphas)
					bool bMask = !bBump && MaskTex.Contains( Entry.Base );
					if( Tex.ARGB.Length > 0 ) {
						if( sArtRoot == null ) {
							nMasterTexel = Tex.ARGB[0];
						}
						uint nArtTexel = Tex.ARGB[0];
						int nSetAlpha = MaskTexel.Alpha( Entry.Base, aData, Tex, bBump, Master.IsGameCube, ref sAid );
						Tex.ARGB[0] = _MaskRules( Entry.Base, bBump, bMask, Tex.HasAlpha, Tex.ARGB[0], nSetAlpha, TexelLines, Master.IsGameCube, ref nMaskCleared );
						// What the art changed for pasm's lightmapper: the texel this run writes against the one the master alone
						// gives, by how much light each lets through a mask (_TexelPass)...
						if( sArtRoot != null && !Master.IsLightMap( Entry.Base ) ) {
							int nNone = 0;
							uint nMasterOnly = _MaskRules( Entry.Base, bBump, bMask, Tex.HasAlpha, nMasterTexel, nSetAlpha, null, Master.IsGameCube, ref nNone );
							if( Tex.HasAlpha && nMasterOnly != Tex.ARGB[0] && Enumerable.Range( 0, 3 ).Any( c => Math.Abs( _TexelPass( nMasterOnly, c * 8 ) - _TexelPass( Tex.ARGB[0], c * 8 ) ) > 0.002 ) ) {
								// (a mask of a compiled material: a warning; any other texture with alpha: a note, in the file only)
								double fChange = Enumerable.Range( 0, 3 ).Max( c => Math.Abs( _TexelPass( nMasterOnly, c * 8 ) - _TexelPass( Tex.ARGB[0], c * 8 ) ) );
								Program.ArtWarn( bMask, fChange, string.Format( System.Globalization.CultureInfo.InvariantCulture,
									"texture {0}.tga: top-left texel A R G B {1} from the art; the mst alone gives {2}. Light passing a surface masked with it: {3} of red/green/blue with the art's, {4} without.",
									Entry.Base, _Argb( Tex.ARGB[0] ), _Argb( nMasterOnly ), _PassText( Tex.ARGB[0] ), _PassText( nMasterOnly ) ) );
							}
						}
					}
					bool bLightMap = Master.IsLightMap( Entry.Base );
					// (the layout's folder: pasmlayout.csv by default, OutLayout.cs; the art tree's when --layout names one)
					// (a lightmap: the folder given, whole path; Path.Combine( sOut, sDir ) is then that folder)
					string sDir = bLightMap ? sLightMapOut : OutLayout.Folder( Entry.Base + ".tga", "TGA" ), sRel;
					if( !bLightMap && OutLayout.Active && Layout == null ) {
						nPlaced++;
					}
					if( !bLightMap && Layout != null && Layout.TryGetValue( Entry.Base, out sRel ) ) {
						// Under TGA\ as in pasm's own local folder: its lightmapper finds transparency masks only
						// there (LightMapTex.cpp LoadFile: TGA\, TGA\Levels\<level>\, TGA\Props\, ...)...
						bool bUnderTga = sRel.Equals( "TGA", StringComparison.OrdinalIgnoreCase ) || sRel.StartsWith( "TGA\\", StringComparison.OrdinalIgnoreCase );
						string sArtDir = bUnderTga ? sRel : Path.Combine( "TGA", sRel );
						// (a mask in a folder pasm's lightmapper searches where the shipped layout has it in one it does not, or the
						// reverse, changes the bake: said to the user)
						if( !sArtDir.Equals( sDir, StringComparison.OrdinalIgnoreCase ) && LmSearches( sArtDir ) != LmSearches( sDir ) ) {
							Program.ArtWarn( true, 1, string.Format( "texture {0}.tga: written to the art's folder {1}, which pasm's lightmapper {2}; the shipped layout has it in {3}, which it {4}. {5}",
								Entry.Base, sArtDir, LmSearches( sArtDir ) ? "searches for transparency masks" : "does not search", sDir == "" ? "the top folder" : sDir, LmSearches( sDir ) ? "searches" : "does not search",
								LmSearches( sArtDir ) ? "Where the bake reads it, it now finds it." : "Where the bake reads it, it no longer finds it (a mask it cannot find blocks light fully)." ) );
						}
						sDir = sArtDir;
						nPlaced++;
					}
					// A bump map's source is the art's height map: pasm made the game's normal map from its alpha (NVIDIA's 3x3
					// kernel, Lib\nv_norm_lib) and compiled that as DXT1, so the height is not in the master at all.  With the
					// art at hand, its TGA and .aid go out as they are: all 19 of retail's compile back bit for bit from them...
					if( bBump && _ArtBump( sArtFile, Tex ) ) {
						Directory.CreateDirectory( Path.Combine( sOut, sDir ) );
						// (the art's files are often read-only: the copy must not be, or the next run cannot replace it)
						string sBumpOut = Path.Combine( sOut, sDir, Entry.Base + ".tga" );
						if( File.Exists( sBumpOut ) ) File.SetAttributes( sBumpOut, FileAttributes.Normal );
						File.Copy( sArtFile, sBumpOut, true );
						File.SetAttributes( sBumpOut, FileAttributes.Normal );
						sAid = File.ReadAllText( Path.ChangeExtension( sArtFile, ".aid" ) );
						ArtBumps.Add( Entry.Base );
					} else if( bBump && Tex.GcFormat.HasValue ) {
						// (a GameCube master's: the steps between heights, not a normal map; GcTex.cs)...
						double fFit;
						uint[] anHeight = GcMaster.Heights( Tex, out fFit );
						Tga.Write( Path.Combine( sOut, sDir, Entry.Base + ".tga" ), Tex.Width, Tex.Height, anHeight, true );
						sAid += string.Format( System.Globalization.CultureInfo.InvariantCulture, "# height map worked back out of the GameCube's bump map (the opacity is the height); pasm's steps of it are {0:0.0} levels from the game's on average\r\n", fFit );
						HeightBumps.Add( string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0} ({1:0.0})", Entry.Base, fFit ) );
					} else if( bBump ) {
						// Without the art: the height map worked back out of the normal map (BumpHeight.cs), in the alpha as the
						// art had it, with the bump_scale that makes pasm's conversion give the same slopes back; fitted through
						// a model of pasm's compile (its normals, mips and DXT1) to the master's texels...
						double fScale, fFit;
						uint[] anHeight = BumpHeight.FromMaster( aData, Tex, out fScale, out fFit );
						Tga.Write( Path.Combine( sOut, sDir, Entry.Base + ".tga" ), Tex.Width, Tex.Height, anHeight, true );
						sAid = string.Format( System.Globalization.CultureInfo.InvariantCulture,
							"texture_usage=bump\r\n" + (fScale > 0 ? "bump_scale={0:0.####}\r\n" : "") + "# height map worked back out of the game's normal map (the opacity is the height); pasm's compile of it, modelled, is {1:0.0} levels from the game's on average\r\n", fScale, fFit );
						HeightBumps.Add( string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0} ({1:0.0})", Entry.Base, fFit ) );
					} else {
						Tga.Write( Path.Combine( sOut, sDir, Entry.Base + ".tga" ), Tex.Width, Tex.Height, Tex.ARGB, Tex.HasAlpha );
					}
					// (lmpass.csv: the copy a mesh is pointed at, the same image, where the layout puts it: TGA\root)...
					foreach( string[] p in Tex.GcFormat.HasValue ? new string[0][] : DataFiles.LmPass().Where( p => p[1].Equals( Entry.Base, StringComparison.OrdinalIgnoreCase ) ) ) {
						string sCopyDir = OutLayout.Folder( p[2] + ".tga", Path.Combine( "TGA", "root" ) );
						Directory.CreateDirectory( Path.Combine( sOut, sCopyDir ) );
						File.Copy( Path.Combine( sOut, sDir, Entry.Base + ".tga" ), Path.Combine( sOut, sCopyDir, p[2] + ".tga" ), true );
						if( sAid != "" ) File.WriteAllText( Path.Combine( sOut, sCopyDir, p[2] + ".aid" ), sAid );
						Console.WriteLine( "unpasm: {0}.tga written as {1}\\{2}.tga too (lmpass.csv)", Entry.Base, sCopyDir, p[2] );
					}
					string sAidPath = Path.Combine( sOut, sDir, Entry.Base + ".aid" );
					if( sAid != "" ) {
						File.WriteAllText( sAidPath, sAid );
						nAids++;
						foreach( string sLine in sAid.Split( '\n' ).Where( l => l.Contains( "=" ) && !l.Contains( "#" ) ) ) {
							string sKey = sLine.Trim();
							int k;
							AidKeys[sKey] = (AidKeys.TryGetValue( sKey, out k ) ? k : 0) + 1;
						}
					} else if( File.Exists( sAidPath ) ) {
						File.Delete( sAidPath );
					}
					string sFmt = Tex.GcFormat.HasValue ? Tex.GcFormat.Value.ToString() : Tex.Format.ToString();
					int n;
					Formats[sFmt] = (Formats.TryGetValue( sFmt, out n ) ? n : 0) + 1;
					nWritten++;
					if( bLightMap ) {
						nLightMaps++;
					}
				}
			}
			Console.WriteLine( "unpasm: {0} textures written ({1} lightmaps), {2} placed by the layout, {3} failed; {4} with an .aid ({5}{6}).", nWritten, nLightMaps, nPlaced, nFailed, nAids,
				Layout != null ? "the art tree's folders" : OutLayout.Describe(), Layout != null && OutLayout.Active ? "; the art tree's folders over " + Path.GetFileName( OutLayout.File ) : "" );
			if( LeftOut.Count > 0 ) {
				Console.WriteLine( "  {0} lightmap textures (.tga) left out (pasm bakes its own; --retail-lightmaps writes them beside the output), by the level's name without its first three letters: {1}",
					LeftOut.Values.Sum(), string.Join( " ", LeftOut.Select( p => p.Key + " " + p.Value ) ) );
			}
			if( NotHalved.Count > 0 ) {
				Console.WriteLine( "  {0} used as detail maps but not halved by pasm (written as they are, no texture_usage=detail): {1}", NotHalved.Count, string.Join( " ", NotHalved ) );
			}
			if( ArtBumps.Count > 0 ) {
				Console.WriteLine( "  {0} bump maps written as the art's height map with the art's .aid: {1}", ArtBumps.Count, string.Join( " ", ArtBumps ) );
			}
			if( HeightBumps.Count > 0 ) {
				Console.WriteLine( "  {0} bump maps written as height maps worked out of their normal maps (how far pasm's compile, modelled, of each is from the game's, levels): {1}", HeightBumps.Count, string.Join( " ", HeightBumps ) );
			}
			if( NotNormalMaps.Count > 0 ) {
				Console.WriteLine( "  {0} used in bump slots but no normal maps (written as textures, no texture_usage=bump): {1}", NotNormalMaps.Count, string.Join( " ", NotNormalMaps ) );
			}
			Console.WriteLine( "  {0} transparency masks' clear top-left texels written with no colour (light passes, as in retail's lightmaps)", nMaskCleared );
			Program.Summary = string.Format( "{0} textures{1}{2}", nWritten - nLightMaps, sLightMapOut != null ? string.Format( "; retail's {0} lightmaps to {1}", nLightMaps, sLightMapOut ) : string.Format( "; {0} lightmap textures (.tga) left out", LeftOut.Values.Sum() ), nFailed > 0 ? ", " + nFailed + " failed" : "" );
			if( sArtRoot == null && TexelLines.Count > 0 ) {
				TexelLines.Sort( StringComparer.Ordinal );
				File.WriteAllLines( Path.Combine( sOut, "_texel0.txt" ), TexelLines );
			}
			if( sArtRoot != null ) {
				Console.WriteLine( "  top-left texels against the art: {0} taken from it, {1} already the same or kept, {2} with no art, {3} art unread or another size, {4} another image; {5} kept from the mst because the art's would block light", anTexel[0], anTexel[1], anTexel[2], anTexel[3], anTexel[4], nArtBlocks );
				TexelLines.Sort( StringComparer.Ordinal );
				TexelLines.Insert( 0, "# The top-left texel of each texture against the art's own TGA (pasm's lightmapper reads only that texel of a transparency mask)." );
				TexelLines.Insert( 1, "# taken: the art's texel written; unread: the art's file is another size or kind; other art: the art's image is not this one. Only textures with alpha are listed for the last two." );
				File.WriteAllLines( Path.Combine( sOut, "_texel0.txt" ), TexelLines );
			}
			foreach( string s in Formats.Keys.OrderByDescending( k => Formats[k] ) ) {
				Console.WriteLine( "  {0,-10} {1}", s, Formats[s] );
			}
			foreach( string s in AidKeys.Keys.OrderByDescending( k => AidKeys[k] ) ) {
				Console.WriteLine( "  .aid {0,-24} {1}", s, AidKeys[s] );
			}
			return nFailed > 0 ? 2 : 0;
		}

		// Does the art hold this bump map's height map?  Its TGA, the size of the compiled normal map, with an .aid beside
		// it that says texture_usage = bump...
		static bool _ArtBump( string sArt, XbTex Tex ) {
			if( sArt == null || !File.Exists( sArt ) ) {
				return false;
			}
			string sAid = Path.ChangeExtension( sArt, ".aid" );
			if( !File.Exists( sAid ) || !File.ReadAllText( sAid ).Replace( " ", "" ).Replace( "\t", "" ).ToLowerInvariant().Contains( "texture_usage=bump" ) ) {
				return false;
			}
			byte[] a = new byte[18];
			using( FileStream f = File.OpenRead( sArt ) ) {
				if( f.Read( a, 0, 18 ) != 18 ) {
					return false;
				}
			}
			return Bin.U16( a, 12 ) == Tex.Width && Bin.U16( a, 14 ) == Tex.Height;
		}

		// The top-left texel a texture goes out with, by the two rules for what pasm's lightmapper reads there (Lines: the
		// _texel0.txt lines, or null to only work the texel out)...
		static uint _MaskRules( string sName, bool bBump, bool bMask, bool bHasAlpha, uint nTexel, int nSetAlpha, List<string> Lines, bool bGameCube, ref int nCleared ) {
			// A mask's fully clear top-left texel goes out with no colour.  pasm's ray keeps 1 - alpha and then multiplies
			// by the texel's colour whenever it has any (Radiosity.cpp ~3288), so a clear but coloured corner darkens the
			// light: City 1 and 2's smoke (1/0/1) went black, Station 2's rail glow cards (165/162/165) cast shadows,
			// where retail's lightmaps show the light passing.  (The master's DXT3 keeps a clear texel's colour; the art's
			// is mostly the same.)  _texel0.txt lists them as "cleared"...
			// (11/20: a nearly clear corner, DXT3's lowest alpha step 17 or less, the same: Ruins 1's lamp posts and the
			// wall06 rubble shaded the sun at 0.93 x their brown corner where retail let 0.8 through; 7 masks, 13 worlds
			// tested; the alpha is kept)...
			if( bMask && bHasAlpha && (nTexel >> 24) <= MASK_CLEAR_ALPHA && (nTexel & 0xffffff) != 0 ) {
				uint nA = nTexel >> 24;
				if( Lines != null ) Lines.Add( string.Format( "cleared   {0,-16} A R G B {1} -> ({2}, 0, 0, 0): a {3} mask corner, so light passes", sName, _Argb( nTexel ), nA, nA == 0 ? "clear" : "nearly clear" ) );
				nTexel = nA << 24;
				nCleared++;
			}
			// (lmtexel.csv: a mask whose top-left texel retail's bake read in another colour, the alpha kept, or in another alpha
			// (nSetAlpha, checked by MaskTexel.cs; -1: none).  Read off the Xbox's lightmaps: not for a GameCube master, which has no
			// recovery data)...
			MaskTexelRow Row;
			if( !bBump && bHasAlpha && !bGameCube && DataFiles.LmTexel().TryGetValue( sName, out Row ) && (Row.HasColor || nSetAlpha >= 0) ) {
				uint nNew = (nSetAlpha >= 0 ? (uint)nSetAlpha << 24 : nTexel & 0xff000000) | (Row.HasColor ? Row.Color : nTexel & 0xffffff);
				if( Lines != null ) Lines.Add( string.Format( "set       {0,-16} A R G B {1} -> {2}: lmtexel.csv", sName, _Argb( nTexel ), _Argb( nNew ) ) );
				nTexel = nNew;
			}
			return nTexel;
		}

		// How much light a texel lets through a mask, as text: "0.25/0.25/0.25"...
		static string _PassText( uint c ) {
			return string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0:0.##}/{1:0.##}/{2:0.##}", _TexelPass( c, 16 ), _TexelPass( c, 8 ), _TexelPass( c, 0 ) );
		}

		// Does pasm's lightmapper look for a mask texture in this folder of the local folder?  CLightMapTex::LoadFile()
		// (pasm's LightMapping\LightMapTex.cpp) tries TGA\, then these by name, and a mask it does not find blocks light
		// like a solid surface: TGA\root and TGA\Levels\MULTIPLAYER are not searched, which the layout uses...
		static readonly string[] _LM_FOLDERS = { "TGA", "TGA\\Effects", "TGA\\Layouts", "TGA\\Levels", "TGA\\Props", "TGA\\Props\\MIL", "TGA\\Robots", "TGA\\texture anims", "TGA\\Weapons" };
		static readonly string[] _LM_LEVELS = { "Access The Ruins", "Breakout", "Career Decision", "Clean Up", "Coliseum 1", "Coliseum 2", "Coliseum 3", "Coliseum 4",
			"Colonel Alloy", "Destroy Mil Base", "Destroy The Comm Array", "Escape Mil City", "Factory Demo", "Final Battle", "General Corrosive", "Hold Your Ground",
			"Mil City Hub", "Morbot Gateway", "Morbot Region", "Night Sneak", "Race To The Rocket", "RAT Race", "Reactor", "Research Facility", "Ruins", "Seal the Mines",
			"Secret Rendezvous", "Sniper", "Space Dock", "Space Station", "Spy Vs. Spy", "Swarmer Boss", "Warpath", "Wasteland Chase", "Wasteland Journey", "Window Washer",
			"Zombiebot Boss" };
		public static bool LmSearches( string sDir ) {
			sDir = sDir.Replace( '/', '\\' ).Trim( '\\' );
			return _LM_FOLDERS.Any( f => f.Equals( sDir, StringComparison.OrdinalIgnoreCase ) ) || _LM_LEVELS.Any( l => ("TGA\\Levels\\" + l).Equals( sDir, StringComparison.OrdinalIgnoreCase ) );
		}

		// The highest corner alpha textures' clear-texel rule writes with no colour (DXT3's lowest step above 0 is 17)...
		const uint MASK_CLEAR_ALPHA = 17;

		// Every texture a compiled material of the master uses as its transparency mask (Z mask), worlds and meshes alike...
		static HashSet<string> _MaskTextures( Mst Master ) {
			HashSet<string> Set = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			Action<XbMesh> Add = m => {
				foreach( XbMaterial x in m.Materials ) {
					if( x.ZMask != null && !string.IsNullOrEmpty( x.ZMask.Name ) ) Set.Add( x.ZMask.Name );
				}
			};
			foreach( MstEntry e in Master.Entries ) {
				try {
					if( e.Ext == "wld" ) {
						foreach( XbMesh m in XbWorld.Read( Master, e ).Meshes ) Add( m );
					} else if( e.Ext == "ape" ) {
						Add( XbMesh.Read( Master, e ) );
					}
				} catch( Exception ) {
					// (an entry that doesn't parse names no masks)
				}
			}
			return Set;
		}

		// Does texel a block light that texel b lets through, in any colour (under half of b's, and 0.1 less)?  A ray
		// through a transparency mask keeps 1 - alpha (none at 255) and, when the texel has any colour, that times the
		// colour (Radiosity.cpp RayTrace, near line 3288; LightMapTex.cpp GetColor reads only the top-left texel).  DXT
		// rounding (a few levels) is not blocking...
		static bool _TexelBlocksMore( uint a, uint b ) {
			for( int s = 0; s < 24; s += 8 ) {
				double fA = _TexelPass( a, s ), fB = _TexelPass( b, s );
				if( fA < 0.5 * fB && fB - fA > 0.1 ) {
					return true;
				}
			}
			return false;
		}

		static double _TexelPass( uint c, int nShift ) {
			uint nAlpha = c >> 24;
			if( nAlpha == 255 ) {
				return 0;
			}
			double fPass = 1 - nAlpha / 255.0;
			if( (c & 0xffffff) != 0 ) {
				fPass *= ((c >> nShift) & 0xff) / 255.0;
			}
			return fPass;
		}

		static string _Argb( uint c ) { return string.Format( "({0}, {1}, {2}, {3})", c >> 24, (c >> 16) & 0xff, (c >> 8) & 0xff, c & 0xff ); }

		// The art's own top-left texel for a texture decoded from the master, when the art's TGA is the same image: pasm's
		// lightmapper reads only that texel of a transparency mask (LightMapTex.cpp GetColor), and a DXT decode does not
		// keep it (a clear DXT1 texel loses its colour; DXT3 turns an exact black into (2, 1, 2) or the reverse).  The
		// same image = same size, colours within 16 levels on average where ours shows, alpha within 16 (DXT noise is
		// 4-9).  0 = taken, 1 = already the same, 2 = no art, 3 = art unread or another size, 4 = another image...
		static int _ArtTexel( XbTex Tex, string sArt ) {
			if( sArt == null || !File.Exists( sArt ) || Tex.ARGB.Length == 0 ) {
				return 2;
			}
			int nW, nH;
			uint[] an;
			try {
				an = Tga.Read( sArt, out nW, out nH );
			} catch( Exception ) {
				return 3;
			}
			if( nW != Tex.Width || nH != Tex.Height || an.Length != Tex.ARGB.Length ) {
				return 3;
			}
			double fColour = 0, fAlpha = 0;
			long nColour = 0;
			for( int i = 0; i < an.Length; i++ ) {
				uint a = an[i], b = Tex.ARGB[i];
				fAlpha += Math.Abs( (int)(a >> 24) - (int)(b >> 24) );
				if( (b >> 24) == 0 ) {
					continue;
				}
				for( int s = 0; s < 24; s += 8 ) {
					fColour += Math.Abs( (int)((a >> s) & 0xff) - (int)((b >> s) & 0xff) );
				}
				nColour += 3;
			}
			if( fAlpha / an.Length > 16 || (nColour > 0 && fColour / nColour > 16) ) {
				return 4;
			}
			// (a texture without alpha stays without: its TGA is written 24-bit and pasm's format choice hangs on that)
			uint nTexel = Tex.HasAlpha ? an[0] : (an[0] & 0xffffff) | 0xff000000;
			// (and a cutout stays a cutout: with alpha of only 0 and 255 pasm picks DXT1 and thresholds the mips' alpha
			// itself; one in-between texel would end that, so there only the colour is taken.  tegc_grat01)
			uint nAlpha = nTexel >> 24;
			if( Tex.HasAlpha && nAlpha != 0 && nAlpha != 255 && Tex.ARGB.All( c => (c >> 24) == 0 || (c >> 24) == 255 ) ) {
				nTexel = (nTexel & 0xffffff) | (Tex.ARGB[0] & 0xff000000);
			}
			if( nTexel == Tex.ARGB[0] ) {
				return 1;
			}
			Tex.ARGB[0] = nTexel;
			return 0;
		}

	}
}
