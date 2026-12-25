using System; using System.Collections.Generic; using System.Linq;
namespace Unpasm { static class XRel { public static void Run( List<LList> Ls, int[] I ) { var K = new Links( Ls ); K.Close(); foreach( int a in I ) Console.WriteLine( a + " before: " + string.Join( " ", I.Where( b => K.Is( a, b ) ) ) ); } } }
