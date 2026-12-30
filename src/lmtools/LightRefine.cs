//////////////////////////////////////////////////////////////////////////////////////
// LightRefine.cs - fitted lights refined against pasm's own bake of them: bake, compare,
//   correct, bake again.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// LightModel's bake leaves out what pasm adds (indirect light, masks, edge blending), so
// lights fitted through it alone land off when pasm bakes them (round 19: Hold RMS 5.3,
// Research 2 24 against retail, where the sources' real lights give ~3). Here pasm's bake
// of the current lights is sampled at retail's texels (each texel's triangle found in the
// rebuilt world by its corners, its lightmap read at the same barycentric point, as
// lmcompare does), and the model only has to say how the texels move when a light's
// amplitude or the sky changes (LightFitter.InitRefine / Refine).
//
// lmrefine <retail mst> <rebuilt mst> <retail world> <rebuilt world> <lights in> <lights out>
//   [-damping f] [-new n] [-samples n] [-nosky] [-nospots] [-source <wld> | -clear <world>_recover.txt] [-ratio d]
// -ratio d: lights corrected by the bake's own ratio to retail where each shines (LightFitter.RatioCorrect), not by
// the model's step; the sky kept.
// Suns keep their directions (sun_search.sh finds those with pasm's bakes). -source / -clear: the
// occluders pasm's bake has not blocking (the source's *nolmblock / *nolmuse, or recovery's list);
// without either, every occluder blocks in the model.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/13/26 Claude      Created.
// 12/11/26 Claude      The lights-file writer (Line, Write) moved to core\Recovery.cs (LightsFile), shared with unpasm.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class LightRefine {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		// An lmfit -out file: header (floor, sky), then "name type x y z dx dy dz r cr cg cb i" a line...
		// (sKeep: lights whose name starts with it are marked Keep: lmrefine -keep, lmloop -keepin leaves them all)...
		public static List<LmFitLight> Read( string sFile, out int[] Floor, out double[] SkyH, out double[] SkyZ, string sKeep = null ) {
			List<LmFitLight> L = new List<LmFitLight>();
			Floor = new int[3]; SkyH = null; SkyZ = null;
			foreach( string sLine in File.ReadAllLines( sFile ) ) {
				string[] a = sLine.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
				if( sLine.StartsWith( "#" ) ) {
					// (the header only: "# <world>: floor r/g/b; sky h ... z ..."; other # lines are notes)
					if( a.Length < 3 || !a[1].EndsWith( ":" ) || a[2] != "floor" ) continue;
					int i = Array.IndexOf( a, "floor" );
					if( i > 0 ) Floor = a[i + 1].TrimEnd( ';' ).Split( '/' ).Select( int.Parse ).ToArray();
					i = Array.IndexOf( a, "h" );
					if( i > 0 ) {
						SkyH = a[i + 1].Split( '/' ).Select( x => double.Parse( x, IC ) ).ToArray();
						SkyZ = a[i + 3].Split( '/' ).Select( x => double.Parse( x, IC ) ).ToArray();
					}
					continue;
				}
				LmFitLight f = new LmFitLight();
				f.Type = int.Parse( a[1] );
				if( sKeep != null && a[0].StartsWith( sKeep, StringComparison.OrdinalIgnoreCase ) ) f.Keep = true;
				double[] v = a.Skip( 2 ).Select( x => double.Parse( x, IC ) ).ToArray();
				double fR = v[6], fI = v[10];
				double[] rgb = { v[7], v[8], v[9] };
				if( f.Type == 2 ) {
					f.X = v[3]; f.Y = v[4]; f.Z = v[5];
					for( int c = 0; c < 3; c++ ) f.A[c] = rgb[c] * fI;
				} else if( f.Type == 0 ) {
					// (a spot: its direction, then its full cone angles at the end of the line; 2.85 x radius x 20)
					f.X = v[0]; f.Y = v[1]; f.Z = v[2]; f.R = fR;
					f.DX = v[3]; f.DY = v[4]; f.DZ = v[5];
					if( v.Length >= 13 ) { f.Inner = v[11]; f.Outer = v[12]; }
					for( int c = 0; c < 3; c++ ) f.A[c] = 57 * fR * fI * rgb[c];
				} else {
					f.X = v[0]; f.Y = v[1]; f.Z = v[2]; f.R = fR;
					for( int c = 0; c < 3; c++ ) f.A[c] = 2.85 * fR * fI * rgb[c];
				}
				L.Add( f );
			}
			return L;
		}

		// Which face of its corners a triangle is: its winding (v0, v1, v2) as an even or odd permutation of the corners
		// in key order. A two-sided surface's faces share their corners and wind opposite ways; keyed by corners alone
		// (until 11/14) the second face's texels were read from the first face's lightmap: we01's plaza deck underside
		// (retail 2/2/2) was read from its sunlit top (165/142/107), and refinements chased that. UNPASM_TRIKEY_OLD=1:
		// the old key...
		static readonly bool _bOldKey = Environment.GetEnvironmentVariable( "UNPASM_TRIKEY_OLD" ) == "1";
		public static string Side( int[] o ) {
			if( _bOldKey ) return "";
			bool bEven = (o[0] == 0 && o[1] == 1) || (o[0] == 1 && o[1] == 2) || (o[0] == 2 && o[1] == 0);
			return bEven ? "|+" : "|-";
		}

		// A world's lightmapped triangles by their corners (lmcompare's key): lightmap and UVs in key order...
		public static Dictionary<string, Tuple<XbTex, double[]>> Lit( Mst m, XbWorld w ) {
			return LitAll( m, w ).ToDictionary( kv => kv.Key, kv => kv.Value[0] );
		}

		// The same, every triangle of a key in the master's order: stacked triangles with the same corners and side (Station 2's
		// decals, Morbot 1's floors) each have their own lightmap, and the first alone stood for all of them, so lmmap counted
		// retail against retail 1.6 off on Station 2...
		public static Dictionary<string, List<Tuple<XbTex, double[]>>> LitAll( Mst m, XbWorld w ) {
			var D = new Dictionary<string, List<Tuple<XbTex, double[]>>>();
			var Cache = new Dictionary<string, XbTex>( StringComparer.OrdinalIgnoreCase );
			foreach( XbMesh Mesh in w.Meshes ) foreach( XbMaterial Mtl in Mesh.Materials ) {
				if( Mtl.LightMaps.Count == 0 || Mtl.LightMaps[0].Tex == null ) continue;
				string sTex = Mtl.LightMaps[0].Tex.Name;
				XbTex T;
				if( !Cache.TryGetValue( sTex, out T ) ) { MstEntry e = m.Find( sTex + ".tga" ); Cache[sTex] = T = e == null ? null : XbTex.Decode( m.Read( e ) ); }
				if( T == null ) continue;
				foreach( XbCluster Cl in Mtl.Clusters ) {
					XbVB VB = Mesh.VBs[Cl.VB];
					if( VB.LMTCCount == 0 ) continue;
					int nSet = Math.Max( 0, Math.Min( VB.LMTCCount - 1, (int)Mtl.LightMaps[0].STIndex - VB.TCCount ) );
					foreach( int[] t in Mesh.Triangles( Cl ) ) {
						XbMesh.Vertex[] v = t.Select( i => Mesh.GetVertex( Cl.VB, i ) ).ToArray();
						string[] k = v.Select( x => string.Format( IC, "{0:F2},{1:F2},{2:F2}", x.Pos.X, x.Pos.Y, x.Pos.Z ) ).ToArray();
						int[] o = Enumerable.Range( 0, 3 ).OrderBy( j => k[j], StringComparer.Ordinal ).ToArray();
						string sKey = k[o[0]] + "|" + k[o[1]] + "|" + k[o[2]] + Side( o );
						List<Tuple<XbTex, double[]>> L;
						if( !D.TryGetValue( sKey, out L ) ) D[sKey] = L = new List<Tuple<XbTex, double[]>>();
						L.Add( Tuple.Create( T, o.SelectMany( j => new double[] { v[j].LMU[nSet], v[j].LMV[nSet] } ).ToArray() ) );
					}
				}
			}
			return D;
		}

		public static double[] Sample( XbTex T, double u, double v ) {
			double x = u * T.Width - 0.5, y = v * T.Height - 0.5;
			int x0 = (int)Math.Floor( x ), y0 = (int)Math.Floor( y );
			double fx = x - x0, fy = y - y0;
			double[] r = new double[3];
			for( int dy = 0; dy < 2; dy++ ) for( int dx = 0; dx < 2; dx++ ) {
				int px = Math.Max( 0, Math.Min( T.Width - 1, x0 + dx ) ), py = Math.Max( 0, Math.Min( T.Height - 1, y0 + dy ) );
				uint n = T.ARGB[py * T.Width + px];
				double w = (dx == 0 ? 1 - fx : fx) * (dy == 0 ? 1 - fy : fy);
				r[0] += w * ((n >> 16) & 0xff); r[1] += w * ((n >> 8) & 0xff); r[2] += w * (n & 0xff);
			}
			return r;
		}

		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			int nSamples = Opt( "-samples" ) != null ? int.Parse( Opt( "-samples" ) ) : 300000;
			int nNew = Opt( "-new" ) != null ? int.Parse( Opt( "-new" ) ) : 60;
			string sWorldR = asArgs[3], sWorldB = asArgs[4];
			DateTime tStart = DateTime.Now;
			double fSecsScene = 0, fSecsLights = 0;
			using( Mst R = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				XbWorld wr = XbWorld.Read( R, R.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, sWorldR, StringComparison.OrdinalIgnoreCase ) ) );
				XbWorld wb = XbWorld.Read( B, B.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, sWorldB, StringComparison.OrdinalIgnoreCase ) ) );
				var Objects = wr.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) && (s.MeshInstFlags & 0x8) != 0 ).Select( s => Tuple.Create( LmScene.CasterName( s ), s.Mtx ) ).ToList();
				LmScene S = LmScene.Build( R, wr, Objects, nSamples );
				if( Opt( "-source" ) != null ) S.Bvh.Off = LightBlock.SourceOff( S, wr, ApeFile.Read( File.ReadAllBytes( Opt( "-source" ) ) ) );
				else if( Opt( "-clear" ) != null ) S.Bvh.Off = LightFitCmd.ClearOff( S, Opt( "-clear" ) );
				// pasm's bake at retail's texels...
				var Lit = LightRefine.Lit( B, wb );
				int N = S.Samples.Count, nHave = 0;
				double[][] Reb = { new double[N], new double[N], new double[N] };
				bool[] Have = new bool[N];
				double[] Sq0 = new double[3];
				for( int i = 0; i < N; i++ ) {
					LmSample s = S.Samples[i];
					Tuple<XbTex, double[]> t;
					if( !Lit.TryGetValue( s.TriKey, out t ) ) continue;
					double[] uv = t.Item2, w = s.Bary;
					double[] c = Sample( t.Item1, w[0] * uv[0] + w[1] * uv[2] + w[2] * uv[4], w[0] * uv[1] + w[1] * uv[3] + w[2] * uv[5] );
					int[] o = { s.R, s.G, s.B };
					for( int ch = 0; ch < 3; ch++ ) { Reb[ch][i] = c[ch] / 255.0; Sq0[ch] += (c[ch] - o[ch]) * (c[ch] - o[ch]); }
					Have[i] = true; nHave++;
				}
				Console.WriteLine( string.Format( IC, "{0} -> {1}: {2} samples, {3} found in the rebuild; RMS now {4:0.0}/{5:0.0}/{6:0.0}", sWorldR, sWorldB, N, nHave,
					Math.Sqrt( Sq0[0] / nHave ), Math.Sqrt( Sq0[1] / nHave ), Math.Sqrt( Sq0[2] / nHave ) ) );
				int[] Floor; double[] SkyH, SkyZ;
				// (-keep <prefix>: lights named so stay exactly as they are: the ratio, the refit and the pruning skip them; for lamps the
				// lightmaps can't judge, such as those fitted to vertex colours, lmvtx: lmrefine dropped we10's, 11/22)...
				List<LmFitLight> Cur = Read( asArgs[5], out Floor, out SkyH, out SkyZ, Opt( "-keep" ) );
				if( Opt( "-keep" ) != null ) Console.WriteLine( "  kept as they are: {0} lights named {1}*", Cur.Count( f => f.Keep ), Opt( "-keep" ) );
				fSecsScene = (DateTime.Now - tStart).TotalSeconds;
				LightFitter F = new LightFitter( S, new List<LmLight>() );
				F.Floor = Floor;			// (the floor stays as fitted: the rebuild was baked with it)
				F.FitSky = !asArgs.Contains( "-nosky" );
				F.FitSpots = !asArgs.Contains( "-nospots" );
				LightFitter.NoHotGuard = asArgs.Contains( "-nohotguard" );
				if( Opt( "-damping" ) != null ) F.Damping = double.Parse( Opt( "-damping" ), IC );
				if( Opt( "-localshare" ) != null ) F.LocalShare = double.Parse( Opt( "-localshare" ), IC );
				if( Opt( "-mingain" ) != null ) F.MinGain = double.Parse( Opt( "-mingain" ), IC );
				// (-thin n: a candidate light scored on every n-th nearby texel while it's searched; 1 = all, as before)...
				if( Opt( "-thin" ) != null ) LightFitter.ThinSearch = int.Parse( Opt( "-thin" ) );
				// (-thinfar n: every n x thin-th past 128 units from the seed; 1 = no thinner far away)...
				if( Opt( "-thinfar" ) != null ) LightFitter.ThinFar = int.Parse( Opt( "-thinfar" ) );
				LightFitter.LooseDark = asArgs.Contains( "-loosedark" );
				LightFitter.SatKnown = asArgs.Contains( "-satknown" );
				F.Verbose = asArgs.Contains( "-v" );
				DateTime t0 = DateTime.Now;
				F.InitRefine( Reb, Have, Cur, SkyH, SkyZ );
				fSecsLights = (DateTime.Now - t0).TotalSeconds;
				// (-relocate x0 y0 z0 x1 y1 z1 [-relocstep f]: the omnis in that box moved to where they fit best; LightFitter.Relocate)...
				int nReloc = Array.IndexOf( asArgs, "-relocate" );
				if( nReloc > 0 && nReloc + 6 < asArgs.Length ) {
					double[] Box = Enumerable.Range( 1, 6 ).Select( k => double.Parse( asArgs[nReloc + k], IC ) ).ToArray();
					List<string> Moves;
					if( Opt( "-relocpasses" ) != null ) LightFitter.RelocPasses = int.Parse( Opt( "-relocpasses" ) );
					double fE0r = F.Error();
					int nMoved = F.Relocate( Box, Opt( "-relocstep" ) != null ? double.Parse( Opt( "-relocstep" ), IC ) : 1.0, out Moves );
					Console.WriteLine( string.Format( IC, "  relocate: {0} of {1} lights in the box moved; model error {2:0.0} -> {3:0.0}", nMoved, Moves.Count, fE0r, F.Error() ) );
					foreach( string s in Moves ) Console.WriteLine( "    " + s );
				}
				// (-sunamp r g b: the strongest sun set to that (lmsunedge's slopes: what its shadow edges say), the residual
				// then showing the change from the bake; -fixsuns: the suns' amplitudes not refitted)...
				F.FixSuns = asArgs.Contains( "-fixsuns" );
				int nSunAmp = Array.IndexOf( asArgs, "-sunamp" );
				if( nSunAmp > 0 ) F.SetSun( new[] { double.Parse( asArgs[nSunAmp + 1], IC ), double.Parse( asArgs[nSunAmp + 2], IC ), double.Parse( asArgs[nSunAmp + 3], IC ) } );
				// (-ratio d: the lights the bake can judge corrected by its ratio to retail where each shines, then frozen, and
				// the sky kept: only unjudged lights and new ones go through the model...)
				if( Opt( "-ratio" ) != null ) {
					F.FitSky = false;
					if( Opt( "-ratiomin" ) != null ) { F.RatioMin = double.Parse( Opt( "-ratiomin" ), IC ); F.FitSky = !asArgs.Contains( "-nosky" ); }
					var Judged = F.RatioCorrect( Reb, Have, double.Parse( Opt( "-ratio" ), IC ) );
					Func<double[], double> Off = f => f.Max( x => Math.Abs( Math.Log( x ) ) );
					Console.WriteLine( string.Format( IC, "  ratio: {0} of {1} lights judged by the bake; {2} moved over 10%, {3} over 50%; model error after {4:0.0}",
						Judged.Count, Cur.Count, Judged.Count( j => Off( j.Item2 ) > Math.Log( 1.1 ) ), Judged.Count( j => Off( j.Item2 ) > Math.Log( 1.5 ) ), F.Error() ) );
					foreach( var j in Judged.OrderByDescending( j => Off( j.Item2 ) * Math.Sqrt( j.Item3 ) ).Take( 12 ) )
						Console.WriteLine( string.Format( IC, "    {0} at ({1:0.#}, {2:0.#}, {3:0.#}): x {4:0.00}/{5:0.00}/{6:0.00} over {7} texels",
							j.Item1.Type == 0 ? "spot" : j.Item1.Type == 1 ? "omni" : "sun", j.Item1.X, j.Item1.Y, j.Item1.Z, j.Item2[0], j.Item2[1], j.Item2[2], j.Item3 ) );
				}
				double fE0 = F.Error();
				int nAdded = F.Refine( nNew, 4.0 / 255 );
				double fE1 = F.Error();
				Console.WriteLine( string.Format( IC, "  times: scene and bake {0:0} s, the lights' geometry {1:0} s, amplitudes {2:0} s, new lights {3:0} s ({5:0.0} M texels scored); {4:0} s in all",
					fSecsScene, fSecsLights, F.SecsRefit, F.SecsSearch, (DateTime.Now - tStart).TotalSeconds, F.SearchSamples / 1e6 ) );
				List<ApeLight> Ape;
				F.AsLights( out Ape );
				LightsFile.Write( asArgs[6], sWorldR, Floor, F.SkyH, F.SkyZ, Ape );
				Console.WriteLine( string.Format( IC, "  {0} lights in, {1} out ({2} added); sky h {3:0.00}/{4:0.00}/{5:0.00} z {6:0.00}/{7:0.00}/{8:0.00}; model error {9:0.0} -> {10:0.0} ({11:0%})",
					Cur.Count, Ape.Count, nAdded, F.SkyH[0], F.SkyH[1], F.SkyH[2], F.SkyZ[0], F.SkyZ[1], F.SkyZ[2], fE0, fE1, fE0 > 0 ? 1 - fE1 / fE0 : 0 ) );
			}
			return 0;
		}
	}
}
