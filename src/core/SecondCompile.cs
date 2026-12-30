//////////////////////////////////////////////////////////////////////////////////////
// SecondCompile.cs - the worlds pasm has to compile twice to give the master's basis vectors: _second_compile.txt.
//
// A bump-mapped vertex buffer has a tangent and a binormal a vertex (FDX8BasisVectors_t).  A world's first compile
// works out a pair for every vertex of the world (KongToVisFile.cpp BuildNBTs, line 265, called at 979).  pasm keeps
// them in VIS\<world>.vis for the materials with a bump map only (KongDef.cpp 406-411), and a later compile of the same
// .wld loads the world from that file (CompileDlg.cpp 2736, CheckForVisFile): the vertices are zeroed
// (KongDef.cpp 114) and get back only what the file holds (583-590), and MLMesh_PC.cpp 762 writes the rest as zeros.
// So a vertex whose pair is all zero in the master was compiled from a .vis: no first compile makes one, and nothing in
// a .wld or .aid asks for it.  The worlds with one are listed, with what the user does in pasm.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/30/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class SecondCompile {
		public const string FILE = "_second_compile.txt";		// (pasm's scan skips *.txt)

		// Was this world last compiled from its .vis?...
		public static bool Needs( XbWorld w ) {
			return w.Meshes.Any( m => m.VBs.Any( v => v.BasisZeros > 0 ) );
		}

		// A PowerShell line, for the output folder, that gives files (named from that folder) a new time...
		public static string NewTimeLine( IEnumerable<string> Files ) {
			return string.Join( ",", Files.Select( s => "'" + s + "'" ) ) + " | ForEach-Object { (Get-Item $_).LastWriteTime = Get-Date }";
		}

		// A world's .wld, from the output folder, where the layout puts it...
		public static string WldPath( string sWorld ) {
			return Path.Combine( OutLayout.Folder( sWorld + ".wld", Path.Combine( "Worlds", sWorld ) ), sWorld + ".wld" );
		}

		// The list, in the output folder; none where no world needs it...
		public static void Write( string sOut, List<string> Worlds ) {
			if( Worlds.Count == 0 ) {
				return;
			}
			List<string> Names = Worlds.OrderBy( s => s, StringComparer.Ordinal ).ToList();
			List<string> Lines = new List<string> {
				"These " + Names.Count + " worlds need a second compile in pasm to come out as in the master:", string.Join( " ", Names ),
				"",
				"The master's bump mapping data (the basis vectors, two directions a vertex) is zero on some vertices of these worlds. pasm writes",
				"those zeros only when it compiles a world again from its own VIS\\<world>.vis; a world's first compile sets every one. Nothing else",
				"differs: the lighting is the same after one compile.",
				"",
				"1. Compile everything as usual (Local Rescan & Compile) and let it finish.",
				"2. Leave VIS\\ and LightMaps\\ as they are.",
				"3. Give only the .wld files below a new time. In PowerShell, in this folder (in Explorer, type powershell in the address bar and",
				"   press Enter), paste this line:",
				"",
				NewTimeLine( Names.Select( WldPath ) ),
				"",
				"4. Local Rescan & Compile again. No world is baked again, so this takes minutes, not hours.",
				"",
				"Do this for these worlds only: a second compile of any other world with bump maps puts zeros where the master has none."
			};
			File.WriteAllLines( Path.Combine( sOut, FILE ), Lines );
			Console.WriteLine( "unpasm: {0} worlds need a second compile in pasm for the master's basis vectors: {1} ({2} says how)", Names.Count, string.Join( " ", Names ), FILE );
		}
	}
}
