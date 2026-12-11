//////////////////////////////////////////////////////////////////////////////////////
// DataFiles.cs - the Recovered Data folder beside unpasm.exe and its small tables.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/01/26 unpasm      Created for the shipping build from the development unpasm's Program.cs (_LmPass, _LmTexel, _StandIns).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class DataFiles {
		public const string FOLDER = "Recovered Data";

		// The folder: "Recovered Data" beside unpasm.exe, or --data <folder>...
		static string _sRoot;
		public static string Root {
			get { return _sRoot ?? (_sRoot = Path.Combine( AppDomain.CurrentDomain.BaseDirectory, FOLDER )); }
			set { _sRoot = value; }
		}
		// Worlds\<world>.txt: each world's recovery data (Recovery.cs)...
		public static string Worlds { get { return Path.Combine( Root, "Worlds" ); } }
		// Tables\pasmlayout.csv: the folder of pasm's local folder each file goes to (OutLayout.cs)...
		public static string Layout { get { return Path.Combine( Root, "Tables", "pasmlayout.csv" ); } }
		// Script Includes\*.inc: the Small include library the scripts are decompiled against and compile with (Assets.cs)...
		public static string ScriptIncludes { get { return Path.Combine( Root, "Script Includes" ); } }
		static string _Table( string sName ) { return Path.Combine( Root, "Tables", sName ); }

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
			string sFile = _Table( "lmpass.csv" );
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

		// Tables\lmtexel.csv: "<texture>,<r>,<g>,<b>" rows, 0-255. The textures step writes that
		// colour into the mask's top-left texel, its alpha kept: the one texel pasm's lightmapper reads, whose colour a ray
		// through the mask is multiplied by (with 1 - alpha and the material's tint). For masks where retail's lightmaps show
		// another colour than the master's texel gives (11/20: Station 1's pit glass tess_glas03, 128/128/128 at alpha 236
		// lets 3.7% through, retail's pools under it fit 7.5%, white)...
		public static Dictionary<string, uint> LmTexel() {
			Dictionary<string, uint> D = new Dictionary<string, uint>( StringComparer.OrdinalIgnoreCase );
			string sFile = _Table( "lmtexel.csv" );
			if( !File.Exists( sFile ) ) {
				return D;
			}
			foreach( string sLine in File.ReadAllLines( sFile ) ) {
				string[] a = sLine.Split( ',' ).Select( s => s.Trim() ).ToArray();
				uint r, g, b;
				if( a.Length == 4 && !a[0].StartsWith( "#" ) && uint.TryParse( a[1], out r ) && uint.TryParse( a[2], out g ) && uint.TryParse( a[3], out b ) && r < 256 && g < 256 && b < 256 ) {
					D[a[0]] = (r << 16) | (g << 8) | b;
				}
			}
			return D;
		}

		// Tables\standins.csv: "<placed mesh>,<mesh the game draws>" lines for placed meshes the master lacks and whose swap
		// is in the game's code, not their game data (vehiclerat.cpp draws every RAT outside the Rat Race and Wasteland Chase
		// as GRMRRata_00)...
		public static Dictionary<string, StandInRecipe> StandIns() {
			Dictionary<string, StandInRecipe> Map = new Dictionary<string, StandInRecipe>( StringComparer.OrdinalIgnoreCase );
			string sFile = _Table( "standins.csv" );
			if( !File.Exists( sFile ) ) {
				return Map;
			}
			foreach( string sLine in File.ReadAllLines( sFile ) ) {
				string[] a = sLine.Split( ',' );
				if( a.Length == 2 && a[0].Trim() != "" && a[1].Trim() != "" ) {
					Map[a[0].Trim()] = StandInRecipe.Parse( a[0].Trim(), a[1] );
				}
			}
			return Map;
		}
	}
}
