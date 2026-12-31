//////////////////////////////////////////////////////////////////////////////////////
// Recovery.cs - a world's recovery data file (unpasm: Recovered Data\Worlds\<world>.txt; lmtools: Recovered\<world>.txt)
// read and put back.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// What a compiled world keeps of its bake: the lightmaps, the engine lights that were also
// bake lights, the static placements. What it loses: every *onlylm light, the ambient light,
// the .aid's sky and budget, which materials and objects did not block, the art's vertex
// colours, the source's triangle order. A world's data file holds those (its format is in
// Recovered Data\README.txt); here it is read and the world decompiled with it.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/01/26 Claude      Created for the shipping build from the development unpasm's LightFit.cs and LightRefine.cs.
// 12/10/26 Claude      From the development unpasm (12/09): "#! fold", "#! nofold", "#! orderwind", "#! u1tag", "#! backs", "#! uncut...".
// 12/11/26 Claude      One copy for unpasm and lmtools: lmtools' LmApply, LightRefine and LmRecovery (lmtools\LightFit.cs, the
//                      fitter's half) use these; UNPASM_VRTESTS / UNPASM_TURNFOLD and the sky detail switch in lmtools only.
// 12/29/26 Claude      "#! lmlights first" (the cloud's fitter).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {

	// A lights file's lines as APE lights, and back...
	static class LightsFile {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		// A lights file (a world's data file is one) as APE lights: the header's floor and sky (null when none), then a light a
		// line, "name type x y z dx dy dz r cr cg cb i" and a spot's full cone angles (inner, outer; radians)...
		public static List<ApeLight> ParseLights( string sFile, out int[] Floor, out double[] SkyH, out double[] SkyZ ) {
			List<ApeLight> L = new List<ApeLight>();
			Floor = new[] { 0, 0, 0 }; SkyH = null; SkyZ = null;
			foreach( string sLine in System.IO.File.ReadAllLines( sFile ) ) {
				string[] a = sLine.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
				// (a blank line holds nothing: a[0] below threw on one, we08multi08.txt 12/20, and the whole world failed)...
				if( a.Length == 0 ) continue;
				if( sLine.StartsWith( "#" ) ) {
					// (the header only: "# <world>: floor r/g/b; sky h ... z ..."; other # lines are notes, and so is a header cut short)
					if( a.Length < 4 || !a[1].EndsWith( ":" ) || a[2] != "floor" ) continue;
					int i = Array.IndexOf( a, "floor" );
					if( i > 0 ) Floor = a[i + 1].TrimEnd( ';' ).Split( '/' ).Select( int.Parse ).ToArray();
					i = Array.IndexOf( a, "h" );
					if( i > 0 && i + 3 < a.Length ) {
						SkyH = a[i + 1].Split( '/' ).Select( x => double.Parse( x, IC ) ).ToArray();
						SkyZ = a[i + 3].Split( '/' ).Select( x => double.Parse( x, IC ) ).ToArray();
						if( SkyH.Concat( SkyZ ).Max() <= 0.004 ) SkyH = SkyZ = null;
					}
					continue;
				}
				// (after the numbers a line may carry "key=value"s, a source's own light as it was: flags, id, motif;
				// "\s" in a name is a space)
				string[] asKeyed = a.Skip( 1 ).Where( x => x.Contains( "=" ) ).ToArray();
				a = new[] { a[0] }.Concat( a.Skip( 1 ).Where( x => !x.Contains( "=" ) ) ).ToArray();
				if( a.Length < 13 ) continue;
				ApeLight l = New( a[0] == "\\e" ? "" : (a[0].StartsWith( "\\h" ) ? "#" + a[0].Substring( 2 ) : a[0]).Replace( "\\s", " " ), uint.Parse( a[1] ) );
				foreach( string sKeyed in asKeyed ) {
					string sKey = sKeyed.Substring( 0, sKeyed.IndexOf( '=' ) ), sVal = sKeyed.Substring( sKeyed.IndexOf( '=' ) + 1 );
					if( sKey == "flags" ) l.Flags = Convert.ToUInt32( sVal, 16 );
					else if( sKey == "id" ) l.LightID = ushort.Parse( sVal );
					else if( sKey == "motif" ) l.MotifID = uint.Parse( sVal );
				}
				l.Sphere.Pos = new Vec3( float.Parse( a[2], IC ), float.Parse( a[3], IC ), float.Parse( a[4], IC ) );
				l.Dir = new Vec3( float.Parse( a[5], IC ), float.Parse( a[6], IC ), float.Parse( a[7], IC ) );
				l.Sphere.Radius = float.Parse( a[8], IC );
				l.Color = new Vec3( float.Parse( a[9], IC ), float.Parse( a[10], IC ), float.Parse( a[11], IC ) );
				l.Intensity = float.Parse( a[12], IC );
				if( l.Type == 0 && a.Length >= 15 ) { l.SpotInner = float.Parse( a[13], IC ); l.SpotOuter = float.Parse( a[14], IC ); }
				l.Orientation.Pos = l.Sphere.Pos;
				if( l.Type == 0 || l.Type == 2 ) Orient( l );
				L.Add( l );
			}
			return L;
		}

		// A spot's or sun's orientation from its direction: Front = the direction (the decompiler reads a compiled
		// light's direction from it), Up as near world up as it goes, Right = Up x Front (identity's handedness)...
		public static void Orient( ApeLight l ) {
			double fx = l.Dir.X, fy = l.Dir.Y, fz = l.Dir.Z, n = Math.Sqrt( fx * fx + fy * fy + fz * fz );
			if( n < 1e-9 ) return;
			fx /= n; fy /= n; fz /= n;
			double wx = 0, wy = 1, wz = 0;
			if( Math.Abs( fy ) > 0.99 ) { wy = 0; wz = 1; }
			double d = wx * fx + wy * fy + wz * fz;
			double ux = wx - d * fx, uy = wy - d * fy, uz = wz - d * fz, nu = Math.Sqrt( ux * ux + uy * uy + uz * uz );
			ux /= nu; uy /= nu; uz /= nu;
			l.Orientation.Front = new Vec3( (float)fx, (float)fy, (float)fz );
			l.Orientation.Up = new Vec3( (float)ux, (float)uy, (float)uz );
			l.Orientation.Right = new Vec3( (float)(uy * fz - uz * fy), (float)(uz * fx - ux * fz), (float)(ux * fy - uy * fx) );
		}

		public static ApeLight New( string sName, uint nType ) {
			ApeLight l = new ApeLight();
			l.Name = sName; l.Type = nType; l.Flags = 0x30;
			l.Orientation.Right = new Vec3( 1, 0, 0 ); l.Orientation.Up = new Vec3( 0, 1, 0 ); l.Orientation.Front = new Vec3( 0, 0, 1 );
			l.CoronaTex = ""; l.PerPixelTex = ""; l.ParentBone = ""; l.LightID = 0xffff; l.CoronaScale = 1;
			return l;
		}

		// A light's line: "name type x y z dx dy dz r cr cg cb i", and a spot's full cone angles (inner, outer)...
		public static string Line( ApeLight l ) {
			string s = string.Format( IC, "{0} {1} {2:0.###} {3:0.###} {4:0.###} {5:0.#####} {6:0.#####} {7:0.#####} {8:0.###} {9:0.####} {10:0.####} {11:0.####} {12:0.#####}", l.Name, l.Type, l.Sphere.Pos.X, l.Sphere.Pos.Y, l.Sphere.Pos.Z, l.Dir.X, l.Dir.Y, l.Dir.Z, l.Sphere.Radius, l.Color.X, l.Color.Y, l.Color.Z, l.Intensity );
			if( l.Type == 0 ) s += string.Format( IC, " {0:0.#####} {1:0.#####}", l.SpotInner, l.SpotOuter );
			return s;
		}

		public static void Write( string sFile, string sWorld, int[] Floor, double[] SkyH, double[] SkyZ, List<ApeLight> Ape ) {
			using( StreamWriter W = new StreamWriter( sFile ) ) {
				W.WriteLine( string.Format( IC, "# {0}: floor {1}/{2}/{3}; sky h {4:0.###}/{5:0.###}/{6:0.###} z {7:0.###}/{8:0.###}/{9:0.###}", sWorld, Floor[0], Floor[1], Floor[2], SkyH[0], SkyH[1], SkyH[2], SkyZ[0], SkyZ[1], SkyZ[2] ) );
				foreach( ApeLight l in Ape ) W.WriteLine( Line( l ) );
			}
		}

	}

	// What a compiled world's bake lost, read back from its lightmaps (worlds --recover): the lightmap-only lights,
	// the ambient floor, the sky, and which occluders didn't block (lmtools: the fitter's half, Run and Store, in LightFit.cs)...
	partial class LmRecovery {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;
		public List<ApeLight> Lights = new List<ApeLight>();
		public int[] Floor = new int[3];
		public double[] SkyH, SkyZ;
		public Dictionary<XbMaterial, uint> MtlFlags = new Dictionary<XbMaterial, uint>();
		public HashSet<int> NoLMUse = new HashSet<int>();		// shape indices
		// Shape indices lit by the bake but casting no shadow ("#! noblock objNNN"): the 2003 pasm takes bRayTest for a placed
		// object from its object flags (!(flags & 0x10000), pasm.exe 0x00446C41), never from its materials' *nolmblock...
		public HashSet<int> NoBlock = new HashSet<int>();
		public List<string> Report = new List<string>();
		// From a stored answer made by lmdata: area lights (r, g, b, intensity), the .aid's lines ("key=value") and
		// triangle edits (apetris' arguments after the two files)...
		public Dictionary<XbMaterial, float[]> MtlLight = new Dictionary<XbMaterial, float[]>();
		public List<string> AidLines = new List<string>(), TriEdits = new List<string>();
		// (lights the compiled world keeps that the answer changes: "type x y z flags")
		public List<string> LightFixes = new List<string>();
		// (unlit world materials that are / are not vertex radiosity lit, and the art's colours for such vertices:
		// "<segment> <first vertex> <rrggbb>[*count] ...")
		public Dictionary<XbMaterial, bool> VertRad = new Dictionary<XbMaterial, bool>();
		public List<string> ColorLines = new List<string>();
		public List<string> GeoLines = new List<string>();		// (#! gc... lines: a GameCube world's recovered source triangles, GcGeo.cs)

		// The world's .wld as written, with this data file's geometry lines put back (GcGeo.cs); as it was, and the user told why,
		// when they do not fit it...
		public byte[] Finish( byte[] aWld, string sWorld ) {
			if( GeoLines.Count == 0 ) return aWld;
			string sWhy;
			byte[] r = GcGeo.Apply( aWld, GeoLines, out sWhy );
			if( r == null ) {
				Console.Error.WriteLine( "unpasm: {0}: the data file's geometry lines were not used ({1}): the world is written as decompiled", sWorld, sWhy );
				return aWld;
			}
			Console.WriteLine( "{0,-14} geometry: the source triangles of the data file put back", sWorld );
			return r;
		}

		// The bytes a world's data file is keyed to: an Xbox mst's entry, a GameCube mst's as the disc holds it...
		public static byte[] KeyBytes( Mst Master, MstEntry Entry ) { return Master.IsGameCube ? Master.ReadRaw( Entry ) : Master.Read( Entry ); }
		// (the source's triangle order, as the compiled world's triangles: "<volume>.<material>.<cluster>.<triangle>[+<count>]")
		public List<string> Order = new List<string>();
		// (lmdata's kind place of each compiled material, "#! mtlorder <volume>.<material>=<place>"...)
		public Dictionary<string, int> MtlOrder = new Dictionary<string, int>();
		// ("#! snapcells [<in> <out> <limit>]": LmData.SnapCells as the last step of worlds --recover (null: no such line), and
		// "#! vrtests": the decompiler's two tests on vertex radiosity materials, Decompile.VrTests...)
		// ("#! turnfold": two-sided world faces kept by their fronts where the compiled order shows them, Decompile.TurnFold...)
		public string SnapCells;
		// ("#! viscell <volume> <cell> points x,y,z ... edges a-b[-f0[-f1]] ... faces e,e,...:nx,ny,nz:cx,cy,cz ...": a vis volume whose cells the
		// compiled world does not settle (pasm cut them, or made a portal of a cut), as its source had them: all its cells, in order)...
		public Dictionary<int, List<CellGeom>> VisCells = new Dictionary<int, List<CellGeom>>();
		public bool VrTests, TurnFold;
		// ("#! fold volNN:MM", "#! nofold" [lm | volNN:MM]: Decompile.ForceFold / NoFoldAll / NoFoldLM / NoFold)...
		public HashSet<XbMaterial> Fold = new HashSet<XbMaterial>();
		public HashSet<XbMaterial> NoFold = new HashSet<XbMaterial>();
		public bool NoFoldAll;
		public bool NoFoldLM;
		// ("#! orderwind": ApplyOrder gives a face and its back (same corners, one material) the places whose compiled triangle winds
		// as each does; without it the first in the source takes the first place, whichever way it faces: Work5 12/03...)
		public bool OrderWind;
		// ("#! lmlights first": the lightmap-only lights stand before the game's own in the world file.  pasm adds a corner's lights
		// up in the file's order, and the last bit of the sum turns on it: one object colour of Research 2)
		public bool LMLightsFirst;
		// ("#! u1tag": unlit materials' layer-0 LIGHTMAP_SLOT tagged with their segment's lightmap name, LmData.TagUnlitSlot; opt-in per
		// world since 12/03: pasm bakes of the tag won on Repair 1 and Station 1, lost on City 2 and Research 2...)
		public bool U1Tag;
		// ("#! kinds" / "#! kinds direct": the materials merged world-wide in the one order the compiled volumes agree on, and with
		// direct the lists pasm does not strip put in their compiled order: KindOrder.Step; opt-in, the last edit made)...
		public bool Kinds, KindsDirect;
		public bool ListCorners;				// ("#! listcorners": KindOrder.Corners)
		public List<string> ListOrder;			// ("#! listorder": the source orders of single compiled lists: KindOrder.PutLists)
		// ("#! backs <segment> <material> <t>[.<r>],...": a two-sided material's backs written out as one-sided triangles of its own, after
		// its fronts, in the order given, each front t's (v1, v0, v2) turned r corners on; LmData.WriteBacks; opt-in, worker 4 12/08)...
		public List<string> Backs = new List<string>();
		// ("#! uncut" [oneseg]: the cut pieces put back together, LmUncut; opt-in, worker 1 prototype 12/08)...
		// ("#! walk": the source's triangles whole and in pasm's own first order, core\Walk.cs; in place of every line that edits or orders pieces)...
		public List<string> Walk = new List<string>();
		public void OnlyWalk() {
			TriEdits.Clear(); Order.Clear(); MtlOrder.Clear(); Backs.Clear(); SnapCells = null; ListOrder.Clear(); U1Tag = Kinds = KindsDirect = ListCorners = Uncut = false;
		}
		public bool Uncut, UncutOneSeg, UncutTopo, UncutV2, UncutV3, UncutSameVol;
		public List<string> UncutVeto = new List<string>();
		public List<string> UncutSet = new List<string>();
		public List<string> UncutUnits = new List<string>();
		public List<string> UncutKeep = new List<string>();
		public Dictionary<int, List<int>> UncutOrders = new Dictionary<int, List<int>>();

		// A world's data file: Recovered Data\Worlds\<world>.txt, a lights file (the lightmap-only lights, the floor and
		// sky) with "#! " lines: the retail world's SHA-256 (the file is used only for those bytes) and everything else
		// the bake read (README.txt in that folder has the format; "vol13:019 <texture>" = volume mesh 13's material 19;
		// "obj019 <mesh>" = the 19th static placement)...

		public static string Hash( byte[] a ) {
			using( var H = System.Security.Cryptography.SHA256.Create() ) return BitConverter.ToString( H.ComputeHash( a ) ).Replace( "-", "" );
		}

		static ApeLight _Ambient( int[] Floor ) {
			// (the floor as an ambient *onlylm light, half a 5/6/5 step up so it stores the same)
			int[] q = { 4, 2, 4 };
			ApeLight Amb = new ApeLight();
			Amb.Name = "lmambient"; Amb.Type = 3; Amb.Flags = 0x30; Amb.Intensity = 1; Amb.LightID = 0xffff;
			Amb.CoronaTex = Amb.PerPixelTex = Amb.ParentBone = ""; Amb.CoronaScale = 1;
			Amb.Orientation.Right = new Vec3( 1, 0, 0 ); Amb.Orientation.Up = new Vec3( 0, 1, 0 ); Amb.Orientation.Front = new Vec3( 0, 0, 1 );
			Amb.Color = new Vec3( Math.Min( 1f, (Floor[0] + (Floor[0] > 0 ? q[0] : 0)) * 2f / 255 ), Math.Min( 1f, (Floor[1] + (Floor[1] > 0 ? q[1] : 0)) * 2f / 255 ), Math.Min( 1f, (Floor[2] + (Floor[2] > 0 ? q[2] : 0)) * 2f / 255 ) );
			return Amb;
		}

		// The data file for this world, when there is one for its bytes; null otherwise...
		public static LmRecovery FromStore( XbWorld w, string sWorld, byte[] aWorld ) {
			// (retail's, then the E3 2003 build's: Worlds\E3\<world>.txt)
			foreach( string sFolder in new[] { DataFiles.Worlds, Path.Combine( DataFiles.Worlds, "E3" ) } ) {
				string sFile = Path.Combine( sFolder, sWorld.ToLowerInvariant() + ".txt" );
				if( !File.Exists( sFile ) ) continue;
				string sHash = File.ReadAllLines( sFile ).Where( s => s.StartsWith( "#! sha256 " ) ).Select( s => s.Substring( 10 ).Trim() ).FirstOrDefault();
				if( sHash != null && string.Equals( sHash, Hash( aWorld ), StringComparison.OrdinalIgnoreCase ) ) return FromFile( w, sFile );
			}
			return null;
		}

		// A data file read for this world...
		public static LmRecovery FromFile( XbWorld w, string sFile ) {
			string[] asLines = File.ReadAllLines( sFile );
			LmRecovery R = new LmRecovery();
			double[] SkyH, SkyZ;
			R.Lights = LightsFile.ParseLights( sFile, out R.Floor, out SkyH, out SkyZ );
			R.SkyH = SkyH; R.SkyZ = SkyZ;
			if( R.Floor.Max() > 0 ) R.Lights.Add( _Ambient( R.Floor ) );
			List<int> ShapeIdx = Enumerable.Range( 0, w.Shapes.Count ).Where( i => w.Shapes[i].Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( w.Shapes[i].MeshName ) && (w.Shapes[i].MeshInstFlags & 0x8) != 0 ).ToList();
			foreach( string s in asLines.Where( x => x.StartsWith( "#! clear " ) ) ) {
				string sName = s.Substring( 9 ).Trim();
				var mv = System.Text.RegularExpressions.Regex.Match( sName, @"^vol(\d+):(\d+)" );
				var mo = System.Text.RegularExpressions.Regex.Match( sName, @"^obj(\d+)" );
				if( mv.Success ) {
					int nVol = int.Parse( mv.Groups[1].Value ), nMtl = int.Parse( mv.Groups[2].Value );
					if( nVol < w.Meshes.Count && nMtl < w.Meshes[nVol].Materials.Count ) R.MtlFlags[w.Meshes[nVol].Materials[nMtl]] = Decompile.MAT_DO_NOT_BLOCK_LM;
				} else if( mo.Success ) {
					int nObj = int.Parse( mo.Groups[1].Value );
					if( nObj < ShapeIdx.Count ) R.NoLMUse.Add( ShapeIdx[nObj] );
				}
				R.Report.Add( "not blocking: " + sName );
			}
			foreach( string s in asLines.Where( x => x.StartsWith( "#! noblock " ) ) ) {
				string sName = s.Substring( 11 ).Trim();
				var mo = System.Text.RegularExpressions.Regex.Match( sName, @"^obj(\d+)" );
				if( !mo.Success ) continue;
				int nObj = int.Parse( mo.Groups[1].Value );
				if( nObj < ShapeIdx.Count ) R.NoBlock.Add( ShapeIdx[nObj] );
				R.Report.Add( "lit, casting no shadow: " + sName );
			}
			foreach( string s in asLines.Where( x => x.StartsWith( "#! area " ) ) ) {
				string[] a = s.Substring( 8 ).Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
				if( a.Length < 6 ) continue;
				var mv = System.Text.RegularExpressions.Regex.Match( a[0], @"^vol(\d+):(\d+)" );
				if( !mv.Success ) continue;
				int nVol = int.Parse( mv.Groups[1].Value ), nMtl = int.Parse( mv.Groups[2].Value );
				if( nVol < w.Meshes.Count && nMtl < w.Meshes[nVol].Materials.Count ) R.MtlLight[w.Meshes[nVol].Materials[nMtl]] = a.Skip( a.Length - 4 ).Select( x => float.Parse( x, IC ) ).ToArray();
				R.Report.Add( "area light: " + s.Substring( 8 ) );
			}
			// ("#! walkaid": an .aid line that goes with "#! walk" lines (the designers' light budget, summed over whole triangles); of its own name, so that
			// an unpasm from before them, which leaves the walk lines out, leaves it out too...)
			R.AidLines = asLines.Where( x => x.StartsWith( "#! aid " ) || x.StartsWith( "#! walkaid " ) ).Select( x => x.Substring( x.IndexOf( ' ', 3 ) + 1 ).Trim() ).ToList();
			R.TriEdits = asLines.Where( x => x.StartsWith( "#! apetris " ) ).Select( x => x.Substring( 11 ).Trim() ).ToList();
			R.LightFixes = asLines.Where( x => x.StartsWith( "#! light " ) ).Select( x => x.Substring( 9 ).Trim() ).ToList();
			R.Order = asLines.Where( x => x.StartsWith( "#! order " ) ).SelectMany( x => x.Substring( 9 ).Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ).ToList();
			foreach( string sTok in asLines.Where( x => x.StartsWith( "#! mtlorder " ) ).SelectMany( x => x.Substring( 12 ).Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ) ) {
				int nEq = sTok.IndexOf( '=' );
				if( nEq > 0 ) R.MtlOrder[sTok.Substring( 0, nEq )] = int.Parse( sTok.Substring( nEq + 1 ) );
			}
			foreach( string s in asLines.Where( x => x.StartsWith( "#! vertrad " ) || x.StartsWith( "#! novertrad " ) ) ) {
				var mv = System.Text.RegularExpressions.Regex.Match( s.Substring( s.IndexOf( ' ', 3 ) + 1 ), @"^vol(\d+):(\d+)" );
				if( !mv.Success ) continue;
				int nVol = int.Parse( mv.Groups[1].Value ), nMtl = int.Parse( mv.Groups[2].Value );
				if( nVol < w.Meshes.Count && nMtl < w.Meshes[nVol].Materials.Count ) R.VertRad[w.Meshes[nVol].Materials[nMtl]] = s.StartsWith( "#! vertrad " );
			}
			R.NoFoldAll = asLines.Any( x => x.Trim() == "#! nofold" );
			R.NoFoldLM = asLines.Any( x => x.Trim() == "#! nofold lm" );
			foreach( string s in asLines.Where( x => x.StartsWith( "#! nofold " ) ) ) {
				var mn = System.Text.RegularExpressions.Regex.Match( s.Substring( 10 ).Trim(), @"^vol(\d+):(\d+)" );
				if( !mn.Success ) continue;
				int nVol = int.Parse( mn.Groups[1].Value ), nMtl = int.Parse( mn.Groups[2].Value );
				if( nVol < w.Meshes.Count && nMtl < w.Meshes[nVol].Materials.Count ) R.NoFold.Add( w.Meshes[nVol].Materials[nMtl] );
			}
			foreach( string s in asLines.Where( x => x.StartsWith( "#! fold " ) ) ) {
				var mf = System.Text.RegularExpressions.Regex.Match( s.Substring( 8 ).Trim(), @"^vol(\d+):(\d+)" );
				if( !mf.Success ) continue;
				int nVol = int.Parse( mf.Groups[1].Value ), nMtl = int.Parse( mf.Groups[2].Value );
				if( nVol < w.Meshes.Count && nMtl < w.Meshes[nVol].Materials.Count ) R.Fold.Add( w.Meshes[nVol].Materials[nMtl] );
			}
			R.ColorLines = asLines.Where( x => x.StartsWith( "#! colors " ) ).Select( x => x.Substring( 10 ).Trim() ).ToList();
			R.GeoLines = asLines.Where( x => x.StartsWith( "#! gc" ) ).ToList();
			R.SnapCells = asLines.Where( x => x == "#! snapcells" || x.StartsWith( "#! snapcells " ) ).Select( x => x.Substring( 12 ).Trim() ).FirstOrDefault();
			foreach( string s in asLines.Where( x => x.StartsWith( "#! viscell " ) ) ) {
				string[] a = s.Substring( 11 ).Split( new[] { ' ', '\r' }, StringSplitOptions.RemoveEmptyEntries );
				int nVol = int.Parse( a[0] );
				List<CellGeom> L;
				if( !R.VisCells.TryGetValue( nVol, out L ) ) R.VisCells[nVol] = L = new List<CellGeom>();
				if( int.Parse( a[1] ) != L.Count ) throw new FormatException( "#! viscell " + a[0] + " " + a[1] + ": cells out of order" );
				L.Add( DecompileWorld.CellOf( a, 2 ) );
			}
			R.VrTests = asLines.Any( x => x.Trim() == "#! vrtests" );
			R.TurnFold = asLines.Any( x => x.Trim() == "#! turnfold" );
			R.OrderWind = asLines.Any( x => x.Trim() == "#! orderwind" );
			R.LMLightsFirst = asLines.Any( x => x.Trim() == "#! lmlights first" );
			R.U1Tag = asLines.Any( x => x.Trim() == "#! u1tag" );
			R.KindsDirect = asLines.Any( x => x.Trim() == "#! kinds direct" );
			R.Kinds = R.KindsDirect || asLines.Any( x => x.Trim() == "#! kinds" );
			R.ListCorners = asLines.Any( x => x.Trim() == "#! listcorners" );
			R.ListOrder = asLines.Where( x => x.StartsWith( "#! listorder " ) ).Select( x => x.Substring( 13 ).Trim() ).ToList();
			// ("#! listmix <volume>.<compiled material> <list>x<count> ...": how a material's compiled lists lay among each other in the source)
			R.ListOrder.AddRange( asLines.Where( x => x.StartsWith( "#! listmix " ) ).Select( x => "mix " + x.Substring( 11 ).Trim() ) );
			// ("#! listflip <volume>.<compiled material>": a two-sided material whose fronts are the faces the source has as its backs)
			R.ListOrder.AddRange( asLines.Where( x => x.StartsWith( "#! listflip " ) ).Select( x => "flip " + x.Substring( 12 ).Trim() ) );
			R.Backs = asLines.Where( x => x.StartsWith( "#! backs " ) ).Select( x => x.Substring( 9 ).Trim() ).ToList();
			R.Uncut = asLines.Any( x => x.Trim() == "#! uncut" || x.Trim() == "#! uncut oneseg" || x.Trim() == "#! uncut topo" );
			R.UncutTopo = asLines.Any( x => x.Trim() == "#! uncut topo" );
			R.UncutV2 = asLines.Any( x => x.Trim() == "#! uncut v2" );
			R.UncutV3 = asLines.Any( x => x.Trim() == "#! uncut v3" );
			R.UncutSameVol = asLines.Any( x => x.Trim() == "#! uncut samevol" );
			R.UncutVeto = asLines.Where( x => x.StartsWith( "#! uncutveto " ) ).Select( x => x.Substring( 13 ).Trim() ).ToList();
			R.UncutSet = asLines.Where( x => x.StartsWith( "#! uncutset " ) ).Select( x => x.Substring( 12 ).Trim() ).ToList();
			R.UncutKeep = asLines.Where( x => x.StartsWith( "#! uncutkeep " ) ).Select( x => x.Substring( 13 ).Trim() ).ToList();
			R.UncutUnits = asLines.Where( x => x.StartsWith( "#! uncutunits " ) ).SelectMany( x => x.Substring( 14 ).Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ) ).ToList();
			foreach( string x in asLines.Where( x => x.StartsWith( "#! uncutorder " ) ) ) {
				string[] a = x.Substring( 14 ).Trim().Split( ' ' );
				if( a.Length < 2 ) continue;
				int nM = int.Parse( a[0] );
				List<int> L;
				if( !R.UncutOrders.TryGetValue( nM, out L ) ) R.UncutOrders[nM] = L = new List<int>();
				L.AddRange( a[1].Split( ',' ).Where( t => t.Length > 0 ).Select( int.Parse ) );
			}
			R.UncutOneSeg = asLines.Any( x => x.Trim() == "#! uncut oneseg" || x.Trim() == "#! uncut topo" );
			R.Walk = asLines.Where( x => x.StartsWith( "#! walk " ) ).Select( x => x.Substring( 8 ).Trim() ).ToList();
			// ("#! listbase noorder": the list lines were made over the world without its "#! order" lines, which stay in the file for an unpasm that does not know the list lines)
			if( asLines.Any( x => x.Trim() == "#! listbase noorder" ) ) { R.Order.Clear(); R.MtlOrder.Clear(); }
			if( R.Walk.Count > 0 ) R.OnlyWalk();
			string sNote = asLines.Where( x => x.StartsWith( "#! from " ) ).Select( x => x.Substring( 8 ) ).FirstOrDefault() ?? "";
			R.Report.Insert( 0, string.Format( IC, "stored answer ({0}): {1} lightmap-only lights ({2} suns, {3} spots), floor {4}/{5}/{6}, sky {7}; {8} world materials *nolmblock, {9} objects *nolmuse",
				sNote, R.Lights.Count( l => l.Type != 3 ), R.Lights.Count( l => l.Type == 2 ), R.Lights.Count( l => l.Type == 0 ), R.Floor[0], R.Floor[1], R.Floor[2], SkyH != null ? "yes" : "none", R.MtlFlags.Count, R.NoLMUse.Count ) );
			return R;
		}

		// The world decompiled with an answer's lights and flags in (null: the master alone)...
		public static DecompileWorld.Result DecompileWith( XbWorld w, string sWorld, LmRecovery Rec ) {
			try {
				Decompile.ForceFold = Rec != null && Rec.Fold.Count > 0 ? Rec.Fold : null;
				Decompile.NoFoldAll = Rec != null && Rec.NoFoldAll; Decompile.NoFoldLM = Rec != null && Rec.NoFoldLM; Decompile.NoFold = Rec != null && Rec.NoFold.Count > 0 ? Rec.NoFold : null;
				Decompile.ExtraMtlFlags = Rec != null ? Rec.MtlFlags : null;
				Decompile.VertRadOverride = Rec != null ? Rec.VertRad : null;
#if LMTOOLS
				Decompile.VrTests = (Rec != null && Rec.VrTests) || Environment.GetEnvironmentVariable( "UNPASM_VRTESTS" ) == "1";
#else
				Decompile.VrTests = Rec != null && Rec.VrTests;
#endif
				Decompile.VrSplits.Clear();
				Decompile.VrCorners.Clear();
#if LMTOOLS
				Decompile.TurnFold = (Rec != null && Rec.TurnFold) || Environment.GetEnvironmentVariable( "UNPASM_TURNFOLD" ) == "1";
#else
				Decompile.TurnFold = Rec != null && Rec.TurnFold;
#endif
				Decompile.TurnFoldCount = Decompile.TurnFoldTris = 0;
				Decompile.ExtraMtlLight = Rec != null ? Rec.MtlLight : null;
				DecompileWorld.NoLMUse = Rec != null ? Rec.NoLMUse : null;
				DecompileWorld.VisCells = Rec != null && Rec.VisCells.Count > 0 ? Rec.VisCells : null;
				DecompileWorld.NoBlock = Rec != null ? Rec.NoBlock : null;
				DecompileWorld.ExtraLights = Rec != null ? Rec.Lights : null;
				DecompileWorld.ExtraLightsFirst = Rec != null && Rec.LMLightsFirst;
				return DecompileWorld.World( w, sWorld );
			} finally {
				Decompile.ForceFold = null; Decompile.NoFoldAll = false; Decompile.NoFoldLM = false; Decompile.NoFold = null; Decompile.ExtraMtlFlags = null; Decompile.VertRadOverride = null; Decompile.VrTests = false; Decompile.TurnFold = false; Decompile.ExtraMtlLight = null; DecompileWorld.NoLMUse = null; DecompileWorld.VisCells = null; DecompileWorld.NoBlock = null; DecompileWorld.ExtraLights = null; DecompileWorld.ExtraLightsFirst = false;
			}
		}

		// A sky as the .aid has it: colours 0-255 and the intensity (the largest colour past 1, else 1)...
		public static double SkySplit( double[] SkyH, double[] SkyZ, out int[] H, out int[] Z ) {
			double fI = Math.Max( 1, Math.Max( SkyH.Max(), SkyZ.Max() ) );
			H = SkyH.Select( x => (int)Math.Round( x / fI * 255 ) ).ToArray();
			Z = SkyZ.Select( x => (int)Math.Round( x / fI * 255 ) ).ToArray();
			return fI;
		}

		// The .aid's sky lines (a data file's own "#! aid" lines replace them where it has any: LmData.ApplyAid)...
#if !LMTOOLS
		const int SKY_DETAIL = 1;			// (the sky from 26 directions, pasm's default)
#endif
		public string SkyAid() {
			if( SkyH == null ) return "";
			System.Text.StringBuilder s = new System.Text.StringBuilder();
			s.AppendLine( "# Sky light fitted to the shipped lightmaps by unpasm (worlds --recover):" );
#if LMTOOLS
			s.AppendLine( "light_map_skylight_detail=" + LmScene.SkyDetail );		// (-skydetail)
#else
			s.AppendLine( "light_map_skylight_detail=" + SKY_DETAIL );
#endif
			string[] k = { "red", "green", "blue" };
			int[] H, Z;
			double fIntens = SkySplit( SkyH, SkyZ, out H, out Z );
			for( int c = 0; c < 3; c++ ) s.AppendLine( string.Format( IC, "light_map_skylight_horiz_{0}={1}", k[c], H[c] ) );
			for( int c = 0; c < 3; c++ ) s.AppendLine( string.Format( IC, "light_map_skylight_zenith_{0}={1}", k[c], Z[c] ) );
			s.AppendLine( string.Format( IC, "light_map_skylight_intens={0:0.###}", fIntens ) );
			return s.ToString();
		}
	}
}
