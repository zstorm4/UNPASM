using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	// one list's target: does an experiment give retail's strips and list
	class Tgt {
		public LList L; public int N; public int[] Of;		// (Of: id -> place in Want; ids are places in Want)
		public Dictionary<ulong,int> StripAt = new Dictionary<ulong,int>(); public List<ulong[]> Strip = new List<ulong[]>(); public List<int>[] Before;
		public int nMaxV; public Dictionary<ulong,int> IdOf = new Dictionary<ulong,int>();
		public Tgt( LList l ) {
			L = l; N = l.P.Count; for( int i = 0; i < N; i++ ) IdOf[Lab.K( l.Want[i] )] = i; if( IdOf.Count != N ) Console.WriteLine( "  doubles in " + l.Name );
			nMaxV = l.P.Max( t => t.Max() ); int at = l.nList;
			foreach( int[] t in l.T ) { int n = t.Count( z => z >= 0 ); var u = Enumerable.Range( at, n ).Select( z => Lab.K( l.Want[z] ) ).ToArray(); StripAt[u[0]] = Strip.Count; Strip.Add( u ); at += n; }
			if( at != N ) Console.WriteLine( "  strips do not fill" );
			Before = new List<int>[l.nList]; var Ca = new Queue<int>(); var In = new HashSet<int>();
			for( int i = 0; i < l.nList; i++ ) Before[i] = new List<int>();
			for( int a = 0; a < l.nList; a++ ) {
				Func<int,int> H = b => l.Want[b].Count( v => In.Contains( v ) ); int ha = H( a );
				for( int b = a + 1; b < l.nList; b++ ) { int hb = H( b ); if( hb == ha ) Before[b].Add( a ); }
				foreach( int v in l.Want[a] ) { if( In.Contains( v ) ) continue; if( Ca.Count == 18 ) In.Remove( Ca.Dequeue() ); Ca.Enqueue( v ); In.Add( v ); }
			}
		}
		public StripSim Sim = new StripSim(); public int[] FV, Id; public bool[] Have;
		public void Init( List<int[]> P ) { FV = P.SelectMany( t => t ).ToArray(); Id = P.Select( t => IdOf[Lab.K( t )] ).ToArray(); Sim.Init( FV, N, nMaxV, Id ); Sim.Hold = true; Have = new bool[N]; }
		public string Why; List<int> _Now = new List<int>(); public int NowStrips;
		// 1 fits; 0 the strips are right but the list's order is not; -1 not retail's
		public int Fits( SExp x ) {
			_Now.Clear(); int R = 1; NowStrips = 0; Why = "";
			foreach( SPiece p in Sim.Pieces( x ) ) {
				if( p.Count >= 12 ) {
					int[] I = StripSim.Indices( Sim.Faces( p ) ); var D = new List<ulong>();
					for( int t = 0; t + 2 < I.Length; t++ ) { int a = I[t], b = I[t + 1], c = I[t + 2]; if( a == b || b == c || a == c ) continue; D.Add( Lab.K( (t & 1) == 0 ? new[] { a, b, c } : new[] { b, a, c } ) ); }
					int s; if( !StripAt.TryGetValue( D[0], out s ) || !Strip[s].SequenceEqual( D ) ) { R = -1; Why = "strip"; break; } NowStrips++; continue;
				}
				for( int g = 0; g < p.G.Length; g++ ) {
					int id = p.G[g]; if( id < 0 ) { g += 2; continue; }
					if( id >= L.nList ) { R = -1; Why = "strip face loose"; break; }
					if( R > 0 ) foreach( int b in Before[id] ) if( !Have[b] ) { R = 0; Why = "L" + id + " needs L" + b; break; }
					Have[id] = true; _Now.Add( id );
				}
				if( R < 0 ) break;
			}
			foreach( int b in _Now ) Have[b] = false; return R;
		}
		public void Commit( int f, SExp x ) { foreach( ushort u in x.F ) if( u != 0xffff ) Have[u] = true; Sim.CommitAt( f, x ); }
	}
	static partial class Lab {
		static int Main( string[] a ) {
			if( a[0] == "walkjoin" || a[0] == "walkjoind" || a[0] == "wldkeys" || a[0] == "walklists" || a[0] == "clipattr" ) return Program.MainOld( a );
			if( a[0] == "nbfix" ) { XNb.Fix( a[1], a[2], a[3] ); return 0; }
			if( a[0] == "nbchk" ) { XNb.Run( a[1], int.Parse( a[2] ), a[3] ); return 0; }
			var Ls = Load( a[1] );
			if( a[0] == "rand" ) { XRand.Run( Ls.First( z => z.Name == a[2] ), int.Parse( a[3] ), int.Parse( a[4] ) ); return 0; }
			if( a[0] == "link" ) { XLink.Run( Ls, a[2], int.Parse( a[3] ), int.Parse( a[4] ) ); return 0; }
			if( a[0] == "has" ) { XHas.Run( Ls, a[2], int.Parse( a[3] ), int.Parse( a[4] ), int.Parse( a[5] ), a[6].Split( (char)44 ).Select( int.Parse ).ToArray(), a.Length < 8 ); return 0; }
			if( a[0] == "whole" ) { XWhole.Run( Ls, a[2], int.Parse( a[3] ), int.Parse( a[4] ), a[5], a[6] ); return 0; }
			if( a[0] == "fit" ) { var X = new XFit( Ls, a[2], a[3] ); X.Run( a[4] == "-" ? X.Rand( int.Parse( a[5] ) ) : X.Near( File.ReadAllLines( a[4] ).Select( z => int.Parse( z.Split( (char)9 )[0] ) ).ToList() ), int.Parse( a[5] ), double.Parse( a[6] ), double.Parse( a[7] ), a[8] ); return 0; }
			if( a[0] == "tell" ) { XTell.Run( Ls, a[2], a[3], a[4].Split( (char)44 ).Select( int.Parse ).ToArray() ); return 0; }
			if( a[0] == "str" ) { XStr.Run( Ls, a[2], int.Parse( a[3] ), 1 ); return 0; }
			if( a[0] == "win" ) { XWin.Run( Ls, a[2], a[3] == "" ? new int[0] : a[3].Split( (char)44 ).Select( int.Parse ).ToArray(), a[4] ); return 0; }
			if( a[0] == "start" ) { XStart.Run( Ls, a[2], a[3], int.Parse( a[4] ) ); return 0; }
			if( a[0] == "pull" ) { XPull.Run( Ls, a[2], int.Parse( a[3] ), int.Parse( a[4] ), int.Parse( a[5] ), a[6] ); return 0; }
			if( a[0] == "one" ) { XOne.Run( Ls, int.Parse( a[2] ), int.Parse( a[3] ), int.Parse( a[4] ), int.Parse( a[5] ), a[6] ); return 0; }
			if( a[0] == "cloud" ) { XCloud.Run( Ls, Load( a[2] ), a[3], a[4], "34a00000 00000000 3498eee6", "34a00000 bf19d1ad 34992108", int.Parse( a[5] ), double.Parse( a[6] ), a[7] ); return 0; }
			if( a[0] == "path" ) { XPath.Run( Ls, int.Parse( a[2] ), int.Parse( a[3] ) ); return 0; }
			if( a[0] == "before" ) { XBefore.Run( Ls, a[2], a[3], a[4] ); return 0; }
			if( a[0] == "dub" ) { XDub.Run( Ls, a[2] ); return 0; }
			if( a[0] == "two" ) { XTwo.Run( Ls, a[2], a[3], a[4] ); return 0; }
			if( a[0] == "sat" ) { XSat.Run( Ls, a[2], a[3], a.Length < 5 ); return 0; }
			if( a[0] == "fitd" || a[0] == "wholed" || a[0] == "crossd" || a[0] == "strd" || a[0] == "pairsd" || a[0] == "evald" ) { var X = new XFitD( Ls, a[2], a.Last() == "charts" ); if( a[0] == "evald" ) { X.Many( a[3], a[4], 0 ); return 0; } var S0 = a[3] == "-" ? X.K.Items.ToList() : X.Near( File.ReadAllLines( a[3] ).Select( z => int.Parse( z.Split( (char)9 )[0] ) ).ToList() ); if( a[0] == "pairsd" ) X.Pairs( S0, a[4].Split( (char)44 ).Select( int.Parse ).ToArray(), a[5], double.Parse( a[6] ) ); else if( a[0] == "strd" ) X.Turns( S0, int.Parse( a[4] ) ); else if( a[0] == "crossd" ) X.Cross( S0, int.Parse( a[4] ), int.Parse( a[5] ), int.Parse( a[6] ), int.Parse( a[7] ), a[8] ); else if( a[0] == "wholed" ) X.Whole( S0, int.Parse( a[4] ), 1 ); else X.Run( S0, int.Parse( a[4] ), double.Parse( a[5] ), double.Parse( a[6] ), a[7] ); return 0; }
			if( a[0] == "rel" ) { XRel.Run( Ls, a[2].Split( (char)44 ).Select( int.Parse ).ToArray() ); return 0; }
			if( a[0] == "decode" ) foreach( LList l in Ls ) if( l.P.Count >= 12 && (a.Length < 3 || a[2] == l.Name) ) {
				var T = new Tgt( l ); T.Init( l.P ); int nIn = 0, nR = 0; Console.WriteLine( l.Name + " " + T.N + " list " + l.nList );
				while( true ) {
					var F = new List<KeyValuePair<float,int>>(); int n0 = 0; var Seen = new HashSet<SExp>();
					for( int i = 0; i < T.N; i++ ) if( T.Sim.StripId[i] < 0 ) { int j; SExp x = T.Sim.BestExperiment( i, out j ); int q = T.Fits( x ); if( q > 0 ) F.Add( new KeyValuePair<float,int>( x.Val, i ) ); else if( q == 0 ) n0++; }
					if( F.Count == 0 ) { Console.WriteLine( "  stop after " + nR + " rounds, " + nIn + " in; right but for the list's order: " + n0 ); if( nIn < T.N ) for( int i = 0; i < T.N; i++ ) if( T.Sim.StripId[i] < 0 ) { int j; SExp x = T.Sim.BestExperiment( i, out j ); int q = T.Fits( x ); if( a.Length > 3 ) Console.WriteLine( "    " + i + " item " + l.Item[i] + " id " + T.Id[i] + " val " + x.Val + " " + q + " " + T.Why ); } break; }
					var b = F.OrderByDescending( z => z.Key ).First(); int jj; SExp w = T.Sim.BestExperiment( b.Value, out jj ); T.Fits( w ); int nf = w.F.Count( u => u != 0xffff );
					if( a.Length > 4 ) Console.WriteLine( "  round " + nR + ": " + F.Count + " fit, vals " + string.Join( " ", F.GroupBy( z => z.Key ).OrderByDescending( z => z.Key ).Take( 8 ).Select( z => z.Key + "x" + z.Count() ) ) + "; takes " + b.Value + " faces " + nf + " strips " + T.NowStrips );
					T.Commit( b.Value, w ); nIn += nf; nR++;
				}
			}
			return 0;
		}
	}
}
