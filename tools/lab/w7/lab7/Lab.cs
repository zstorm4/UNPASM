using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	class LChart { public int Vol, W, H; public int[] Top; public int[][] C; public List<int[]> T = new List<int[]>(); public List<int[]> Links = new List<int[]>(); public Dictionary<int,List<int[]>> Of = new Dictionary<int,List<int[]>>(); public HashSet<int>[] Under; }
	class LList { public string Name; public int nLo, nList; public List<int> Item = new List<int>(); public List<int[]> P = new List<int[]>(); public List<int[]> Want = new List<int[]>(); public List<int> WantItem = new List<int>(); public List<int[]> SI = new List<int[]>(); public List<int[]> T = new List<int[]>(); public List<int> StripDeg = new List<int>(); public List<int[]> Pk = new List<int[]>(); }
	static partial class Lab {
		public static List<LChart> Charts = new List<LChart>();
		public static List<LList> Load( string s ) {
			var R = new List<LList>(); LList c = null; int nS = 0; var Rs = new List<int[]>();
			foreach( string l in File.ReadAllLines( s ) ) {
				string[] a = l.Split( '\t' );
				if( a[0] == "L" ) { c = new LList { Name = a[1] }; R.Add( c ); Rs.Clear(); }
				else if( a[0] == "ix" && a[1].StartsWith( "lo" ) ) c.nLo = int.Parse( a[1].Split( ' ' )[1] );
				else if( a[0] == "ix" ) foreach( string t in a[1].Split( ' ' ) ) { string[] q = t.Split( ':' ); c.Item.Add( int.Parse( q[0] ) ); c.P.Add( q[1].Split( ',' ).Select( int.Parse ).ToArray() ); }
				else if( a[0] == "cv" ) Charts.Add( new LChart { Vol = int.Parse( a[1] ), W = int.Parse( a[2] ), H = int.Parse( a[3] ), Top = a[4].Split( ' ' ).Select( int.Parse ).ToArray() } );
				else if( a[0] == "cc" ) { var h = Charts.Last(); h.C = a[1].Split( ' ' ).Select( t => t.Split( ',' ).Select( int.Parse ).ToArray() ).ToArray(); h.Under = h.C.Select( x => new HashSet<int>( Enumerable.Range( 0, h.C.Length ).Where( j => { int[] d = h.C[j]; return d[1] < x[1] && d[0] < x[0] + x[2] && x[0] < d[0] + d[2]; } ) ) ).ToArray(); }
				else if( a[0] == "ct" ) { var h = Charts.Last(); foreach( string t in a[1].Split( ' ' ) ) { int[] z = t.Split( ':' ).Select( int.Parse ).ToArray(); List<int[]> q; if( !h.Of.TryGetValue( z[0], out q ) ) h.Of[z[0]] = q = new List<int[]>(); q.Add( z ); } }
				else if( a[0] == "cl" && a[1] != "" ) Charts.Last().Links = a[1].Split( ' ' ).Select( t => t.Split( '-' ).Select( int.Parse ).ToArray() ).ToList();
				else if( a[0] == "wx" ) foreach( string t in a[1].Split( ' ' ) ) { string[] q = t.Split( ':' ); c.WantItem.Add( int.Parse( q[0] ) ); c.Want.Add( q[1].Split( ',' ).Select( int.Parse ).ToArray() ); }
				else if( a[0] == "si" ) c.SI.Add( a[1].Split( ' ' ).Select( int.Parse ).ToArray() );
				else if( a[0] == "pk" ) foreach( string t in a[1].Split( '|' ) ) c.Pk.Add( t.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( int.Parse ).ToArray() );
				else if( a[0] == "rl" ) c.nList = a[1].Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Length;
				else if( a[0] == "rs" ) c.T.Add( a[1].Split( ' ' ).Select( int.Parse ).ToArray() );
			}
			return R;
		}
		public static ulong K( int[] f ) { int a = f[0], b = f[1], c = f[2]; if( b < a && b < c ) { int t = a; a = b; b = c; c = t; } else if( c < a && c < b ) { int t = c; c = b; b = a; a = t; } return ((ulong)(uint)a << 42) | ((ulong)(uint)b << 21) | (uint)c; }
	}
}
