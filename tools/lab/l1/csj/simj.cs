// slotsim (from worker 2's lrscan) <walk.csv> <lmv> <lights.txt (unpasm apelights)> <aid> <Hemisphere.h> <out prefix> [-order <file of walk places>] [-outtol t]
// pasm's lightmap triangle list, edge links and link-skip ray rule rebuilt from a source walk (awalk2.exe), with the installed bake's
// texels (lmcompare -export) laid on it (pasm2 LightMapping; rules with file:line in ..\notes.md):
//  list   = walk order; NO_DRAW (0x01), NO_LM_USE (0x20) without VERT_RADIOSITY (0x80), additive shaders 18 / 31 left out
//           (LightMapGen.cpp 234-255); a two-sided material's back faces (corners 1,0,2) after its last front (ApeToKongFormat.cpp 733-797)
//  links  = BuildConnectivityData (LightingSolution.cpp 1766-1813): i ascending, j > i while i has < 3 matches; i.slot[e]=j, j.slot[e']=i
//           (overwriting); EdgeMatch (LightingSolution.h 582-642) with VtxEqual |d| < 0.01 per axis
//  skip   = RayTrace (Radiosity.cpp 3209-3253): C is skipped for texel origin O when a slot of C holds O, or C is coplanar with O;
//           a ray hit needs u >= eps (0.001 point / 1e-4 sky / 0.5 unit-length dir), |fDist| > 0.1, u < 1 (not dir) (3263-3279);
//           DO_NOT_BLOCK_LM (0x40) never blocks (LightMapGen.cpp 343)
//  origin = the first list triangle rasterizing the texel (Rasterize 3682-3993, mask gate EmitPointLight 778/867)
// For each texel, each light / sky direction whose ray crosses a triangle C sharing an edge with O and where C alone decides:
//   LEAK = C skipped while P lies inside O;  SEAM = C blocking while P lies outside O (extrapolated texel);  skipok / shadow otherwise.
// Output <prefix>_cases.csv (one row per (kind, O, C)) and <prefix>_texels.csv (per texel: origin, P, out, ours, retail)...
using System; using System.IO; using System.IO.Compression; using System.Collections.Generic; using System.Globalization; using System.Linq;
using System.Text.RegularExpressions;
struct V3 {
	public double x, y, z;
	public V3( double a, double b, double c ) { x = a; y = b; z = c; }
	public static V3 operator +( V3 a, V3 b ) { return new V3( a.x + b.x, a.y + b.y, a.z + b.z ); }
	public static V3 operator -( V3 a, V3 b ) { return new V3( a.x - b.x, a.y - b.y, a.z - b.z ); }
	public static V3 operator *( V3 a, double s ) { return new V3( a.x * s, a.y * s, a.z * s ); }
	public double Dot( V3 b ) { return x * b.x + y * b.y + z * b.z; }
	public V3 Cross( V3 b ) { return new V3( y * b.z - z * b.y, z * b.x - x * b.z, x * b.y - y * b.x ); }
	public double Len() { return Math.Sqrt( Dot( this ) ); }
	public double this[int i] { get { return i == 0 ? x : i == 1 ? y : z; } }
}
class WTri { public int place, seg, mtl, fl, two, sh; public string tex; public V3[] c = new V3[3], vn = new V3[3]; }
class Light { public double str = 1; public double Box { get { return Environment.GetEnvironmentVariable( "OLDRANGE" ) == "1" ? 2 * I : 2 * 2.85 * I; } } public double[] col = new double[3]; public bool lmonly; public string name; public int ty; public V3 p, d; public double r, r0, I, lum, cin, cout; }
class Tex { public double[] sim = new double[3], fin = new double[3]; public int o; public V3 P, nI; public double outd; public double[] ours = new double[3], ret = new double[3]; public int lb, x, y; }
class Case { public int n; public double E; public double[] so = new double[3], sr = new double[3]; public HashSet<int> tx = new HashSet<int>(); public double sse; public Dictionary<int, double> et = new Dictionary<int, double>(); public double gain; }
class P {
	static IFormatProvider IC = CultureInfo.InvariantCulture;
	static List<WTri> W = new List<WTri>();
	static List<int[]> L = new List<int[]>();	// (walk index, back)
	static V3[][] C, VN; static V3[] N; static double[] D; static bool[] Block;
	static int[][] Slot; static int[] Nm;
	static Dictionary<int, HashSet<int>> SkipBy = new Dictionary<int, HashSet<int>>();
	static Dictionary<int, HashSet<int>> Adj = new Dictionary<int, HashSet<int>>();
	static Dictionary<string, HashSet<int>> Edges = new Dictionary<string, HashSet<int>>();
	static double D2( string s ) { return double.Parse( s, IC ); }
	// slotopt <walk.csv> <lmv> <apelights> <aid> <Hemisphere.h> <out prefix> <x0 y0 z0 x1 y1 z1> -lights <data file> -free name,name,... [-iters n] [-clear c] [-step s] [-noxyz] [-nostr] [-fix name,...]
	// Coordinate descent on the free lights' position and strength against retail, with pasm's direct light computed texel by texel
	// (as slotsim) on the texels of the lmv triangles whose centre is in the box: prediction = ours + (sim(new) - sim(installed)) after
	// pasm's grow + 3x3 blur, one weight per lit triangle (as lmcompare's by-triangle)...
	static double Scale = 726.75; static bool NoSkipLava = false, NoSkip = false;
	static List<Light> LT; static List<Tex> TX; static float[][][] Con; static double[][] Fix; static List<Tex> TT; static float[][][] ConT; static double[][] FixT; static int Shooter = -1; static double[] ShRad = new double[3]; static Dictionary<int, float[]> FvCache = new Dictionary<int, float[]>(); static double BounceMul = 1;	// Con[light][texel][c]
	static int[][] MIdx; static float[][] MW; static double[] Wt; static bool[] Inside; static double[][] Ours, Ret, Base;
	static double Clr = 1.5; static double MaxMove = 1e9; static double MinStr = 0, MaxStr = 1e9; static Dictionary<int, double> OrigS = new Dictionary<int, double>(); static Dictionary<int, V3> Orig = new Dictionary<int, V3>(); static double Sgn = -1; static bool NoClamp = false;
	static int Main( string[] a ) {
		{ int nc = int.Parse( Environment.GetEnvironmentVariable( "NCPU" ) ?? "3" ); System.Diagnostics.Process.GetCurrentProcess().ProcessorAffinity = (IntPtr)(((1 << nc) - 1) << int.Parse( Environment.GetEnvironmentVariable( "CPU0" ) ?? "0" )); System.Threading.ThreadPool.SetMaxThreads( Math.Max( nc, Environment.ProcessorCount ), 100 ); }
		string sTrs = null; string sLtFile = null, sTri = null, sVtx = null, sTex = null, sOVtx = null; double vw = 1, tw = 1, ow = 0.05; bool bBounce = false; int nCand = 500; int tstep = 20; var free = new List<string>(); int iters = 6; double step0 = 1.0; bool bXYZ = true, bStr = true; double[] amb = { 11, 11, 0 };
		double[] box = new double[6]; for( int i = 0; i < 6; i++ ) box[i] = D2( a[6 + i] );
		for( int i = 12; i < a.Length; i++ ) {
			if( a[i] == "-lights" ) sLtFile = a[++i]; else if( a[i] == "-tri" ) sTri = a[++i]; else if( a[i] == "-vtx" ) sVtx = a[++i]; else if( a[i] == "-tex" ) sTex = a[++i]; else if( a[i] == "-tw" ) tw = D2( a[++i] ); else if( a[i] == "-ovtx" ) sOVtx = a[++i]; else if( a[i] == "-ow" ) ow = D2( a[++i] ); else if( a[i] == "-maxmove" ) MaxMove = D2( a[++i] ); else if( a[i] == "-minstr" ) MinStr = D2( a[++i] ); else if( a[i] == "-maxstr" ) MaxStr = D2( a[++i] ); else if( a[i] == "-bounce" ) { bBounce = true; nCand = int.Parse( a[++i] ); } else if( a[i] == "-bmul" ) BounceMul = D2( a[++i] ); else if( a[i] == "-amb" ) amb = a[++i].Split( ',' ).Select( D2 ).ToArray(); else if( a[i] == "-tstep" ) tstep = int.Parse( a[++i] ); else if( a[i] == "-vw" ) vw = D2( a[++i] ); else if( a[i] == "-sgn" ) Sgn = D2( a[++i] ); else if( a[i] == "-free" ) free = a[++i].Split( ',' ).ToList(); else if( a[i] == "-iters" ) iters = int.Parse( a[++i] );
			else if( a[i] == "-trs" ) sTrs = a[++i]; else if( a[i] == "-trw" ) TrW = D2( a[++i] ); else if( a[i] == "-clear" ) Clr = D2( a[++i] ); else if( a[i] == "-step" ) step0 = D2( a[++i] ); else if( a[i] == "-noxyz" ) bXYZ = false; else if( a[i] == "-nostr" ) bStr = false;
		}
		LoadWalk( a[0] ); BuildList( null ); Links();
		{ int io = Array.IndexOf( a, "-objtris" ); if( io > 0 ) AppendObjects( a[io + 1], Array.IndexOf( a, "-lights" ) > 0 ? a[Array.IndexOf( a, "-lights" ) + 1] : null ); } { int im = Array.IndexOf( a, "-masks" ); if( im > 0 ) { if( MaskT == null || MaskT.Length < C.Length ) { var MT = MaskT ?? new double[0][]; Array.Resize( ref MT, C.Length ); MaskT = MT; } LoadMasks( a[im + 1] ); } }
		var lmv = LoadLmv( a[1] );
		LT = LoadLights( a[2] ); LT = LT.Where( q => !q.lmonly ).ToList(); var dl = LoadDataLights( sLtFile ); LT.AddRange( dl ); LT = DedupLights( LT );
		BuildGrid();
		if( Environment.GetEnvironmentVariable( "JOWN" ) != null ) { Own( lmv, Environment.GetEnvironmentVariable( "JOWN" ), a[3], a[4] ); return 0; } if( Environment.GetEnvironmentVariable( "VERTSIM" ) != null ) { VertSim( Environment.GetEnvironmentVariable( "VERTSIM" ), a[3], a[4], amb ); return 0; }
		if( sTri != null ) { TX = TriSamples( sTri, box ); NoClamp = true; } else TX = Texels2( lmv, box ); if( Environment.GetEnvironmentVariable( "CHARTONLY" ) == "1" ) return 0; int nTri0 = TX.Count; int nTexS = 0; if( sTex != null ) { var ts = TexSamples( sTex, box, tstep ); nTexS = ts.Count; TX.AddRange( ts ); } int nTri = TX.Count; NTri = nTri; int nV0 = TX.Count; if( sVtx != null ) TX.AddRange( VtxSamples( sVtx, box ) ); int nObj0 = TX.Count; if( sOVtx != null ) TX.AddRange( ObjVtx( sOVtx, box ) ); int nt = TX.Count; Grp = new int[nt]; for( int i = 0; i < nt; i++ ) Grp[i] = i >= nObj0 ? 3 : i >= nV0 ? 2 : i >= nTri0 ? 1 : 0;
		Console.WriteLine( "texels {0}, lights {1}", nt, LT.Count );
		// weights: one per origin triangle over its inside texels...
		Inside = TX.Select( t => t.outd <= 0.02 ).ToArray();
		var cnt = new Dictionary<int, int>(); for( int i = 0; i < nt; i++ ) if( Inside[i] && i < nTri0 ) { int c; cnt.TryGetValue( TX[i].o, out c ); cnt[TX[i].o] = c + 1; }
		Wt = new double[nt]; double twe = nTexS > 0 ? tw * cnt.Count / nTexS : 0; for( int i = 0; i < nt; i++ ) if( Inside[i] ) Wt[i] = i >= nObj0 ? ow : i >= nTri ? vw : i >= nTri0 ? twe : 1.0 / cnt[TX[i].o];
		// TEXW=<f>: lightmap texels weighted (1-f) by triangle (as lmcompare's by-triangle) + f by texel (as the by-texel score), same total (w2 we09x)...
		if( Environment.GetEnvironmentVariable( "TEXW" ) != null ) { double fw = D2( Environment.GetEnvironmentVariable( "TEXW" ) ); int nIn = 0; for( int i = 0; i < nTri0; i++ ) if( Inside[i] ) nIn++; double pt = (double)cnt.Count / Math.Max( nIn, 1 ); for( int i = 0; i < nTri0; i++ ) if( Inside[i] ) Wt[i] = (1 - fw) / cnt[TX[i].o] + fw * pt; Console.WriteLine( "TEXW {0}: {1} inside texels, {2} triangles", fw, nIn, cnt.Count ); }
		Ours = TX.Select( t => t.ours.ToArray() ).ToArray(); Ret = TX.Select( t => t.ret.ToArray() ).ToArray();
		if( sTri != null || sTex != null ) { MIdx = Enumerable.Range( 0, nt ).Select( i => new[] { i } ).ToArray(); MW = Enumerable.Range( 0, nt ).Select( i => new[] { 1f } ).ToArray(); } else BuildBlur( nV0 );
		if( sTrs == "lmv" ) AddLmvSamples( lmv ); else if( sTrs != null ) AddTriSamples( sTrs, nTri0, cnt.Count );
		if( Environment.GetEnvironmentVariable( "JFIT" ) != null ) Prune( int.Parse( Env( "JBLK", "5" ) ) );
		// fixed light that no move changes: the sky (aid + Hemisphere.h) and directional lights (suns), computed once...
		Fix = new double[TX.Count][];
		{
			var Sky = (Environment.GetEnvironmentVariable( "NOSKY" ) == "1") ? new List<Tuple<V3, double, double[]>>() : LoadSky( a[3], a[4] );
			double sunScale = Environment.GetEnvironmentVariable( "SUNSCALE" ) != null ? D2( Environment.GetEnvironmentVariable( "SUNSCALE" ) ) : 255;
			double skyScale = Environment.GetEnvironmentVariable( "SKYSCALE" ) != null ? D2( Environment.GetEnvironmentVariable( "SKYSCALE" ) ) : 255;
			var suns = LT.Where( q => q.ty == 2 ).ToList();
			Console.WriteLine( "fixed: sky directions {0}, suns {1}", Sky.Count, suns.Count );
			string fxc = Environment.GetEnvironmentVariable( "FIXCACHE" ); bool hit = false; if( fxc != null && File.Exists( fxc ) ) { using( var br = new BinaryReader( new BufferedStream( File.OpenRead( fxc ), 1 << 20 ) ) ) if( br.ReadInt32() == TX.Count ) { for( int i = 0; i < TX.Count; i++ ) Fix[i] = new[] { br.ReadDouble(), br.ReadDouble(), br.ReadDouble() }; hit = true; } }
			if( !hit ) System.Threading.Tasks.Parallel.For( 0, TX.Count, i => {
				var t = TX[i]; var f = new double[3];
				foreach( var sk in Sky ) { double cs = sk.Item1.Dot( t.nI ); if( cs <= 0 ) continue; var tr = Trans( t.o, t.P, sk.Item1 * 10000.0, 1e-4, false ); if( tr == null ) continue; for( int c = 0; c < 3; c++ ) f[c] += cs * sk.Item3[c] * skyScale * tr[c]; }
				foreach( var sn in suns ) { V3 dp = sn.d * -1; double cs = dp.Dot( t.nI ); if( cs <= 0 ) continue; var tr = Trans( t.o, t.P, dp * (1.0 / Math.Max( dp.Len(), 1e-9 )), 0.5, true ); if( tr == null ) continue; for( int c = 0; c < 3; c++ ) f[c] += cs * sn.col[c] * sunScale * tr[c]; }
				Fix[i] = f;
			} );
			if( !hit && fxc != null ) using( var bw = new BinaryWriter( new BufferedStream( File.Create( fxc ), 1 << 20 ) ) ) { bw.Write( TX.Count ); foreach( var f in Fix ) foreach( double d in f ) bw.Write( d ); }
		}
		if( bBounce ) {
			var all = Texels2( lmv, new double[] { -1e9, -1e9, -1e9, 1e9, 1e9, 1e9 } );
			Console.WriteLine( "bounce: {0} texels to find the shooter among", all.Count );
			var tot = new double[all.Count];
			var skyL = (Environment.GetEnvironmentVariable( "NOSKY" ) == "1") ? new List<Tuple<V3, double, double[]>>() : LoadSky( a[3], a[4] );
			System.Threading.Tasks.Parallel.For( 0, all.Count, i => { var t = all[i]; double sum = 0; foreach( var sk in skyL ) { double cs = sk.Item1.Dot( t.nI ); if( cs <= 0 ) continue; if( Blockers( t.o, t.P, sk.Item1 * 10000.0, 1e-4, false ).Any() ) continue; for( int c = 0; c < 3; c++ ) sum += cs * sk.Item3[c] * 255; } tot[i] = sum; } );
			Cull = Environment.GetEnvironmentVariable( "JFIT" ) != null ? 10 : 0; for( int l = 0; l < LT.Count; l++ ) { var cc = ContribOn( LT[l], all ); for( int i = 0; i < all.Count; i++ ) if( cc[i] != null ) tot[i] += cc[i][0] + cc[i][1] + cc[i][2]; }
			Cull = 0; var idxs = Enumerable.Range( 0, all.Count ).OrderByDescending( i => tot[i] ).Take( nCand ).ToList();
			TT = idxs.Select( i => all[i] ).ToList();
			Console.WriteLine( "bounce: hottest texel ({0:F2},{1:F2},{2:F2}) sum {3:F0}; candidate {4} at {5:F0}", TT[0].P.x, TT[0].P.y, TT[0].P.z, tot[idxs[0]], nCand, tot[idxs[idxs.Count - 1]] );
			FixT = new double[TT.Count][];
			System.Threading.Tasks.Parallel.For( 0, TT.Count, i => { var t = TT[i]; var f = new double[3]; foreach( var sk in skyL ) { double cs = sk.Item1.Dot( t.nI ); if( cs <= 0 ) continue; if( Blockers( t.o, t.P, sk.Item1 * 10000.0, 1e-4, false ).Any() ) continue; for( int c = 0; c < 3; c++ ) f[c] += cs * sk.Item3[c] * 255; } FixT[i] = f; } );
			ConT = new float[LT.Count][][];
		}
		Con = new float[LT.Count][][];
		for( int l = 0; l < LT.Count; l++ ) Con[l] = Contrib( LT[l] );
		Base = Final( amb );
		if( Environment.GetEnvironmentVariable( "JFIT" ) != null ) { JFit( Environment.GetEnvironmentVariable( "JFIT" ), amb, sLtFile ); return 0; }
		if( Environment.GetEnvironmentVariable( "NNFIT" ) != null ) { NNFit( Environment.GetEnvironmentVariable( "NNFIT" ), amb ); return 0; }
		if( Environment.GetEnvironmentVariable( "PERLIGHT" ) != null ) {	// PERLIGHT=x,y,z,r[,ymin]: object-vertex samples within r of the point: mean per-light direct, fixed (sky/suns) and bounce terms (we06x)...
			var q = Environment.GetEnvironmentVariable( "PERLIGHT" ).Split( ',' ).Select( D2 ).ToArray(); V3 Q = new V3( q[0], q[1], q[2] ); double ymin = q.Length > 4 ? q[4] : -1e9;
			var sel = new List<int>(); for( int i = 0; i < TX.Count; i++ ) if( Grp[i] == 3 && (TX[i].P - Q).Len() < q[3] && TX[i].P.y >= ymin ) sel.Add( i );
			float[] fv; FvCache.TryGetValue( Shooter, out fv );
			Console.WriteLine( "PERLIGHT {0} samples; shooter {1} at ({2:F2},{3:F2},{4:F2}) radiance {5:F0}/{6:F0}/{7:F0}", sel.Count, Shooter, Shooter >= 0 ? TT[Shooter].P.x : 0, Shooter >= 0 ? TT[Shooter].P.y : 0, Shooter >= 0 ? TT[Shooter].P.z : 0, ShRad[0], ShRad[1], ShRad[2] );
			var mr = new double[3]; var mo = new double[3]; var mb = new double[3]; var mf = new double[3]; var mbo = new double[3];
			foreach( int i in sel ) for( int c = 0; c < 3; c++ ) { mr[c] += Ret[i][c] / sel.Count; mo[c] += Ours[i][c] / sel.Count; mb[c] += Base[i][c] / sel.Count; if( Fix != null && Fix[i] != null ) mf[c] += Fix[i][c] / sel.Count; if( fv != null ) mbo[c] += fv[i] * ShRad[c] / sel.Count; }
			Console.WriteLine( string.Format( IC, "  mean retail {0:F1}/{1:F1}/{2:F1} pasm {3:F1}/{4:F1}/{5:F1} sim {6:F1}/{7:F1}/{8:F1} fixed {9:F1}/{10:F1}/{11:F1} bounce {12:F2}/{13:F2}/{14:F2}", mr[0], mr[1], mr[2], mo[0], mo[1], mo[2], mb[0], mb[1], mb[2], mf[0], mf[1], mf[2], mbo[0], mbo[1], mbo[2] ) );
			var rows = new List<Tuple<double, string>>();
			for( int l = 0; l < LT.Count; l++ ) { var m = new double[3]; foreach( int i in sel ) { var cc = Con[l][i]; if( cc != null ) for( int c = 0; c < 3; c++ ) m[c] += cc[c] / sel.Count; } double tot = m[0] + m[1] + m[2]; if( tot > 0.05 ) rows.Add( Tuple.Create( tot, string.Format( IC, "  {0,-12} ty {1} at ({2:F2},{3:F2},{4:F2}) str {5:F4}: {6:F2}/{7:F2}/{8:F2}", LT[l].name, LT[l].ty, LT[l].p.x, LT[l].p.y, LT[l].p.z, LT[l].col.Max(), m[0], m[1], m[2] ) ) ); }
			foreach( var r in rows.OrderByDescending( z => z.Item1 ) ) Console.WriteLine( r.Item2 );
			return 0;
		}
		if( Environment.GetEnvironmentVariable( "DIAG" ) != null ) {
			var q = Environment.GetEnvironmentVariable( "DIAG" ).Split( ',' ).Select( D2 ).ToArray(); V3 Q = new V3( q[0], q[1], q[2] );
			int bi = 0; double bd = 1e9; for( int i = 0; i < TX.Count; i++ ) { double d = (TX[i].P - Q).Len(); if( d < bd ) { bd = d; bi = i; } } var dt = Environment.GetEnvironmentVariable( "DIAGT" ); if( dt != null ) { var q2 = dt.Split( ',' ).Select( int.Parse ).ToArray(); for( int i = 0; i < TX.Count; i++ ) if( TX[i].lb == q2[0] && TX[i].x == q2[1] && TX[i].y == q2[2] && TX[i].o >= 0 ) { bi = i; break; } }
			var t = TX[bi]; Console.WriteLine( "DIAG sample {0} tex " + TX[bi].lb + "," + TX[bi].x + "," + TX[bi].y + " outd " + TX[bi].outd.ToString( "F2", IC ) + " at ({1:F2},{2:F2},{3:F2}) n ({4:F2},{5:F2},{6:F2}) o {7} ours {8}/{9}/{10} sim {11:F0}/{12:F0}/{13:F0}", bi, t.P.x, t.P.y, t.P.z, t.nI.x, t.nI.y, t.nI.z, t.o, Ours[bi][0], Ours[bi][1], Ours[bi][2], Base[bi][0], Base[bi][1], Base[bi][2] );
			{ var SkyD = LoadSky( a[3], a[4] ); var bt = new Dictionary<string, int>(); int nb = 0, nv = 0;
				foreach( var sk in SkyD ) { double cs = sk.Item1.Dot( t.nI ); if( cs <= 0 ) continue; nv++; var bl = Blockers( t.o, t.P, sk.Item1 * 10000.0, 1e-4, false ).Take( 1 ).ToList(); if( bl.Count > 0 ) { nb++; string k = bl[0] < L.Count ? W[L[bl[0]][0]].tex + " fl" + W[L[bl[0]][0]].fl : "object"; int c0; bt.TryGetValue( k, out c0 ); bt[k] = c0 + 1; } }
				Console.WriteLine( "  sky: {0} directions face the texel, {1} blocked by: {2}", nv, nb, string.Join( ", ", bt.Select( kv => kv.Key + " x" + kv.Value ) ) ); }
			for( int l = 0; l < LT.Count; l++ ) { var Lt = LT[l]; if( Lt.ty == 2 ) continue; V3 V = Lt.p - t.P; double d = V.Len(); double F = V.Dot( t.nI ) / d / (Math.PI * d * d); double un = Math.Max( 0, F ) * Lt.I * Lt.col.Max() * Scale; if( un < 2 ) continue;
				var bl = Blockers( t.o, t.P, V, 0.001, false ).Take( 2 ).ToList(); bool inbox = Math.Abs( V.x ) < Lt.Box && Math.Abs( V.y ) < Lt.Box && Math.Abs( V.z ) < Lt.Box;
				foreach( int b in bl ) if( b < L.Count ) Console.WriteLine( "    blk {0} walk {1} back {2} fl 0x{3:x} two {4} c {5} slots {6} nm {7}", b, L[b][0], L[b][1], W[L[b][0]].fl, W[L[b][0]].two, string.Join( " ", C[b].Select( v => "(" + v.x.ToString( "R", IC ) + "," + v.y.ToString( "R", IC ) + "," + v.z.ToString( "R", IC ) + ")" ) ), string.Join( ",", Slot[b] ), Nm[b] );
					Console.WriteLine( "  {0,-12} d {1,6:F1} unoccl {2,6:F0} inbox {3} blockers {4}", Lt.name, d, un, inbox, string.Join( " ", bl.Select( b => b + ":" + (b < L.Count ? W[L[b][0]].tex : "obj") + "@(" + ((C[b][0].x + C[b][1].x + C[b][2].x) / 3).ToString( "F1", IC ) + "," + ((C[b][0].y + C[b][1].y + C[b][2].y) / 3).ToString( "F1", IC ) + "," + ((C[b][0].z + C[b][1].z + C[b][2].z) / 3).ToString( "F1", IC ) + ")" ) ) ); }
		}
		if( Environment.GetEnvironmentVariable( "EXPLAIN2" ) != null ) Explain2( Environment.GetEnvironmentVariable( "EXPLAIN2" ) );
		if( Environment.GetEnvironmentVariable( "EXPLAIN" ) != null ) Explain( Environment.GetEnvironmentVariable( "EXPLAIN" ) );
		Groups( "installed", Base );
		double e0 = Err( Base, amb ); Console.WriteLine( "installed: weighted err {0:F3} (triangles {1}, vertex samples {3}), ours-retail {2:F3}", e0, cnt.Count, ErrOurs(), nt - nTri );
		if( Environment.GetEnvironmentVariable( "PRED" ) != null ) {	// PRED=<data file>,...: the simulator's prediction of each variant (same names; place, colour, strength taken)...
			var keepC = Con.ToArray(); var keepL = LT.Select( q => new { p = q.p, col = q.col.ToArray(), I = q.I, d = q.d } ).ToList();
			foreach( string vf in Environment.GetEnvironmentVariable( "PRED" ).Split( ',' ) ) {
				var vl = LoadDataLights( vf ); int nch = 0;
				for( int l = 0; l < LT.Count; l++ ) { var q = vl.FirstOrDefault( v => v.name == LT[l].name ); if( q == null ) continue; if( (q.p - LT[l].p).Len() > 1e-6 || Math.Abs( q.col.Max() - LT[l].col.Max() ) > 1e-9 || Math.Abs( q.I - LT[l].I ) > 1e-9 ) { LT[l].p = q.p; LT[l].col = q.col.ToArray(); LT[l].I = q.I; LT[l].d = q.d; Con[l] = Contrib( LT[l] ); nch++; } }
				Console.WriteLine( "variant {0}: {1} lights changed", vf, nch ); Groups( "variant " + vf, Final( amb ) ); Console.WriteLine( "variant {0}: weighted err {1:F4}", vf, Err( Final( amb ), amb ) );
				for( int l = 0; l < LT.Count; l++ ) { LT[l].p = keepL[l].p; LT[l].col = keepL[l].col.ToArray(); LT[l].I = keepL[l].I; LT[l].d = keepL[l].d; Con[l] = keepC[l]; }
			}
			return 0;
		}
		var fidx = free.Select( nm => LT.FindIndex( q => q.name == nm ) ).ToList();
		if( fidx.Any( q => q < 0 ) ) { Console.WriteLine( "unknown free light" ); return 1; }
		double cur = e0; foreach( int l in fidx ) { Orig[l] = LT[l].p; OrigS[l] = LT[l].col.Max(); } if( Environment.GetEnvironmentVariable( "ORIGFROM" ) != null ) { var ol = LoadDataLights( Environment.GetEnvironmentVariable( "ORIGFROM" ) ); foreach( int l in fidx ) { var q = ol.FirstOrDefault( v => v.name == LT[l].name ); if( q != null ) { Orig[l] = q.p; OrigS[l] = q.col.Max(); } } Console.WriteLine( "move / strength limits from {0}", Environment.GetEnvironmentVariable( "ORIGFROM" ) ); }
		for( int it = 0; it < iters; it++ ) {
			double st = step0 / (1 << Math.Min( it, 3 ));
			foreach( int l in fidx ) {
				var Lt = LT[l];
				// moves: x, y, z +-st; strength x(1 +- 0.1/(it+1))...
				var tries = new List<Action<Light, int>>();
				for( int ax = 0; bXYZ && ax < 3; ax++ ) for( int sg = -1; sg <= 1; sg += 2 ) { int ax_ = ax, sg_ = sg; tries.Add( ( q, u ) => q.p = Add( q.p, ax_, u * sg_ * st ) ); }
				if( bStr ) for( int sg = -1; sg <= 1; sg += 2 ) { int sg_ = sg; double f = 1 + sg_ * 0.12 / (it + 1); tries.Add( ( q, u ) => q.col = q.col.Select( c => u > 0 ? c * f : c / f ).ToArray() ); }
				foreach( var tr in tries ) {
					while( true ) {
						var oldp = Lt.p; var oldc = Lt.col.ToArray(); var oldC = Con[l];
						tr( Lt, 1 );
						if( MinDist( Lt.p ) < Clr || (Lt.p - Orig[l]).Len() > MaxMove || Lt.col.Max() < MinStr * OrigS[l] || Lt.col.Max() > MaxStr * OrigS[l] ) { Lt.p = oldp; Lt.col = oldc; break; }
						Con[l] = Contrib( Lt ); var F = Final( amb ); double e = Err( F, amb );
						if( e < cur - 1e-6 ) { cur = e; Console.WriteLine( "  it {0} {1} -> ({2:F2},{3:F2},{4:F2}) str x{5:F3}: {6:F3}", it, Lt.name, Lt.p.x, Lt.p.y, Lt.p.z, Lt.col.Max(), e ); }
						else { Lt.p = oldp; Lt.col = oldc; Con[l] = oldC; break; }
					}
				}
			}
			Console.WriteLine( "iteration {0}: {1:F3}", it, cur );
		}
		using( var f = new StreamWriter( a[5] + "_lights.txt" ) ) foreach( int l in fidx ) { var q = LT[l]; double s = q.col.Max(); f.WriteLine( string.Format( IC, "{0} {1} {2:F3} {3:F3} {4:F3} 0 0 0 {5:F3} {6:F4} {7:F4} {8:F4} {9:F5}", q.name, q.ty, q.p.x, q.p.y, q.p.z, q.r, q.col[0] / s, q.col[1] / s, q.col[2] / s, s ) ); }
		var Fn = Final( amb ); Groups( "result", Fn );
		using( var f = new StreamWriter( a[5] + "_tex.csv" ) ) {
			f.WriteLine( "o,walk,x,y,z,in,w,oR,oG,oB,pR,pG,pB,rR,rG,rB,sR,sG,sB,lb,tx,ty,rawR,rawG,rawB" );
			for( int i = 0; i < nt; i++ ) { var t = TX[i]; var p = Pred( Fn, i ); f.WriteLine( string.Format( IC, "{0},{1},{2:F3},{3:F3},{4:F3},{5},{6:F4},{7},{8},{9},{10:F0},{11:F0},{12:F0},{13},{14},{15}", t.o, t.o >= 0 ? L[t.o][0] : -1, t.P.x, t.P.y, t.P.z, Inside[i] ? 1 : 0, Wt[i], Ours[i][0], Ours[i][1], Ours[i][2], p[0], p[1], p[2], Ret[i][0], Ret[i][1], Ret[i][2] ) + string.Format( IC, ",{0:F0},{1:F0},{2:F0},{3},{4},{5},{6:F1},{7:F1},{8:F1}", Base[i][0], Base[i][1], Base[i][2], t.lb, t.x, t.y, LastRaw[i][0], LastRaw[i][1], LastRaw[i][2] ) ); }
		}
		return 0;
	}
	// EXPLAIN=<csv lb,tx,ty,dR,dG,dB (pasm - sim)>: for each listed texel, the blocked lights whose unoccluded contribution matches the difference
	// (within 35%, or the best one), counted by first blocker triangle...
	// EXPLAIN2=<csv lb,tx,ty,...>: per listed texel, every light's unoccluded contribution (R,G,B) and its transmission in the simulator...
	static void Explain2( string fn ) {
		var at = new Dictionary<long, int>(); for( int i = 0; i < TX.Count; i++ ) if( TX[i].o >= 0 ) at[Key( TX[i].lb, TX[i].x, TX[i].y )] = i;
		using( var w = new StreamWriter( fn + ".ex2.csv" ) ) {
			w.WriteLine( "lb,tx,ty,o,light,cR,cG,cB,tR,tG,tB,nblk,blk" );
			foreach( string ln in File.ReadLines( fn ) ) {
				var p = ln.Split( ',' ); if( p[0] == "lb" ) continue; int lb = int.Parse( p[0] ), x = int.Parse( p[1] ), y = int.Parse( p[2] );
				int i; if( !at.TryGetValue( Key( lb, x, y ), out i ) ) continue; var t = TX[i];
				for( int l = 0; l < LT.Count; l++ ) { var Lt = LT[l]; if( Lt.ty == 2 ) continue; V3 V = Lt.p - t.P; double bx = Lt.Box; if( !(Math.Abs( V.x ) < bx && Math.Abs( V.y ) < bx && Math.Abs( V.z ) < bx) ) continue; double d = V.Len(); V3 Vu = V * (1 / d);
					double F = Vu.Dot( t.nI ) / (Math.PI * d * d); if( Lt.ty == 0 ) { double fas = -Vu.Dot( Lt.d ); F *= fas <= 0 ? 0 : Math.Max( 0, Math.Min( 1, (fas - Lt.cout) / Math.Max( Lt.cin - Lt.cout, 1e-6 ) ) ); } if( F <= 0 ) continue;
					var bl = Blockers( t.o, t.P, V, 0.001, false ).ToList(); var tr = Trans( t.o, t.P, V, 0.001, false ) ?? new double[3];
					w.WriteLine( string.Format( IC, "{0},{1},{2},{3},{4},{5:F3},{6:F3},{7:F3},{8:F4},{9:F4},{10:F4},{11},{12}", lb, x, y, t.o, Lt.name, F * Lt.I * Lt.col[0] * Scale, F * Lt.I * Lt.col[1] * Scale, F * Lt.I * Lt.col[2] * Scale, tr[0], tr[1], tr[2], bl.Count, string.Join( ";", bl.Select( b => b < L.Count ? b + ":" + W[L[b][0]].tex : "obj" + b ) ) ) ); }
			}
		}
	}
	// VERTSIM=<out.csv>: pasm's vertex radiosity (Radiosity.cpp Build_VertexOnly, GenerateElementMaps_Vertex, EmitLight_Vertex,
	// ApplyRadiosityToElement, HemisphereLight_Element, DispenseLight_Vertex / EmitEnergyToElement, RenderVertexColors) over the list's vertices:
	// elements merged by ElementMap::AddVertex (bucket (u32)(x*512) % 512, same normal within 0.1 and place within 0.25 per axis, first
	// match; element 0 keeps +n, the others -n), illumination 0.01, reflectance 0.95, rays with no origin triangle (no link / coplanar skip),
	// one bounce from the element with the largest radiance with pasm's sign (fA2 = -V.N) and no clamp to 1, elements on row 0 or column 0
	// of the 1024-wide map not shot (m_BrightestElem[_NUM_BELEM] read past the array: 0, 0)...
	static void VertSim( string fn, string aid, string hem, double[] amb ) {
		var ePos = new List<V3>(); var eN = new List<V3>(); var buckets = new Dictionary<uint, List<int>>();
		var vElem = new List<int[]>();	// (list tri, corner, element)
		bool bFirst = true;
		for( int k = 0; k < L.Count; k++ ) for( int c = 0; c < 3; c++ ) {
			V3 p = C[k][c], n = VN[k][c];
			uint bk = (uint)(long)(float)((float)p.x * 512f) % 512u;
			int el = -1; List<int> bl;
			if( bFirst ) { bFirst = false; el = 0; ePos.Add( p ); eN.Add( n ); buckets[bk] = new List<int> { 0 }; }
			else {
				if( !buckets.TryGetValue( bk, out bl ) ) buckets[bk] = bl = new List<int>();
				foreach( int e in bl ) { V3 sn = eN[e] * (e == 0 ? -1.0 : 1.0); /* stored: element 0 +n, others -n; VecEq(stored, n, -1) */
					V3 st = e == 0 ? eN[0] : eN[e] * -1.0;
					if( Math.Abs( -st.x - n.x ) < 0.1 && Math.Abs( -st.y - n.y ) < 0.1 && Math.Abs( -st.z - n.z ) < 0.1 && Math.Abs( ePos[e].x - p.x ) < 0.25 && Math.Abs( ePos[e].y - p.y ) < 0.25 && Math.Abs( ePos[e].z - p.z ) < 0.25 ) { el = e; break; } }
				if( el < 0 ) { el = ePos.Count; ePos.Add( p ); eN.Add( n ); bl.Add( el ); }
			}
			vElem.Add( new[] { k, c, el } );
		}
		int neW = ePos.Count;
		// OBJVTX=<objvtx csv>: the placed objects' vertices after the world's, as LightMapGen adds them (simobj, 12/03)...
		var oRows = new List<string[]>(); var oElem = new List<int>();
		string sOV = Environment.GetEnvironmentVariable( "OBJVTX" );
		if( sOV != null ) foreach( string ln in File.ReadLines( sOV ) ) {
			var q = ln.Split( ',' ); if( q[0] == "obj" ) continue;
			V3 p = new V3( (float)D2( q[4] ), (float)D2( q[5] ), (float)D2( q[6] ) ), n = new V3( (float)D2( q[7] ), (float)D2( q[8] ), (float)D2( q[9] ) );
			uint bk = (uint)(long)(float)((float)p.x * 512f) % 512u; int el = -1; List<int> bl;
			if( !buckets.TryGetValue( bk, out bl ) ) buckets[bk] = bl = new List<int>();
			foreach( int e in bl ) { V3 st = e == 0 ? eN[0] : eN[e] * -1.0;
				if( Math.Abs( -st.x - n.x ) < 0.1 && Math.Abs( -st.y - n.y ) < 0.1 && Math.Abs( -st.z - n.z ) < 0.1 && Math.Abs( ePos[e].x - p.x ) < 0.25 && Math.Abs( ePos[e].y - p.y ) < 0.25 && Math.Abs( ePos[e].z - p.z ) < 0.25 ) { el = e; break; } }
			if( el < 0 ) { el = ePos.Count; ePos.Add( p ); eN.Add( n ); bl.Add( el ); }
			oRows.Add( q ); oElem.Add( el );
		}
		int ne = ePos.Count; if( sOV != null ) Console.WriteLine( "object vertices {0}: elements {1} -> {2} ({3} merged into world elements)", oRows.Count, neW, ne, oElem.Count( e => e < neW ) ); Console.WriteLine( "vertex elements: {0} from {1} list corners", ne, vElem.Count );
		// the normal pasm lights an element with: n (outward) for all but element 0, whose stored +n acts as -n...
		var nUse = new V3[ne]; for( int e = 0; e < ne; e++ ) { double ln = eN[e].Len(); nUse[e] = ln > 0 ? eN[e] * ((e == 0 ? -1.0 : 1.0) / ln) : eN[e]; }
		var Sky = LoadSky( aid, hem ); var suns = LT.Where( q => q.ty == 2 ).ToList();
		var ill = new double[ne][]; const double Rfl = 0.95;
		bool bNoBox = Environment.GetEnvironmentVariable( "VNOBOX" ) == "1";
		System.Threading.Tasks.Parallel.For( 0, ne, e => {
			var r = new double[3]; V3 P = ePos[e], n = nUse[e];
			foreach( var Lt in LT ) {
				if( Lt.ty == 2 ) { V3 dp = Lt.d * -1; double cs = dp.Dot( n ); if( cs <= 0 ) continue; var tr = Trans( -1, P, dp * (1.0 / Math.Max( dp.Len(), 1e-9 )), 0.5, true ); if( tr == null ) continue; for( int c = 0; c < 3; c++ ) r[c] += cs * Lt.col[c] * 255 * tr[c] * Rfl; continue; }
				V3 V = Lt.p - P; double bx = Lt.Box; if( !bNoBox && !(Math.Abs( V.x ) < bx && Math.Abs( V.y ) < bx && Math.Abs( V.z ) < bx) ) continue;
				double d = V.Len(); if( d == 0 ) continue; V3 Vu = V * (1 / d); double F = Vu.Dot( n ) / (Math.PI * d * d);
				if( Lt.ty == 0 ) { double fas = -Vu.Dot( Lt.d ); F *= fas <= 0 ? 0 : Math.Max( 0, Math.Min( 1, (fas - Lt.cout) / Math.Max( Lt.cin - Lt.cout, 1e-6 ) ) ); }
				if( F <= 0 ) continue; var tr2 = Trans( -1, P, V, 0.001, false ); if( tr2 == null ) continue;
				for( int c = 0; c < 3; c++ ) r[c] += F * Lt.I * Lt.col[c] * Scale * tr2[c] * Rfl;
			}
			foreach( var sk in Sky ) { double cs = sk.Item1.Dot( n ); if( cs <= 0 ) continue; var tr = Trans( -1, P, sk.Item1 * 10000.0, 1e-4, false ); if( tr == null ) continue; for( int c = 0; c < 3; c++ ) r[c] += cs * sk.Item3[c] * 255 * tr[c] * Rfl; }
			ill[e] = r;
		} );
		// one bounce...
		var bnc = new double[ne][]; int sh = -1; double best = 0;
		int neSh = Environment.GetEnvironmentVariable( "VNOOBJSHOOT" ) == "1" ? neW : ne;	// (the old path: object elements lit but never the shooter)...
		for( int e = 0; e < neSh; e++ ) { double sm = ill[e][0] + ill[e][1] + ill[e][2]; if( sm > best ) { best = sm; sh = e; } }
		if( Environment.GetEnvironmentVariable( "VTOP" ) != null ) { foreach( int e in Enumerable.Range( 0, ne ).OrderByDescending( q => ill[q][0] + ill[q][1] + ill[q][2] ).Take( 8 ) ) Console.WriteLine( "vertex element {0} at ({1:F2},{2:F2},{3:F2}) n ({4:F2},{5:F2},{6:F2}) radiance {7:F0}/{8:F0}/{9:F0}", e, ePos[e].x, ePos[e].y, ePos[e].z, nUse[e].x, nUse[e].y, nUse[e].z, ill[e][0], ill[e][1], ill[e][2] ); }	// (we06x)...
		bool bNoB = Environment.GetEnvironmentVariable( "VNOBOUNCE" ) == "1", bSkipRow = Environment.GetEnvironmentVariable( "VNOSKIP" ) != "1";
		Console.WriteLine( "vertex shooter element {0} at ({1:F2},{2:F2},{3:F2}) n ({4:F2},{5:F2},{6:F2}) radiance {7:F0}/{8:F0}/{9:F0}", sh, ePos[sh].x, ePos[sh].y, ePos[sh].z, nUse[sh].x, nUse[sh].y, nUse[sh].z, ill[sh][0], ill[sh][1], ill[sh][2] );
		System.Threading.Tasks.Parallel.For( 0, ne, e => {
			bnc[e] = new double[3]; if( bNoB || e == sh ) return; if( bSkipRow && (e < 1024 || e % 1024 == 0) ) return;
			V3 V = ePos[sh] - ePos[e]; if( V.z == 0 ) return; double d = V.Len(); if( d == 0 ) return; V3 Vu = V * (1 / d);
			double a1 = Vu.Dot( nUse[sh] ), a2 = -Vu.Dot( nUse[e] );
			if( Environment.GetEnvironmentVariable( "VBSIGN" ) != "0" ) a2 = -a2;	// (the bakes: a facing pair is lit, as in the lightmap bounce; VBSIGN=0 = the source read literally)...
			double F = a1 * a2 / (Math.PI * d * d); if( F <= 0 ) return;
			var tr = Trans( -1, ePos[sh], (ePos[e] - ePos[sh]) * 0.99, 0.001 / 0.99, false ); if( tr == null ) return;
			for( int c = 0; c < 3; c++ ) bnc[e][c] = F * Rfl * ill[sh][c] * tr[c];
		} );
		Console.WriteLine( "vertex shooter is {0}", sh >= neW ? "an OBJECT element (" + string.Join( " ", Enumerable.Range( 0, oRows.Count ).Where( i => oElem[i] == sh ).Select( i => oRows[i][1] ).Distinct() ) + ")" : "a world element" );
		if( Environment.GetEnvironmentVariable( "OBJOUT" ) != null ) using( var w = new StreamWriter( Environment.GetEnvironmentVariable( "OBJOUT" ) ) ) {
			w.WriteLine( "obj,name,x,y,z,nx,ny,nz,el,rR,rG,rB,bR,bG,bB,tR,tG,tB" );
			for( int i = 0; i < oRows.Count; i++ ) {
				var q = oRows[i]; int e = oElem[i]; var v = new double[3]; for( int j = 0; j < 3; j++ ) v[j] = 0.01f * 255.0 + ill[e][j] + bnc[e][j];
				float fr = (float)(v[0] / 255), fg = (float)(v[1] / 255), fb = (float)(v[2] / 255); float m = (float)Math.Sqrt( fr * fr + fg * fg + fb * fb ); if( m > 2 ) { float kk = 2 / m; fr *= kk; fg *= kk; fb *= kk; }
				var f = new[] { Math.Max( fr, (float)(amb[0] / 255) ), Math.Max( fg, (float)(amb[1] / 255) ), Math.Max( fb, (float)(amb[2] / 255) ) };
				for( int j = 0; j < 3; j++ ) f[j] = Math.Min( 1f, Math.Max( 0f, f[j] + (float)D2( q[10 + j] ) ) );
				w.WriteLine( string.Format( IC, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9:F3},{10:F3},{11:F3},{12:F3},{13:F3},{14:F3},{15},{16},{17}", q[0], q[1], q[4], q[5], q[6], q[7], q[8], q[9], e, ill[e][0], ill[e][1], ill[e][2], bnc[e][0], bnc[e][1], bnc[e][2], (int)(f[0] * 255f), (int)(f[1] * 255f), (int)(f[2] * 255f) ) );
			}
		}
		using( var w = new StreamWriter( fn ) ) {
			w.WriteLine( "walk,corner,tex,x,y,z,el,rR,rG,rB,bR,bG,bB,tR,tG,tB,uR,uG,uB" );
			foreach( var q in vElem ) {
				int k = q[0], c = q[1], e = q[2]; var wt = W[L[k][0]]; if( (wt.fl & 0x80) == 0 ) continue;
				var v = new double[3]; for( int j = 0; j < 3; j++ ) v[j] = 0.01f * 255.0 + ill[e][j] + bnc[e][j];
				float fr = (float)(v[0] / 255), fg = (float)(v[1] / 255), fb = (float)(v[2] / 255); float m = (float)Math.Sqrt( fr * fr + fg * fg + fb * fb ); if( m > 2 ) { float kk = 2 / m; fr *= kk; fg *= kk; fb *= kk; }
				var f = new[] { Math.Min( 1f, Math.Max( fr, (float)(amb[0] / 255) ) ), Math.Min( 1f, Math.Max( fg, (float)(amb[1] / 255) ) ), Math.Min( 1f, Math.Max( fb, (float)(amb[2] / 255) ) ) };
				V3 p = C[k][c];
				w.WriteLine( string.Format( IC, "{0},{1},{2},{3:F3},{4:F3},{5:F3},{6},{7:F3},{8:F3},{9:F3},{10:F3},{11:F3},{12:F3},{13},{14},{15},{16},{17},{18}", L[k][0], c, wt.tex, p.x, p.y, p.z, e, ill[e][0], ill[e][1], ill[e][2], bnc[e][0], bnc[e][1], bnc[e][2],
					(int)(f[0] * 255f), (int)(f[1] * 255f), (int)(f[2] * 255f), (int)Math.Round( f[0] * 255f ), (int)Math.Round( f[1] * 255f ), (int)Math.Round( f[2] * 255f ) ) );
			}
		}
	}
	static int SharedV( int a, int b ) { int n = 0; for( int i = 0; i < 3; i++ ) for( int j = 0; j < 3; j++ ) if( (C[a][i] - C[b][j]).Len() < 0.02 ) { n++; break; } return n; }
	static void Explain( string fn ) {
		var at = new Dictionary<long, int>(); for( int i = 0; i < TX.Count; i++ ) if( TX[i].o >= 0 ) at[Key( TX[i].lb, TX[i].x, TX[i].y )] = i;
		var cnt = new Dictionary<string, int>(); int nT = 0, nExp = 0;
		using( var w = new StreamWriter( fn + ".explain.csv" ) ) {
			w.WriteLine( "lb,tx,ty,o,owalk,otex,light,dsum,csum,blk,bwalk,btex,bback,bslots,nblk,shared,fdist,u,outd" );
			foreach( string ln in File.ReadLines( fn ) ) {
				var p = ln.Split( ',' ); if( p[0] == "lb" ) continue; int lb = int.Parse( p[0] ), x = int.Parse( p[1] ), y = int.Parse( p[2] ); double dsum = D2( p[3] ) + D2( p[4] ) + D2( p[5] );
				int i; if( !at.TryGetValue( Key( lb, x, y ), out i ) ) continue; nT++; var t = TX[i];
				int bestL = -1; double bestE = 1e9, bestC = 0; List<int> bestB = null;
				for( int l = 0; l < LT.Count; l++ ) { var Lt = LT[l]; if( Lt.ty == 2 ) continue; V3 V = Lt.p - t.P; double bx = Lt.Box; if( !(Math.Abs( V.x ) < bx && Math.Abs( V.y ) < bx && Math.Abs( V.z ) < bx) ) continue; double d = V.Len(); V3 Vu = V * (1 / d);
					double F = Vu.Dot( t.nI ) / (Math.PI * d * d); if( Lt.ty == 0 ) { double fas = -Vu.Dot( Lt.d ); F *= fas <= 0 ? 0 : Math.Max( 0, Math.Min( 1, (fas - Lt.cout) / Math.Max( Lt.cin - Lt.cout, 1e-6 ) ) ); } if( F <= 0 ) continue;
					var bl = Blockers( t.o, t.P, V, 0.001, false ).ToList(); if( bl.Count == 0 ) continue;
					double cs = F * Lt.I * (Lt.col[0] + Lt.col[1] + Lt.col[2]) * Scale; double e = Math.Abs( cs - dsum ); if( e < bestE ) { bestE = e; bestL = l; bestC = cs; bestB = bl; } }
				if( bestL < 0 ) continue; bool ok = bestE < 0.35 * Math.Max( dsum, 3 ); if( !ok ) continue; nExp++;
				int b = bestB[0]; string k = b < L.Count ? b + ":" + W[L[b][0]].tex : "obj" + b; int c0; cnt.TryGetValue( LT[bestL].name + " " + k, out c0 ); cnt[LT[bestL].name + " " + k] = c0 + 1;
				w.WriteLine( string.Format( IC, "{0},{1},{2},{3},{4},{5},{6},{7:F1},{8:F1},{9},{10},{11},{12},{13},{14}", lb, x, y, t.o, L[t.o][0], W[L[t.o][0]].tex, LT[bestL].name, dsum, bestC, b, b < L.Count ? L[b][0] : -1, b < L.Count ? W[L[b][0]].tex : "obj", b < L.Count ? L[b][1] : -1, b < L.Count ? string.Join( ";", Slot[b] ) : "", bestB.Count ) + "," + SharedV( t.o, b ) + "," + (D[b] + N[b].Dot( t.P )).ToString( "F3", IC ) + "," + (-(D[b] + N[b].Dot( t.P )) / N[b].Dot( LT[bestL].p - t.P )).ToString( "F4", IC ) + "," + t.outd.ToString( "F3", IC ) );
			}
		}
		Console.WriteLine( "EXPLAIN: {0} texels, {1} explained by one blocked light", nT, nExp );
		foreach( var kv in cnt.OrderByDescending( q => q.Value ).Take( 40 ) ) Console.WriteLine( "  {0,6} {1}", kv.Value, kv.Key );
	}
	// pasm's light radius: fOOR2 = rcpss( r * r ), fRadius = rsqrtss( fOOR2 ) (LightMapGen.cpp 637, LightingSolution.cpp 776; fdx8math.inl), 500
	// when fOOR2 <= 0.00001; Intel's tables (IntelSse.cs)...
	static bool ExactR = Environment.GetEnvironmentVariable( "EXACTR" ) == "1";
	static double PasmRadius( double r ) { if( ExactR ) return r > 316.2 ? 500 : r; float rr = (float)r; float oor2 = Unpasm.IntelSse.Rcp( rr * rr ); if( !(oor2 > 0.00001f) ) return 500; return Unpasm.IntelSse.Rsqrt( oor2 ); }
	static V3 Add( V3 p, int ax, double d ) { return ax == 0 ? new V3( p.x + d, p.y, p.z ) : ax == 1 ? new V3( p.x, p.y + d, p.z ) : new V3( p.x, p.y, p.z + d ); }
	static double MinDist( V3 p ) {
		double best = 1e9;
		for( int k = 0; k < L.Count; k++ ) {
			if( !Block[k] || N[k].Len() < 0.5 ) continue;
			double dpl = Math.Abs( N[k].Dot( p ) + D[k] ); if( dpl > best ) continue;
			V3 q = p - N[k] * (N[k].Dot( p ) + D[k]); bool ins = true;
			for( int a = 0; a < 3; a++ ) { int b = (a + 1) % 3; if( (C[k][b] - C[k][a]).Cross( q - C[k][a] ).Dot( N[k] ) < 0 ) { ins = false; break; } }
			double d = ins ? dpl : 1e9;
			if( !ins ) for( int a = 0; a < 3; a++ ) { V3 A = C[k][a], B = C[k][(a + 1) % 3], e = B - A; double t = Math.Max( 0, Math.Min( 1, (p - A).Dot( e ) / Math.Max( e.Dot( e ), 1e-12 ) ) ); d = Math.Min( d, (A + e * t - p).Len() ); }
			best = Math.Min( best, d );
		}
		return best;
	}
	static float[][] Contrib( Light Lt ) { var C2 = ContribOn( Lt, TT ); if( C2 != null ) ConT[LT.IndexOf( Lt )] = C2; return ContribOn( Lt, TX ); }
	static float[][] ContribOn( Light Lt, List<Tex> set ) {
		if( set == null ) return null;
		var o = new float[set.Count][];
		System.Threading.Tasks.Parallel.For( 0, set.Count, i => {
			var t = set[i]; o[i] = null; if( Lt.ty == 2 || t.lb < 0 ) return;
			V3 V = Lt.p - t.P;
			double bx = Lt.Box; if( !(Math.Abs( V.x ) < bx && Math.Abs( V.y ) < bx && Math.Abs( V.z ) < bx) ) return;
			double d = V.Len(); if( d == 0 ) return; V3 Vu = V * (1 / d);
			double F = Vu.Dot( t.nI ) / (Math.PI * d * d);
			if( Lt.ty == 0 ) { double fas = -Vu.Dot( Lt.d ); double S = fas <= 0 ? 0 : Math.Max( 0, Math.Min( 1, (fas - Lt.cout) / Math.Max( Lt.cin - Lt.cout, 1e-6 ) ) ); F *= S; }
			if( F <= 0 ) return; if( Cull > 0 && F * Lt.I * Lt.col.Max() * Scale < Cull ) return;
			var tr = Trans( t.o, t.P, V, 0.001, false ); if( tr == null ) return;
			o[i] = new float[] { (float)(F * Lt.I * Lt.col[0] * Scale * tr[0]), (float)(F * Lt.I * Lt.col[1] * Scale * tr[1]), (float)(F * Lt.I * Lt.col[2] * Scale * tr[2]) };
		} );
		return o;
	}
	// blur matrix: rasterized texels + the texels GrowData fills from them (two rings), then the 3x3 average of nonzero...

	static double TrW = 1;
	// -trs <lmcompare -dump of the control>: each sample (lmcompare's bilinear point of a triangle, retail aRGB, control bRGB) as a prediction
	// target = control + the change of the (blurred) texels nearest to it on the same plane (up to 4 within 3 units, |n.n| > 0.8, weights 1/(d+0.1));
	// total weight TrW x the triangle count (lmcompare's RMS: every sample alike)...
	static void AddTriSamples( string fn, int nTex, int nTriW ) {
		var grid = new Dictionary<long, List<int>>(); double cs = 2.0; double rmax = Environment.GetEnvironmentVariable( "TRSR" ) != null ? D2( Environment.GetEnvironmentVariable( "TRSR" ) ) : 3; int gr = (int)Math.Ceiling( rmax / cs );
		Func<double, double, double, long> gk = ( x, y, z ) => (((long)Math.Floor( x / cs ) + 100000) << 40) ^ (((long)Math.Floor( y / cs ) + 100000) << 20) ^ ((long)Math.Floor( z / cs ) + 100000);
		bool bOut = Environment.GetEnvironmentVariable( "TRSOUT" ) != null; for( int i = 0; i < nTex; i++ ) { if( (!Inside[i] && !bOut) || TX[i].o < 0 ) continue; long k = gk( TX[i].P.x, TX[i].P.y, TX[i].P.z ); List<int> l; if( !grid.TryGetValue( k, out l ) ) grid[k] = l = new List<int>(); l.Add( i ); }
		var nw = new List<Tex>(); var ix = new List<int[]>(); var wv = new List<float[]>(); int miss = 0;
		foreach( string ln in File.ReadLines( fn ) ) {
			var p = ln.Split( ',' ); if( p[0] == "world" ) continue;
			V3 n = new V3( D2( p[1] ), D2( p[2] ), D2( p[3] ) ), P = new V3( D2( p[4] ), D2( p[5] ), D2( p[6] ) );
			var cand = new List<Tuple<double, int>>();
			for( int dx = -gr; dx <= gr; dx++ ) for( int dy = -gr; dy <= gr; dy++ ) for( int dz = -gr; dz <= gr; dz++ ) {
				List<int> l; if( !grid.TryGetValue( gk( P.x + dx * cs, P.y + dy * cs, P.z + dz * cs ), out l ) ) continue;
				foreach( int i in l ) { double d = (TX[i].P - P).Len(); if( d > rmax ) continue; if( Math.Abs( TX[i].nI.Dot( n ) ) < 0.8 * Math.Max( n.Len(), 1e-9 ) ) continue; cand.Add( Tuple.Create( d, i ) ); }
			}
			if( cand.Count == 0 ) { miss++; continue; }
			var best = cand.OrderBy( q => q.Item1 ).Take( 4 ).ToList(); double ws = best.Sum( q => 1 / (q.Item1 + 0.1) );
			var m = new Dictionary<int, double>();
			foreach( var q in best ) { double w = 1 / (q.Item1 + 0.1) / ws; for( int j = 0; j < MIdx[q.Item2].Length; j++ ) { double o; m.TryGetValue( MIdx[q.Item2][j], out o ); m[MIdx[q.Item2][j]] = o + w * MW[q.Item2][j]; } }
			var t = new Tex(); t.o = -1; t.P = P; t.nI = TX[best[0].Item2].nI; t.outd = 0;
			for( int c = 0; c < 3; c++ ) { t.ret[c] = D2( p[7 + c] ); t.ours[c] = D2( p[10 + c] ); }
			nw.Add( t ); ix.Add( m.Keys.ToArray() ); wv.Add( m.Values.Select( q => (float)q ).ToArray() );
		}
		int n0 = TX.Count, na = nw.Count; TX.AddRange( nw );
		Array.Resize( ref MIdx, n0 + na ); Array.Resize( ref MW, n0 + na ); Array.Resize( ref Grp, n0 + na ); Array.Resize( ref Wt, n0 + na ); Array.Resize( ref Inside, n0 + na ); Array.Resize( ref Ours, n0 + na ); Array.Resize( ref Ret, n0 + na );
		for( int k = 0; k < na; k++ ) { int i = n0 + k; MIdx[i] = ix[k]; MW[i] = wv[k]; Grp[i] = 4; Wt[i] = TrW * nTriW / na; Inside[i] = true; Ours[i] = nw[k].ours.ToArray(); Ret[i] = nw[k].ret.ToArray(); }
		Console.WriteLine( "lmcompare samples {0} (not placed {1}), weight {2} x {3} triangles", na, miss, TrW, nTriW );
	}
	static void BuildBlur( int nTexels ) {
		var at = new Dictionary<long, int>(); for( int i = 0; i < nTexels; i++ ) at[Key( TX[i].lb, TX[i].x, TX[i].y )] = i;
		// grown texels as combinations (here: copies) of a rasterized texel...
		var src = new Dictionary<long, int>(); foreach( var kv in at ) src[kv.Key] = kv.Value;
		int[][] nb = { new[] { -1, 0 }, new[] { 1, 0 }, new[] { 0, -1 }, new[] { 0, 1 } };
		for( int ring = 0; ring < 2; ring++ ) {
			var add = new Dictionary<long, int>();
			// pasm's loop: x outer, y inner, all reading the previous state...
			var cand = new HashSet<long>();
			foreach( var k in src.Keys ) { int lb = (int)(k >> 40), y = (int)((k >> 20) & 0xFFFFF), x = (int)(k & 0xFFFFF); foreach( var q in nb ) { long kk = Key( lb, x + q[0], y + q[1] ); if( !src.ContainsKey( kk ) ) cand.Add( kk ); } }
			foreach( long kk in cand ) { int lb = (int)(kk >> 40), y = (int)((kk >> 20) & 0xFFFFF), x = (int)(kk & 0xFFFFF); foreach( var q in nb ) { int s; if( src.TryGetValue( Key( lb, x + q[0], y + q[1] ), out s ) ) { add[kk] = s; break; } } }
			foreach( var kv in add ) src[kv.Key] = kv.Value;
		}
		GrowSrc = src;
		MIdx = new int[TX.Count][]; MW = new float[TX.Count][];
		for( int i = 0; i < TX.Count; i++ ) {
			if( i >= nTexels ) { MIdx[i] = new[] { i }; MW[i] = new[] { 1f }; continue; }
			var t = TX[i]; var l = new List<int>();
			for( int dy = -1; dy <= 1; dy++ ) for( int dx = -1; dx <= 1; dx++ ) { int s; if( src.TryGetValue( Key( t.lb, t.x + dx, t.y + dy ), out s ) ) l.Add( s ); }
			MIdx[i] = l.ToArray(); MW[i] = l.Select( q => 1.0f / l.Count ).ToArray();
		}
	}
	static long Key( int lb, int x, int y ) { return ((long)lb << 40) | ((long)y << 20) | (long)x; }
	static double[][] Final( double[] amb ) {
		int nt = TX.Count; var raw = new double[nt][];
		float[] Fv = null;
		if( TT != null ) {
			int best = -1; double bs = -1; double[] br = null;
			for( int k = 0; k < TT.Count; k++ ) { var r = new double[3]; for( int c = 0; c < 3; c++ ) r[c] = FixT[k][c]; for( int l = 0; l < LT.Count; l++ ) { var cc = ConT[l] != null ? ConT[l][k] : null; if( cc != null ) { r[0] += cc[0]; r[1] += cc[1]; r[2] += cc[2]; } } double sm = r[0] + r[1] + r[2]; if( sm > bs ) { bs = sm; best = k; br = r; } }
			if( best != Shooter ) { Shooter = best; }
			ShRad = br;
			if( !FvCache.TryGetValue( best, out Fv ) ) { Fv = ShotF( TT[best] ); FvCache[best] = Fv; Console.WriteLine( "  shooter ({0:F2},{1:F2},{2:F2}) n ({6:F2},{7:F2},{8:F2}) radiance {3:F0}/{4:F0}/{5:F0}; samples reached {9}, sum F {10:F3}", TT[best].P.x, TT[best].P.y, TT[best].P.z, br[0], br[1], br[2], TT[best].nI.x, TT[best].nI.y, TT[best].nI.z, Fv.Count( q => q > 0 ), Fv.Sum() ); }
		}
		System.IO.StreamWriter dw = null; if( Environment.GetEnvironmentVariable( "DUMPRAW" ) != null && !Dumped ) { Dumped = true; dw = new System.IO.StreamWriter( Environment.GetEnvironmentVariable( "DUMPRAW" ) ); dw.WriteLine( "lb,tx,ty,o,tR,tG,tB,fR,fG,fB,bR,bG,bB,bF,sR,sG,sB,nd,ny" ); }
			for( int i = 0; i < nt; i++ ) { if( dw != null ) { var fx = Fix != null && Fix[i] != null ? Fix[i] : new double[3]; var tt = new double[3]; var ts = new double[3]; for( int l = 0; l < LT.Count; l++ ) { var c = Con[l][i]; if( c != null ) for( int q = 0; q < 3; q++ ) { if( LT[l].ty == 0 ) ts[q] += c[q]; else tt[q] += c[q]; } } double bf = Fv != null ? Fv[i] : 0; dw.WriteLine( string.Format( IC, "{0},{1},{2},{3},{4:R},{5:R},{6:R},{7:R},{8:R},{9:R},{10:R},{11:R},{12:R},{13:R}", TX[i].lb, TX[i].x, TX[i].y, TX[i].o, tt[0], tt[1], tt[2], fx[0], fx[1], fx[2], bf * ShRad[0] * BounceMul, bf * ShRad[1] * BounceMul, bf * ShRad[2] * BounceMul, bf ) + string.Format( IC, ",{0:R},{1:R},{2:R},{3:F6},{4:F4}", ts[0], ts[1], ts[2], TX[i].o >= 0 ? TX[i].nI.Dot( N[TX[i].o] ) : 0, TX[i].nI.y ) ); }
				var s = new double[3]; if( !NoBase ) { s[0] = s[1] = s[2] = 0.01f * 255.0; } if( Fix != null && Fix[i] != null ) { s[0] += Fix[i][0]; s[1] += Fix[i][1]; s[2] += Fix[i][2]; } if( Fv != null && Fv[i] > 0 ) for( int c = 0; c < 3; c++ ) s[c] += Fv[i] * ShRad[c] * BounceMul; for( int l = 0; l < LT.Count; l++ ) { var c = Con[l][i]; if( c != null ) { s[0] += c[0]; s[1] += c[1]; s[2] += c[2]; } } if( LastLin == null ) LastLin = new double[nt][]; LastLin[i] = (double[])s.Clone(); if( !NoClamp ) Gamma( s ); raw[i] = s; }
		if( dw != null ) dw.Close();
		LastRaw = raw;
		if( !NoClamp && Environment.GetEnvironmentVariable( "EXACT" ) == "1" ) return GrowBlurExact( raw, amb );
		var F = new double[nt][];
		for( int i = 0; i < nt; i++ ) { var s = new double[3]; for( int j = 0; j < MIdx[i].Length; j++ ) for( int c = 0; c < 3; c++ ) s[c] += raw[MIdx[i][j]][c] * MW[i][j]; for( int c = 0; c < 3; c++ ) s[c] = NoClamp ? Math.Max( s[c], amb[c] ) : Math.Max( Math.Floor( s[c] ), amb[c] ); F[i] = s; }
		return F;
	}
	// NNFIT=<out prefix>: non-negative least squares on the linear light model (agent 1, 12/22): per-channel scales of the free data lamps
	// and energies of grid candidate omnis (radius 60: no reach limit inside this world), on a subsample of the texels plus every
	// vertex sample; retail's floor texels count one-sided.  NNSTEP, NNFROZEN (regex), NNCAND (file of x y z, or "grid"), NNL1 (list), NNSMAX...
	static string Env( string k, string d ) { return Environment.GetEnvironmentVariable( k ) ?? d; }
	static void NNFit( string pre, double[] amb ) {
		int nt = TX.Count; int step = int.Parse( Env( "NNSTEP", "5" ) ); var frozen = new Regex( Env( "NNFROZEN", "^wtwin|^Omni" ) ); double smax = D2( Env( "NNSMAX", "4" ) ), smin = D2( Env( "NNSMIN", "0" ) );
		double[] wg = Env( "NNW", "1,1,0.3,0.3" ).Split( ',' ).Select( D2 ).ToArray();	// by-tri, texel, world vtx, object vtx
		double[] fl = Env( "NNFLOOR", "8,24,8" ).Split( ',' ).Select( D2 ).ToArray();
		int nSat = 0; var S = new List<int>(); for( int i = 0; i < nt; i++ ) { if( !Inside[i] ) continue; if( Grp[i] == 0 ) { if( (uint)(i * 2654435761u) % (uint)step != 0 ) continue; bool sat = false; foreach( int j in MIdx[i] ) { var ll = LastLin[j]; if( ll[0] > 250 || ll[1] > 250 || ll[2] > 250 ) { sat = true; break; } } if( sat ) { nSat++; continue; } } else if( Grp[i] != 2 && Grp[i] != 3 ) continue; S.Add( i ); }
		int n = S.Count; var gs = new double[4]; var gn = new int[4]; foreach( int i in S ) { gn[Grp[i]]++; if( Grp[i] == 0 ) gs[0] += Wt[i]; }
		Console.WriteLine( "nnfit: {0} samples (texels {1}, world vtx {2}, object vtx {3}), saturated texels left out {4}", n, gn[0], gn[2], gn[3], nSat );
		var w = new double[n]; var wt = new double[n]; var k = new double[n]; var tex = new bool[n]; var p0 = new double[n * 3]; var ret = new double[n * 3];
		for( int q = 0; q < n; q++ ) { int i = S[q]; int g = Grp[i]; tex[q] = g == 0; k[q] = g == 0 ? 1 : Kv; if( g == 0 ) { wt[q] = Wt[i] / gs[0]; w[q] = wg[0] * wt[q] + wg[1] / gn[0]; } else w[q] = wg[g] / gn[g];
			for( int c = 0; c < 3; c++ ) { ret[q * 3 + c] = Ret[i][c]; if( g == 0 ) { double s = 0; for( int j = 0; j < MIdx[i].Length; j++ ) s += LastLin[MIdx[i][j]][c] * MW[i][j]; p0[q * 3 + c] = s; ret[q * 3 + c] = Ret[i][c] - Ours[i][c] + Math.Max( s, amb[c] ); } else p0[q * 3 + c] = Ours[i][c]; } }
		// existing free lamps: blurred contributions on the samples...
		var fr = new List<int>(); for( int l = 0; l < LT.Count; l++ ) if( !frozen.IsMatch( LT[l].name ) && LT[l].ty != 2 && LT[l].col.Max() > 0 ) fr.Add( l );
		var AE = new float[fr.Count][];
		System.Threading.Tasks.Parallel.For( 0, fr.Count, a => { int l = fr[a]; var o = new float[n * 3]; for( int q = 0; q < n; q++ ) { int i = S[q]; for( int j = 0; j < MIdx[i].Length; j++ ) { var cc = Con[l][MIdx[i][j]]; if( cc == null ) continue; float m = MW[i][j] * (float)k[q]; o[q * 3] += cc[0] * m; o[q * 3 + 1] += cc[1] * m; o[q * 3 + 2] += cc[2] * m; } } AE[a] = o; } );
		// candidates...
		var CP = new List<V3>(); string sc = Env( "NNCAND", "" );
		if( sc == "grid" ) { double[] rr = Env( "NNR", "0,20,40,60,80,100,112" ).Split( ',' ).Select( D2 ).ToArray(), yy = Env( "NNY", "-72,-55,-38,-20,-3,14,31,48,65,82,99,112" ).Split( ',' ).Select( D2 ).ToArray(); int naz = int.Parse( Env( "NNAZ", "12" ) );
			foreach( double r in rr ) foreach( double y in yy ) for( int a = 0; a < (r == 0 ? 1 : naz); a++ ) { double az = (a + 0.5 * (((int)(y + 1000) / 17) % 2)) * 2 * Math.PI / naz; CP.Add( new V3( r * Math.Sin( az ), y, r * Math.Cos( az ) ) ); } }
		else if( sc != "" ) foreach( string ln in File.ReadAllLines( sc ) ) { var sp = ln.Split( new[] { ' ', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries ); if( sp.Length >= 3 ) CP.Add( new V3( D2( sp[0] ), D2( sp[1] ), D2( sp[2] ) ) ); }
		CP = CP.Where( pp => MinDist( pp ) >= Clr ).ToList();
		var AC = new float[CP.Count][]; var ST = S.Select( i => TX[i] ).ToList();
		for( int a = 0; a < CP.Count; a++ ) { var Lt = new Light(); Lt.name = "c"; Lt.ty = 1; Lt.p = CP[a]; Lt.r0 = Lt.r = 60; Lt.I = 1; Lt.col = new double[] { 1, 1, 1 }; Lt.I = 60; var cc = ContribOn( Lt, ST ); var o = new float[n]; double sm = 0; for( int q = 0; q < n; q++ ) if( cc[q] != null ) { o[q] = cc[q][0] / 60 * (float)k[q]; sm += o[q]; } AC[a] = sm > 0 ? o : null; }
		{ var keep = Enumerable.Range( 0, CP.Count ).Where( a => AC[a] != null ).ToList(); CP = keep.Select( a => CP[a] ).ToList(); AC = keep.Select( a => AC[a] ).ToArray(); }
		Console.WriteLine( "nnfit: free lamps {0}, candidates {1}", fr.Count, CP.Count );
		int ne = fr.Count, nc = CP.Count; var sE = new double[ne * 3]; for( int i = 0; i < sE.Length; i++ ) sE[i] = 1; var eC = new double[nc * 3];
		var p = (double[])p0.Clone();
		Func<string, double[]> report = tag => { var se = new double[4]; var sw = new double[4]; for( int q = 0; q < n; q++ ) { double s = 0; for( int c = 0; c < 3; c++ ) { double v = p[q * 3 + c], r = ret[q * 3 + c], e; if( tex[q] ) { e = r <= amb[c] + 0.5 ? Math.Max( 0, v - amb[c] ) : Math.Max( v, amb[c] ) - r; } else e = Math.Max( 0, Math.Min( 255, v ) ) - r; s += e * e; } int g = Grp[S[q]]; if( g == 0 ) { se[0] += wt[q] * s / 3; sw[0] += wt[q]; se[1] += s / 3; sw[1] += 1; } else { se[g] += s / 3; sw[g] += 1; } }
			var o = Enumerable.Range( 0, 4 ).Select( g => Math.Sqrt( se[g] / Math.Max( sw[g], 1e-9 ) ) ).ToArray(); Console.WriteLine( "nnfit {0}: by-tri {1:F3}, texels {2:F3}, world vtx {3:F3}, object vtx {4:F3}", tag, o[0], o[1], o[2], o[3] ); return o; };
		report( "start" );
		int passes = int.Parse( Env( "NNPASS", "60" ) ); bool bEx = Env( "NNEXIST", "1" ) == "1";
		foreach( string sl in Env( "NNL1", "0" ).Split( ',' ) ) {
			double lam = D2( sl );
			for( int it = 0; it < passes; it++ ) {
				System.Threading.Tasks.Parallel.For( 0, 3, c => {
					for( int a = 0; a < ne + nc; a++ ) {
						bool ex = a < ne; if( ex && !bEx ) continue; float[] A = ex ? AE[a] : AC[a - ne]; int st = ex ? 3 : 1, of = ex ? c : 0; double g = 0, H = 0;
						for( int q = 0; q < n; q++ ) { double av = A[q * st + of]; if( av == 0 ) continue; double v = p[q * 3 + c], r = ret[q * 3 + c], e; if( tex[q] && r <= amb[c] + 0.5 ) { if( v <= amb[c] ) continue; e = v - amb[c]; } else e = v - r; g += w[q] * e * av; H += w[q] * av * av; }
						if( H <= 0 ) continue; double cur = ex ? sE[a * 3 + c] : eC[(a - ne) * 3 + c]; double nv = cur - (g + (ex ? 0 : lam)) / H; nv = ex ? Math.Max( smin, Math.Min( smax, nv ) ) : Math.Max( 0, nv ); double d = nv - cur; if( d == 0 ) continue;
						if( ex ) sE[a * 3 + c] = nv; else eC[(a - ne) * 3 + c] = nv;
						for( int q = 0; q < n; q++ ) { double av = A[q * st + of]; if( av != 0 ) p[q * 3 + c] += d * av; }
					}
				} );
				if( it % 10 == 9 || it == passes - 1 ) { int nz = 0; for( int a = 0; a < nc; a++ ) if( eC[a * 3] + eC[a * 3 + 1] + eC[a * 3 + 2] > 0.5 ) nz++; report( "l1 " + sl + " pass " + (it + 1) + " new " + nz ); }
			}
			using( var f = new StreamWriter( pre + "_" + sl + ".txt" ) ) {
				for( int a = 0; a < ne; a++ ) { var q = LT[fr[a]]; f.WriteLine( string.Format( IC, "S {0} {1:F4} {2:F4} {3:F4}", q.name, sE[a * 3], sE[a * 3 + 1], sE[a * 3 + 2] ) ); }
				for( int a = 0; a < nc; a++ ) { double m = Math.Max( eC[a * 3], Math.Max( eC[a * 3 + 1], eC[a * 3 + 2] ) ); if( m < 0.5 ) continue; f.WriteLine( string.Format( IC, "N {0:F3} {1:F3} {2:F3} {3:F3} {4:F3} {5:F3}", CP[a].x, CP[a].y, CP[a].z, eC[a * 3], eC[a * 3 + 1], eC[a * 3 + 2] ) ); }
			}
		}
	}
	// JFIT=<out prefix> (agent L1, 12/23): joint refit of the free data lamps' colours and places, after the cloud fitter's levelfit2: every round
	// linearises (three colour scales, three moves by central differences) on a sample of the texels, lmcompare's samples (-trs) and every world
	// and object vertex; bounded least squares; then each lamp takes the best of several exact options (full, half, colour only, move only, none) by
	// coordinate descent.  Everything is measured as pasm's bake + the simulator's change.  JW = weights by-tri,texels,world vtx,object vtx...
	static int RowId = 0; static double ShSum = 0; static double Cull = 0; static Dictionary<long, int> GrowSrc;
	// lmcompare's / score.py's own samples: four points a triangle, bilinear in our lightmap (every tap a blurred texel, grown ones included)...
	static void AddLmvSamples( Lmv m ) {
		double[][] B4 = { new[] { 1 / 3.0, 1 / 3.0, 1 / 3.0 }, new[] { 2 / 3.0, 1 / 6.0, 1 / 6.0 }, new[] { 1 / 6.0, 2 / 3.0, 1 / 6.0 }, new[] { 1 / 6.0, 1 / 6.0, 2 / 3.0 } };
		var nw = new List<Tex>(); var ix = new List<int[]>(); var wv = new List<float[]>(); int miss = 0;
		for( int ti = 0; ti < m.tri.Count; ti++ ) { var f = m.tri[ti]; int la = m.lm[ti][0], lb = m.lm[ti][1];
			foreach( var b in B4 ) { var t = new Tex(); t.o = -1; t.lb = -1 - m.lm[ti][0]; t.x = ti; t.P = new V3( b[0] * f[3] + b[1] * f[6] + b[2] * f[9], b[0] * f[4] + b[1] * f[7] + b[2] * f[10], b[0] * f[5] + b[1] * f[8] + b[2] * f[11] ); t.nI = new V3( f[0], f[1], f[2] ); var mm = new Dictionary<int, double>(); double lost = 0;
				for( int sd = 0; sd < 2; sd++ ) { int lx = sd == 0 ? la : lb, uo = sd == 0 ? 12 : 18, Wd = m.size[lx][0], Hd = m.size[lx][1]; double u = (b[0] * f[uo] + b[1] * f[uo + 2] + b[2] * f[uo + 4]) * Wd - .5, v = (b[0] * f[uo + 1] + b[1] * f[uo + 3] + b[2] * f[uo + 5]) * Hd - .5; int x0 = (int)Math.Floor( u ), y0 = (int)Math.Floor( v ); double fx = u - x0, fy = v - y0;
					for( int dy = 0; dy < 2; dy++ ) for( int dx = 0; dx < 2; dx++ ) { double w = (dx == 1 ? fx : 1 - fx) * (dy == 1 ? fy : 1 - fy); if( w <= 0 ) continue; int px = Math.Max( 0, Math.Min( Wd - 1, x0 + dx ) ), py = Math.Max( 0, Math.Min( Hd - 1, y0 + dy ) ); for( int c = 0; c < 3; c++ ) { double q = w * m.img[lx][(py * Wd + px) * 3 + c]; if( sd == 0 ) t.ret[c] += q; else t.ours[c] += q; }
						if( sd == 1 ) { var l = new List<int>(); int s0; if( GrowSrc.TryGetValue( Key( lb, px, py ), out s0 ) ) for( int j = -1; j <= 1; j++ ) for( int i = -1; i <= 1; i++ ) { int s; if( GrowSrc.TryGetValue( Key( lb, px + i, py + j ), out s ) ) l.Add( s ); } if( l.Count == 0 ) lost += w; foreach( int s in l ) { double o; mm.TryGetValue( s, out o ); mm[s] = o + w / l.Count; } } } }
				if( lost > 0.3 || mm.Count == 0 ) { miss++; continue; } nw.Add( t ); ix.Add( mm.Keys.ToArray() ); wv.Add( mm.Values.Select( q => (float)q ).ToArray() ); } }
		int n0 = TX.Count, na = nw.Count; TX.AddRange( nw );
		Array.Resize( ref MIdx, n0 + na ); Array.Resize( ref MW, n0 + na ); Array.Resize( ref Grp, n0 + na ); Array.Resize( ref Wt, n0 + na ); Array.Resize( ref Inside, n0 + na ); Array.Resize( ref Ours, n0 + na ); Array.Resize( ref Ret, n0 + na );
		for( int k = 0; k < na; k++ ) { int i = n0 + k; MIdx[i] = ix[k]; MW[i] = wv[k]; Grp[i] = 4; Wt[i] = 1; Inside[i] = true; Ours[i] = nw[k].ours.ToArray(); Ret[i] = nw[k].ret.ToArray(); }
		Console.WriteLine( "lmv samples {0} (taps outside the walk's texels: {1})", na, miss );
	}
	// only the rows the fit uses and the raw texels under them stay in TX (Grp 1 = a support texel, no row)...
	static bool InBlock( Tex t, int blk ) { uint h = (uint)((t.x >> 3) * 73856093 ^ (t.y >> 3) * 19349663 ^ t.lb * 83492791); h ^= h >> 13; h *= 2654435761u; h ^= h >> 16; return h % (uint)blk == 0; }
	static void Prune( int blk ) {
		int nt = TX.Count; var row = new bool[nt]; var keep = new bool[nt]; for( int i = 0; i < nt; i++ ) { row[i] = Grp[i] != 0 && Grp[i] != 1 || Grp[i] == 0 && Inside[i] && InBlock( TX[i], blk ); if( row[i] ) { if( Grp[i] != 4 ) keep[i] = true; foreach( int j in MIdx[i] ) keep[j] = true; if( Grp[i] == 4 ) keep[i] = true; } }
		var nx = new int[nt]; var K = new List<int>(); for( int i = 0; i < nt; i++ ) if( keep[i] ) { nx[i] = K.Count; K.Add( i ); }
		var g = K.Select( i => row[i] ? Grp[i] : 1 ).ToArray(); MIdx = K.Select( i => row[i] ? MIdx[i].Select( j => nx[j] ).ToArray() : new int[0] ).ToArray(); MW = K.Select( i => row[i] ? MW[i] : new float[0] ).ToArray(); Wt = K.Select( i => Wt[i] ).ToArray(); Inside = K.Select( i => Inside[i] ).ToArray(); Ours = K.Select( i => Ours[i] ).ToArray(); Ret = K.Select( i => Ret[i] ).ToArray(); TX = K.Select( i => TX[i] ).ToList(); Grp = g;
		Console.WriteLine( "pruned: {0} -> {1} samples", nt, TX.Count );
	}
	static void JFit( string pre, double[] amb, string sData ) {
		int nt = TX.Count; var frozen = new Regex( Env( "JFROZEN", "^wtwin|^Omni|^Dyn" ) ); Regex fixC = Env( "JFIXC", "" ) == "" ? null : new Regex( Env( "JFIXC", "" ) ); int rounds = int.Parse( Env( "JROUNDS", "4" ) ), blk = int.Parse( Env( "JBLK", "5" ) ); double[] wg = Env( "JW", "1,0.5,0.5,0.5" ).Split( ',' ).Select( D2 ).ToArray();
		double sm = D2( Env( "JS", "0.3" ) ), mm = D2( Env( "JM", "0.6" ) ), totMove = D2( Env( "JMAX", "6" ) ), totS = D2( Env( "JSMAX", "2.5" ) ), rid = D2( Env( "JRIDGE", "0.02" ) );
		// rows: 8 x 8 texel blocks, one in <blk>...
		var S = new List<int>(); bool bTrs = Grp.Any( g => g == 4 );
		for( int i = 0; i < nt; i++ ) { if( Grp[i] == 1 ) continue; if( Grp[i] == 0 ) { if( !Inside[i] ) continue; if( !InBlock( TX[i], blk ) ) continue; } S.Add( i ); }
		int n = S.Count; var uix = new Dictionary<int, int>(); var U = new List<int>(); var RI = new int[n][]; for( int q = 0; q < n; q++ ) { var m = MIdx[S[q]]; RI[q] = new int[m.Length]; for( int j = 0; j < m.Length; j++ ) { int u; if( !uix.TryGetValue( m[j], out u ) ) { u = U.Count; uix[m[j]] = u; U.Add( m[j] ); } RI[q][j] = u; } }
		int nu = U.Count; var UT = U.Select( i => TX[i] ).ToList(); int nl0 = LT.Count; string sStart = Environment.GetEnvironmentVariable( "JSTART" ); List<Light> sl = sStart == null ? null : LoadDataLights( sStart ).Where( q => q.ty != 2 ).ToList();
		if( sl != null ) foreach( var q in sl ) if( !LT.Any( z => z.name == q.name ) && !LT.Any( z => (z.p - q.p).Len() < 1e-6 && z.ty == q.ty && Math.Abs( z.col.Max() - q.col.Max() ) < 1e-9 ) ) LT.Add( q );
		int nl = LT.Count; if( TT != null ) { Array.Resize( ref ConT, nl ); for( int l = nl0; l < nl; l++ ) ConT[l] = new float[TT.Count][]; }
		var CU = new float[nl][][]; for( int l = 0; l < nl; l++ ) CU[l] = l < nl0 ? U.Select( i => Con[l][i] ).ToArray() : new float[nu][];
		var fvU = new float[nu]; float[] fv0 = null; if( TT != null ) { FvCache.TryGetValue( Shooter, out fv0 ); for( int u = 0; u < nu; u++ ) fvU[u] = Grp[U[u]] == 2 || Grp[U[u]] == 3 ? 0 : fv0[U[u]]; }
		var gU = U.Select( i => Grp[i] == 2 || Grp[i] == 3 ? 0.95 : 1.0 ).ToArray();
		int shot0 = Shooter; Con = null; GC.Collect();
		var grp = S.Select( i => Grp[i] ).ToArray(); var gn = new int[5]; foreach( int g in grp ) gn[g]++;
		Console.WriteLine( "jfit: rows {0} (texels {1}, lmcompare {2}, world vtx {3}, object vtx {4}), raw samples {5}", n, gn[0], gn[4], gn[2], gn[3], nu );
		Func<double[]> shr = () => { var r = new double[3]; if( TT == null ) return r; int best = -1; double bs = -1; for( int k = 0; k < TT.Count; k++ ) { var x = new double[3]; for( int c = 0; c < 3; c++ ) x[c] = FixT[k][c]; for( int l = 0; l < nl; l++ ) { var cc = ConT[l] != null ? ConT[l][k] : null; if( cc != null ) for( int c = 0; c < 3; c++ ) x[c] += cc[c]; } double s = x[0] + x[1] + x[2]; if( s > bs ) { bs = s; best = k; r = x; } } if( best != Shooter ) { Shooter = best; float[] fv1; if( !FvCache.TryGetValue( best, out fv1 ) ) { fv1 = ShotF( TT[best] ); FvCache[best] = fv1; } for( int u = 0; u < nu; u++ ) fvU[u] = gU[u] < 1 ? 0 : fv1[U[u]]; Console.WriteLine( "  shooter now ({0:F1},{1:F1},{2:F1}) sum {3:F0}, shot sum F {4:F2}", TT[best].P.x, TT[best].P.y, TT[best].P.z, bs, fv1.Sum() ); } ShSum = bs; ShRad = r; return r; };
		double[][] lin = null;
		Func<double[][]> final0 = () => { var sr = shr(); lin = new double[nu][]; var rw = new double[nu][];
			System.Threading.Tasks.Parallel.For( 0, nu, u => { var s = new double[3]; int i = U[u]; for( int c = 0; c < 3; c++ ) s[c] = (NoBase ? 0 : 0.01f * 255.0) + (Fix[i] != null ? Fix[i][c] : 0) + fvU[u] * sr[c] * BounceMul; double gg = gU[u]; for( int l = 0; l < nl; l++ ) { var cc = CU[l][u]; if( cc != null ) { s[0] += cc[0] * gg; s[1] += cc[1] * gg; s[2] += cc[2] * gg; } } lin[u] = (double[])s.Clone(); Gamma( s ); rw[u] = s; } );
			var o = new double[n][]; System.Threading.Tasks.Parallel.For( 0, n, q => { var s = new double[3]; for( int j = 0; j < RI[q].Length; j++ ) for( int c = 0; c < 3; c++ ) s[c] += rw[RI[q][j]][c] * MW[S[q]][j]; bool bV = grp[q] == 2 || grp[q] == 3; for( int c = 0; c < 3; c++ ) s[c] = Math.Max( s[c], amb[c] ); o[q] = s; } ); return o; };
		// the hottest texel may be one no candidate list holds (a lamp moved close to a surface): it joins the list...
		Func<double[][]> final = () => { var r = final0(); if( TT == null ) return r; for( int tries = 0; tries < 6; tries++ ) { int bu = -1; double bs = ShSum * 1.0001; for( int u = 0; u < nu; u++ ) { if( gU[u] < 1 || UT[u].lb < 0 || UT[u].o < 0 ) continue; double z = lin[u][0] + lin[u][1] + lin[u][2] - 3 * (NoBase ? 0 : 0.01f * 255.0) - fvU[u] * ShRad.Sum() * BounceMul; if( z > bs ) { bs = z; bu = u; } } if( bu < 0 ) break;
			var one = new List<Tex> { UT[bu] }; TT.Add( UT[bu] ); Array.Resize( ref FixT, TT.Count ); FixT[TT.Count - 1] = Fix[U[bu]] ?? new double[3]; for( int l = 0; l < nl; l++ ) if( ConT[l] != null ) { var cc = ConT[l]; Array.Resize( ref cc, TT.Count ); cc[TT.Count - 1] = CU[l][bu]; ConT[l] = cc; } r = final0(); } return r; };
		var F0 = final(); var kq = grp.Select( g => g == 2 || g == 3 ? 0.95 : 1.0 ).ToArray();
		{ var bst = new Dictionary<int, int>(); Func<int, double> dv = q => { double z = 0; for( int c = 0; c < 3; c++ ) z += Math.Abs( F0[q][c] - Ours[S[q]][c] ); return z; }; for( int q = 0; q < n; q++ ) if( grp[q] == 2 ) { int o, r = TX[S[q]].y; if( !bst.TryGetValue( r, out o ) || dv( q ) < dv( o ) ) bst[r] = q; } for( int q = 0; q < n; q++ ) if( grp[q] == 2 && bst[TX[S[q]].y] != q ) { grp[q] = 1; gn[2]--; } }
		Func<double[][], double[]> meas = F => { var se = new double[4]; var sw = new double[4]; for( int q = 0; q < n; q++ ) { if( grp[q] == 1 ) continue; int i = S[q]; double s = 0; for( int c = 0; c < 3; c++ ) { double p = Math.Max( 0, Math.Min( 255, Ours[i][c] + (F[q][c] - F0[q][c]) ) ) - Ret[i][c]; s += p * p / 3; } int g = grp[q]; if( g == 4 ) { se[0] += s; sw[0]++; } else if( g == 0 ) { se[1] += s; sw[1]++; if( !bTrs ) { se[0] += s * Wt[i]; sw[0] += Wt[i]; } } else { se[g] += s; sw[g]++; } } return Enumerable.Range( 0, 4 ).Select( g => se[g] / Math.Max( sw[g], 1e-9 ) ).ToArray(); };
		var m0 = meas( F0 ); double swt = 0; for( int q = 0; q < n; q++ ) if( grp[q] == 0 ) swt += Wt[S[q]];
		var wq = new double[n]; for( int q = 0; q < n; q++ ) { int g = grp[q]; if( g == 4 ) wq[q] = wg[0] / m0[0] / gn[4]; else if( g == 0 ) wq[q] = wg[1] / m0[1] / gn[0] + (bTrs ? 0 : wg[0] / m0[0] * Wt[S[q]] / swt); else if( g == 1 ) wq[q] = 0; else wq[q] = m0[g] > 0 ? wg[g] / m0[g] / gn[g] : 0; }
		Func<double[], double> obj = m => wg[0] * m[0] / m0[0] + wg[1] * m[1] / m0[1] + (m0[2] > 0 ? wg[2] * m[2] / m0[2] : 0) + (m0[3] > 0 ? wg[3] * m[3] / m0[3] : 0);
		Func<string, double[], string> show = ( t, m ) => string.Format( IC, "jfit {0}: by-tri {1:F3}, texels {2:F3}, world vtx {3:F3}, object vtx {4:F3}; objective {5:F4}", t, Math.Sqrt( m[0] ), Math.Sqrt( m[1] ), Math.Sqrt( m[2] ), Math.Sqrt( m[3] ), obj( m ) );
		Console.WriteLine( show( "start", m0 ) );
		{ var se = new double[5]; var sb = new double[5]; for( int q = 0; q < n; q++ ) { int i = S[q]; for( int c = 0; c < 3; c++ ) { double d = F0[q][c] - Ours[i][c]; se[grp[q]] += d * d / 3; sb[grp[q]] += d / 3; } } Console.WriteLine( "jfit simulator against pasm (rms / mean): " + string.Join( ", ", new[] { 0, 4, 2, 3 }.Where( g => gn[g] > 0 ).Select( g => string.Format( IC, "group {0} {1:F2} / {2:F2}", g, Math.Sqrt( se[g] / gn[g] ), sb[g] / gn[g] ) ) ) ); }
		if( Environment.GetEnvironmentVariable( "JRIG" ) != null ) { RigScan( amb, S, RI, grp, gU, UT, CU, lin ); return; } if( Environment.GetEnvironmentVariable( "JTIE" ) != null ) { TieFit( pre, amb, S, RI, grp, wq, gU, UT, CU, lin, F0 ); return; }
		double[][] cur = F0; double bestO = obj( m0 );
		if( sl != null ) {	// the lamps of the start file in place of the base's (the base stays what pasm baked)...
			int nc = 0; for( int l = 0; l < nl; l++ ) { var q = sl.FirstOrDefault( z => z.name == LT[l].name ); if( q == null ) { if( l < nl0 && LoadDataLights( sData ).Any( z => z.name == LT[l].name ) ) { LT[l].col = new double[3]; CU[l] = new float[nu][]; if( TT != null ) ConT[l] = new float[TT.Count][]; nc++; } continue; } if( l < nl0 && (q.p - LT[l].p).Len() < 1e-6 && Math.Abs( q.col[0] - LT[l].col[0] ) + Math.Abs( q.col[1] - LT[l].col[1] ) + Math.Abs( q.col[2] - LT[l].col[2] ) < 1e-7 && Math.Abs( q.I - LT[l].I ) < 1e-6 ) continue; LT[l] = q; CU[l] = ContribOn( q, UT ); if( TT != null ) ConT[l] = ContribOn( q, TT ); nc++; }
			cur = final();
			var ms = meas( cur ); bestO = obj( ms ); Console.WriteLine( "start file: " + nc + " lamps changed" ); Console.WriteLine( show( "start file", ms ) ); sData = sStart;
		}
		var names0 = LoadDataLights( sData ).Select( q => q.name ).ToList(); var free = new List<int>(); double shs = ShRad.Sum();
		for( int l = 0; l < nl; l++ ) { if( LT[l].ty == 2 || LT[l].col.Max() <= 0 || frozen.IsMatch( LT[l].name ) || !names0.Contains( LT[l].name ) ) continue; free.Add( l ); }
		int nf = free.Count, np = nf * 6; var p0 = LT.Select( q => q.p ).ToArray(); var c0 = LT.Select( q => q.col.ToArray() ).ToArray(); var spF = LT.Select( q => 1.0 ).ToArray();
		Console.WriteLine( "jfit: free lamps {0}", nf );
		Func<float[][], bool[], int[][], float[][]> blurOn = null;
		for( int rd = 0; rd < rounds; rd++ ) {
			var t0 = DateTime.Now; final();
			var mask = new bool[nu * 3]; for( int u = 0; u < nu; u++ ) for( int c = 0; c < 3; c++ ) mask[u * 3 + c] = lin[u][c] < 254.5;
			// rows of one lamp from raw differences: row -> 3 channels...
			Func<float[][], float[][], double, Dictionary<int, float[]>> rowsOf = null; var inv = new List<int>[nu]; for( int q = 0; q < n; q++ ) for( int j = 0; j < RI[q].Length; j++ ) { if( inv[RI[q][j]] == null ) inv[RI[q][j]] = new List<int>( 4 ); inv[RI[q][j]].Add( q ); inv[RI[q][j]].Add( j ); }
			rowsOf = ( a, b, f ) => { var d = new Dictionary<int, float[]>(); for( int u = 0; u < nu; u++ ) { var x = a[u]; var y = b == null ? null : b[u]; if( x == null && y == null ) continue; if( inv[u] == null ) continue; float v0 = (float)(((x == null ? 0 : x[0]) - (y == null ? 0 : y[0])) * f), v1 = (float)(((x == null ? 0 : x[1]) - (y == null ? 0 : y[1])) * f), v2 = (float)(((x == null ? 0 : x[2]) - (y == null ? 0 : y[2])) * f); if( !mask[u * 3] ) v0 = 0; if( !mask[u * 3 + 1] ) v1 = 0; if( !mask[u * 3 + 2] ) v2 = 0; if( v0 == 0 && v1 == 0 && v2 == 0 ) continue; var il = inv[u]; for( int k = 0; k < il.Count; k += 2 ) { int q = il[k]; float w = MW[S[q]][il[k + 1]] * (float)kq[q]; float[] o; if( !d.TryGetValue( q, out o ) ) d[q] = o = new float[3]; o[0] += v0 * w; o[1] += v1 * w; o[2] += v2 * w; } } return d; };
			var hs = free.Select( l => D2( Env( "JH", "0.3" ) ) ).ToArray(); var okm = new bool[nf * 3];
			// per row: lamp index, 12 values (colour part, d/dx, d/dy, d/dz per channel)...
			var rowL = new List<int>[n]; var rowV = new List<float[]>[n]; for( int q = 0; q < n; q++ ) { rowL[q] = new List<int>(); rowV[q] = new List<float[]>(); }
			Cull = 0.4;
			for( int a = 0; a < nf; a++ ) {
				int l = free[a]; var Lt = LT[l]; var pp = Lt.p; var cols = new Dictionary<int, float[]>[4]; cols[0] = rowsOf( CU[l], null, 1 );
				for( int ax = 0; ax < 3; ax++ ) { double h = hs[a]; bool up = MinDist( Add( pp, ax, h ) ) >= Clr, dn = MinDist( Add( pp, ax, -h ) ) >= Clr; if( !up && !dn ) continue; okm[a * 3 + ax] = true; float[][] A = CU[l], B = CU[l]; if( up ) { Lt.p = Add( pp, ax, h ); A = ContribOn( Lt, UT ); } if( dn ) { Lt.p = Add( pp, ax, -h ); B = ContribOn( Lt, UT ); } Lt.p = pp; cols[ax + 1] = rowsOf( A, B, up && dn ? 0.5 : 1 ); }
				var keys = new Dictionary<int, float[]>(); for( int j = 0; j < 4; j++ ) if( cols[j] != null ) foreach( var kv in cols[j] ) { float[] v; if( !keys.TryGetValue( kv.Key, out v ) ) keys[kv.Key] = v = new float[12]; for( int c = 0; c < 3; c++ ) v[j * 3 + c] = kv.Value[c]; }
				foreach( var kv in keys ) { rowL[kv.Key].Add( a ); rowV[kv.Key].Add( kv.Value ); }
			}
			Cull = 0; Console.WriteLine( "  round {0}: derivatives {1:F0} s", rd + 1, (DateTime.Now - t0).TotalSeconds );
			var res = new double[n * 3]; for( int q = 0; q < n; q++ ) for( int c = 0; c < 3; c++ ) { int i = S[q]; res[q * 3 + c] = Math.Max( 0, Math.Min( 255, Ours[i][c] + (cur[q][c] - F0[q][c]) ) ) - Ret[i][c]; }
			var H = new double[np][]; for( int i = 0; i < np; i++ ) H[i] = new double[np]; var gr = new double[np]; object lk = new object();
			System.Threading.Tasks.Parallel.ForEach( System.Collections.Concurrent.Partitioner.Create( 0, n, Math.Max( 1, n / 24 ) ), new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, rg => { var h = new double[np * np]; var g = new double[np];
				var ip = new int[4 * nf]; var vp = new double[4 * nf];
				for( int q = rg.Item1; q < rg.Item2; q++ ) { if( rowL[q].Count == 0 || wq[q] == 0 ) continue; bool bV = grp[q] == 2 || grp[q] == 3; for( int c = 0; c < 3; c++ ) { if( cur[q][c] <= amb[c] + 0.01 ) continue; int m = 0; for( int k = 0; k < rowL[q].Count; k++ ) { int a = rowL[q][k]; var v = rowV[q][k]; if( v[c] != 0 ) { ip[m] = a * 6 + c; vp[m++] = v[c]; } for( int j = 1; j < 4; j++ ) if( v[j * 3 + c] != 0 ) { ip[m] = a * 6 + 2 + j; vp[m++] = v[j * 3 + c]; } }
					double w = wq[q] / 3, e = res[q * 3 + c]; for( int x = 0; x < m; x++ ) { double wv = w * vp[x]; g[ip[x]] += wv * e; int o = ip[x] * np; for( int y = 0; y < m; y++ ) h[o + ip[y]] += wv * vp[y]; } } }
				lock( lk ) for( int i = 0; i < np; i++ ) { gr[i] += g[i]; for( int j = 0; j < np; j++ ) H[i][j] += h[i * np + j]; } } );
			double md = 0; for( int i = 0; i < np; i++ ) md = Math.Max( md, H[i][i] );
			var lo = new double[np]; var hi = new double[np]; for( int a = 0; a < nf; a++ ) { int l = free[a]; for( int c = 0; c < 3; c++ ) { double r = c0[l][c] > 0 ? LT[l].col[c] / c0[l][c] : 1; lo[a * 6 + c] = Math.Max( -sm, 1 / totS / r - 1 ); hi[a * 6 + c] = Math.Min( sm, totS / r - 1 ); if( lo[a * 6 + c] > 0 ) lo[a * 6 + c] = 0; if( hi[a * 6 + c] < 0 ) hi[a * 6 + c] = 0; } if( fixC != null && fixC.IsMatch( LT[l].name ) ) for( int c = 0; c < 3; c++ ) lo[a * 6 + c] = hi[a * 6 + c] = 0; for( int ax = 0; ax < 3; ax++ ) if( okm[a * 3 + ax] ) { lo[a * 6 + 3 + ax] = -mm; hi[a * 6 + 3 + ax] = mm; } }
			var xs = new double[np]; var Hx = new double[np]; for( int it = 0; it < 400; it++ ) { double mc = 0; for( int i = 0; i < np; i++ ) { double d = H[i][i] * (1 + rid) + md * 1e-6; if( H[i][i] <= 0 ) continue; double nv = xs[i] - (gr[i] + Hx[i] + (H[i][i] * rid + md * 1e-6) * xs[i]) / d; nv = Math.Max( lo[i], Math.Min( hi[i], nv ) ); double dx = nv - xs[i]; if( dx == 0 ) continue; xs[i] = nv; var hi_ = H[i]; for( int j = 0; j < np; j++ ) Hx[j] += dx * hi_[j]; mc = Math.Max( mc, Math.Abs( dx ) ); } if( mc < 1e-5 ) break; }
			double lp = 0; for( int i = 0; i < np; i++ ) lp += gr[i] * xs[i] * 2 + xs[i] * Hx[i]; Console.WriteLine( string.Format( IC, "  linear model: objective {0:F4} -> {1:F4}", bestO, bestO + lp ) );
			// exact options per lamp: 0 keep, 1 full, 2 half, 3 colour only, 4 move only, 5 half colour, 6 minus half...
			double[][] fac = { new[] { 1.0, 1 }, new[] { 0.5, 0.5 }, new[] { 1.0, 0 }, new[] { 0, 1.0 }, new[] { 0.5, 0 }, new[] { 0.3, 1.0 } };
			var opC = new float[nf][][][]; var opR = new List<KeyValuePair<int, float[]>[]>[nf]; var opP = new V3[nf][]; var opL = new double[nf][][];
			for( int a = 0; a < nf; a++ ) { int l = free[a]; var Lt = LT[l]; var pp = Lt.p; var cc = Lt.col; opC[a] = new float[fac.Length][][]; opR[a] = new List<KeyValuePair<int, float[]>[]>(); opP[a] = new V3[fac.Length]; opL[a] = new double[fac.Length][]; var geo = new Dictionary<string, float[][]>();
				for( int o = 0; o < fac.Length; o++ ) { V3 np_ = pp; for( int ax = 0; ax < 3; ax++ ) np_ = Add( np_, ax, xs[a * 6 + 3 + ax] * hs[a] * fac[o][1] ); if( (np_ - p0[l]).Len() > totMove ) np_ = p0[l] + (np_ - p0[l]) * (totMove / (np_ - p0[l]).Len()); double mv = (np_ - pp).Len(); if( mv > 1e-6 && MinDist( np_ ) < Clr ) { opC[a][o] = null; opR[a].Add( null ); continue; }
					var nc = Enumerable.Range( 0, 3 ).Select( c => cc[c] * (1 + xs[a * 6 + c] * fac[o][0]) ).ToArray(); opP[a][o] = np_; opL[a][o] = nc; string gk = string.Format( IC, "{0:F5},{1:F5},{2:F5}", np_.x, np_.y, np_.z ); float[][] G; if( mv <= 1e-6 ) G = CU[l]; else if( !geo.TryGetValue( gk, out G ) ) { Lt.p = np_; Lt.col = cc; G = ContribOn( Lt, UT ); Lt.p = pp; geo[gk] = G; }
					var N2 = new float[nu][]; float[] sf = Enumerable.Range( 0, 3 ).Select( c => cc[c] > 0 ? (float)(nc[c] / cc[c]) : 1f ).ToArray(); for( int u = 0; u < nu; u++ ) if( G[u] != null ) N2[u] = new[] { G[u][0] * sf[0], G[u][1] * sf[1], G[u][2] * sf[2] }; opR[a].Add( rowsOf( N2, CU[l], 1 ).ToArray() ); if( o == 1 || true ) opC[a][o] = null; } }
			var ch = new int[nf]; for( int a = 0; a < nf; a++ ) ch[a] = -1; var e1 = (double[])res.Clone();
			Func<KeyValuePair<int, float[]>[], double, double> dobj = ( R, sg ) => { if( R == null ) return 0; double s = 0; foreach( var kv in R ) { int q = kv.Key; for( int c = 0; c < 3; c++ ) { double d = sg * kv.Value[c]; s += wq[q] / 3 * d * (2 * e1[q * 3 + c] + d); } } return s; };
			Action<KeyValuePair<int, float[]>[], double> app = ( R, sg ) => { if( R != null ) foreach( var kv in R ) for( int c = 0; c < 3; c++ ) e1[kv.Key * 3 + c] += sg * kv.Value[c]; };
			for( int a = 0; a < nf; a++ ) if( opR[a][0] != null ) { ch[a] = 0; app( opR[a][0], 1 ); }
			for( int it = 0; it < 12; it++ ) { int nc = 0; for( int a = 0; a < nf; a++ ) { if( ch[a] >= 0 ) app( opR[a][ch[a]], -1 ); int bo = -1; double bv = -1e-7; for( int o = 0; o < fac.Length; o++ ) { if( opR[a][o] == null ) continue; double v = dobj( opR[a][o], 1 ); if( v < bv ) { bv = v; bo = o; } } if( bo != ch[a] ) nc++; ch[a] = bo; if( bo >= 0 ) app( opR[a][bo], 1 ); } if( nc == 0 ) break; }
			// apply; whole-round check with the clamps, floor and bounce; undone (and the bounds halved) when it does not gain...
			var svP = LT.Select( q => q.p ).ToArray(); var svC = LT.Select( q => q.col ).ToArray(); var svU = (float[][][])CU.Clone(); var svT = TT != null ? (float[][][])ConT.Clone() : null; int nch = 0;
			for( int a = 0; a < nf; a++ ) if( ch[a] >= 0 ) { int l = free[a]; LT[l].p = opP[a][ch[a]]; LT[l].col = opL[a][ch[a]]; CU[l] = ContribOn( LT[l], UT ); if( TT != null ) ConT[l] = ContribOn( LT[l], TT ); nch++; }
			var nw = final(); var mn = meas( nw ); double on = obj( mn ); Console.WriteLine( show( "round " + (rd + 1) + " (" + nch + " lamps; options " + string.Join( "/", Enumerable.Range( -1, fac.Length + 1 ).Select( o => ch.Count( z => z == o ) ) ) + ", " + (DateTime.Now - t0).TotalSeconds.ToString( "F0" ) + " s)", mn ) );
			if( on >= bestO - 1e-5 ) { for( int l = 0; l < nl; l++ ) { LT[l].p = svP[l]; LT[l].col = svC[l]; CU[l] = svU[l]; if( TT != null ) { var cc = svT[l]; if( cc.Length < TT.Count ) { int k0 = cc.Length; Array.Resize( ref cc, TT.Count ); var ex = ContribOn( LT[l], TT.Skip( k0 ).ToList() ); for( int k = k0; k < TT.Count; k++ ) cc[k] = ex[k - k0]; } ConT[l] = cc; } } final(); sm /= 2; mm /= 2; Console.WriteLine( "  no gain: undone, bounds halved" ); if( sm < 0.03 ) break; continue; }
			cur = nw; bestO = on; using( var f = new StreamWriter( pre + "_res.csv" ) ) { f.WriteLine( "world,nx,ny,nz,px,py,pz,aR,aG,aB,bR,bG,bB" ); for( int q = 0; q < n; q++ ) if( grp[q] == 4 ) { var t = TX[S[q]]; int i = S[q]; f.WriteLine( string.Format( IC, "p,{0:F3},{1:F3},{2:F3},{3:F2},{4:F2},{5:F2},", t.nI.x, t.nI.y, t.nI.z, t.P.x, t.P.y, t.P.z ) + string.Join( ",", Enumerable.Range( 0, 3 ).Select( c => Ret[i][c].ToString( "F1", IC ) ) ) + "," + string.Join( ",", Enumerable.Range( 0, 3 ).Select( c => Math.Max( 0, Math.Min( 255, Ours[i][c] + nw[q][c] - F0[q][c] ) ).ToString( "F1", IC ) ) ) ); } } WriteData( sData, pre + "_r" + (rd + 1) + ".txt", p0, c0 );
		}
	}
	// JTIE=<poses file: x y z yaw>: the lamps matching JDROP taken out; energies of candidate omnis on a grid in the clones' own frame, every candidate the same at all
	// clones, by non-negative least squares (one-sided at the floor and at retail's 255), with the other lamps matching JTFREE rescaled per channel...
	static void TieFit( string pre, double[] amb, List<int> S, int[][] RI, int[] grp, double[] wq, double[] gU, List<Tex> UT, float[][][] CU, double[][] lin, double[][] F0 ) {
		int n = S.Count, nu = UT.Count, nl = LT.Count; var drop = new Regex( Env( "JDROP", "^wand" ) ); var fre = new Regex( Env( "JTFREE", "^lmfit" ) ); var po = File.ReadAllLines( Env( "JTIE", "" ) ).Select( x => x.Split( ' ' ).Select( D2 ).ToArray() ).ToArray();
		Func<string, string, double[]> lst = ( k, d ) => Env( k, d ).Split( ',' ).Select( D2 ).ToArray(); double[] rr = lst( "JTR", "3,5,7,9,11,14" ), yy = lst( "JTY", "-8,-4,0,3,6,9,13" ); int naz = int.Parse( Env( "JTAZ", "24" ) ); double lam = D2( Env( "JTL1", "0" ) );
		var gp = new List<V3>(); if( Env( "JTCAND", "" ) != "" ) gp = File.ReadAllLines( Env( "JTCAND", "" ) ).Select( x => x.Split( ' ' ).Select( D2 ).ToArray() ).Select( x => new V3( x[0], x[1], x[2] ) ).ToList(); else foreach( double r in rr ) foreach( double y in yy ) for( int a = 0; a < (r == 0 ? 1 : naz); a++ ) gp.Add( new V3( r * Math.Cos( a * 2 * Math.PI / naz ), y, r * Math.Sin( a * 2 * Math.PI / naz ) ) );
		Func<Func<int, float[]>, double, float[]> blur = ( f, sc ) => { var o = new float[n * 3]; for( int q = 0; q < n; q++ ) for( int j = 0; j < RI[q].Length; j++ ) { var c = f( RI[q][j] ); if( c == null ) continue; float w = MW[S[q]][j] * (float)(gU[RI[q][j]] * sc); o[q * 3] += c[0] * w; o[q * 3 + 1] += c[1] * w; o[q * 3 + 2] += c[2] * w; } return o; };
		var p = new double[n * 3]; for( int q = 0; q < n; q++ ) for( int j = 0; j < RI[q].Length; j++ ) for( int c = 0; c < 3; c++ ) p[q * 3 + c] += lin[RI[q][j]][c] * MW[S[q]][j];
		var tg = new double[n * 3]; for( int q = 0; q < n; q++ ) for( int c = 0; c < 3; c++ ) tg[q * 3 + c] = Ret[S[q]][c] - Ours[S[q]][c] + Math.Max( amb[c], Math.Min( 255, p[q * 3 + c] ) );
		Func<double, int, int, double> err = ( v, q, c ) => { double T = tg[q * 3 + c], R = Ret[S[q]][c]; if( R <= amb[c] + 0.5 ) return Math.Max( 0, v - amb[c] ); if( R >= 250 && v >= T ) return 0; return Math.Max( v, amb[c] ) - T; };
		var near = new bool[n]; for( int q = 0; q < n; q++ ) { V3 P = TX[S[q]].P; near[q] = po.Any( z => (new V3( z[0], z[1], z[2] ) - P).Len() < 45 ); }
		Action<string> rep = tag => { var se = new double[6]; var sw = new double[6]; for( int q = 0; q < n; q++ ) { if( grp[q] == 1 ) continue; double s = 0; for( int c = 0; c < 3; c++ ) { double e = err( p[q * 3 + c], q, c ); s += e * e / 3; } se[grp[q]] += s; sw[grp[q]]++; if( near[q] && grp[q] == 4 ) { se[5] += s; sw[5]++; } } Console.WriteLine( string.Format( IC, "tie {0}: by-tri {1:F3} (within 45 of a clone {2:F3}), texels {3:F3}, world vtx {4:F3}, object vtx {5:F3}", tag, Math.Sqrt( se[4] / Math.Max( 1, sw[4] ) ), Math.Sqrt( se[5] / Math.Max( 1, sw[5] ) ), Math.Sqrt( se[0] / sw[0] ), Math.Sqrt( se[2] / Math.Max( 1, sw[2] ) ), Math.Sqrt( se[3] / Math.Max( 1, sw[3] ) ) ) ); };
		{ int ns = 0, n4 = 0; for( int q = 0; q < n; q++ ) { bool st = false; foreach( int u in RI[q] ) if( lin[u][0] > 250 || lin[u][1] > 250 || lin[u][2] > 250 ) st = true; if( st && grp[q] != 1 ) { ns++; if( grp[q] == 4 ) n4++; grp[q] = 1; wq[q] = 0; } } Console.WriteLine( "tie: saturated rows left out {0} ({1} lmcompare)", ns, n4 ); }
		rep( "as it is" );
		for( int l = 0; l < nl; l++ ) if( drop.IsMatch( LT[l].name ) ) { int l_ = l; var b = blur( u => CU[l_][u], 1 ); for( int i = 0; i < p.Length; i++ ) p[i] -= b[i]; } rep( "lamps out" );
		var A = new List<float[]>(); var nm = new List<string>(); var val = new List<double[]>(); var ex = new List<bool>();
		for( int l = 0; l < nl; l++ ) if( !drop.IsMatch( LT[l].name ) && fre.IsMatch( LT[l].name ) && LT[l].ty != 2 ) { int l_ = l; A.Add( blur( u => CU[l_][u], 1 ) ); nm.Add( LT[l].name ); val.Add( new double[] { 1, 1, 1 } ); ex.Add( true ); }
		Cull = 0.15; var t0 = DateTime.Now;
		foreach( var g in gp ) { var sum = new float[nu]; int np = 0; foreach( var z in po ) { double a = z[3] * Math.PI / 180; var P = new V3( z[0] + g.x * Math.Cos( a ) - g.z * Math.Sin( a ), z[1] + g.y, z[2] + g.x * Math.Sin( a ) + g.z * Math.Cos( a ) ); if( MinDist( P ) < 0.6 ) continue; np++; var Lt = new Light { name = "c", ty = 1, p = P, r = 60, r0 = 60, I = 60, col = new double[] { 1, 1, 1 } }; var cc = ContribOn( Lt, UT ); for( int u = 0; u < nu; u++ ) if( cc[u] != null ) sum[u] += cc[u][0] / 60; }
			if( np < po.Length / 2 ) continue; var o = new float[n]; for( int q = 0; q < n; q++ ) for( int j = 0; j < RI[q].Length; j++ ) o[q] += sum[RI[q][j]] * MW[S[q]][j] * (float)gU[RI[q][j]]; A.Add( o ); nm.Add( string.Format( IC, "({0:F2} {1:F2} {2:F2}) r {3:F1} a {4:F0} at {5} clones", g.x, g.y, g.z, Math.Sqrt( g.x * g.x + g.z * g.z ), (Math.Atan2( g.z, g.x ) * 180 / Math.PI + 360) % 360, np ) ); val.Add( new double[3] ); ex.Add( false ); }
		Cull = 0; Console.WriteLine( "tie: {0} candidates, {1} rescaled lamps, {2:F0} s", ex.Count( z => !z ), ex.Count( z => z ), (DateTime.Now - t0).TotalSeconds );
		int[][] nzl = A.Select( ( v, k ) => { int st = ex[k] ? 3 : 1; return Enumerable.Range( 0, n ).Where( q => wq[q] > 0 && (v[q * st] != 0 || st == 3 && (v[q * 3 + 1] != 0 || v[q * 3 + 2] != 0)) ).ToArray(); } ).ToArray();
		for( int it = 0; it < int.Parse( Env( "JTPASS", "150" ) ); it++ ) { double mc = 0; System.Threading.Tasks.Parallel.For( 0, 3, c => { for( int k = 0; k < A.Count; k++ ) { var v = A[k]; int st = ex[k] ? 3 : 1, of = ex[k] ? c : 0; double g = 0, H = 0; foreach( int q in nzl[k] ) { double av = v[q * st + of]; if( av == 0 ) continue; double pv = p[q * 3 + c], e = err( pv, q, c ); if( e == 0 && pv <= amb[c] ) continue; if( e == 0 && Ret[S[q]][c] >= 250 ) continue; if( pv < amb[c] && e < 0 ) { } g += wq[q] * e * av; H += wq[q] * av * av; } if( H <= 0 ) continue; double cu = val[k][c], nv = ex[k] ? Math.Max( 0.3, Math.Min( 3, cu - g / H ) ) : Math.Max( 0, cu - (g + lam * 1e-6) / H ); double d = nv - cu; if( d == 0 ) continue; val[k][c] = nv; foreach( int q in nzl[k] ) p[q * 3 + c] += d * v[q * st + of]; } } ); if( it % 30 == 29 ) rep( "pass " + (it + 1) ); }
		foreach( int k in Enumerable.Range( 0, A.Count ).Where( k => !ex[k] && val[k].Max() > 0.5 ).OrderByDescending( k => val[k].Sum() ) ) Console.WriteLine( string.Format( IC, "  T {0}: energy {1:F1}/{2:F1}/{3:F1}", nm[k], val[k][0], val[k][1], val[k][2] ) );
		var tot = new double[3]; for( int k = 0; k < A.Count; k++ ) if( !ex[k] ) for( int c = 0; c < 3; c++ ) tot[c] += val[k][c]; Console.WriteLine( string.Format( IC, "  total energy {0:F1}/{1:F1}/{2:F1}", tot[0], tot[1], tot[2] ) );
		using( var f = new StreamWriter( pre + "_tie.txt" ) ) for( int k = 0; k < A.Count; k++ ) f.WriteLine( string.Format( IC, "{0} {1} {2:F3} {3:F3} {4:F3}", ex[k] ? "S" : "T", nm[k], val[k][0], val[k][1], val[k][2] ) );
	}
	// JRIG=1 with JTIE: per clone, four equal lamps on a ring (radius JRR, height JRY in the clone's frame): every turn and every rectangle half angle in 5-degree
	// steps, one energy per channel by least squares, against the samples within JRD of the clone; the lamps matching JDROP near it out...
	static void RigScan( double[] amb, List<int> S, int[][] RI, int[] grp, double[] gU, List<Tex> UT, float[][][] CU, double[][] lin ) {
		int n = S.Count, nl = LT.Count; var drop = new Regex( Env( "JDROP", "^wand" ) ); var po = File.ReadAllLines( Env( "JTIE", "" ) ).Select( x => x.Split( ' ' ).Select( D2 ).ToArray() ).ToArray();
		Func<string, string, double[]> lst = ( k, d ) => Env( k, d ).Split( ',' ).Select( D2 ).ToArray(); double[] rr = lst( "JRR", "8,9,10" ), yy = lst( "JRY", "3.24" ); double dist = D2( Env( "JRD", "40" ) ); int nc4 = 72;
		var tot = new Dictionary<string, double>();
		for( int pi = 0; pi < po.Length; pi++ ) { var z = po[pi]; var PC = new V3( z[0], z[1], z[2] );
			var Q = new List<int>(); for( int q = 0; q < n; q++ ) { if( grp[q] == 1 || (TX[S[q]].P - PC).Len() > dist ) continue; bool st = false; foreach( int u in RI[q] ) if( lin[u].Max() > 250 ) st = true; if( !st ) Q.Add( q ); }
			var us = Q.SelectMany( q => RI[q] ).Distinct().ToList(); var ux = new Dictionary<int, int>(); for( int i = 0; i < us.Count; i++ ) ux[us[i]] = i; var ut = us.Select( u => UT[u] ).ToList(); int m = Q.Count; if( m < 20 ) continue;
			Func<float[][], float[]> blur = v => { var o = new float[m * 3]; for( int i = 0; i < m; i++ ) { int q = Q[i]; for( int j = 0; j < RI[q].Length; j++ ) { var c = v[ux[RI[q][j]]]; if( c == null ) continue; float w = MW[S[q]][j] * (float)gU[RI[q][j]]; for( int k = 0; k < 3; k++ ) o[i * 3 + k] += c[k] * w; } } return o; };
			var p = new double[m * 3]; for( int i = 0; i < m; i++ ) { int q = Q[i]; for( int j = 0; j < RI[q].Length; j++ ) for( int c = 0; c < 3; c++ ) p[i * 3 + c] += lin[RI[q][j]][c] * MW[S[q]][j]; }
			var tg = new double[m * 3]; for( int i = 0; i < m; i++ ) for( int c = 0; c < 3; c++ ) tg[i * 3 + c] = Ret[S[Q[i]]][c] - Ours[S[Q[i]]][c] + Math.Max( amb[c], p[i * 3 + c] );
			var wt = Q.Select( q => grp[q] == 4 ? 1.0 : grp[q] == 0 ? 0.5 : 0.3 ).ToArray(); double sw = wt.Sum();
			Func<double, int, int, double> er = ( v, i, c ) => Ret[S[Q[i]]][c] <= amb[c] + 0.5 ? Math.Max( 0, v - amb[c] ) : Math.Max( v, amb[c] ) - tg[i * 3 + c];
			double e0 = 0; for( int i = 0; i < m; i++ ) for( int c = 0; c < 3; c++ ) { double e = er( p[i * 3 + c], i, c ); e0 += wt[i] * e * e / 3; }
			for( int l = 0; l < nl; l++ ) if( drop.IsMatch( LT[l].name ) && (LT[l].p - PC).Len() < 25 ) { var b = blur( us.Select( u => CU[l][u] ).ToArray() ); for( int i = 0; i < p.Length; i++ ) p[i] -= b[i]; }
			var res = new List<Tuple<double, string, string>>(); Cull = 0.1;
			foreach( double y in yy ) foreach( double r in rr ) { var A = new float[nc4][]; for( int a = 0; a < nc4; a++ ) { double an = (a * 5 + z[3]) * Math.PI / 180; var P = new V3( z[0] + r * Math.Cos( an ), z[1] + y, z[2] + r * Math.Sin( an ) ); var Lt = new Light { name = "c", ty = 1, p = P, r = 60, r0 = 60, I = 60, col = new double[] { 1, 1, 1 } }; var full = blur( ContribOn( Lt, ut ) ); A[a] = new float[m]; for( int i = 0; i < m; i++ ) A[a][i] = full[i * 3] / 60; }
				var ro = new System.Collections.Concurrent.ConcurrentBag<Tuple<double, string, string>>();
				System.Threading.Tasks.Parallel.For( 4, 10, h => { for( int t = 0; t < 36; t++ ) { int[] ix = { t + h, t + 36 - h, t + 36 + h, t + 72 - h }; var s = new double[m]; foreach( int a in ix ) for( int i = 0; i < m; i++ ) s[i] += A[(a + 72) % 72][i]; double se = 0; var en = new double[3]; for( int c = 0; c < 3; c++ ) { double x = 180; for( int k = 0; k < 6; k++ ) { double g = 0, H = 0; for( int i = 0; i < m; i++ ) { if( s[i] == 0 ) continue; double v = p[i * 3 + c] + x * s[i], e = er( v, i, c ); if( v < amb[c] ) continue; g += wt[i] * e * s[i]; H += wt[i] * s[i] * s[i]; } if( H <= 0 ) break; x = Math.Max( 0, x - g / H ); } en[c] = x; for( int i = 0; i < m; i++ ) { double e = er( p[i * 3 + c] + x * s[i], i, c ); se += wt[i] * e * e / 3; } }
					ro.Add( Tuple.Create( Math.Sqrt( se / sw ), string.Format( IC, "y{0:F1} r{1:F1} h{2}", y, r, h * 5 ), string.Format( IC, "turn {0,3} E {1:F0}/{2:F0}/{3:F0}", t * 5, en[0], en[1], en[2] ) ) ); } } ); res.AddRange( ro ); }
			if( Env( "JRFIT", "" ) == "1" ) {	// params: turn, dx, dz, dy (clone frame turned), half sizes a, b; one energy per channel...
				Func<double[], Tuple<double, double[]>> ev = v => { var s = new double[m]; double an = (v[0] + z[3]) * Math.PI / 180, ca = Math.Cos( an ), sa = Math.Sin( an ); for( int k = 0; k < 4; k++ ) { double lx = (k == 0 || k == 3 ? 1 : -1) * v[4] + v[1], lz = (k < 2 ? 1 : -1) * v[5] + v[2]; var P = new V3( z[0] + lx * ca - lz * sa, z[1] + 3.24 + v[3], z[2] + lx * sa + lz * ca ); if( MinDist( P ) < 0.5 ) return Tuple.Create( 1e9, new double[3] ); var Lt = new Light { name = "c", ty = 1, p = P, r = 60, r0 = 60, I = 60, col = new double[] { 1, 1, 1 } }; var full = blur( ContribOn( Lt, ut ) ); for( int i = 0; i < m; i++ ) s[i] += full[i * 3] / 60; }
					double se = 0; var en = new double[3]; for( int c = 0; c < 3; c++ ) { double x = 180; for( int k = 0; k < 6; k++ ) { double g = 0, H = 0; for( int i = 0; i < m; i++ ) { if( s[i] == 0 ) continue; double vv = p[i * 3 + c] + x * s[i], e = er( vv, i, c ); if( vv < amb[c] ) continue; g += wt[i] * e * s[i]; H += wt[i] * s[i] * s[i]; } if( H <= 0 ) break; x = Math.Max( 0, x - g / H ); } en[c] = x; for( int i = 0; i < m; i++ ) { double e = er( p[i * 3 + c] + x * s[i], i, c ); se += wt[i] * e * e / 3; } } return Tuple.Create( Math.Sqrt( se / sw ), en ); };
				var best3 = res.OrderBy( q => q.Item1 ).ToList(); var starts = new List<double[]>(); foreach( var q in best3 ) { var pp = q.Item2.Split( ' ' ); double r = D2( pp[1].Substring( 1 ) ), h = D2( pp[2].Substring( 1 ) ) * Math.PI / 180, t = D2( q.Item3.Substring( 5, 3 ).Trim() ); if( starts.Any( z2 => Math.Abs( ((z2[0] - t) % 90 + 135) % 90 - 45 ) < 12 && Math.Abs( ((z2[0] - t) % 180 + 270) % 180 - 90 ) < 12 ) ) continue; starts.Add( new[] { t, 0, 0, 0, r * Math.Cos( h ), r * Math.Sin( h ) } ); if( starts.Count == 3 ) break; }
				foreach( var v0 in starts ) { var v = (double[])v0.Clone(); var cu = ev( v ); double[] st = { 4, 0.5, 0.5, 0.5, 0.5, 0.5 }; for( int it = 0; it < 30 && st[0] > 0.2; it++ ) { bool any = false; for( int k = 0; k < 6; k++ ) for( int sg = -1; sg <= 1; sg += 2 ) { while( true ) { var t = (double[])v.Clone(); t[k] += sg * st[k]; var e = ev( t ); if( e.Item1 < cu.Item1 - 1e-4 ) { v = t; cu = e; any = true; } else break; } } if( !any ) for( int k = 0; k < 6; k++ ) st[k] /= 2; }
					Console.WriteLine( string.Format( IC, "rigfit {0}: {1:F2} turn {2:F1} (world {3:F1}) off {4:F2} {5:F2} dy {6:F2} half {7:F2} x {8:F2} E {9:F0}/{10:F0}/{11:F0}", pi, cu.Item1, v[0], (v[0] + z[3]) % 360, v[1], v[2], v[3], v[4], v[5], cu.Item2[0], cu.Item2[1], cu.Item2[2] ) ); }
			}
			Cull = 0; Console.WriteLine( "rig {0}: {1} samples, as it is {2:F2}; best: {3}", pi, m, Math.Sqrt( e0 / sw ), string.Join( " | ", res.OrderBy( q => q.Item1 ).Take( 5 ).Select( q => string.Format( IC, "{0:F2} {1} {2}", q.Item1, q.Item2, q.Item3 ) ) ) );
			foreach( var g in res.GroupBy( q => q.Item2 ) ) { double b = g.Min( q => q.Item1 ); double o; tot.TryGetValue( g.Key, out o ); tot[g.Key] = o + b * b * sw; }
		}
		foreach( var kv in tot.OrderBy( q => q.Value ).Take( 25 ) ) Console.WriteLine( "rig shape {0}: total {1:F0}", kv.Key, kv.Value ); Console.WriteLine( "rig done" );
	}
	// JOWN=<out csv> (agent L1, 12/24; the cloud fitter's we02-owner finding): texels that several list triangles of one material block rasterize belong to the first of them; for
	// every pair (owner A, other B) the change of squared error on retail's lightmap (same map, same texel) if B stood before A, from the texels' light under either owner...
	static double[] RawOf( Tex t, List<Tuple<V3, double, double[]>> Sky ) {
		var f = new double[3]; for( int c = 0; c < 3; c++ ) f[c] = 0.01f * 255.0;
		foreach( var sk in Sky ) { double cs = sk.Item1.Dot( t.nI ); if( cs <= 0 ) continue; var tr = Trans( t.o, t.P, sk.Item1 * 10000.0, 1e-4, false ); if( tr == null ) continue; for( int c = 0; c < 3; c++ ) f[c] += cs * sk.Item3[c] * 255 * tr[c]; }
		foreach( var L_ in LT ) {
			if( L_.ty == 2 ) { V3 dp = L_.d * -1; double cs = dp.Dot( t.nI ); if( cs <= 0 ) continue; var tr = Trans( t.o, t.P, dp * (1.0 / Math.Max( dp.Len(), 1e-9 )), 0.5, true ); if( tr == null ) continue; for( int c = 0; c < 3; c++ ) f[c] += cs * L_.col[c] * 255 * tr[c]; continue; }
			V3 V = L_.p - t.P; double bx = L_.Box; if( !(Math.Abs( V.x ) < bx && Math.Abs( V.y ) < bx && Math.Abs( V.z ) < bx) ) continue; double d = V.Len(); if( d == 0 ) continue; V3 Vu = V * (1 / d); double F = Vu.Dot( t.nI ) / (Math.PI * d * d);
			if( L_.ty == 0 ) { double fas = -Vu.Dot( L_.d ); F *= fas <= 0 ? 0 : Math.Max( 0, Math.Min( 1, (fas - L_.cout) / Math.Max( L_.cin - L_.cout, 1e-6 ) ) ); } if( F <= 0 || F * L_.I * L_.col.Max() * Scale < 0.05 ) continue;
			var t2 = Trans( t.o, t.P, V, 0.001, false ); if( t2 == null ) continue; for( int c = 0; c < 3; c++ ) f[c] += F * L_.I * L_.col[c] * Scale * t2[c]; }
		Gamma( f ); return f; }
	static Tex TexOn( int k, double[] mb, int lb, int x, int y ) {
		var cc = C[k]; var u = new double[3]; var v = new double[3]; for( int j = 0; j < 3; j++ ) { u[j] = AffU( mb, cc[j], 0 ); v[j] = AffU( mb, cc[j], 1 ); } double[] l = Bary( u[0], v[0], u[1], v[1], u[2], v[2], x + 0.5, y + 0.5 ); if( l == null ) return null;
		var t = new Tex(); t.o = k; t.lb = lb; t.x = x; t.y = y; t.P = cc[0] * l[0] + cc[1] * l[1] + cc[2] * l[2];
		V3 v0 = t.P - C[k][0], e2 = C[k][2] - C[k][0], e1 = C[k][1] - C[k][0]; double fm = 1.0 / Math.Max( e1.Cross( e2 ).Len(), 1e-12 ); double fS = Math.Max( 0, Math.Min( 1, v0.Cross( e2 ).Dot( N[k] ) * fm ) ), fT = Math.Max( 0, Math.Min( 1, e1.Cross( v0 ).Dot( N[k] ) * fm ) ), fR = Math.Max( 0, Math.Min( 1, 1 - (fS + fT) ) );
		V3 nI = VN[k][0] * fR + VN[k][1] * fS + VN[k][2] * fT; double ln = nI.Len(); t.nI = ln > 0.01 ? nI * (1 / ln) : new V3( 0, 1, 0 ); if( VN[k][0].Len() < 0.01 ) t.nI = N[k]; return t; }
	static void Own( Lmv m, string fn, string aid, string hem ) {
		var Sky = LoadSky( aid, hem ); var idx = new Dictionary<string, List<int>>(); for( int k = 0; k < L.Count; k++ ) { string s = CK( C[k][0], C[k][1], C[k][2] ); List<int> l; if( !idx.TryGetValue( s, out l ) ) idx[s] = l = new List<int>(); l.Add( k ); }
		var km = new Dictionary<int, object[]>(); int off = 0;
		for( int i = 0; i < m.tri.Count; i++ ) { var f = m.tri[i]; V3 nl = new V3( f[0], f[1], f[2] ); List<int> ks; int k; if( idx.TryGetValue( CK( new V3( f[3], f[4], f[5] ), new V3( f[6], f[7], f[8] ), new V3( f[9], f[10], f[11] ) ), out ks ) ) { k = ks[0]; if( ks.Count > 1 ) { var k2 = ks.Where( q => N[q].Dot( nl ) > 0 ).ToList(); if( k2.Count > 0 ) k = k2[0]; } } else { k = Containing( new V3( (f[3] + f[6] + f[9]) / 3, (f[4] + f[7] + f[10]) / 3, (f[5] + f[8] + f[11]) / 3 ), nl ); if( k < 0 ) continue; }
			if( km.ContainsKey( k ) ) continue; int la = m.lm[i][0], lb = m.lm[i][1]; bool same = la == lb - m.na && m.size[la][0] == m.size[lb][0] && m.size[la][1] == m.size[lb][1]; for( int q = 0; q < 6 && same; q++ ) if( Math.Abs( (f[12 + q] - f[18 + q]) * m.size[lb][q % 2] ) > 0.05 ) same = false; if( !same ) off++; var mb = AffMap( f, 18, m.size[lb][0], m.size[lb][1] ); if( mb == null ) continue; km[k] = new object[] { lb, mb, la, same }; }
		var cov = new Dictionary<long, List<int>>(); foreach( int k in km.Keys.OrderBy( q => q ) ) { int lb = (int)km[k][0]; var mb = (double[])km[k][1]; var fc = new double[3, 2]; for( int j = 0; j < 3; j++ ) { fc[j, 0] = AffU( mb, C[k][j], 0 ); fc[j, 1] = AffU( mb, C[k][j], 1 ); } foreach( var xy in Raster( fc, m.size[lb][0], m.size[lb][1] ) ) { long key = Key( lb, xy[0], xy[1] ); List<int> l; if( !cov.TryGetValue( key, out l ) ) cov[key] = l = new List<int>( 1 ); l.Add( k ); } }
		int multi = cov.Values.Count( q => q.Count > 1 ); Console.WriteLine( "own: triangles {0} ({1} off place), texels {2}, shared {3}", km.Count, off, cov.Count, multi );
		// light of every (texel, owner) candidate: the present owner, and each later coverer of the same material...
		var jobs = new List<Tuple<long, int>>(); foreach( var kv in cov ) { if( kv.Value.Count < 2 ) continue; int A = kv.Value[0]; if( !(bool)km[A][3] ) continue; bool any = false; foreach( int B in kv.Value.Skip( 1 ) ) if( W[L[A][0]].seg == W[L[B][0]].seg && W[L[A][0]].mtl == W[L[B][0]].mtl && L[A][1] == L[B][1] && L[A][0] != L[B][0] ) { jobs.Add( Tuple.Create( kv.Key, B ) ); any = true; } if( any ) jobs.Add( Tuple.Create( kv.Key, A ) ); }
		var val = new double[jobs.Count][]; System.Threading.Tasks.Parallel.For( 0, jobs.Count, i => { long key = jobs[i].Item1; int k = jobs[i].Item2; var t = TexOn( k, (double[])km[k][1], (int)(key >> 40), (int)(key & 0xFFFFF), (int)((key >> 20) & 0xFFFFF) ); val[i] = t == null ? null : RawOf( t, Sky ); } );
		var V = new Dictionary<long, Dictionary<int, double[]>>(); for( int i = 0; i < jobs.Count; i++ ) { Dictionary<int, double[]> d; if( !V.TryGetValue( jobs[i].Item1, out d ) ) V[jobs[i].Item1] = d = new Dictionary<int, double[]>(); d[jobs[i].Item2] = val[i]; }
		var pairs = new Dictionary<long, List<Tuple<long, double[]>>>(); foreach( var kv in V ) { int A = cov[kv.Key][0]; double[] va; if( !kv.Value.TryGetValue( A, out va ) || va == null ) continue; foreach( var q in kv.Value ) { if( q.Key == A || q.Value == null ) continue; long pk = ((long)A << 32) | (uint)q.Key; List<Tuple<long, double[]>> l; if( !pairs.TryGetValue( pk, out l ) ) pairs[pk] = l = new List<Tuple<long, double[]>>(); l.Add( Tuple.Create( kv.Key, new[] { q.Value[0] - va[0], q.Value[1] - va[1], q.Value[2] - va[2] } ) ); } }
		var rows = new List<Tuple<double, string>>(); foreach( var p in pairs ) { int A = (int)(p.Key >> 32), B = (int)(p.Key & 0xFFFFFFFF); var dl = new Dictionary<long, double[]>(); double mx = 0; foreach( var t in p.Value ) { mx = Math.Max( mx, t.Item2.Max( z => Math.Abs( z ) ) ); int lb = (int)(t.Item1 >> 40), x = (int)(t.Item1 & 0xFFFFF), y = (int)((t.Item1 >> 20) & 0xFFFFF); for( int dy = -1; dy <= 1; dy++ ) for( int dx = -1; dx <= 1; dx++ ) { long k = Key( lb, x + dx, y + dy ); if( x + dx < 0 || y + dy < 0 || !cov.ContainsKey( k ) ) continue; int c0 = 0; for( int j = -1; j <= 1; j++ ) for( int i = -1; i <= 1; i++ ) if( cov.ContainsKey( Key( lb, x + dx + i, y + dy + j ) ) ) c0++; double[] o; if( !dl.TryGetValue( k, out o ) ) dl[k] = o = new double[3]; for( int c = 0; c < 3; c++ ) o[c] += t.Item2[c] / c0; } }
			if( mx < 3 ) continue; double g = 0, e0 = 0; foreach( var q in dl ) { int lb = (int)(q.Key >> 40), x = (int)(q.Key & 0xFFFFF), y = (int)((q.Key >> 20) & 0xFFFFF), la = lb - m.na, i = (y * m.size[lb][0] + x) * 3; for( int c = 0; c < 3; c++ ) { double e = m.img[lb][i + c] - m.img[la][i + c], n = e + q.Value[c]; g += e * e - n * n; e0 += e * e; } }
			var wa = W[L[A][0]]; rows.Add( Tuple.Create( g, string.Format( IC, "{0},{1},{2},{3},{4},{5},{6:F0},{7:F0},{8},{9:F0},{10:F1},{11:F1},{12:F1}", wa.seg, wa.mtl, wa.tex, L[A][0], L[B][0], p.Value.Count, g, e0, L[A][1], mx, C[A][0].x, C[A][0].y, C[A][0].z ) ) ); }
		using( var f = new StreamWriter( fn ) ) { f.WriteLine( "seg,mtl,tex,placeA,placeB,texels,gain,err,back,maxd,x,y,z" ); foreach( var r in rows.OrderByDescending( q => q.Item1 ) ) f.WriteLine( r.Item2 ); }
		Console.WriteLine( "own: pairs {0} with a difference; gaining over 50: {1}, sum {2:F0}; total squared error of the maps {3:F0}", rows.Count, rows.Count( r => r.Item1 > 50 ), rows.Where( r => r.Item1 > 50 ).Sum( r => r.Item1 ), cov.Keys.Sum( key => { int lb = (int)(key >> 40), x = (int)(key & 0xFFFFF), y = (int)((key >> 20) & 0xFFFFF), i = (y * m.size[lb][0] + x) * 3, la = lb - m.na; if( la >= m.na || m.size[la][0] != m.size[lb][0] || m.size[la][1] != m.size[lb][1] ) return 0.0; double s = 0; for( int c = 0; c < 3; c++ ) { double e = m.img[lb][i + c] - m.img[la][i + c]; s += e * e; } return s; } ) );
	}
	// the data file with the changed lamps' lines (place, colour, strength); a line FindLight dropped as a duplicate of a changed lamp changes with it...
	static void WriteData( string src, string dst, V3[] p0, double[][] c0 ) {
		var txt = File.ReadAllText( src, System.Text.Encoding.GetEncoding( 28591 ) ); string nl = txt.Contains( "\r\n" ) ? "\r\n" : "\n"; var L2 = txt.Split( new[] { nl }, StringSplitOptions.None ); var by = new Dictionary<string, int>(); for( int l = 0; l < LT.Count; l++ ) by[LT[l].name] = l; var done = new Dictionary<string, string[]>(); int n = 0;
		for( int i = 0; i < L2.Length; i++ ) { if( L2[i].StartsWith( "#" ) || L2[i].Trim() == "" ) continue; var f = L2[i].Split( ' ' ); if( f.Length < 13 || (f[1] != "0" && f[1] != "1") ) continue; string key = string.Join( " ", f.Skip( 1 ) ); int l; if( !by.TryGetValue( f[0], out l ) ) { string[] g; if( done.TryGetValue( key, out g ) ) { L2[i] = f[0] + " " + string.Join( " ", g ); n++; } continue; }
			bool mv = (LT[l].p - p0[l]).Len() > 1e-6, cl = Enumerable.Range( 0, 3 ).Any( c => Math.Abs( LT[l].col[c] - c0[l][c] ) > 1e-6 ); if( !mv && !cl ) continue; if( mv ) { f[2] = LT[l].p.x.ToString( "0.####", IC ); f[3] = LT[l].p.y.ToString( "0.####", IC ); f[4] = LT[l].p.z.ToString( "0.####", IC ); } if( cl ) { double m = LT[l].col.Max(); for( int c = 0; c < 3; c++ ) f[9 + c] = (LT[l].col[c] / m).ToString( "0.####", IC ); f[12] = m.ToString( "0.#####", IC ); } L2[i] = string.Join( " ", f ); done[key] = f.Skip( 1 ).ToArray(); n++; }
		File.WriteAllText( dst, string.Join( nl, L2 ), System.Text.Encoding.GetEncoding( 28591 ) ); Console.WriteLine( "  {0}: {1} lamp lines changed", dst, n );
	}
	static double[][] LastLin;
	static bool Dumped = false; static int NTri = int.MaxValue; static double[][] LastRaw; static int[] Grp; static double TexSgn = -1; static double Kv = 0.5;
	static void Groups( string tag, double[][] F ) {
		var se = new double[5]; var sw = new double[5]; var n = new int[5];
		for( int i = 0; i < TX.Count; i++ ) { var p = Pred( F, i ); double s = 0; for( int c = 0; c < 3; c++ ) s += (p[c] - Ret[i][c]) * (p[c] - Ret[i][c]); double w = Grp[i] == 0 ? Wt[i] : 1; se[Grp[i]] += w * s / 3; sw[Grp[i]] += w; n[Grp[i]]++; }
		string[] nm = { "by-tri", "texels", "world vtx", "object vtx", "lmcompare samples" };
		Console.WriteLine( tag + ": " + string.Join( ", ", Enumerable.Range( 0, 5 ).Where( g => n[g] > 0 ).Select( g => string.Format( IC, "{0} {1:F3} ({2})", nm[g], Math.Sqrt( se[g] / sw[g] ), n[g] ) ) ) );
	}
	// pasm's one indirect shot (Radiosity.cpp DispenseLight / FindHighestEnergy / EmitHighestEnergy): the texel with the largest R+G+B
	// radiance shoots to every texel: F = cos(shooter) cos(texel) / (pi r^2), clamped to [0, 1], ray from the shooter with its triangle as origin...
	// pasm starts every element's illumination at 0.01 in each channel (ElementMap.cpp 170, 325): (u8)(0.01 x 255) = 2 on a texel no light
	// reaches, so no rasterized texel is ever black for FixUpLightValues or GrowData, and every lit texel carries the 0.01 too...
	static bool NoBase = Environment.GetEnvironmentVariable( "NOBASE" ) == "1";
	static bool OldSign = Environment.GetEnvironmentVariable( "OLDSIGN" ) == "1";
	static float[] ShotF( Tex sh ) {
		var o = new float[TX.Count];
		System.Threading.Tasks.Parallel.For( 0, TX.Count, i => {
			var t = TX[i]; V3 V = sh.P - t.P; double r = V.Len(); if( r == 0 ) return; V3 Vu = V * (1 / r);
			double a1 = -Vu.Dot( sh.nI ), a2 = Vu.Dot( t.nI ); if( OldSign && (a1 <= 0 || a2 <= 0) ) return;
			double F; if( ExactR ) F = a1 * a2 / (Math.PI * r * r); else { float fr = (float)r, inv = Unpasm.IntelSse.Rcp( fr ); float b1 = (float)(-(V.x * inv * sh.nI.x + V.y * inv * sh.nI.y + V.z * inv * sh.nI.z)), b2 = (float)(V.x * inv * t.nI.x + V.y * inv * t.nI.y + V.z * inv * t.nI.z); F = b1 * b2 * Unpasm.IntelSse.Rcp( 3.14159265359f * fr * fr ); a1 = b1; a2 = b2; } if( F <= 0 ) return; if( F > 1 ) F = 1;   // pasm clamps the PRODUCT: both cosines negative (behind the shooter, facing away) is lit (Radiosity.cpp 1574-1579)...
			var tr = Trans( sh.o, sh.P, (t.P - sh.P) * 0.99, 0.001 / 0.99, false ); if( tr == null ) return;
			o[i] = (float)(F * (tr[0] + tr[1] + tr[2]) / 3);
		} );
		return o;
	}
	// pasm's RenderLMapTexel: ApplyGamma (an rgb magnitude over 2 is scaled to 2, then each channel clamped to [0, 1]) and SetColor's
	// (u8)(v * 255) truncation, in f32 as pasm does (Radiosity.cpp ApplyGamma, LightMapTex.cpp 187-196)...
	static void Gamma( double[] s ) {
		float r = (float)(s[0] / 255.0), g = (float)(s[1] / 255.0), b = (float)(s[2] / 255.0);
		if( Environment.GetEnvironmentVariable( "NOGAMMA" ) != "1" ) {
			float m = (float)Math.Sqrt( r * r + g * g + b * b );
			if( m > 2.0f ) { float k = 2.0f / m; r *= k; g *= k; b *= k; }
		}
		r = Math.Max( 0f, Math.Min( 1f, r ) ); g = Math.Max( 0f, Math.Min( 1f, g ) ); b = Math.Max( 0f, Math.Min( 1f, b ) );
		s[0] = (int)(r * 255.0f); s[1] = (int)(g * 255.0f); s[2] = (int)(b * 255.0f);
	}
	// a ray's transmission: null when an opaque blocker is hit, else the product of the transparency masks it crosses (pasm's
	// RayTrace: a ZMask with alpha < 1 passes (1 - alpha), tinted by its corner colour x the material tint: MaskRGB from unpasm's model)...
	static double[][] MaskT;
	static double[] Trans( int o, V3 S, V3 dp, double eps, bool bdir ) {
		double[] f = null;
		foreach( int t in Blockers( o, S, dp, eps, bdir ) ) {
			var m = MaskT != null && t < MaskT.Length ? MaskT[t] : null; if( m == null ) return null;
			if( f == null ) f = new double[] { 1, 1, 1 };
			for( int c = 0; c < 3; c++ ) f[c] *= m[c];
			if( f[0] + f[1] + f[2] <= 0 ) return null;
		}
		return f ?? One;
	}
	static readonly double[] One = { 1, 1, 1 };
	static void LoadMasks( string fn ) {
		// world materials by texture name (the masks file of objtris: group name "volNN:MMM tex"), objects per triangle (objtris columns)...
		var byTex = new Dictionary<string, double[]>( StringComparer.OrdinalIgnoreCase );
		foreach( string ln in File.ReadLines( fn ) ) { var p = ln.Split( ',' ); if( p[0] == "grp" ) continue; var nm = p[1].Split( ' ' ); if( !nm[0].StartsWith( "vol" ) || nm.Length < 2 ) continue; if( !byTex.ContainsKey( nm[1] ) ) byTex[nm[1]] = new[] { D2( p[2] ), D2( p[3] ), D2( p[4] ) }; }
		if( MaskT == null ) MaskT = new double[C.Length][];
		// only a material whose APE shader has a transparency mask gets pZMask (KongDef.cpp SetShaderTypes: cBASE 1, tBASE 2, etbsBASE 5,
		// cBASE_LERP_tLAYER 7, tBASE_LERP_tLAYER 8, cBASE_LERP_vLAYER 10, cBASE_LERP_pLAYER 12, etBASE_ADD_rbENV 16, pBASE 29, epbsBASE 30);
		// the same texture on an opaque shader (0, 15, ...) blocks (RayTrace returns 0 for a hit without a ZMask)...
		var maskSh = new HashSet<int> { 1, 2, 5, 7, 8, 10, 12, 16, 29, 30 }; bool bAllSh = Environment.GetEnvironmentVariable( "MASKANYSHADER" ) == "1";
		int nw = 0, nOpq = 0; for( int k = 0; k < L.Count; k++ ) { double[] m; if( byTex.TryGetValue( W[L[k][0]].tex, out m ) ) { if( !bAllSh && !maskSh.Contains( W[L[k][0]].sh ) ) { nOpq++; continue; } MaskT[k] = m; nw++; } }
		Console.WriteLine( "masks: {0} triangles with a mask texture on an opaque shader block", nOpq );
		Console.WriteLine( "masks: {0} textures, {1} world triangles pass light", byTex.Count, nw );
	}
	// pasm's GrowData (9 passes, x outer / y inner, each texel left / right / up / down from the previous pass, a black texel = empty) and
	// BlurFilter (3x3, nonzero taps only, edge clamp, (u8)(sum x f32 1/n)) and ApplyMinRGB, on each lightmap's texels: the rasterized ones
	// plus 9 rings of empties around them; texels of other charts outside our selection count as empty (LightMapTex.cpp 857-1010)...
	static Dictionary<long, int> GBIdx; static List<long> GBKeys; static int GBRaster;
	static double[][] GrowBlurExact( double[][] raw, double[] amb ) {
		int nt = TX.Count;
		if( GBIdx == null ) {
			GBIdx = new Dictionary<long, int>(); GBKeys = new List<long>();
			for( int i = 0; i < nt; i++ ) { if( TX[i].o < 0 ) continue; long k = Key( TX[i].lb, TX[i].x, TX[i].y ); if( !GBIdx.ContainsKey( k ) ) { GBIdx[k] = GBKeys.Count; GBKeys.Add( k ); } }
			GBRaster = GBKeys.Count;
			var front = new List<long>( GBKeys );
			for( int ring = 0; ring < 9; ring++ ) {
				var nf = new List<long>();
				foreach( long k in front ) { int lb = (int)(k >> 40), y = (int)((k >> 20) & 0xFFFFF), x = (int)(k & 0xFFFFF);
					for( int d = 0; d < 4; d++ ) { int X = x + (d == 0 ? -1 : d == 1 ? 1 : 0), Y = y + (d == 2 ? -1 : d == 3 ? 1 : 0); if( X < 0 || Y < 0 ) continue; long kk = Key( lb, X, Y ); if( !GBIdx.ContainsKey( kk ) ) { GBIdx[kk] = GBKeys.Count; GBKeys.Add( kk ); nf.Add( kk ); } } }
				front = nf;
			}
		}
		int nk = GBKeys.Count; var V = new int[nk, 3];
		var rowOf = new int[nk]; for( int j = 0; j < nk; j++ ) rowOf[j] = -1;
		for( int i = 0; i < nt; i++ ) { if( TX[i].o < 0 ) continue; int j = GBIdx[Key( TX[i].lb, TX[i].x, TX[i].y )]; rowOf[j] = i; for( int c = 0; c < 3; c++ ) V[j, c] = (int)raw[i][c]; }
		// neighbours (-1: none)...
		var NB = new int[nk, 4];
		for( int j = 0; j < nk; j++ ) { long k = GBKeys[j]; int lb = (int)(k >> 40), y = (int)((k >> 20) & 0xFFFFF), x = (int)(k & 0xFFFFF);
			for( int d = 0; d < 4; d++ ) { int X = x + (d == 0 ? -1 : d == 1 ? 1 : 0), Y = y + (d == 2 ? -1 : d == 3 ? 1 : 0); int q; NB[j, d] = X >= 0 && Y >= 0 && GBIdx.TryGetValue( Key( lb, X, Y ), out q ) ? q : -1; } }
		Func<int[,], int, bool> nz = ( A, j ) => A[j, 0] != 0 || A[j, 1] != 0 || A[j, 2] != 0;
		for( int it = 0; it < 9; it++ ) {
			var O = (int[,])V.Clone();
			for( int j = 0; j < nk; j++ ) { if( nz( O, j ) ) continue; for( int d = 0; d < 4; d++ ) { int q = NB[j, d]; if( q >= 0 && nz( O, q ) ) { for( int c = 0; c < 3; c++ ) V[j, c] = O[q, c]; break; } } }
		}
		float[] mult = { 1f, 1f / 2f, 1f / 3f, 1f / 4f, 1f / 5f, 1f / 6f, 1f / 7f, 1f / 8f, 1f / 9f };
		var F = new double[nt][];
		for( int i = 0; i < nt; i++ ) {
			if( TX[i].o < 0 ) { F[i] = raw[i]; continue; }
			int j = GBIdx[Key( TX[i].lb, TX[i].x, TX[i].y )]; long k = GBKeys[j]; int lb = (int)(k >> 40), y = (int)((k >> 20) & 0xFFFFF), x = (int)(k & 0xFFFFF);
			var o = new double[3];
			if( nz( V, j ) ) {
				float[] sum = new float[3]; int n = 0;
				int[] XO = { 0, -1, 1, 0, 0, -1, -1, 1, 1 }, YO = { 0, 0, 0, -1, 1, -1, 1, -1, 1 };
				for( int t = 0; t < 9; t++ ) { int q; if( !GBIdx.TryGetValue( Key( lb, Math.Max( 0, x + XO[t] ), Math.Max( 0, y + YO[t] ) ), out q ) ) continue; if( !nz( V, q ) ) continue; for( int c = 0; c < 3; c++ ) sum[c] += V[q, c]; n++; }
				for( int c = 0; c < 3; c++ ) o[c] = (int)(sum[c] * mult[n - 1]);
			}
			for( int c = 0; c < 3; c++ ) o[c] = Math.Max( o[c], amb[c] );
			F[i] = o;
		}
		return F;
	}
	static double[] Pred( double[][] F, int i ) { var p = new double[3]; double k = (i >= NTri && (Grp == null || i >= Grp.Length || Grp[i] != 4)) ? Kv : 1; for( int c = 0; c < 3; c++ ) p[c] = Math.Max( 0, Math.Min( 255, Ours[i][c] + k * (F[i][c] - Base[i][c]) ) ); return p; }
	static double Err( double[][] F, double[] amb ) { double e = 0, w = 0; for( int i = 0; i < TX.Count; i++ ) { if( !Inside[i] ) continue; var p = Pred( F, i ); double s = 0; for( int c = 0; c < 3; c++ ) s += (p[c] - Ret[i][c]) * (p[c] - Ret[i][c]); e += Wt[i] * s / 3; w += Wt[i]; } return Math.Sqrt( e / w ); }
	static double ErrOurs() { double e = 0, w = 0; for( int i = 0; i < TX.Count; i++ ) { if( !Inside[i] ) continue; double s = 0; for( int c = 0; c < 3; c++ ) s += (Ours[i][c] - Ret[i][c]) * (Ours[i][c] - Ret[i][c]); e += Wt[i] * s / 3; w += Wt[i]; } return Math.Sqrt( e / w ); }
	// pasm's FindLight (LightingSolution.cpp 951-967, called by AddLight 763): a light whose type, direction, position and fOOR2 (all f32) equal an
	// earlier light's is not added (the earlier one's colour stays); a directional light's position is -dir x 1e6 and its fOOR2 1e7, so its
	// direction decides (LightMapGen.cpp 614-629)...
	static List<Light> DedupLights( List<Light> lt ) {
		if( Environment.GetEnvironmentVariable( "NODEDUP" ) == "1" ) return lt;
		var o = new List<Light>(); var seen = new HashSet<string>();
		foreach( var q in lt ) {
			float r = (float)q.r0; float oor2 = q.ty == 2 ? 1e7f : Unpasm.IntelSse.Rcp( r * r );
			V3 pp = q.ty == 2 ? q.d * -1000000.0 : q.p; V3 dd = q.ty == 1 ? new V3( 0, 0, 0 ) : q.d;
			string k = q.ty + "|" + BitConverter.ToInt32( BitConverter.GetBytes( (float)dd.x ), 0 ) + "," + BitConverter.ToInt32( BitConverter.GetBytes( (float)dd.y ), 0 ) + "," + BitConverter.ToInt32( BitConverter.GetBytes( (float)dd.z ), 0 ) + "|" + BitConverter.ToInt32( BitConverter.GetBytes( (float)pp.x ), 0 ) + "," + BitConverter.ToInt32( BitConverter.GetBytes( (float)pp.y ), 0 ) + "," + BitConverter.ToInt32( BitConverter.GetBytes( (float)pp.z ), 0 ) + "|" + BitConverter.ToInt32( BitConverter.GetBytes( oor2 ), 0 );
			if( !seen.Add( k ) ) { Console.WriteLine( "FindLight: {0} equals an earlier light: not added", q.name ); continue; }
			o.Add( q );
		}
		return o;
	}
	static List<Light> LoadDataLights( string fn ) {
		var o = new List<Light>();
		foreach( string ln in File.ReadAllLines( fn ) ) {
			if( ln.StartsWith( "#" ) ) continue; var p = ln.Split( new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries ); if( p.Length < 13 ) continue;
			int ty; if( !int.TryParse( p[1], out ty ) || ty == 3 ) continue;
			var Lt = new Light(); Lt.name = p[0]; Lt.ty = ty; Lt.p = new V3( D2( p[2] ), D2( p[3] ), D2( p[4] ) ); Lt.d = new V3( D2( p[5] ), D2( p[6] ), D2( p[7] ) );
			Lt.r0 = D2( p[8] ); Lt.r = PasmRadius( Lt.r0 ); double s = D2( p[12] ); Lt.col = new[] { D2( p[9] ) * s, D2( p[10] ) * s, D2( p[11] ) * s };
			Lt.str = s; Lt.I = ty == 2 ? 1 : Lt.r * (ty == 0 ? 20 : 1);
			if( ty == 0 && p.Length >= 15 ) { Lt.cin = Math.Cos( D2( p[13] ) * 0.5 ); Lt.cout = Math.Cos( D2( p[14] ) * 0.5 ); }
			o.Add( Lt );
		}
		return o;
	}
	// tri samples: lmcompare -dump rows (world,nx,ny,nz,px,py,pz,retail RGB, ours RGB): one sample per lit triangle, on the list triangle
	// that holds the point and faces against the dump's normal (the dump's normal is the compiled winding, opposite to pasm's)...
	static List<Tex> TriSamples( string fn, double[] box ) {
		var o = new List<Tex>(); int miss = 0;
		foreach( string ln in File.ReadAllLines( fn ) ) {
			var p = ln.Split( ',' ); if( p[0] == "world" ) continue;
			V3 n = new V3( D2( p[1] ), D2( p[2] ), D2( p[3] ) ), P = new V3( D2( p[4] ), D2( p[5] ), D2( p[6] ) );
			if( P.x < box[0] || P.x > box[3] || P.y < box[1] || P.y > box[4] || P.z < box[2] || P.z > box[5] ) continue;
			int best = -1; double bd = 1e9;
			for( int k = 0; k < L.Count; k++ ) {
				if( Sgn * N[k].Dot( n ) < 0.9 ) continue;
				double dpl = Math.Abs( N[k].Dot( P ) + D[k] ); if( dpl > 0.03 ) continue;
				double out_ = 0; for( int a = 0; a < 3; a++ ) { int b = (a + 1) % 3; V3 e = C[k][b] - C[k][a]; double sd = e.Cross( P - C[k][a] ).Dot( N[k] ) / Math.Max( e.Len(), 1e-9 ); if( sd < 0 ) out_ = Math.Max( out_, -sd ); }
				double d = dpl + out_; if( d < bd ) { bd = d; best = k; }
			}
			if( best < 0 || bd > 0.05 ) { miss++; continue; }
			var t = new Tex(); t.o = best; t.P = P; t.outd = 0;
			{
				int k = best; V3 v0 = P - C[k][0], e2 = C[k][2] - C[k][0], e1 = C[k][1] - C[k][0]; double fm = 1.0 / Math.Max( e1.Cross( e2 ).Len(), 1e-12 );
				double fS = Math.Max( 0, Math.Min( 1, v0.Cross( e2 ).Dot( N[k] ) * fm ) ), fT = Math.Max( 0, Math.Min( 1, e1.Cross( v0 ).Dot( N[k] ) * fm ) ), fR = Math.Max( 0, Math.Min( 1, 1 - (fS + fT) ) );
				V3 nI = VN[k][0] * fR + VN[k][1] * fS + VN[k][2] * fT; double ln2 = nI.Len(); t.nI = ln2 > 0.01 ? nI * (1 / ln2) : N[k]; if( VN[k][0].Len() < 0.01 ) t.nI = N[k];
			}
			for( int c = 0; c < 3; c++ ) { t.ret[c] = D2( p[7 + c] ); t.ours[c] = D2( p[10 + c] ); }
			o.Add( t );
		}
		Console.WriteLine( "tri samples {0}, not placed {1}", o.Count, miss );
		return o;
	}
	// vertex samples: vrcolors -csv rows (world,texture,x,y,z,retail RGB,ours RGB) on VERT_RADIOSITY materials; pasm's vertex path has no
	// origin triangle (no link skip), normal = the walk's vertex normal...
	static List<Tex> ObjVtx( string fn, double[] box ) {
		var o = new List<Tex>(); double sg = Environment.GetEnvironmentVariable( "OFLIP" ) == "1" ? -1.0 : 1.0;
		var OV = new Dictionary<long, List<V3[]>>(); Func<double, double, double, long> ok = ( x, y, z ) => (((long)Math.Floor( x * 10 ) + 500000) << 42) ^ (((long)Math.Floor( y * 10 ) + 500000) << 21) ^ ((long)Math.Floor( z * 10 ) + 500000); int nEx = 0;
		if( Environment.GetEnvironmentVariable( "JOBJ" ) != null ) foreach( string ln in File.ReadLines( Environment.GetEnvironmentVariable( "JOBJ" ) ) ) { var q = ln.Split( ',' ); if( q[0] == "obj" ) continue; var p1 = new V3( D2( q[4] ), D2( q[5] ), D2( q[6] ) ); long k = ok( p1.x, p1.y, p1.z ); List<V3[]> l; if( !OV.TryGetValue( k, out l ) ) OV[k] = l = new List<V3[]>(); l.Add( new[] { p1, new V3( D2( q[7] ), D2( q[8] ), D2( q[9] ) ) } ); }
		foreach( string ln in File.ReadAllLines( fn ) ) {
			var p = ln.Split( ',' ); if( p[0] == "world" ) continue;
			V3 P = new V3( D2( p[5] ), D2( p[6] ), D2( p[7] ) ), n = new V3( D2( p[8] ), D2( p[9] ), D2( p[10] ) );
			if( P.x < box[0] || P.x > box[3] || P.y < box[1] || P.y > box[4] || P.z < box[2] || P.z > box[5] || n.Len() < 0.01 ) continue;
			var t = new Tex(); t.o = -1; t.nI = n * (sg / n.Len()); t.P = P + t.nI * 0.05; t.outd = 0;
			if( OV.Count > 0 ) { V3[] bo = null; double bs = 0.85; for( int a = -1; a <= 1; a++ ) for( int b = -1; b <= 1; b++ ) for( int d = -1; d <= 1; d++ ) { List<V3[]> l; if( OV.TryGetValue( ok( P.x + a * 0.1, P.y + b * 0.1, P.z + d * 0.1 ), out l ) ) foreach( var q in l ) if( (q[0] - P).Len() < 0.03 ) { double cs = q[1].Dot( t.nI ) / Math.Max( q[1].Len(), 1e-9 ); if( cs > bs ) { bs = cs; bo = q; } } } if( bo != null ) { nEx++; t.P = bo[0]; t.nI = bo[1] * (1 / bo[1].Len()); } }
			for( int c = 0; c < 3; c++ ) { t.ret[c] = D2( p[11 + c] ); t.ours[c] = D2( p[14 + c] ); }
			o.Add( t );
		}
		Console.WriteLine( "object vertex samples {0}, exact corners {1}", o.Count, nEx );
		return o;
	}
	static List<Tex> VtxSamples( string fn, double[] box ) {
		var o = new List<Tex>(); int miss = 0;
		foreach( string ln in File.ReadAllLines( fn ) ) {
			var p = ln.Split( ',' ); if( p[0] == "world" ) continue;
			V3 P = new V3( D2( p[2] ), D2( p[3] ), D2( p[4] ) );
			if( P.x < box[0] || P.x > box[3] || P.y < box[1] || P.y > box[4] || P.z < box[2] || P.z > box[5] ) continue;
			if( Environment.GetEnvironmentVariable( "JFIT" ) != null ) {
				var cn = new List<V3[]>(); for( int pass = 0; pass < 2 && cn.Count == 0; pass++ ) foreach( var w in W ) { if( (w.fl & 0x80) == 0 || pass == 0 && w.tex != p[1] ) continue; for( int k = 0; k < 3; k++ ) if( Math.Abs( w.c[k].x - P.x ) < 0.006 && Math.Abs( w.c[k].y - P.y ) < 0.006 && Math.Abs( w.c[k].z - P.z ) < 0.006 && w.vn[k].Len() > 0.01 ) { V3 u = w.vn[k] * (1 / w.vn[k].Len()); if( !cn.Any( z => z[1].Dot( u ) > 0.9999 ) ) cn.Add( new[] { w.c[k], u } ); if( w.two != 0 && !cn.Any( z => z[1].Dot( u ) < -0.9999 ) ) cn.Add( new[] { w.c[k], u * -1 } ); } }
				if( cn.Count == 0 ) { miss++; continue; } RowId++; foreach( var z in cn ) { var tt = new Tex(); tt.o = -1; tt.P = z[0]; tt.nI = z[1]; tt.y = RowId; for( int c = 0; c < 3; c++ ) { tt.ret[c] = D2( p[5 + c] ); tt.ours[c] = D2( p[8 + c] ); } o.Add( tt ); } continue;
			}
			V3 nsum = new V3( 0, 0, 0 ); V3 Pe = P; bool got = false;
			foreach( var w in W ) {
				if( (w.fl & 0x80) == 0 || w.tex != p[1] ) continue;
				for( int k = 0; k < 3; k++ ) if( Math.Abs( w.c[k].x - P.x ) < 0.006 && Math.Abs( w.c[k].y - P.y ) < 0.006 && Math.Abs( w.c[k].z - P.z ) < 0.006 ) { nsum = w.vn[k]; Pe = w.c[k]; got = true; break; }
				if( got ) break;
			}
			if( !got ) foreach( var w in W ) {
				if( (w.fl & 0x80) == 0 ) continue;
				for( int k = 0; k < 3; k++ ) if( Math.Abs( w.c[k].x - P.x ) < 0.006 && Math.Abs( w.c[k].y - P.y ) < 0.006 && Math.Abs( w.c[k].z - P.z ) < 0.006 ) { nsum = w.vn[k]; Pe = w.c[k]; got = true; break; }
				if( got ) break;
			}
			if( !got || nsum.Len() < 0.01 ) { miss++; continue; }
			var t = new Tex(); t.o = -1; t.P = Pe; t.nI = nsum * ((Environment.GetEnvironmentVariable( "VFLIP" ) == "1" ? -1.0 : 1.0) / nsum.Len()); if( Environment.GetEnvironmentVariable( "VOFF" ) != null ) t.P = t.P + t.nI * D2( Environment.GetEnvironmentVariable( "VOFF" ) ); t.outd = 0;
			for( int c = 0; c < 3; c++ ) { t.ret[c] = D2( p[5 + c] ); t.ours[c] = D2( p[8 + c] ); }
			o.Add( t );
		}
		Console.WriteLine( "vertex samples {0}, not placed {1}", o.Count, miss );
		return o;
	}
	// texel samples: lmlampscan -dump rows (x,y,z,nx,ny,nz,retail RGB, ours RGB), every tstep-th, placed on the list triangle that holds the
	// point and faces with the normal (as TriSamples): the by-texel measure in the objective...
	static List<Tex> TexSamples( string fn, double[] box, int step ) {
		var o = new List<Tex>(); int miss = 0, n = 0;
		var byPlane = new Dictionary<long, List<int>>();
		for( int k = 0; k < L.Count; k++ ) { long key = (long)Math.Round( D[k] * 4 ); List<int> l; if( !byPlane.TryGetValue( key, out l ) ) byPlane[key] = l = new List<int>(); l.Add( k ); }
		foreach( string ln in File.ReadLines( fn ) ) {
			if( ln.StartsWith( "x" ) ) continue; if( n++ % step != 0 ) continue;
			var p = ln.Split( ',' ); V3 P = new V3( D2( p[0] ), D2( p[1] ), D2( p[2] ) ), nn = new V3( D2( p[3] ), D2( p[4] ), D2( p[5] ) );
			if( P.x < box[0] || P.x > box[3] || P.y < box[1] || P.y > box[4] || P.z < box[2] || P.z > box[5] ) continue;
			int best = -1; double bd = 1e9;
			for( int k = 0; k < L.Count; k++ ) {
				if( TexSgn * N[k].Dot( nn ) < 0.9 ) continue;
				double dpl = Math.Abs( N[k].Dot( P ) + D[k] ); if( dpl > 0.05 ) continue;
				double out_ = 0; for( int a = 0; a < 3; a++ ) { int b = (a + 1) % 3; V3 e = C[k][b] - C[k][a]; double sd = e.Cross( P - C[k][a] ).Dot( N[k] ) / Math.Max( e.Len(), 1e-9 ); if( sd < 0 ) out_ = Math.Max( out_, -sd ); }
				double d = dpl + out_; if( d < bd ) { bd = d; best = k; }
			}
			if( best < 0 || bd > 0.3 ) { miss++; continue; }
			var t = new Tex(); t.o = best; t.P = P; t.outd = 0; t.nI = nn * ((Environment.GetEnvironmentVariable( "TEXNFLIP" ) == "1" ? TexSgn : 1.0) / Math.Max( nn.Len(), 1e-9 ));
			for( int c = 0; c < 3; c++ ) { t.ret[c] = D2( p[6 + c] ); t.ours[c] = D2( p[9 + c] ); }
			o.Add( t );
		}
		Console.WriteLine( "texel samples {0}, not placed {1}", o.Count, miss );
		return o;
	}
	// placed objects' casting triangles (objtris.exe: unpasm's LmScene casters, world space) as extra blockers; objects marked
	// "#! clear objNNN" / "#! noblock objNNN" in the data file are left out. They are in no list: never linked, never an origin...
	static void AppendObjects( string fn, string sData ) {
		var off = new HashSet<string>();
		if( sData != null ) foreach( string ln in File.ReadAllLines( sData ) ) { var p = ln.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ); if( p.Length >= 3 && p[0] == "#!" && (p[1] == "clear" || p[1] == "noblock") && p[2].StartsWith( "obj" ) ) off.Add( p[2] ); }
		var tris = new List<V3[]>(); var omask = new List<double[]>(); int nOff = 0;
		foreach( string ln in File.ReadLines( fn ) ) {
			var p = ln.Split( ',' ); if( p[0] == "grp" ) continue;
			string obj = p[1].Split( ' ' )[0]; if( off.Contains( obj ) ) { nOff++; continue; }
			tris.Add( new[] { new V3( D2( p[2] ), D2( p[3] ), D2( p[4] ) ), new V3( D2( p[5] ), D2( p[6] ), D2( p[7] ) ), new V3( D2( p[8] ), D2( p[9] ), D2( p[10] ) ) } );
			omask.Add( p.Length > 13 && D2( p[11] ) >= 0 ? new[] { D2( p[11] ), D2( p[12] ), D2( p[13] ) } : null );
		}
		int n0 = C.Length, n = n0 + tris.Count;
		Array.Resize( ref C, n ); Array.Resize( ref VN, n ); Array.Resize( ref N, n ); Array.Resize( ref D, n ); Array.Resize( ref Block, n );
		for( int i = 0; i < tris.Count; i++ ) {
			int k = n0 + i; C[k] = tris[i]; VN[k] = new[] { new V3( 0, 0, 0 ), new V3( 0, 0, 0 ), new V3( 0, 0, 0 ) };
			V3 nr = (C[k][1] - C[k][0]).Cross( C[k][2] - C[k][0] ); double m = nr.Len(); if( m == 0 ) m = 1; N[k] = nr * (1 / m); D[k] = -N[k].Dot( C[k][0] ); Block[k] = true;
		}
		var MT = MaskT ?? new double[n0][]; Array.Resize( ref MT, n ); for( int i = 0; i < tris.Count; i++ ) MT[n0 + i] = omask[i]; MaskT = MT;
		Console.WriteLine( "object blockers: {0} triangles ({1} left out: clear / noblock)", tris.Count, nOff );
	}
	// a lightmap triangle whose corners are no walk triangle's (pasm's clipped pieces, the compiled split): the first walk triangle in list
	// order whose plane holds its centroid (within 0.05) facing the same way and that contains it...
	static int Containing( V3 P, V3 nl ) {
		if( NoContain ) return -1;
		for( int k = 0; k < L.Count; k++ ) {
			if( N[k].Dot( nl ) < 0.99 ) continue;
			if( Math.Abs( (P - C[k][0]).Dot( N[k] ) ) > 0.05 ) continue;
			V3 e1 = C[k][1] - C[k][0], e2 = C[k][2] - C[k][0], v0 = P - C[k][0]; V3 nn = e1.Cross( e2 ); double d = nn.Dot( nn ); if( d < 1e-12 ) continue;
			double b1 = v0.Cross( e2 ).Dot( nn ) / d, b2 = e1.Cross( v0 ).Dot( nn ) / d;
			if( b1 >= -1e-4 && b2 >= -1e-4 && b1 + b2 <= 1 + 1e-4 ) return k;
		}
		return -1;
	}
	static bool NoContain = Environment.GetEnvironmentVariable( "NOCONTAIN" ) == "1"; static int NContain = 0;
	static List<Tex> Texels2( Lmv m, double[] box ) {
		var idx = new Dictionary<string, List<int>>();
		for( int k = 0; k < L.Count; k++ ) { string s = CK( C[k][0], C[k][1], C[k][2] ); List<int> l; if( !idx.TryGetValue( s, out l ) ) idx[s] = l = new List<int>(); l.Add( k ); }
		var map = new Dictionary<int, int>();
		for( int i = 0; i < m.tri.Count; i++ ) {
			var f = m.tri[i]; V3 nl = new V3( f[0], f[1], f[2] );
			double cx = (f[3] + f[6] + f[9]) / 3, cy = (f[4] + f[7] + f[10]) / 3, cz = (f[5] + f[8] + f[11]) / 3;
			if( cx < box[0] || cx > box[3] || cy < box[1] || cy > box[4] || cz < box[2] || cz > box[5] ) continue;
			List<int> ks; if( !idx.TryGetValue( CK( new V3( f[3], f[4], f[5] ), new V3( f[6], f[7], f[8] ), new V3( f[9], f[10], f[11] ) ), out ks ) ) { int kc = Containing( new V3( cx, cy, cz ), nl ); if( kc < 0 ) continue; ks = new List<int> { kc }; NContain++; }
			int k = ks[0]; if( ks.Count > 1 ) { var k2 = ks.Where( q => N[q].Dot( nl ) > 0 ).ToList(); if( k2.Count > 0 ) k = k2[0]; }
			map[i] = k;
		}
		Console.WriteLine( "texels: {0} of {1} lightmap triangles matched to the walk ({2} by containment)", map.Count, m.tri.Count, NContain );
		if( Environment.GetEnvironmentVariable( "NORASTWALK" ) != "1" ) return TexelsWalk( m, map );
		var cov = new Dictionary<long, int[]>();
		foreach( var kv in map ) {
			var f = m.tri[kv.Key]; int lb = m.lm[kv.Key][1]; int Wd = m.size[lb][0], H = m.size[lb][1];
			var fc = new double[3, 2]; for( int j = 0; j < 3; j++ ) { fc[j, 0] = f[18 + 2 * j] * Wd; fc[j, 1] = f[19 + 2 * j] * H; }
			foreach( var xy in Raster( fc, Wd, H ) ) {
				long key = ((long)lb << 40) | ((long)xy[1] << 20) | (long)xy[0]; int[] cur;
				if( !cov.TryGetValue( key, out cur ) || kv.Value < cur[0] ) cov[key] = new[] { kv.Value, kv.Key };
			}
		}
		var TX = new List<Tex>();
		foreach( var kv in cov ) {
			int lb = (int)(kv.Key >> 40), y = (int)((kv.Key >> 20) & 0xFFFFF), x = (int)(kv.Key & 0xFFFFF); int k = kv.Value[0], ti = kv.Value[1];
			var f = m.tri[ti]; int Wd = m.size[lb][0], H = m.size[lb][1];
			double[] l = Bary( f[18] * Wd, f[19] * H, f[20] * Wd, f[21] * H, f[22] * Wd, f[23] * H, x + 0.5, y + 0.5 ); if( l == null ) continue;
			var cc = new[] { new V3( f[3], f[4], f[5] ), new V3( f[6], f[7], f[8] ), new V3( f[9], f[10], f[11] ) };
			var t = new Tex(); t.o = k; t.lb = lb; t.x = x; t.y = y;
			t.P = cc[0] * l[0] + cc[1] * l[1] + cc[2] * l[2];
			for( int j = 0; j < 3; j++ ) if( l[j] < 0 ) { V3 A = cc[(j + 1) % 3], B = cc[(j + 2) % 3], e = B - A; double hh = e.Cross( cc[j] - A ).Len() / Math.Max( e.Len(), 1e-9 ); t.outd = Math.Max( t.outd, -l[j] * hh ); }
			{
				V3 v0 = t.P - C[k][0], e2 = C[k][2] - C[k][0], e1 = C[k][1] - C[k][0]; double fm = 1.0 / Math.Max( e1.Cross( e2 ).Len(), 1e-12 );
				double fS = Math.Max( 0, Math.Min( 1, v0.Cross( e2 ).Dot( N[k] ) * fm ) ), fT = Math.Max( 0, Math.Min( 1, e1.Cross( v0 ).Dot( N[k] ) * fm ) ), fR = Math.Max( 0, Math.Min( 1, 1 - (fS + fT) ) );
				V3 nI = VN[k][0] * fR + VN[k][1] * fS + VN[k][2] * fT; double ln = nI.Len();
				t.nI = ln > 0.01 ? nI * (1 / ln) : new V3( 0, 1, 0 );
				if( VN[k][0].Len() < 0.01 ) t.nI = N[k];
			}
			int la = m.lm[ti][0]; int Wr = m.size[la][0], Hr = m.size[la][1];
			double qx = l[0] * f[12] * Wr + l[1] * f[14] * Wr + l[2] * f[16] * Wr, qy = l[0] * f[13] * Hr + l[1] * f[15] * Hr + l[2] * f[17] * Hr;
			int xr = Math.Min( Math.Max( (int)Math.Floor( qx ), 0 ), Wr - 1 ), yr = Math.Min( Math.Max( (int)Math.Floor( qy ), 0 ), Hr - 1 );
			for( int c = 0; c < 3; c++ ) { t.ours[c] = m.img[lb][(y * Wd + x) * 3 + c]; t.ret[c] = m.img[la][(yr * Wr + xr) * 3 + c]; }
			TX.Add( t );
		}
		return TX;
	}
	// pasm rasterizes its own list triangles (Rasterize 3682: every list triangle, corners through its chart matrix), not the compiled
	// pieces the master keeps (a list triangle the compile cut keeps only some of its pieces, slivers dropped). Each list triangle's chart
	// map (texel coordinates as an affine function of the plane) is taken from any master piece of it; the list triangle's own corners
	// are then rasterized, and each texel's origin is the first list triangle rasterizing it, its sample point on that triangle's plane...
	static double[] AffMap( float[] f, int uo, int W, int H ) {
		// u*W, v*H = a*p + b*q + c over the piece's corners, (p, q) the two axes other than its normal's largest...
		double nx = Math.Abs( f[0] ), ny = Math.Abs( f[1] ), nz = Math.Abs( f[2] ); int ax = nx >= ny && nx >= nz ? 0 : ny >= nz ? 1 : 2; int ia = ax == 0 ? 1 : 0, ib = ax == 2 ? 1 : 2;
		var p = new double[3]; var q = new double[3]; for( int j = 0; j < 3; j++ ) { p[j] = f[3 + 3 * j + ia]; q[j] = f[3 + 3 * j + ib]; }
		double det = p[0] * (q[1] - q[2]) - q[0] * (p[1] - p[2]) + (p[1] * q[2] - p[2] * q[1]); if( Math.Abs( det ) < 1e-9 ) return null;
		var r = new double[8]; r[6] = ia; r[7] = ib;
		for( int c = 0; c < 2; c++ ) {
			double u0 = f[uo + c] * (c == 0 ? W : H), u1 = f[uo + 2 + c] * (c == 0 ? W : H), u2 = f[uo + 4 + c] * (c == 0 ? W : H);
			r[3 * c + 0] = (u0 * (q[1] - q[2]) - q[0] * (u1 - u2) + (u1 * q[2] - u2 * q[1])) / det;
			r[3 * c + 1] = (p[0] * (u1 - u2) - u0 * (p[1] - p[2]) + (p[1] * u2 - p[2] * u1)) / det;
			r[3 * c + 2] = (p[0] * (q[1] * u2 - q[2] * u1) - q[0] * (p[1] * u2 - p[2] * u1) + u0 * (p[1] * q[2] - p[2] * q[1])) / det;
		}
		return r;
	}
	static double AffU( double[] r, V3 P, int c ) { double p = P[(int)r[6]], q = P[(int)r[7]]; return r[3 * c] * p + r[3 * c + 1] * q + r[3 * c + 2]; }
	// pasm's chart allocation (LightingSolution.cpp AllocateLightMapForVolume 2223-2704, AllocLMapBlock 2141, GenerateLightMapMatrix 2187),
	// redone per volume (segment) for the lightmapped list triangles, in list order: clusters = a head (first untaken triangle) plus every
	// triangle reached over edge links with the head's FindST axis and normal . head's > 0.9; each cluster's rounded box, its w x h
	// (+5, scaled into the map, at least 6), placed by the skyline allocator. Checked against the master's UVs of the triangles it has;
	// gives the charts of list triangles the master lacks (e.g. a second copy of the same triangle, which pasm lightmaps too)...
	static int FAx( V3 n, bool bStrict ) {
		double ax = Math.Abs( (float)n.x ), ay = Math.Abs( (float)n.y ), az = Math.Abs( (float)n.z );
		if( bStrict ) { if( ax > ay && ax > az ) return 0; if( ay > ax && ay > az ) return 1; return 2; }
		return ax >= ay && ax >= az ? 0 : ay >= ax && ay >= az ? 1 : 2;
	}
	static float R3( float v ) { float t = v + 0.0005f; int s = (int)((double)t * 1000.0); return (float)((double)(float)s * 0.001); }
	static Dictionary<int, double[][]> ChartAlloc( Lmv m, Dictionary<int, object[]> km ) {
		var outm = new Dictionary<int, double[][]>();	// list tri -> { uv map (cluster axis), raster map (own axis) }
		Func<int, bool> bLm = k => k < L.Count && (W[L[k][0]].fl & 0x84) == 0;
		var segs = new SortedDictionary<int, List<int>>();
		for( int k = 0; k < L.Count; k++ ) if( bLm( k ) ) { int s = W[L[k][0]].seg; List<int> l; if( !segs.TryGetValue( s, out l ) ) segs[s] = l = new List<int>(); l.Add( k ); }
		int nOk = 0, nBad = 0, nNew = 0;
		foreach( var sv in segs ) {
			var tl = sv.Value; int nOk0 = nOk, nBad0 = nBad;
			// the volume's lightmap and sample size from the master's charts of its triangles...
			int lb = -1; var slopes = new Dictionary<double, int>();
			foreach( int k in tl ) { object[] e; if( !km.TryGetValue( k, out e ) ) continue; lb = (int)e[0]; var r = (double[])e[1]; double sl = Math.Round( Math.Max( Math.Abs( r[0] ), Math.Abs( r[1] ) ), 4 ); int c; slopes.TryGetValue( sl, out c ); slopes[sl] = c + 1; }
			if( lb < 0 ) continue;
			int nW = m.size[lb][0], nH = m.size[lb][1];
			double slope = slopes.OrderByDescending( q => q.Value ).ThenBy( q => q.Key ).First().Key;
			float ss = (float)(1.0 / slope); { float best = ss; double be = 1e9; for( int d = -64; d <= 64; d++ ) { float c = (float)Math.Round( ss * 1000 ) / 1000f + d * 1e-6f; double e2 = Math.Abs( 1.0 / c - slope ); if( e2 < be ) { be = e2; best = c; } } ss = (float)Math.Round( (double)ss, 3 ); }
			var envSS = Environment.GetEnvironmentVariable( "SS_" + sv.Key ); if( envSS != null ) ss = (float)D2( envSS );
			float oo = 1.0f / ss;
			var taken = new HashSet<int>(); var alloc = new int[Math.Max( nW, 1024 )];
			var inVol = new HashSet<int>( tl );
			foreach( int head in tl ) {
				if( taken.Contains( head ) ) continue;
				var cl = new List<int> { head }; taken.Add( head ); int hax = FAx( N[head], false );
				var st = new Stack<int>(); st.Push( head );
				// AddTriEdgesToNeighborList: depth first over pEdgeTri[0..2]...
				Action<int> visit = null; visit = t => { for( int i = 0; i < 3; i++ ) { int t2 = Slot[t][i]; if( t2 < 0 || taken.Contains( t2 ) || !inVol.Contains( t2 ) ) continue; if( N[head].Dot( N[t2] ) > 0.9 && FAx( N[t2], false ) == hax ) { taken.Add( t2 ); cl.Add( t2 ); visit( t2 ); } } };
				visit( head );
				var mn = new float[3]; var mx = new float[3]; for( int a = 0; a < 3; a++ ) { mn[a] = float.MaxValue; mx[a] = float.MinValue; }
				foreach( int t in cl ) for( int j = 0; j < 3; j++ ) for( int a = 0; a < 3; a++ ) { float v = (float)C[t][j][a]; if( v < mn[a] ) mn[a] = v; if( v > mx[a] ) mx[a] = v; }
				var vmn = new float[3]; var vmx = new float[3]; var size = new int[3];
				for( int a = 0; a < 3; a++ ) {
					float r0 = R3( mn[a] ), r1 = R3( mx[a] );
					vmn[a] = (float)(ss * (float)Math.Floor( (double)(float)(r0 * oo) )); vmx[a] = (float)(ss * (float)Math.Ceiling( (double)(float)(r1 * oo) ));
					if( a == 2 && Math.Abs( vmn[a] ) < 0.000001f ) vmn[a] = 0;
					size[a] = (int)((double)(vmx[a] - vmn[a]) * oo) + 5;
				}
				int ax = FAx( N[head], true ); int ia = ax == 0 ? 1 : 0, ib = ax == 2 ? 1 : 2;
				int w = size[ia], h = size[ib]; float sa = 1, sb = 1;
				if( w > nW ) { sa = (float)nW / w; w = nW; } if( h > nH ) { sb = (float)nH / h; h = nH; }
				if( w < 6 ) { sa = 6.0f / w; w = 6; } if( h < 6 ) { sb = 6.0f / h; h = 6; }
				// AllocLMapBlock...
				int best = nH, bx = -1, by = 0;
				if( w <= nW && h <= nH ) for( int i = 0; i <= nW - w; i++ ) { int b2 = 0, j; for( j = 0; j < w; j++ ) { if( alloc[i + j] >= best ) break; if( alloc[i + j] > b2 ) b2 = alloc[i + j]; } if( j == w ) { bx = i; by = best = b2; } }
				if( bx < 0 || best + h > nH ) { Console.WriteLine( "chartalloc: seg {0} does not fit (cluster at list {1}); left as the master has it", sv.Key, head ); goto NextSeg; }
				for( int i = 0; i < w; i++ ) alloc[bx + i] = best + h;
				double ka = (double)(oo * sa), kb = (double)(oo * sb);
				if( Environment.GetEnvironmentVariable( "CHARTSEG" ) == sv.Key.ToString() && Environment.GetEnvironmentVariable( "CHARTTRIS" ) == "1" ) foreach( int t in cl ) { object[] e1; string mm = km.TryGetValue( t, out e1 ) ? string.Format( IC, "x {0:F2} y {1:F2}", ((double[])e1[1])[2] - 0.5 + vmn[(int)((double[])e1[1])[6]] * ((double[])e1[1])[0], ((double[])e1[1])[5] - 0.5 + vmn[(int)((double[])e1[1])[7]] * ((double[])e1[1])[4] ) : "none";
					Console.WriteLine( "    t {0} walk {1} mtl {2} fl {3:x} n {4:F3},{5:F3},{6:F3} slot {7} | {8} | {9:F2},{10:F2},{11:F2} {12:F2},{13:F2},{14:F2} {15:F2},{16:F2},{17:F2}", t, L[t][0], W[L[t][0]].mtl, W[L[t][0]].fl, N[t].x, N[t].y, N[t].z, string.Join( ";", Slot[t] ), mm, C[t][0].x, C[t][0].y, C[t][0].z, C[t][1].x, C[t][1].y, C[t][1].z, C[t][2].x, C[t][2].y, C[t][2].z ); }
				if( Environment.GetEnvironmentVariable( "CHARTSEG" ) == sv.Key.ToString() ) { object[] e0; string ms = "-"; foreach( int t in cl ) if( km.TryGetValue( t, out e0 ) ) { var q = (double[])e0[1]; ms = string.Format( IC, "master ax {0},{1} k {2:F4},{3:F4} x {4:F3} y {5:F3} (list {6})", q[6], q[7], q[0] + q[1], q[3] + q[4], q[2] - 0.5 + vmn[(int)q[6]] * (q[0] + q[1]), q[5] - 0.5 + vmn[(int)q[7]] * (q[3] + q[4]), t ); break; }
					Console.WriteLine( "  cl head {0} n {1} ax {2} size {3},{4},{5} vmn {6},{7},{8} w {9} h {10} at {11},{12} k {13:F4},{14:F4} | {15}", head, cl.Count, ax, size[0], size[1], size[2], vmn[0], vmn[1], vmn[2], w, h, bx, by, ka, kb, ms ); }
				foreach( int t in cl ) {
					var uvm = new double[] { ka, 0, bx + 0.5 - vmn[ia] * ka, 0, kb, by + 0.5 - vmn[ib] * kb, ia, ib };
					int oax = FAx( N[t], false ); int oa = oax == 0 ? 1 : 0, ob = oax == 2 ? 1 : 2;
					var rm = new double[] { ka, 0, bx + 0.5 - vmn[oa] * ka, 0, kb, by + 0.5 - vmn[ob] * kb, oa, ob };
					object[] e;
					if( km.TryGetValue( t, out e ) ) {
						var mb = (double[])e[1]; double err = 0; for( int j = 0; j < 3; j++ ) for( int c = 0; c < 2; c++ ) err = Math.Max( err, Math.Abs( AffU( mb, C[t][j], c ) - AffU( uvm, C[t][j], c ) ) );
						if( err < 0.01 ) { nOk++; if( oax != ax ) outm[t] = new[] { mb, rm }; } else { nBad++; if( nBad <= 10 ) Console.WriteLine( "chartalloc: list {0} seg {1} off by {2:F3} (alloc x {3} y {4} w {5} h {6})", t, sv.Key, err, bx, by, w, h ); }
					} else { outm[t] = new[] { uvm, rm, new double[] { lb } }; nNew++; }
				}
			}
			NextSeg:;
			if( nBad > nBad0 && Environment.GetEnvironmentVariable( "CHARTDBG" ) == "1" ) { var ck = new Dictionary<string, int>(); foreach( int t in tl ) { string q = CK( C[t][0], C[t][1], C[t][2] ); int c; ck.TryGetValue( q, out c ); ck[q] = c + 1; } Console.WriteLine( "chartalloc: seg {0} ok {1} off {2} of {3}, duplicate triangles {4}, first list {5}", sv.Key, nOk - nOk0, nBad - nBad0, tl.Count, ck.Values.Count( q => q > 1 ), tl[0] ); }
		}
		Console.WriteLine( "chartalloc: {0} list triangles where the master's chart, {1} not, {2} charts added", nOk, nBad, nNew );
		return outm;
	}
	static List<Tex> TexelsWalk( Lmv m, Dictionary<int, int> map ) {
		// per list triangle: the first master piece with a usable map, both sides...
		var km = new Dictionary<int, object[]>(); int nPieces = 0;
		foreach( var kv in map.OrderBy( q => q.Key ) ) {
			int k = kv.Value; if( km.ContainsKey( k ) ) continue; var f = m.tri[kv.Key];
			int lb = m.lm[kv.Key][1], la = m.lm[kv.Key][0];
			double[] mb = AffMap( f, 18, m.size[lb][0], m.size[lb][1] ), ma = AffMap( f, 12, m.size[la][0], m.size[la][1] ); if( mb == null || ma == null ) continue;
			km[k] = new object[] { lb, mb, la, ma }; nPieces++;
		}
		if( Environment.GetEnvironmentVariable( "CHARTALLOC" ) == "1" ) {
			foreach( var kv in ChartAlloc( m, km ) ) {
				object[] e; if( km.TryGetValue( kv.Key, out e ) ) km[kv.Key] = new object[] { e[0], e[1], e[2], e[3], kv.Value[1] };
				else km[kv.Key] = new object[] { (int)kv.Value[2][0], kv.Value[0], -1, null, kv.Value[1] };
			}
		}
		var cov = new Dictionary<long, int>();
		foreach( var kv in km ) {
			int k = kv.Key, lb = (int)kv.Value[0]; var mb = kv.Value.Length > 4 ? (double[])kv.Value[4] : (double[])kv.Value[1]; int Wd = m.size[lb][0], H = m.size[lb][1];
			var fc = new double[3, 2]; for( int j = 0; j < 3; j++ ) { fc[j, 0] = AffU( mb, C[k][j], 0 ); fc[j, 1] = AffU( mb, C[k][j], 1 ); }
			foreach( var xy in Raster( fc, Wd, H ) ) {
				long key = ((long)lb << 40) | ((long)xy[1] << 20) | (long)xy[0]; int cur;
				if( !cov.TryGetValue( key, out cur ) || k < cur ) cov[key] = k;
			}
		}
		Console.WriteLine( "texels: {0} list triangles rasterized from their own corners", km.Count );
		var TX = new List<Tex>();
		foreach( var kv in cov ) {
			int lb = (int)(kv.Key >> 40), y = (int)((kv.Key >> 20) & 0xFFFFF), x = (int)(kv.Key & 0xFFFFF); int k = kv.Value; var e = km[k];
			var mb = (double[])e[1]; int la = (int)e[2]; var ma = (double[])e[3]; int Wd = m.size[lb][0], H = m.size[lb][1];
			var cc = C[k]; var u = new double[3]; var v = new double[3]; for( int j = 0; j < 3; j++ ) { u[j] = AffU( mb, cc[j], 0 ); v[j] = AffU( mb, cc[j], 1 ); }
			double[] l = Bary( u[0], v[0], u[1], v[1], u[2], v[2], x + 0.5, y + 0.5 ); if( l == null ) continue;
			var t = new Tex(); t.o = k; t.lb = lb; t.x = x; t.y = y;
			t.P = cc[0] * l[0] + cc[1] * l[1] + cc[2] * l[2];
			for( int j = 0; j < 3; j++ ) if( l[j] < 0 ) { V3 A = cc[(j + 1) % 3], B = cc[(j + 2) % 3], ed = B - A; double hh = ed.Cross( cc[j] - A ).Len() / Math.Max( ed.Len(), 1e-9 ); t.outd = Math.Max( t.outd, -l[j] * hh ); }
			{
				V3 v0 = t.P - C[k][0], e2 = C[k][2] - C[k][0], e1 = C[k][1] - C[k][0]; double fm = 1.0 / Math.Max( e1.Cross( e2 ).Len(), 1e-12 );
				double fS = Math.Max( 0, Math.Min( 1, v0.Cross( e2 ).Dot( N[k] ) * fm ) ), fT = Math.Max( 0, Math.Min( 1, e1.Cross( v0 ).Dot( N[k] ) * fm ) ), fR = Math.Max( 0, Math.Min( 1, 1 - (fS + fT) ) );
				V3 nI = VN[k][0] * fR + VN[k][1] * fS + VN[k][2] * fT; double ln = nI.Len();
				t.nI = ln > 0.01 ? nI * (1 / ln) : new V3( 0, 1, 0 );
				if( VN[k][0].Len() < 0.01 ) t.nI = N[k];
			}
			if( la < 0 ) { for( int c = 0; c < 3; c++ ) { t.ours[c] = m.img[lb][(y * Wd + x) * 3 + c]; t.ret[c] = t.ours[c]; } TX.Add( t ); continue; }
			int Wr = m.size[la][0], Hr = m.size[la][1];
			double qx = AffU( ma, t.P, 0 ), qy = AffU( ma, t.P, 1 );
			int xr = Math.Min( Math.Max( (int)Math.Floor( qx ), 0 ), Wr - 1 ), yr = Math.Min( Math.Max( (int)Math.Floor( qy ), 0 ), Hr - 1 );
			for( int c = 0; c < 3; c++ ) { t.ours[c] = m.img[lb][(y * Wd + x) * 3 + c]; t.ret[c] = m.img[la][(yr * Wr + xr) * 3 + c]; }
			TX.Add( t );
		}
		return TX;
	}
	static void LoadWalk( string fn ) {
		var lines = File.ReadAllLines( fn );
		for( int i = 1; i < lines.Length; i++ ) {
			var p = lines[i].Split( ',' ); var w = new WTri();
			w.place = int.Parse( p[0] ); w.seg = int.Parse( p[1] ); w.mtl = int.Parse( p[2] ); w.tex = p[3]; w.fl = int.Parse( p[4] ); w.two = int.Parse( p[5] ); w.sh = int.Parse( p[6] );
			for( int k = 0; k < 3; k++ ) w.c[k] = new V3( D2( p[7 + 3 * k] ), D2( p[8 + 3 * k] ), D2( p[9 + 3 * k] ) );
			for( int k = 0; k < 3; k++ ) w.vn[k] = p.Length > 16 ? new V3( D2( p[16 + 3 * k] ), D2( p[17 + 3 * k] ), D2( p[18 + 3 * k] ) ) : new V3( 0, 0, 0 );
			W.Add( w );
		}
	}
	static bool InList( WTri w ) {
		if( (w.fl & 1) != 0 ) return false;
		if( (w.fl & 0x20) != 0 && (w.fl & 0x80) == 0 ) return false;
		if( w.sh == 18 || w.sh == 31 ) return false;
		return true;
	}
	static void BuildList( List<int> Order ) {
		if( Order == null ) Order = Enumerable.Range( 0, W.Count ).ToList();
		var L1 = new List<int[]>(); var late = new Dictionary<long, List<int[]>>(); var lastof = new Dictionary<long, int>();
		foreach( int wi in Order ) {
			var w = W[wi]; if( !InList( w ) ) continue;
			long k = (long)w.seg * 100000 + w.mtl;
			L1.Add( new[] { wi, 0 } ); lastof[k] = L1.Count - 1;
			if( w.two != 0 ) { List<int[]> l; if( !late.TryGetValue( k, out l ) ) late[k] = l = new List<int[]>(); l.Add( new[] { wi, 1 } ); }
		}
		var ins = new Dictionary<int, List<int[]>>(); foreach( var kv in late ) ins[lastof[kv.Key]] = kv.Value;
		for( int n = 0; n < L1.Count; n++ ) { L.Add( L1[n] ); List<int[]> l; if( ins.TryGetValue( n, out l ) ) L.AddRange( l ); }
		int nn = L.Count; C = new V3[nn][]; VN = new V3[nn][]; N = new V3[nn]; D = new double[nn]; Block = new bool[nn];
		for( int k = 0; k < nn; k++ ) {
			var w = W[L[k][0]];
			C[k] = L[k][1] == 0 ? new[] { w.c[0], w.c[1], w.c[2] } : new[] { w.c[1], w.c[0], w.c[2] };
			VN[k] = L[k][1] == 0 ? new[] { w.vn[0], w.vn[1], w.vn[2] } : new[] { w.vn[1] * -1, w.vn[0] * -1, w.vn[2] * -1 };
			V3 nr = (C[k][1] - C[k][0]).Cross( C[k][2] - C[k][0] ); double m = nr.Len(); if( m == 0 ) m = 1; N[k] = nr * (1 / m);
			D[k] = -N[k].Dot( C[k][0] ); Block[k] = (w.fl & 0x40) == 0; if( Environment.GetEnvironmentVariable( "NOBLOCKTWO" ) == "1" && w.two != 0 ) Block[k] = false; if( Environment.GetEnvironmentVariable( "NOBLOCKBACK" ) == "1" && L[k][1] != 0 ) Block[k] = false;
		}
	}
	static string VK( V3 p ) { return Math.Round( p.x * 100 ) + "," + Math.Round( p.y * 100 ) + "," + Math.Round( p.z * 100 ); }
	static void Links() {
		int n = L.Count; var V = new Dictionary<string, List<int>>();
		var key = new long[n, 3, 3];
		for( int i = 0; i < n; i++ ) for( int k = 0; k < 3; k++ ) {
			key[i, k, 0] = (long)Math.Round( C[i][k].x * 100 ); key[i, k, 1] = (long)Math.Round( C[i][k].y * 100 ); key[i, k, 2] = (long)Math.Round( C[i][k].z * 100 );
			string s = key[i, k, 0] + "," + key[i, k, 1] + "," + key[i, k, 2]; List<int> l; if( !V.TryGetValue( s, out l ) ) V[s] = l = new List<int>(); l.Add( i );
		}
		Slot = new int[n][]; Nm = new int[n];
		for( int i = 0; i < n; i++ ) Slot[i] = new[] { -1, -1, -1 };
		for( int i = 0; i < n; i++ ) {
			var cand = new SortedSet<int>();
			for( int k = 0; k < 3; k++ ) for( int dx = -1; dx <= 1; dx++ ) for( int dy = -1; dy <= 1; dy++ ) for( int dz = -1; dz <= 1; dz++ ) {
				List<int> l; if( V.TryGetValue( (key[i, k, 0] + dx) + "," + (key[i, k, 1] + dy) + "," + (key[i, k, 2] + dz), out l ) ) foreach( int j in l ) if( j > i ) cand.Add( j );
			}
			foreach( int j in cand ) {
				if( Nm[i] >= 3 ) break;
				var ma = new List<int>(); var mb = new List<int>();
				for( int x = 0; x < 3; x++ ) {
					if( ma.Count >= 2 ) break;
					for( int y = 0; y < 3; y++ ) {
						if( Math.Abs( C[i][x].x - C[j][y].x ) < 0.01 && Math.Abs( C[i][x].y - C[j][y].y ) < 0.01 && Math.Abs( C[i][x].z - C[j][y].z ) < 0.01 ) { ma.Add( x ); mb.Add( y ); break; }
					}
				}
				if( ma.Count != 2 ) continue;
				Slot[i][Edge( ma )] = j; Nm[i]++; Slot[j][Edge( mb )] = i; Nm[j]++;
			}
		}
		for( int c = 0; c < n; c++ ) foreach( int o in Slot[c] ) if( o >= 0 ) { HashSet<int> h; if( !SkipBy.TryGetValue( o, out h ) ) SkipBy[o] = h = new HashSet<int>(); h.Add( c ); }
		for( int i = 0; i < n; i++ ) for( int a = 0; a < 3; a++ ) {
			string ka = key[i, a, 0] + "," + key[i, a, 1] + "," + key[i, a, 2], kb = key[i, (a + 1) % 3, 0] + "," + key[i, (a + 1) % 3, 1] + "," + key[i, (a + 1) % 3, 2];
			string e = string.CompareOrdinal( ka, kb ) < 0 ? ka + "|" + kb : kb + "|" + ka; HashSet<int> h; if( !Edges.TryGetValue( e, out h ) ) Edges[e] = h = new HashSet<int>(); h.Add( i );
		}
		foreach( var m in Edges.Values ) foreach( int i in m ) { HashSet<int> h; if( !Adj.TryGetValue( i, out h ) ) Adj[i] = h = new HashSet<int>(); foreach( int j in m ) if( j != i ) h.Add( j ); }
	}
	static int Edge( List<int> m ) {
		if( (m[0] == 0 && m[1] == 1) || (m[0] == 1 && m[1] == 0) ) return 0;
		if( (m[0] == 1 && m[1] == 2) || (m[0] == 2 && m[1] == 1) ) return 1;
		return 2;
	}
	static bool Coplanar( int c, int o ) { for( int k = 0; k < 3; k++ ) if( Math.Abs( (C[c][k] - C[o][0]).Dot( N[o] ) ) > 0.001 ) return false; return true; }
	// ---- lmv ----
	class Lmv { public int na, nb; public List<int[]> size = new List<int[]>(); public List<byte[]> img = new List<byte[]>(); public List<float[]> tri = new List<float[]>(); public List<int[]> lm = new List<int[]>(); }
	static Lmv LoadLmv( string fn ) {
		byte[] b; using( var g = new GZipStream( File.OpenRead( fn ), CompressionMode.Decompress ) ) using( var ms = new MemoryStream() ) { g.CopyTo( ms ); b = ms.ToArray(); }
		var r = new Lmv(); int o = 0; o += 4; r.na = BitConverter.ToInt32( b, o ); o += 4; r.nb = BitConverter.ToInt32( b, o ); o += 4; int nt = BitConverter.ToInt32( b, o ); o += 4;
		for( int i = 0; i < r.na + r.nb; i++ ) { int w = BitConverter.ToUInt16( b, o ), h = BitConverter.ToUInt16( b, o + 2 ); o += 4; var im = new byte[w * h * 3]; Array.Copy( b, o, im, 0, im.Length ); o += im.Length; r.size.Add( new[] { w, h } ); r.img.Add( im ); }
		for( int i = 0; i < nt; i++ ) {
			int la = BitConverter.ToUInt16( b, o ), lb = BitConverter.ToUInt16( b, o + 2 ); var f = new float[24];
			for( int k = 0; k < 24; k++ ) f[k] = BitConverter.ToSingle( b, o + 4 + 4 * k ); o += 100;
			r.tri.Add( f ); r.lm.Add( new[] { la, r.na + lb } );
		}
		return r;
	}
	static string CK( V3 a, V3 b, V3 c ) { var l = new[] { a, b, c }.Select( p => Math.Round( (double)(float)p.x * 500 ) + "," + Math.Round( (double)(float)p.y * 500 ) + "," + Math.Round( (double)(float)p.z * 500 ) ).OrderBy( s => s, StringComparer.Ordinal ); return string.Join( "|", l ); }
	static List<Tex> Texels( Lmv m ) {
		var idx = new Dictionary<string, List<int>>();
		for( int k = 0; k < L.Count; k++ ) { string s = CK( C[k][0], C[k][1], C[k][2] ); List<int> l; if( !idx.TryGetValue( s, out l ) ) idx[s] = l = new List<int>(); l.Add( k ); }
		var map = new Dictionary<int, int>();
		for( int i = 0; i < m.tri.Count; i++ ) {
			var f = m.tri[i]; V3 nl = new V3( f[0], f[1], f[2] );
			List<int> ks; if( !idx.TryGetValue( CK( new V3( f[3], f[4], f[5] ), new V3( f[6], f[7], f[8] ), new V3( f[9], f[10], f[11] ) ), out ks ) ) { int kc = Containing( new V3( (f[3] + f[6] + f[9]) / 3, (f[4] + f[7] + f[10]) / 3, (f[5] + f[8] + f[11]) / 3 ), nl ); if( kc < 0 ) continue; ks = new List<int> { kc }; }
			int k = ks[0]; if( ks.Count > 1 ) { var k2 = ks.Where( q => N[q].Dot( nl ) > 0 ).ToList(); if( k2.Count > 0 ) k = k2[0]; }
			map[i] = k;
		}
		var cov = new Dictionary<long, int[]>();
		foreach( var kv in map ) {
			var f = m.tri[kv.Key]; int lb = m.lm[kv.Key][1]; int Wd = m.size[lb][0], H = m.size[lb][1];
			var fc = new double[3, 2]; for( int j = 0; j < 3; j++ ) { fc[j, 0] = f[18 + 2 * j] * Wd; fc[j, 1] = f[19 + 2 * j] * H; }
			foreach( var xy in Raster( fc, Wd, H ) ) {
				long key = ((long)lb << 40) | ((long)xy[1] << 20) | (long)xy[0]; int[] cur;
				if( !cov.TryGetValue( key, out cur ) || kv.Value < cur[0] ) cov[key] = new[] { kv.Value, kv.Key };
			}
		}
		var TX = new List<Tex>();
		foreach( var kv in cov ) {
			int lb = (int)(kv.Key >> 40), y = (int)((kv.Key >> 20) & 0xFFFFF), x = (int)(kv.Key & 0xFFFFF); int k = kv.Value[0], ti = kv.Value[1];
			var f = m.tri[ti]; int Wd = m.size[lb][0], H = m.size[lb][1];
			double[] l = Bary( f[18] * Wd, f[19] * H, f[20] * Wd, f[21] * H, f[22] * Wd, f[23] * H, x + 0.5, y + 0.5 ); if( l == null ) continue;
			var cc = new[] { new V3( f[3], f[4], f[5] ), new V3( f[6], f[7], f[8] ), new V3( f[9], f[10], f[11] ) };
			var t = new Tex(); t.o = k; t.lb = lb; t.x = x; t.y = y;
			t.P = cc[0] * l[0] + cc[1] * l[1] + cc[2] * l[2];
			for( int j = 0; j < 3; j++ ) if( l[j] < 0 ) { V3 A = cc[(j + 1) % 3], B = cc[(j + 2) % 3], e = B - A; double h = e.Cross( cc[j] - A ).Len() / Math.Max( e.Len(), 1e-9 ); t.outd = Math.Max( t.outd, -l[j] * h ); }
			{
				V3 v0 = t.P - C[k][0], e2 = C[k][2] - C[k][0], e1 = C[k][1] - C[k][0]; double fm = 1.0 / Math.Max( e1.Cross( e2 ).Len(), 1e-12 );
				double fS = Math.Max( 0, Math.Min( 1, v0.Cross( e2 ).Dot( N[k] ) * fm ) ), fT = Math.Max( 0, Math.Min( 1, e1.Cross( v0 ).Dot( N[k] ) * fm ) ), fR = Math.Max( 0, Math.Min( 1, 1 - (fS + fT) ) );
				V3 nI = VN[k][0] * fR + VN[k][1] * fS + VN[k][2] * fT; double ln = nI.Len();
				t.nI = ln > 0.01 ? nI * (1 / ln) : new V3( 0, 1, 0 );
				if( VN[k][0].Len() < 0.01 ) t.nI = N[k];
			}
			int la = m.lm[ti][0]; int Wr = m.size[la][0], Hr = m.size[la][1];
			double qx = l[0] * f[12] * Wr + l[1] * f[14] * Wr + l[2] * f[16] * Wr, qy = l[0] * f[13] * Hr + l[1] * f[15] * Hr + l[2] * f[17] * Hr;
			int xr = Math.Min( Math.Max( (int)Math.Floor( qx ), 0 ), Wr - 1 ), yr = Math.Min( Math.Max( (int)Math.Floor( qy ), 0 ), Hr - 1 );
			for( int c = 0; c < 3; c++ ) { t.ours[c] = m.img[lb][(y * Wd + x) * 3 + c]; t.ret[c] = m.img[la][(yr * Wr + xr) * 3 + c]; }
			TX.Add( t );
		}
		Console.WriteLine( "lmv: {0} of {1} triangles mapped to the list", map.Count, m.tri.Count );
		return TX;
	}
	static double[] Bary( double x0, double y0, double x1, double y1, double x2, double y2, double qx, double qy ) {
		double d = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2); if( Math.Abs( d ) < 1e-12 ) return null;
		double l0 = ((y1 - y2) * (qx - x2) + (x2 - x1) * (qy - y2)) / d, l1 = ((y2 - y0) * (qx - x2) + (x0 - x2) * (qy - y2)) / d;
		return new[] { l0, l1, 1 - l0 - l1 };
	}
	static List<int[]> Raster( double[,] f0, int Wd, int H ) {
		var fc = new double[4, 2];
		for( int i = 0; i < 3; i++ ) {
			double s = f0[i, 0], t = f0[i, 1];
			if( s > Wd ) s = Wd - 0.5; if( s < 0 ) s = 0; if( t > H ) t = H - 0.5; if( t < 0 ) t = 0;
			fc[i, 0] = (float)s; fc[i, 1] = (float)t;
		}
		fc[3, 0] = fc[0, 0]; fc[3, 1] = fc[0, 1];
		int min_y = H, max_y = 0; var mnx = new Dictionary<int, int>(); var mxx = new Dictionary<int, int>();
		Action<int, int> mark = ( x, y ) => { int v; if( !mnx.TryGetValue( y, out v ) || x < v ) mnx[y] = x; if( !mxx.TryGetValue( y, out v ) || x > v ) mxx[y] = x; };
		for( int i = 0; i < 3; i++ ) {
			double xf = fc[i, 0], yf = fc[i, 1], dx = fc[i + 1, 0] - xf, dy = fc[i + 1, 1] - yf;
			if( Math.Abs( dx ) < 1e-7 && Math.Abs( dy ) < 1e-7 ) continue;
			int x = (int)xf, y = (int)yf; if( y < min_y ) min_y = y; if( y > max_y ) max_y = y; int guard = 0;
			if( Math.Abs( dx ) > Math.Abs( dy ) ) {
				double yfrac; int xinc;
				if( dx > 0 ) { yfrac = yf + (Math.Floor( xf ) - xf) * dy / dx; xinc = 1; } else if( dx < 0 ) { yfrac = yf + (Math.Floor( xf ) + 1 - xf) * dy / dx; xinc = -1; } else { yfrac = yf; xinc = 0; }
				double ystep = dx != 0 ? dy / Math.Abs( dx ) : 0;
				while( true ) {
					mark( x, y );
					if( x == (int)fc[i + 1, 0] || x < 0 || x > Wd ) break;
					yfrac += ystep;
					if( dy > 0 ) { if( yfrac > y + 1.0 ) { y++; mark( x, y ); } } else { if( yfrac < y ) { y--; mark( x, y ); } }
					x += xinc; if( ++guard > 4 * (Wd + H) ) break;
				}
			} else {
				double xfrac; int yinc;
				if( dy > 0 ) { xfrac = xf + (Math.Floor( yf ) - yf) * dx / dy; yinc = 1; } else if( dy < 0 ) { xfrac = xf + (Math.Floor( yf ) + 1 - yf) * dx / dy; yinc = -1; } else { xfrac = xf; yinc = 0; }
				double xstep = dy != 0 ? dx / Math.Abs( dy ) : 0;
				while( true ) {
					mark( x, y );
					if( y == (int)fc[i + 1, 1] || y < 0 || y > H ) break;
					xfrac += xstep;
					if( dx > 0 ) { if( xfrac > x + 1.0 ) { x++; mark( x, y ); } } else { if( xfrac < x ) { x--; mark( x, y ); } }
					y += yinc; if( ++guard > 4 * (Wd + H) ) break;
				}
			}
		}
		var outl = new List<int[]>();
		for( int y = Math.Max( min_y, 0 ); y <= Math.Min( max_y, H - 1 ); y++ ) {
			int a, b; if( !mnx.TryGetValue( y, out a ) ) continue; b = mxx[y];
			for( int x = Math.Max( a, 0 ); x <= Math.Min( b, Wd - 1 ); x++ ) outl.Add( new[] { x, y } );
		}
		return outl;
	}
	// ---- lights ----
	static List<Light> LoadLights( string fn ) {
		var rx = new Regex( @"^#\d+\s+(\S+)\s+type (\d) flags (0x[0-9a-f]+) .* at \(([-\d.eE]+), ([-\d.eE]+), ([-\d.eE]+)\) r ([-\d.eE]+) colour ([-\d.eE]+)/([-\d.eE]+)/([-\d.eE]+) x([-\d.eE]+) spot ([-\d.eE]+)/([-\d.eE]+) dir \(([-\d.eE]+), ([-\d.eE]+), ([-\d.eE]+)\)" );
		var o = new List<Light>();
		foreach( string ln in File.ReadAllLines( fn ) ) {
			var m = rx.Match( ln ); if( !m.Success ) continue;
			int ty = int.Parse( m.Groups[2].Value ); int fl = Convert.ToInt32( m.Groups[3].Value, 16 );
			if( ty == 3 || ((fl & 0x20) == 0 && !(Environment.GetEnvironmentVariable( "CAST" ) == "1" && (fl & 0x200) != 0)) || (fl & 0x2) != 0 ) continue;
			var Lt = new Light(); Lt.name = m.Groups[1].Value; Lt.ty = ty;
			Lt.p = new V3( D2( m.Groups[4].Value ), D2( m.Groups[5].Value ), D2( m.Groups[6].Value ) ); Lt.r0 = D2( m.Groups[7].Value ); Lt.r = PasmRadius( Lt.r0 );
			double x = D2( m.Groups[11].Value ); Lt.lum = (D2( m.Groups[8].Value ) + D2( m.Groups[9].Value ) + D2( m.Groups[10].Value )) / 3 * x; Lt.col = new[] { D2( m.Groups[8].Value ) * x, D2( m.Groups[9].Value ) * x, D2( m.Groups[10].Value ) * x }; Lt.lmonly = (fl & 0x10) != 0;
			Lt.str = x; Lt.I = ty == 2 ? 1 : Lt.r * (ty == 0 ? 20 : 1);
			Lt.cin = Math.Cos( D2( m.Groups[12].Value ) * 0.5 ); Lt.cout = Math.Cos( D2( m.Groups[13].Value ) * 0.5 );
			Lt.d = new V3( D2( m.Groups[14].Value ), D2( m.Groups[15].Value ), D2( m.Groups[16].Value ) );
			o.Add( Lt );
		}
		return o;
	}
	static List<Tuple<V3, double, double[]>> LoadSky( string aid, string hem ) {
		var A = new Dictionary<string, string>();
		foreach( string ln in File.ReadAllLines( aid ) ) { if( ln.StartsWith( "#" ) || !ln.Contains( "=" ) ) continue; int k = ln.IndexOf( '=' ); A[ln.Substring( 0, k ).Trim()] = ln.Substring( k + 1 ).Trim(); }
		Func<string, double> g = k => A.ContainsKey( k ) ? D2( A[k] ) : 0;
		int det = (int)g( "light_map_skylight_detail" ); double it = g( "light_map_skylight_intens" );
		double[] hz = { g( "light_map_skylight_horiz_red" ) / 255, g( "light_map_skylight_horiz_green" ) / 255, g( "light_map_skylight_horiz_blue" ) / 255 };
		double[] zn = { g( "light_map_skylight_zenith_red" ) / 255, g( "light_map_skylight_zenith_green" ) / 255, g( "light_map_skylight_zenith_blue" ) / 255 };
		var o = new List<Tuple<V3, double, double[]>>();
		if( det == 0 || it == 0 || hz.Sum() + zn.Sum() == 0 ) return o;
		string txt = File.ReadAllText( hem ); string name = det == 1 ? "Hemisphere_afIco1" : "Hemisphere_afIco2";
		string body = txt.Substring( txt.IndexOf( name ) ); body = body.Substring( body.IndexOf( '{' ) + 1 ); body = body.Substring( 0, body.IndexOf( '}' ) );
		var v = Regex.Matches( body, @"-?\d+\.\d+" ).Cast<Match>().Select( q => D2( q.Value ) ).ToList();
		int np = v.Count / 3; double mul = it / (np - 1);
		for( int i = 0; i + 2 < v.Count; i += 3 ) {
			V3 V = new V3( v[i], v[i + 2], v[i + 1] ); double lum = 0;
			for( int c = 0; c < 3; c++ ) lum += Math.Max( 0, Math.Min( 1, hz[c] + (zn[c] - hz[c]) * V.y ) );
			var pc = new double[3]; for( int c = 0; c < 3; c++ ) pc[c] = mul * Math.Max( 0, Math.Min( 1, hz[c] + (zn[c] - hz[c]) * V.y ) ); o.Add( Tuple.Create( V, mul * lum / 3, pc ) );
		}
		return o;
	}
	// ---- rays ----
	static double Cell = 4; static V3 Go; static Dictionary<long, List<int>> Grid = new Dictionary<long, List<int>>(); static int[] Ghi = new int[3];
	static long GK( int x, int y, int z ) { return ((long)(x + 1000) << 40) | ((long)(y + 1000) << 20) | (long)(z + 1000); }
	static void BuildGrid() {
		double[] mn = { 1e30, 1e30, 1e30 }, mx = { -1e30, -1e30, -1e30 };
		for( int t = 0; t < C.Length; t++ ) for( int k = 0; k < 3; k++ ) for( int a = 0; a < 3; a++ ) { mn[a] = Math.Min( mn[a], C[t][k][a] ); mx[a] = Math.Max( mx[a], C[t][k][a] ); }
		Go = new V3( mn[0] - 1, mn[1] - 1, mn[2] - 1 );
		for( int a = 0; a < 3; a++ ) Ghi[a] = (int)Math.Floor( (mx[a] - Go[a]) / Cell ) + 1;
		for( int t = 0; t < C.Length; t++ ) {
			if( !Block[t] ) continue;
			int[] lo = new int[3], hi = new int[3];
			for( int a = 0; a < 3; a++ ) { double l = Math.Min( C[t][0][a], Math.Min( C[t][1][a], C[t][2][a] ) ), h = Math.Max( C[t][0][a], Math.Max( C[t][1][a], C[t][2][a] ) ); lo[a] = (int)Math.Floor( (l - Go[a]) / Cell ); hi[a] = (int)Math.Floor( (h - Go[a]) / Cell ); }
			for( int x = lo[0]; x <= hi[0]; x++ ) for( int y = lo[1]; y <= hi[1]; y++ ) for( int z = lo[2]; z <= hi[2]; z++ ) { List<int> l; long k = GK( x, y, z ); if( !Grid.TryGetValue( k, out l ) ) Grid[k] = l = new List<int>(); l.Add( t ); }
		}
	}
	static bool Hit( int t, V3 S, V3 dp, double eps, bool bdir ) {
		double den = N[t].Dot( dp ); if( den == 0 ) return false;
		double fd = D[t] + N[t].Dot( S ), u = -fd / den;
		if( !(u >= eps && Math.Abs( fd ) > 0.1 && (u < 1.0 || bdir)) ) return false;
		V3 Q = S + dp * u;
		for( int a = 0; a < 3; a++ ) { int b = (a + 1) % 3; if( (C[t][b] - C[t][a]).Cross( Q - C[t][a] ).Dot( N[t] ) < -1e-6 ) return false; }
		return true;
	}
	static IEnumerable<int> Blockers( int o, V3 S, V3 dp, double eps, bool bdir ) {
		HashSet<int> sk; if( o < 0 || !SkipBy.TryGetValue( o, out sk ) ) sk = new HashSet<int>();
		// clip the ray to the grid box...
		double t0 = 0, t1 = bdir ? 1e9 : 1.0;
		for( int a = 0; a < 3; a++ ) {
			double lo = Go[a], hi = Go[a] + Ghi[a] * Cell;
			if( dp[a] == 0 ) { if( S[a] < lo || S[a] > hi ) yield break; continue; }
			double ta = (lo - S[a]) / dp[a], tb = (hi - S[a]) / dp[a]; if( ta > tb ) { double q = ta; ta = tb; tb = q; }
			t0 = Math.Max( t0, ta ); t1 = Math.Min( t1, tb );
		}
		if( t0 > t1 ) yield break;
		V3 A = S + dp * t0, B = S + dp * t1;
		var seen = new HashSet<int>();
		double[] p = { (A.x - Go.x) / Cell, (A.y - Go.y) / Cell, (A.z - Go.z) / Cell }, q2 = { (B.x - Go.x) / Cell, (B.y - Go.y) / Cell, (B.z - Go.z) / Cell };
		int[] c = { (int)Math.Floor( p[0] ), (int)Math.Floor( p[1] ), (int)Math.Floor( p[2] ) }, end = { (int)Math.Floor( q2[0] ), (int)Math.Floor( q2[1] ), (int)Math.Floor( q2[2] ) };
		int[] step = new int[3]; double[] tmax = new double[3], tdel = new double[3];
		for( int a = 0; a < 3; a++ ) {
			double dd = q2[a] - p[a]; step[a] = Math.Sign( dd );
			if( dd != 0 ) { double nb = dd > 0 ? c[a] + 1 : c[a]; tmax[a] = (nb - p[a]) / dd; tdel[a] = Math.Abs( 1.0 / dd ); } else { tmax[a] = double.PositiveInfinity; tdel[a] = double.PositiveInfinity; }
		}
		for( int it = 0; it < 100000; it++ ) {
			List<int> l;
			if( Grid.TryGetValue( GK( c[0], c[1], c[2] ), out l ) ) foreach( int t in l ) {
				if( !seen.Add( t ) ) continue;
				if( o >= 0 && (t == o || Coplanar( t, o )) ) continue; if( sk.Contains( t ) && !NoSkip && !(NoSkipLava && W[L[t][0]].tex == "tedm_lava") ) continue;
				if( Hit( t, S, dp, eps, bdir ) ) yield return t;
			}
			if( c[0] == end[0] && c[1] == end[1] && c[2] == end[2] ) break;
			int k = tmax[0] < tmax[1] ? (tmax[0] < tmax[2] ? 0 : 2) : (tmax[1] < tmax[2] ? 1 : 2);
			if( tmax[k] > 1.0 ) break;
			c[k] += step[k]; tmax[k] += tdel[k];
		}
	}
}
