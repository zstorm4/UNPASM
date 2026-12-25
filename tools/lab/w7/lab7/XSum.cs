using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq;
namespace Unpasm {
	// (a volume's own average, vgoal: the sum up to this material, its triangles, those of the materials after it, times the reciprocal as given)
	// (a material's average: its lists' triangles in the source's order, every corner added in single floats, times 1 / count; to the bit)
	class XSum {
		public string Name; float[] Want; List<Dictionary<int,float[]>> F = new List<Dictionary<int,float[]>>(); int n; public HashSet<int> Its = new HashSet<int>(); public int Off, Off9; float[] Start = new float[3], After; float Mul;
		public static List<XSum> Load( string f ) {
			var R = new List<XSum>(); var I = CultureInfo.InvariantCulture; foreach( string l in File.ReadLines( f ) ) { var a = l.Split( '\t' ); if( a[0] == "goal" ) { R.Add( new XSum { Name = a[1], Want = a.Skip( 2 ).Select( z => float.Parse( z, I ) ).ToArray() } ); continue; } XSum g; if( a[0] == "vgoal" ) { var q = a.Skip( 2 ).Select( z => float.Parse( z, I ) ).ToArray(); R.Add( new XSum { Name = a[1], Want = q.Take( 3 ).ToArray(), Mul = q[3], Start = q.Skip( 4 ).ToArray() } ); continue; } g = R.Last(); if( a[0] == "s" ) { g.After = a[1] == "" ? new float[0] : a[1].Split( ' ' ).Select( z => float.Parse( z, I ) ).ToArray(); continue; } int k = int.Parse( a[1] ), it = int.Parse( a[2] ); while( g.F.Count <= k ) g.F.Add( new Dictionary<int,float[]>() ); var v = a[3].Split( ' ' ).Select( z => float.Parse( z, I ) ).ToArray(); g.F[k][it] = v; g.n += v.Length / 3; g.Its.Add( it ); } return R;
		}
		static int _St( float a, float b ) { int x = BitConverter.ToInt32( BitConverter.GetBytes( a ), 0 ), y = BitConverter.ToInt32( BitConverter.GetBytes( b ), 0 ); if( x < 0 ) x = int.MinValue - x; if( y < 0 ) y = int.MinValue - y; long d = Math.Abs( (long)x - y ); return d > 100000 ? 100000 : (int)d; }
		public int Cost( List<int> Q ) { float x = Start[0], y = Start[1], z = Start[2]; float[] v; foreach( var h in F ) foreach( int i in Q ) if( h.TryGetValue( i, out v ) ) for( int k = 0; k < v.Length; k += 3 ) { x = (float)(x + v[k]); y = (float)(y + v[k + 1]); z = (float)(z + v[k + 2]); } if( After != null ) for( int k = 0; k < After.Length; k += 3 ) { x = (float)(x + After[k]); y = (float)(y + After[k + 1]); z = (float)(z + After[k + 2]); } float r = Mul != 0 ? Mul : (float)(1f / (float)n); return Off = _St( (float)(x * r), Want[0] ) + _St( (float)(y * r), Want[1] ) + _St( (float)(z * r), Want[2] ); }
	}
}
