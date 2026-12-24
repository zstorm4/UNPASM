//////////////////////////////////////////////////////////////////////////////////////
// BasisSim.cs - lmtools basissim <folder of whole-triangle .wld> <out.txt> <world> [-at x y z r]: the basis vectors pasm gives a world's triangles on its first compile
//////////////////////////////////////////////////////////////////////////////////////
// Ported from ApeToKongFormat.cpp (BuildEdgeDataAcrossEntireKong) and KongToVisFile.cpp (CalculateTangentSpace, BuildNBTs).  Every triangle has its own three vertices there, so a corner's
// vectors are the sum over the triangles met by going from neighbour to neighbour.  pasm.exe then writes the default (0 0 1) (1 0 0) unless one of the two sums is nearly nothing.
// Out: every corner: triangle, corner, place, normal, UV, binormal, tangent (floats as hex)
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Unpasm {
	static class BasisSim {
		class T { public Vec3[] P = new Vec3[3], N = new Vec3[3]; public float[] U = new float[3], V = new float[3]; public Vec3 F, C, Tan, Bin; public float R; public T[] E = new T[3]; public int nE, Id; public string Name; }
		class Edge { public T Tri; public Edge[] Fellow; public LinkedListNode<Edge> Node; public LinkedList<Edge> Bucket; }
		static Vec3 _Sub( Vec3 a, Vec3 b ) { return new Vec3( a.X - b.X, a.Y - b.Y, a.Z - b.Z ); }
		static double _M2( Vec3 a ) { return (double)a.X * a.X + (double)a.Y * a.Y + (double)a.Z * a.Z; }
		static Vec3 _Cross( Vec3 a, Vec3 b ) { return new Vec3( (float)((double)a.Y * b.Z - (double)a.Z * b.Y), (float)((double)a.Z * b.X - (double)a.X * b.Z), (float)((double)a.X * b.Y - (double)a.Y * b.X) ); }
		static Vec3 _Mul( Vec3 a, float f ) { return new Vec3( a.X * f, a.Y * f, a.Z * f ); }
		static Vec3 _Add( Vec3 a, Vec3 b ) { return new Vec3( a.X + b.X, a.Y + b.Y, a.Z + b.Z ); }
		static bool _Same( Vec3 a, Vec3 b ) { return a.X == b.X && a.Y == b.Y && a.Z == b.Z; }
		static bool _Adjacent( T a, T b ) {
			int n = 0; int[] J = new int[2];
			for( int i = 0; i < 3; i++ ) {
				for( int j = 0; j < 3; j++ ) if( _M2( _Sub( a.P[i], b.P[j] ) ) <= 1e-6f ) {
					J[n++] = j; if( n == 2 ) { if( J[0] != J[1] ) return true; n--; } else break;
				}
				if( i == 1 && n == 0 ) return false;
			}
			return false;
		}
		// (as the exe computes it, doubles on the x87: which products are rounded first decides whether a sum is nothing)
		static Vec3 _Flat( double x, double y, double z, Vec3 n ) {
			double f = x == 0 && y == 0 && z == 0 ? 1.0 : 1.0 / Math.Sqrt( (z * z + y * y) + x * x ); x *= f; y *= f; z *= f;
			double d = (n.Z * z + n.Y * y) + n.X * x; float X = (float)(x - n.X * d), Y = (float)(y - n.Y * d); double Z = z - n.Z * d;
			double l = X == 0 && Y == 0 && Z == 0 ? 1.0 : 1.0 / Math.Sqrt( ((double)X * X + (double)Y * Y) + Z * Z );
			return new Vec3( (float)(X * l), (float)(Y * l), (float)((float)Z * l) );
		}
		static double _Inv( double a, double b, double c, double d ) { if( Math.Abs( c ) < 0.00001 ) return 0; double r = a - b / c * d; return r == 0 ? r : 1.0 / r; }
		static void _Tangent( T t ) {
			t.Tan = new Vec3( 1, 0, 0 ); t.Bin = new Vec3( 0, 0, 1 );
			double U1 = (double)t.U[1] - t.U[0], U2 = (double)t.U[2] - t.U[0], V1 = (double)t.V[1] - t.V[0], V2 = (double)t.V[2] - t.V[0]; if( (U1 == 0 && U2 == 0) || (V1 == 0 && V2 == 0) ) return;
			double ax = (double)t.P[1].X - t.P[0].X, ay = (double)t.P[1].Y - t.P[0].Y, az = (double)t.P[1].Z - t.P[0].Z, bx = (double)t.P[2].X - t.P[0].X, by = (double)t.P[2].Y - t.P[0].Y, bz = (double)t.P[2].Z - t.P[0].Z;
			double A = _Inv( U1, V1, V2, U2 ), B = _Inv( U2, V2, V1, U1 );
			t.Tan = _Flat( A * ax + B * bx, A * ay + B * by, A * az + B * bz, t.F );
			A = _Inv( V1, V2, U2, U1 ); B = _Inv( V2, V1, U1, U2 );
			t.Bin = _Flat( A * ax + B * bx, A * ay + B * by, A * az + B * bz, t.F );
		}
		static string _Key( ApeMaterial m ) {
			var W = new BinWriter(); uint a = m.FirstIndex, n = m.NumIndices; m.FirstIndex = m.NumIndices = 0; m.Write( W ); m.FirstIndex = a; m.NumIndices = n; return Convert.ToBase64String( W.ToArray() );
		}
		static string _Hex( params float[] a ) { return string.Join( "", a.Select( x => FBits.Of( x + 0f ).ToString( "x8" ) ) ); }
		public static int Run( string[] asArgs ) {
			ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[1], asArgs[3] + ".wld" ) ) ); var All = new List<T>(); var Backs = new Dictionary<string, List<T>>(); var BackOrder = new List<List<T>>(); List<T> BL; Vec3 At = new Vec3(); float rAt = -1; int nAt = Array.IndexOf( asArgs, "-at" );
			if( nAt > 0 ) { float[] q = asArgs.Skip( nAt + 1 ).Take( 4 ).Select( x => float.Parse( x, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); At = new Vec3( q[0], q[1], q[2] ); rAt = q[3]; }
			// (-order <file>: the materials in the order the file lists their numbers; -vols <mst> <out>: only the volumes each material's triangles are cut into, by the clipper's port)
			var Order = new Dictionary<ApeSegment, List<ApeMaterial>>(); int nOrd = Array.IndexOf( asArgs, "-order" ), nVol = Array.IndexOf( asArgs, "-vols" );
			foreach( ApeSegment sg in f.Segments ) Order[sg] = nOrd < 0 ? sg.Materials.ToList() : File.ReadAllText( asArgs[nOrd + 1] ).Split( new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries ).Select( x => sg.Materials[int.Parse( x )] ).ToList();
			if( nVol > 0 ) using( Mst M = new Mst( asArgs[nVol + 1] ) ) {
				var C = new PasmClip( M.Read( M.Entries.First( e => e.Ext == "wld" && e.Base.ToLowerInvariant() == asArgs[3] ) ) ); var W = new StringBuilder();
				foreach( ApeSegment sg in f.Segments ) for( int n = 0; n < sg.Materials.Count; n++ ) {
					ApeMaterial m = sg.Materials[n]; var S1 = new SortedSet<int>();
					for( int i = 0; i + 2 < m.NumIndices; i += 3 ) { var t = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]] ).Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z } } ).ToArray(); foreach( PasmClip.Piece q in C.Clip( t, PasmClip.FaceNormal( t ) ) ) S1.Add( q.Vol ); }
					W.AppendFormat( "{0}\t{1}\t{2}\t{3}\n", n, string.Join( " ", S1 ), m.Layers[0].Texnames[0], ((int)m.Flags).ToString( "x" ) );
				}
				File.WriteAllText( asArgs[nVol + 2], W.ToString() ); return 0;
			}
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in Order[sg] ) { string sKey = _Key( m ); if( !Backs.ContainsKey( sKey ) ) { Backs[sKey] = BL = new List<T>(); BackOrder.Add( BL ); } for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
				var t = new T { Name = sg.Name + "." + sg.Materials.IndexOf( m ) + " #" + i / 3 + " " + m.Layers[0].Texnames[0] + " " + ((int)m.Flags).ToString( "x" ) }; var pv = new PasmClip.Vert[3];
				for( int k = 0; k < 3; k++ ) { ApeVert v = sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]]; t.P[k] = v.Pos; t.N[k] = v.Norm; t.U[k] = v.U[0]; t.V[k] = v.V[0]; pv[k] = new PasmClip.Vert { P = v.Pos, A = new[] { v.Norm.X, v.Norm.Y, v.Norm.Z } }; }
				if( _M2( _Sub( t.P[0], t.P[1] ) ) < 1e-8f || _M2( _Sub( t.P[1], t.P[2] ) ) < 1e-8f || _M2( _Sub( t.P[2], t.P[0] ) ) < 1e-8f ) continue;
				t.F = PasmClip.FaceNormal( pv ); PasmClip._Bound( t.P[0], t.P[1], t.P[2], out t.C, out t.R ); All.Add( t );
				if( m.Layers[0].TwoSided != 0 ) { var b = new T { Name = t.Name + " back", C = t.C, R = t.R, F = _Mul( t.F, -1 ) }; int[] o = { 1, 0, 2 }; for( int k = 0; k < 3; k++ ) { b.P[k] = t.P[o[k]]; b.N[k] = _Mul( t.N[o[k]], -1 ); b.U[k] = t.U[o[k]]; b.V[k] = t.V[o[k]]; } if( !Backs.TryGetValue( sKey, out BL ) ) { Backs[sKey] = BL = new List<T>(); BackOrder.Add( BL ); } BL.Add( b ); }
			}
			}
			foreach( var q in BackOrder ) All.AddRange( q ); for( int i = 0; i < All.Count; i++ ) All[i].Id = i;
			Vec3 Lo = new Vec3( All.Min( t => t.P.Min( p => p.X ) ), All.Min( t => t.P.Min( p => p.Y ) ), All.Min( t => t.P.Min( p => p.Z ) ) ), Hi = new Vec3( All.Max( t => t.P.Max( p => p.X ) ), All.Max( t => t.P.Max( p => p.Y ) ), All.Max( t => t.P.Max( p => p.Z ) ) );
			int nBox = Array.IndexOf( asArgs, "-box" ); if( nBox > 0 ) { float[] q = asArgs.Skip( nBox + 1 ).Take( 6 ).Select( x => float.Parse( x, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray(); Lo = new Vec3( q[0], q[1], q[2] ); Hi = new Vec3( q[3], q[4], q[5] ); }		// (the world's box, which the edges' buckets divide)
			if( rAt >= 0 || nBox > 0 ) Console.WriteLine( "box " + Lo + " " + Hi );
			double ox = (float)(1.0 / (((double)Hi.X - Lo.X) * (1.01f / 16))), oy = (float)(1.0 / (((double)Hi.Y - Lo.Y) * (1.01f / 16))), oz = (float)(1.0 / (((double)Hi.Z - Lo.Z) * (1.01f / 16)));
			var Bk = new LinkedList<Edge>[4096]; for( int i = 0; i < 4096; i++ ) Bk[i] = new LinkedList<Edge>();
			foreach( T t in All ) {
				var L = new List<Edge>();
				for( int j = 0; j < 3; j++ ) {
					Vec3 q = _Sub( t.P[j], Lo ); int x = Math.Min( 15, (int)(q.X * ox) ), y = Math.Min( 15, (int)(q.Y * oy) ), z = Math.Min( 15, (int)(q.Z * oz) ); var b = Bk[x * 256 + y * 16 + z];
					if( L.Any( e => e.Bucket == b ) ) continue; var n = new Edge { Tri = t, Bucket = b }; n.Node = b.AddLast( n ); L.Add( n );
				}
				foreach( Edge e in L ) e.Fellow = L.Where( o => o != e ).ToArray();
			}
			foreach( var b in Bk ) for( var n = b.First; n != null; ) {
				var nx = n.Next; T t = n.Value.Tri;
				if( t.nE < 3 ) for( var s = nx; s != null; s = s.Next ) {
					T o = s.Value.Tri; if( o.nE >= 3 || t.E[0] == o || t.E[1] == o || t.E[2] == o ) continue;
					float rr = (float)((double)t.R + o.R); if( !(_M2( _Sub( t.C, o.C ) ) < (double)rr * rr) || !_Adjacent( t, o ) ) continue;
					t.E[t.nE++] = o; o.E[o.nE++] = t; if( t.nE == 3 ) break;
				}
				if( t.nE == 3 ) { b.Remove( n ); foreach( Edge e in n.Value.Fellow ) if( e.Node.List != null ) e.Bucket.Remove( e.Node ); }
				n = nx;
			}
			foreach( T t in All ) _Tangent( t );
			var S = new StringBuilder(); int nOdd = 0, nBoth = 0, nClip = Array.IndexOf( asArgs, "-clip" ); PasmClip Clip = null;
			if( nClip > 0 ) using( Mst M = new Mst( asArgs[nClip + 1] ) ) Clip = new PasmClip( M.Read( M.Entries.First( e => e.Ext == "wld" && e.Base.ToLowerInvariant() == asArgs[3] ) ) );
			foreach( T t in All ) {
				string[] asV = new string[3], asK = new string[3]; int[] anU = new int[3];
				for( int v = 0; v < 3; v++ ) {
				Vec3 B = new Vec3(), G = new Vec3(); var Used = new List<T>(); T e = t; bool bAt = rAt >= 0 && _M2( _Sub( t.P[v], At ) ) <= rAt * rAt;
				while( e != null ) {
					B = _Add( B, e.Bin ); G = _Add( G, e.Tan ); T next = null;
					for( int k = 0; k < e.nE && next == null; k++ ) { T o = e.E[k]; if( o == t || Used.Contains( o ) ) continue; for( int j = 0; j < 3; j++ ) if( _Same( o.P[j], t.P[v] ) && _Same( o.N[j], t.N[v] ) ) { next = o; break; } }
					if( Used.Count >= 64 ) break; Used.Add( e ); e = next;
				}
				float b = (float)Math.Sqrt( _M2( B ) ); double g = Math.Sqrt( _M2( G ) ); Vec3 n = t.N[v], B0 = B, G0 = G; bool bOdd = false;
				if( b < 0.00001f && g < 0.00001f ) {
					bOdd = true; nBoth++;
					if( n.X > n.Y && n.X > n.Z ) { B = new Vec3( 0, 0, 1 ); G = new Vec3( 0, 1, 0 ); } else if( n.Y > n.X && n.Y > n.Z ) { B = new Vec3( 1, 0, 0 ); G = new Vec3( 0, 0, 1 ); } else { B = new Vec3( 0, 1, 0 ); G = new Vec3( 1, 0, 0 ); }
				} else if( b < 0.00001f ) { bOdd = true; B = _Cross( G, n ); double l = Math.Sqrt( _M2( B ) ); if( l == 0 ) B = new Vec3( 1, 0, 0 ); else B = _Mul( B, (float)(1.0 / l) ); G = _Cross( B, n ); }
				else if( g < 0.00001f ) { bOdd = true; G = _Cross( B, n ); double l = Math.Sqrt( _M2( G ) ); if( l == 0 ) G = new Vec3( 0, 0, 1 ); else G = _Mul( G, (float)(1.0 / l) ); B = _Cross( G, n ); }
				if( !bOdd ) { B = new Vec3( 1, 0, 0 ); G = new Vec3( 0, 0, 1 ); } else nOdd++;
				asK[v] = _Hex( t.P[v].X, t.P[v].Y, t.P[v].Z, n.X, n.Y, n.Z, t.U[v], t.V[v] ); asV[v] = _Hex( B.X, B.Y, B.Z, G.X, G.Y, G.Z ); anU[v] = Used.Count;
				if( bAt ) Console.WriteLine( "{0} {1} corner {2} n {3} T {4} B {5} | edges {6} | walk {7} | sums B {8} T {9}{10}", t.Id, t.Name, v, n, t.Tan, t.Bin, string.Join( " ", t.E.Take( t.nE ).Select( o => o.Id ) ), string.Join( " ", Used.Select( o => o.Id ) ), B0, G0, bOdd ? " COMPUTED" : "" );
			}
				// (a cut triangle's pieces are copies of it: corner k of a piece keeps the vectors of the whole triangle's corner k, wherever the cut put it.  KongTriClipper.cpp AddPoly)
				if( Clip == null ) for( int v = 0; v < 3; v++ ) S.AppendFormat( "{0}\t{1}\t{2}\t{3}\t{4}\t{5}\n", t.Id, v, asK[v], asV[v], t.Name, anU[v] );
				else foreach( PasmClip.Piece q in Clip.Clip( Enumerable.Range( 0, 3 ).Select( k => new PasmClip.Vert { P = t.P[k], A = new[] { t.N[k].X, t.N[k].Y, t.N[k].Z, t.U[k], t.V[k] } } ).ToArray(), t.F ) )
					for( int v = 0; v < 3; v++ ) S.AppendFormat( "{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\n", t.Id, v, _Hex( q.V[v].P.X, q.V[v].P.Y, q.V[v].P.Z, q.V[v].A[0], q.V[v].A[1], q.V[v].A[2], q.V[v].A[3], q.V[v].A[4] ), asV[v], t.Name, q.Vol, q.Cut ? "cut" : "" );
			}
			File.WriteAllText( asArgs[2], S.ToString() ); Console.WriteLine( "{0}: {1} triangles, {2} corners with computed vectors, {3} by the normal alone", asArgs[3], All.Count, nOdd, nBoth );
			return 0;
		}
	}
}
