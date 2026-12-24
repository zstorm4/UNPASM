//////////////////////////////////////////////////////////////////////////////////////
// WorldKeys.cs - the volume keys of a compiled world (FVisVolume_t::Key) against a source's triangle order
//////////////////////////////////////////////////////////////////////////////////////
// lmtools wldkeys <mst> <folder of .wld> [<world>...] [-v]
//
// pasm's clipper (KongTriClipper.cpp ClipTri) walks the cell tree once with each source triangle's bounding sphere, kind after kind, a two-sided
// kind's backs after its fronts. Each walk takes the next number of one counter, and every volume it meets keeps that number. So a volume's
// key = a base + the place of the LAST source triangle whose sphere touched it: one number a volume, not an order of its triangles.
// Two volumes' keys apart = the source triangles (uncut, backs counted) between those two: a count no other compiled data holds...
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class WorldKeys {
		class Tri { public ApeSegment Sg; public ApeMaterial M; public int Kind, InKind, At; public bool Back; public Vec3 C; public float R; }
		class Node { public Vec3 Min, Max; public int A, B, Cell; }

		static Tri _Tri( ApeSegment sg, ApeMaterial m, int nAt ) {
			Vec3 a = sg.Verts[(int)sg.Indices[nAt]].Pos, b = sg.Verts[(int)sg.Indices[nAt + 1]].Pos, c = sg.Verts[(int)sg.Indices[nAt + 2]].Pos;
			if( _Mag2( a, b ) < 0.00000001 || _Mag2( b, c ) < 0.00000001 || _Mag2( a, c ) < 0.00000001 ) return null;		// (IsZeroAreaTri)
			// (utils_ComputeTriBound)...
			double d12 = _Mag2( a, b ), d13 = _Mag2( a, c ), d23 = _Mag2( b, c ), d = d12; Vec3 p = a, q = b, o = c;
			if( d13 > d ) { d = d13; p = a; q = c; o = b; }
			if( d23 > d ) { d = d23; p = b; q = c; o = a; }
			Vec3 Mid = new Vec3( (float)(q.X + (p.X - q.X) * 0.5), (float)(q.Y + (p.Y - q.Y) * 0.5), (float)(q.Z + (p.Z - q.Z) * 0.5) );
			double r = Math.Sqrt( d ) * 0.5, r2 = _Mag2( Mid, o );
			if( r2 > r * r ) r = Math.Sqrt( r2 );
			return new Tri { Sg = sg, M = m, At = nAt, C = Mid, R = (float)(r * 1.001) };
		}
		static double _Mag2( Vec3 a, Vec3 b ) { double x = (double)a.X - b.X, y = (double)a.Y - b.Y, z = (double)a.Z - b.Z; return x * x + y * y + z * z; }

		// _IntersectNodeAndSphere: true where the sphere lies wholly in a cell met on the way...
		static bool _Walk( List<Node> T, int n, XbWorld w, Tri t, HashSet<int> Hit ) {
			Node o = T[n];
			if( t.C.X + t.R < o.Min.X || t.C.X - t.R > o.Max.X || t.C.Y + t.R < o.Min.Y || t.C.Y - t.R > o.Max.Y || t.C.Z + t.R < o.Min.Z || t.C.Z - t.R > o.Max.Z ) return false;
			bool bIn = false;
			if( o.A != 0xffff ) {
				bIn = _Walk( T, o.A, w, t, Hit );
				if( o.B != 0xffff ) bIn |= _Walk( T, o.B, w, t, Hit );
				if( bIn ) return true;
			}
			if( o.Cell == 0xffff ) return bIn;
			XbVisCell c = w.Cells[o.Cell];
			if( Hit.Contains( c.Volume ) ) return bIn;
			double fMin = double.MaxValue;
			foreach( XbPlane p in c.Planes ) {
				double f = ((double)t.C.X - p.Point.X) * p.Normal.X + ((double)t.C.Y - p.Point.Y) * p.Normal.Y + ((double)t.C.Z - p.Point.Z) * p.Normal.Z;
				if( f + t.R < 0 ) return bIn;
				if( f - t.R < fMin ) fMin = f - t.R;
			}
			Hit.Add( c.Volume );
			return bIn || fMin >= 0;
		}

		static List<Node> _Tree( byte[] a, out int nFirst ) {
			int v = (int)Bin.U32( a, 20 ), nNodes = Bin.U16( a, v + 10 ), p = v + (int)Bin.U32( a, v + 12 );
			nFirst = Bin.U16( a, v + 8 );
			var L = new List<Node>();
			for( int i = 0; i < nNodes; i++, p += 32 ) L.Add( new Node { Min = Vec3.Read( a, p ), Max = Vec3.Read( a, p + 12 ), A = Bin.U16( a, p + 26 ), B = Bin.U16( a, p + 28 ), Cell = Bin.U16( a, p + 30 ) } );
			return L;
		}

		// The source's triangles in the order the clipper takes them...
		static List<Tri> _Order( ApeFile f ) {
			var First = new Dictionary<string, ApeMaterial>(); var Made = new List<ApeMaterial>(); var In = new Dictionary<ApeMaterial, List<Tri>>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string k = KindOrder.FullKey( m ); ApeMaterial a;
				if( !First.TryGetValue( k, out a ) ) { First[k] = a = m; Made.Add( m ); In[m] = new List<Tri>(); }
				for( int i = 0; i + 2 < m.NumIndices; i += 3 ) { Tri t = _Tri( sg, m, (int)m.FirstIndex + i ); if( t != null ) In[a].Add( t ); }
			}
			var L = new List<Tri>(); int nKind = 0;
			foreach( ApeMaterial m in KindOrder.Linked( Made ) ) {
				List<Tri> K = In[m];
				if( m.Layers[0].TwoSided != 0 ) K = K.Concat( K.Select( t => new Tri { Sg = t.Sg, M = t.M, At = t.At, Back = true, C = t.C, R = t.R } ) ).ToList();
				for( int i = 0; i < K.Count; i++ ) { K[i].Kind = nKind; K[i].InKind = i; }
				L.AddRange( K ); nKind++;
			}
			return L;
		}

		// How many of a compiled world's volume keys a source gives, at the base most of them agree on...
		public static int Right( ApeFile f, XbWorld w, byte[] aWorld ) {
			int nRoot; List<Node> T = _Tree( aWorld, out nRoot ); List<Tri> L = _Order( f );
			var Last = new Dictionary<int, int>(); var Hit = new HashSet<int>();
			for( int i = L.Count - 1; i >= 0 && Last.Count < w.Volumes.Count; i-- ) {
				Hit.Clear(); _Walk( T, nRoot, w, L[i], Hit );
				foreach( int v in Hit ) if( !Last.ContainsKey( v ) ) Last[v] = i;
			}
			var V = w.Volumes.Where( v => v.Key != 0 && Last.ContainsKey( v.ID ) ).ToList();
			return V.Count == 0 ? 0 : V.GroupBy( v => (long)v.Key - Last[v.ID] ).Max( g => g.Count() );
		}

		public static int Run( string[] asArgs ) {
			bool bSay = asArgs.Contains( "-v" );
			var Want = new HashSet<string>( asArgs.Skip( 3 ).Where( x => x != "-v" ), StringComparer.OrdinalIgnoreCase );
			int nW = 0, nWhole = 0, nVols = 0, nRight = 0, nPairs = 0, nSame = 0;
			using( Mst M = new Mst( asArgs[1] ) ) {
				foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
					string sFile = Path.Combine( asArgs[2], e.Base.ToLowerInvariant() + ".wld" );
					if( !File.Exists( sFile ) ) continue;
					XbWorld w = XbWorld.Read( M, e ); int nRoot; List<Node> T = _Tree( M.Read( e ), out nRoot );
					List<Tri> L = _Order( ApeFile.Read( File.ReadAllBytes( sFile ) ) );
					var Last = new Dictionary<int, int>(); var Hit = new HashSet<int>();
					for( int i = L.Count - 1; i >= 0 && Last.Count < w.Volumes.Count; i-- ) {
						Hit.Clear(); _Walk( T, nRoot, w, L[i], Hit );
						foreach( int v in Hit ) if( !Last.ContainsKey( v ) ) Last[v] = i;
					}
					var V = w.Volumes.Where( v => v.Key != 0 && Last.ContainsKey( v.ID ) ).OrderBy( v => v.Key ).ToList();
					if( V.Count == 0 ) continue;
					long nBase = V.GroupBy( v => (long)v.Key - Last[v.ID] ).OrderByDescending( g => g.Count() ).ThenByDescending( g => g.Key ).First().Key;
					int nGood = V.Count( v => (long)v.Key - Last[v.ID] == nBase ), nP = 0, nS = 0;
					for( int i = 1; i < V.Count; i++ ) { nP++; if( V[i].Key - (long)V[i - 1].Key == Last[V[i].ID] - (long)Last[V[i - 1].ID] ) nS++; }
					Console.WriteLine( "{0,-12} {1} source triangles (backs counted); {2} of {3} volumes at one base; {4} of {5} neighbouring keys apart by the source's count", e.Base, L.Count, nGood, V.Count, nS, nP );
					nW++; nVols += V.Count; nRight += nGood; nPairs += nP; nSame += nS; if( nGood == V.Count ) nWhole++;
					if( !bSay ) continue;
					uint nLast = V[V.Count - 1].Key;
					for( int i = V.Count - 1; i >= 0; i-- ) {
						Tri t = L[Last[V[i].ID]];
						Console.WriteLine( "  vol {0,3}  retail {1,6} from the last, ours {2,6}  ({3,6})  kind {4} {5}{6} #{7}, {8} index {9}", V[i].ID, nLast - V[i].Key, Last[V[V.Count - 1].ID] - Last[V[i].ID],
							(nLast - V[i].Key) - (long)(Last[V[V.Count - 1].ID] - Last[V[i].ID]), t.Kind, t.M.Layers[0].Texnames[0], t.Back ? " back" : "", t.InKind, t.Sg.Name, t.At );
					}
				}
			}
			Console.WriteLine( "{0} worlds, {1} whole; {2} of {3} volumes; {4} of {5} neighbours", nW, nWhole, nRight, nVols, nSame, nPairs );
			return 0;
		}
	}
}
