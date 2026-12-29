//////////////////////////////////////////////////////////////////////////////////////
// DataFiles.cs - where the recovered data is, and its small tables.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// unpasm: the folder "Recovered Data" beside unpasm.exe (or --data <folder>): Worlds\<world>.txt, Tables\*.csv,
// Animations\*.txt, Script Includes\*.inc.  lmtools (LMTOOLS): as the development tool has them, beside lmtools.exe: Recovered\<world>.txt
// (UNPASM_STORE), pasmlayout.csv, lmpass.csv (UNPASM_LMPASS), lmtexel.csv (UNPASM_LMTEXEL), standins.csv (UNPASM_STANDINS),
// small_include\*.inc (UNPASM_SMALL_INCLUDE).
//////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/01/26 Claude      Created for the shipping build from the development unpasm's Program.cs (_LmPass, _LmTexel, _StandIns).
// 12/11/26 Claude      One copy for unpasm and lmtools: lmtools' paths (LMTOOLS) as the development tool's; Blender's layout.
// 12/17/26 Claude      Animations: the folder of the animations' saved search results.
// 12/22/26 Claude      Meshes: the folder of the object meshes' solved orders (lmtools: meshes --orders <folder>).
// 12/25/26 Claude      lmtexel.csv: an optional alpha column (MaskTexelRow, MaskTexel.cs).
// 12/29/26 Claude      standinrecipes.csv: the stand-ins built by a recipe (StandInData.cs), apart from standins.csv.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	// One texture of lmtexel.csv: the colour and the alpha its top-left texel goes out with, each where given...
	class MaskTexelRow { public bool HasColor; public uint Color; public int Alpha = -1; }

	static class DataFiles {
		public const string FOLDER = "Recovered Data";

		// The folder: "Recovered Data" beside unpasm.exe, or --data <folder>...
		static string _sRoot;
		public static string Root {
			get { return _sRoot ?? (_sRoot = Path.Combine( AppDomain.CurrentDomain.BaseDirectory, FOLDER )); }
			set { _sRoot = value; }
		}
#if LMTOOLS
		// Recovered\<world>.txt beside lmtools.exe: each world's recovery data (Recovery.cs; UNPASM_STORE: another folder, for
		// trying answers out)...
		public static string Worlds { get { return Environment.GetEnvironmentVariable( "UNPASM_STORE" ) ?? Path.Combine( AppDomain.CurrentDomain.BaseDirectory, "Recovered" ); } }
		// The Small include library the scripts are decompiled against and compile with: small_include beside lmtools.exe (the
		// Metal Arms Script Editor's, the game's own being lost), or UNPASM_SMALL_INCLUDE...
		public static string ScriptIncludes {
			get {
				string s = Environment.GetEnvironmentVariable( "UNPASM_SMALL_INCLUDE" );
				return !string.IsNullOrEmpty( s ) ? s : Path.Combine( AppDomain.CurrentDomain.BaseDirectory, "small_include" );
			}
		}
		// Animations\*.txt beside lmtools.exe: the animations' saved search results (AnimHints.cs; UNPASM_ANIMS: another folder)...
		public static string Animations { get { return Environment.GetEnvironmentVariable( "UNPASM_ANIMS" ) ?? Path.Combine( AppDomain.CurrentDomain.BaseDirectory, "Animations" ); } }
		// A table beside lmtools.exe, or the file its variable names...
		static string _Table( string sName, string sVariable ) {
			return Environment.GetEnvironmentVariable( sVariable ) ?? Path.Combine( AppDomain.CurrentDomain.BaseDirectory, sName );
		}
#else
		// Worlds\<world>.txt: each world's recovery data (Recovery.cs)...
		public static string Worlds { get { return Path.Combine( Root, "Worlds" ); } }
		// Script Includes\*.inc: the Small include library the scripts are decompiled against and compile with (Assets.cs)...
		public static string ScriptIncludes { get { return Path.Combine( Root, "Script Includes" ); } }
		// Animations\*.txt: the animations' saved search results (AnimHints.cs); the step works without them, slower...
		public static string Animations { get { return Path.Combine( Root, "Animations" ); } }
		// Meshes\<mesh>.txt: the object meshes' solved orders (MeshOrders.cs); the step works without them, in hours...
		public static string Meshes { get { return Path.Combine( Root, "Meshes" ); } }
		static string _Table( string sName, string sVariable ) { return Path.Combine( Root, "Tables", sName ); }
#endif
		// Tables\pasmlayout.csv: the folder of pasm's local folder each file goes to (OutLayout.cs)...
		public static string Layout { get { return Path.Combine( Root, "Tables", "pasmlayout.csv" ); } }
		// Tables\blenderlayout.csv: the texture tree of a Blender project (--layout blender; not needed otherwise)...
		public static string BlenderLayout { get { return Path.Combine( Root, "Tables", "blenderlayout.csv" ); } }

		// The first part of the folder that is not there, or null when all are...
		public static string Missing() {
			if( !Directory.Exists( Root ) ) return Root;
			if( !Directory.Exists( Worlds ) || !Directory.EnumerateFiles( Worlds, "*.txt" ).Any() ) return Worlds + @"\<world>.txt";
			if( !File.Exists( Layout ) ) return Layout;
			if( !Directory.Exists( ScriptIncludes ) || !Directory.EnumerateFiles( ScriptIncludes, "*.inc" ).Any() ) return ScriptIncludes + @"\*.inc";
			return null;
		}

		// Tables\lmpass.csv: "<mesh>,<texture>,<copy>" rows. Retail's bake let light through
		// that mesh where its mask texture's top-left texel blocks it (found from retail's lightmaps and the placements'
		// baked colours), while the world's own surfaces with that texture block. pasm's lightmapper finds a mask by name in
		// fixed folders only (LightMapTex.cpp LoadFile), so the meshes step points the mesh at <copy> and the textures step writes <copy>
		// (the same image) where the layout puts it (pasmlayout.csv: TGA\root, not searched): the game draws the same, the
		// bake lets light through that mesh only. <copy> must be under 12 characters (pasm refuses longer texture names)...
		public static List<string[]> LmPass() {
			List<string[]> L = new List<string[]>();
			string sFile = _Table( "lmpass.csv", "UNPASM_LMPASS" );
			if( !File.Exists( sFile ) ) {
				return L;
			}
			foreach( string sLine in File.ReadAllLines( sFile ) ) {
				string[] a = sLine.Split( ',' ).Select( s => s.Trim() ).ToArray();
				if( a.Length == 3 && a.All( s => s != "" ) && !a[0].StartsWith( "#" ) ) {
					if( a[2].Length > 11 ) {
						Console.Error.WriteLine( "unpasm: lmpass.csv: {0} is longer than 11 characters (pasm refuses it); row left out", a[2] );
						continue;
					}
					L.Add( a );
				}
			}
			return L;
		}

		// Tables\lmtexel.csv: "<texture>,<r>,<g>,<b>" or "<texture>,<r>,<g>,<b>,<alpha>" rows, 0-255; "<texture>,,,,<alpha>" for
		// the alpha alone. The textures step writes them into the mask's top-left texel: the one texel pasm's lightmapper reads,
		// whose colour a ray through the mask is multiplied by (with 1 - alpha and the material's tint). For masks where retail's
		// lightmaps show another colour than the master's texel gives (11/20: Station 1's pit glass tess_glas03, 128/128/128 at
		// alpha 236 lets 3.7% through, retail's pools under it fit 7.5%, white), or another alpha within the master's DXT3 step
		// or on the same side of a DXT1 cutout's threshold (12/25: Hangar's tesh_wind02, Repair 1's tegc_grat01; MaskTexel.cs checks it).
		// (an unpasm before 12/25 takes rows of four columns only and passes over the others: a texture with both should have two
		// rows, its colour's and its alpha's, so that the older one still gets the colour)...
		public static Dictionary<string, MaskTexelRow> LmTexel() {
			Dictionary<string, MaskTexelRow> D = new Dictionary<string, MaskTexelRow>( StringComparer.OrdinalIgnoreCase );
			string sFile = _Table( "lmtexel.csv", "UNPASM_LMTEXEL" );
			if( !File.Exists( sFile ) ) {
				return D;
			}
			foreach( string sLine in File.ReadAllLines( sFile ) ) {
				string[] a = sLine.Split( ',' ).Select( s => s.Trim() ).ToArray();
				if( (a.Length != 4 && a.Length != 5) || a[0].StartsWith( "#" ) ) {
					continue;
				}
				uint r = 0, g = 0, b = 0, nAlpha = 0;
				bool bColor = uint.TryParse( a[1], out r ) && uint.TryParse( a[2], out g ) && uint.TryParse( a[3], out b ) && r < 256 && g < 256 && b < 256;
				bool bAlpha = a.Length == 5 && uint.TryParse( a[4], out nAlpha ) && nAlpha < 256;
				if( a.Length == 5 && ((!bAlpha && a[4] != "") || (!bColor && (a[1] != "" || a[2] != "" || a[3] != ""))) ) {
					if( s_BadRows.Add( sLine ) ) {
						Console.Error.WriteLine( "unpasm: lmtexel.csv: row not read: {0}", sLine );
					}
					continue;
				}
				if( !bColor && !bAlpha ) {
					continue;
				}
				MaskTexelRow Row;
				if( !D.TryGetValue( a[0], out Row ) ) {
					D[a[0]] = Row = new MaskTexelRow();
				}
				if( bColor ) {
					Row.HasColor = true;
					Row.Color = (r << 16) | (g << 8) | b;
				}
				if( bAlpha ) {
					Row.Alpha = (int)nAlpha;
				}
			}
			return D;
		}
		static readonly HashSet<string> s_BadRows = new HashSet<string>();		// (said once each)

		// Tables\standins.csv: "<placed mesh>,<mesh the game draws>" lines for placed meshes the master lacks and whose swap
		// is in the game's code, not their game data (vehiclerat.cpp draws every RAT outside the Rat Race and Wasteland Chase
		// as GRMRRata_00)...
		public static Dictionary<string, StandInRecipe> StandIns() {
			Dictionary<string, StandInRecipe> Map = new Dictionary<string, StandInRecipe>( StringComparer.OrdinalIgnoreCase );
			// (standinrecipes.csv: the same, its rows in place of the other's for the same mesh.  The rows with -data go there: an
			// unpasm before 12/29 stops at one, and reads standins.csv alone)
			string[] asFiles = { _Table( "standins.csv", "UNPASM_STANDINS" ), _Table( "standinrecipes.csv", "UNPASM_STANDINRECIPES" ) };
			foreach( string sLine in asFiles.Where( File.Exists ).SelectMany( f => File.ReadAllLines( f ) ) ) {
				string[] a = sLine.Split( ',' );
				// (a third column holds the options an unpasm before 12/23 does not know: it takes a row of two columns only, and
				// would stop at "-cut" in the second, so "gosr_door2,gosr_door1,-cut" is a row it passes over; the released
				// unpasm.exe reads this table from the data repository's newest commit)
				if( a.Length >= 2 && !a[0].TrimStart().StartsWith( "#" ) && a[0].Trim() != "" && a[1].Trim() != "" ) {
					Map[a[0].Trim()] = StandInRecipe.Parse( a[0].Trim(), string.Join( " ", a.Skip( 1 ) ) );
				}
			}
			return Map;
		}
	}
}
