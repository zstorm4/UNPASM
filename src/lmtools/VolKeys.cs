//////////////////////////////////////////////////////////////////////////////////////
// VolKeys.cs - volkeys: the volume keys pasm gives a world's source, against the compiled world's.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm's clipper sends each source triangle's bounding sphere through the cell tree (KongTriClipper.cpp ClipTri 722,
// fworld_GetVolumesIntersectingSphere without portals), all of them, kind after kind, a two-sided kind's backs after its
// fronts.  Each walk raises CFWorldKey's global counter by one and every volume it reaches keeps the counter
// (FVisVolume_t::Key), so a compiled volume's key is
//		(the count when the world began) + (the number, from 1, of the last source triangle whose sphere touched it)
// and a volume no sphere touches keeps 0.  The count is not reset between worlds, so its start depends on what that pasm
// run had compiled before; retail's worlds come from more than one run (Sneak 1's and Factory's counts overlap)...
// The keys are the source's triangle order, uncut triangles counted as one...
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/24/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class VolKeys {
		class Tri { public ApeSegment Sg; public ApeMaterial M; public int Kind, At; public bool Back; public Sphere S; }

		static float _Mag2( Vec3 a, Vec3 b ) { return (float)PasmVis.Dist2( a, b ); }

		// utils_ComputeTriBound (utils.cpp 38)...
		static Sphere _Bound( Vec3 p1, Vec3 p2, Vec3 p3 ) {
			float d12 = _Mag2( p1, p2 ), d13 = _Mag2( p1, p3 ), d23 = _Mag2( p2, p3 ), fD = d12;
			Vec3 A = p1, B = p2, Out = p3;
			if( d13 > fD ) { fD = d13; A = p1; B = p3; Out = p2; }
			if( d23 > fD ) { fD = d23; A = p2; B = p3; Out = p1; }
			Sphere s;
			s.Radius = PasmSphere.FastSqrt( fD ) * 0.5f;
			s.Pos = new Vec3( (float)(B.X + (float)((float)(A.X - B.X) * 0.5f)), (float)(B.Y + (float)((float)(A.Y - B.Y) * 0.5f)), (float)(B.Z + (float)((float)(A.Z - B.Z) * 0.5f)) );
			float fR2 = _Mag2( s.Pos, Out );
			if( fR2 > (float)(s.Radius * s.Radius) ) s.Radius = PasmSphere.FastSqrt( fR2 );
			s.Radius = (float)(s.Radius * 1.001f);
			return s;
		}

		// _IntersectNodeAndSphere (fworld_coll.cpp 1998): true = a cell under the node holds the whole sphere...
		static bool _Walk( XbWorld w, int nNode, Sphere s, int nKey, int[] anKey ) {
			XbVisNode n = w.Nodes[nNode];
			if( s.Pos.X + s.Radius < n.Lo.X || s.Pos.X - s.Radius > n.Hi.X || s.Pos.Y + s.Radius < n.Lo.Y || s.Pos.Y - s.Radius > n.Hi.Y || s.Pos.Z + s.Radius < n.Lo.Z || s.Pos.Z - s.Radius > n.Hi.Z ) return false;
			bool bWhole = false;
			if( n.Child1 < w.Nodes.Count ) {
				bWhole = _Walk( w, n.Child1, s, nKey, anKey );
				if( n.Child2 < w.Nodes.Count ) bWhole |= _Walk( w, n.Child2, s, nKey, anKey );
				if( bWhole ) return true;
			}
			if( n.Cell >= w.Cells.Count ) return bWhole;
			XbVisCell c = w.Cells[n.Cell];
			if( anKey[c.Volume] == nKey ) return bWhole;
			float fMin = 1e30f;
			foreach( XbPlane p in c.Planes ) {
				float f = (float)((double)(float)(s.Pos.X - p.Point.X) * p.Normal.X + (double)(float)(s.Pos.Y - p.Point.Y) * p.Normal.Y + (double)(float)(s.Pos.Z - p.Point.Z) * p.Normal.Z);
				if( f + s.Radius < 0 ) return bWhole;
				if( f - s.Radius < fMin ) fMin = f - s.Radius;
			}
			anKey[c.Volume] = nKey;
			return bWhole || fMin >= 0;
		}

		// The source's triangles in the order the clipper takes them...
		static List<Tri> _Order( ApeFile f, out int nFlat ) {
			nFlat = 0;
			var Kind = new Dictionary<string, ApeMaterial>(); var Tris = new Dictionary<ApeMaterial, List<Tri>>(); var World = new List<ApeMaterial>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string k = KindOrder.FullKey( m ); ApeMaterial a;
				if( !Kind.TryGetValue( k, out a ) ) { Kind[k] = a = m; Tris[a] = new List<Tri>(); KindOrder.Link( World, a ); }
				for( int i = (int)m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
					Vec3 p0 = sg.Verts[(int)sg.Indices[i]].Pos, p1 = sg.Verts[(int)sg.Indices[i + 1]].Pos, p2 = sg.Verts[(int)sg.Indices[i + 2]].Pos;
					if( _Mag2( p1, p0 ) < 0.00000001f || _Mag2( p2, p1 ) < 0.00000001f || _Mag2( p2, p0 ) < 0.00000001f ) { nFlat++; continue; }		// (IsZeroAreaTri)
					Tris[a].Add( new Tri { Sg = sg, M = m, At = (i - (int)m.FirstIndex) / 3, S = _Bound( p0, p1, p2 ) } );
				}
			}
			var Out = new List<Tri>();
			for( int k = 0; k < World.Count; k++ ) {
				var L = Tris[World[k]];
				foreach( Tri t in L ) t.Kind = k;
				Out.AddRange( L );
				if( World[k].Layers[0].TwoSided != 0 ) Out.AddRange( L.Select( t => new Tri { Sg = t.Sg, M = t.M, At = t.At, Kind = k, Back = true, S = t.S } ) );
			}
			return Out;
		}

		// volkeys <mst> <folder of .wld sources> [-v] [<world>[=<entry>]...]: each volume's key as the source gives it against the
		// compiled one's.  Base = the count before the world, from the volumes themselves: the value most of them agree on; -v:
		// every volume, with the last triangle that touches it.  -base <n>: that base instead...
		public static int Run( string[] asArgs ) {
			bool bV = asArgs.Contains( "-v" ); int nBase = Array.IndexOf( asArgs, "-base" ); long nGiven = nBase > 0 ? long.Parse( asArgs[nBase + 1] ) : -1;
			var Only = asArgs.Skip( 3 ).Where( ( x, i ) => x != "-v" && (nBase < 0 || (i + 3 != nBase && i + 3 != nBase + 1)) ).Select( x => x.ToLowerInvariant().Split( '=' ) ).ToDictionary( x => x[0], x => x[x.Length - 1] );
			int nRight = 0, nAll = 0;
			using( Mst M = new Mst( asArgs[1] ) ) {
				foreach( string sFile in Directory.GetFiles( asArgs[2], "*.wld" ).OrderBy( x => x, StringComparer.OrdinalIgnoreCase ) ) {
					string sName = Path.GetFileNameWithoutExtension( sFile ).ToLowerInvariant(), sEntry = sName;
					if( Only.Count > 0 && !Only.TryGetValue( sName, out sEntry ) ) continue;
					MstEntry e = M.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, sEntry, StringComparison.OrdinalIgnoreCase ) );
					if( e == null ) continue;
					XbWorld w = XbWorld.Read( M, e );
					int nFlat; List<Tri> L = _Order( ApeFile.Read( File.ReadAllBytes( sFile ) ), out nFlat );
					int[] anKey = new int[w.Volumes.Count];
					int nRoot = w.Nodes.FindIndex( n => n.Parent >= w.Nodes.Count );
					for( int i = 0; i < L.Count; i++ ) _Walk( w, Math.Max( 0, nRoot ), L[i].S, i + 1, anKey );
					var Vols = Enumerable.Range( 0, w.Volumes.Count ).Where( v => w.Volumes[v].Key != 0 && anKey[v] != 0 ).ToList();
					long nB = nGiven >= 0 ? nGiven : Vols.Count == 0 ? 0 : Vols.GroupBy( v => (long)w.Volumes[v].Key - anKey[v] ).OrderByDescending( g => g.Count() ).ThenByDescending( g => g.Key ).First().Key;
					int nOk = Enumerable.Range( 0, w.Volumes.Count ).Count( v => w.Volumes[v].Key == (anKey[v] == 0 ? 0 : nB + anKey[v]) );
					nRight += nOk; nAll += w.Volumes.Count;
					Console.WriteLine( "{0,-14} {1} source triangles ({2} flat ones dropped), {3} kinds; keys right {4} of {5} at base {6}; compiled keys {7}..{8}", sName, L.Count, nFlat, L.Count == 0 ? 0 : L[L.Count - 1].Kind + 1, nOk, w.Volumes.Count, nB, w.Volumes.Min( v => v.Key ), w.Volumes.Max( v => v.Key ) );
					if( bV ) for( int v = 0; v < w.Volumes.Count; v++ ) {
						Tri t = anKey[v] > 0 ? L[anKey[v] - 1] : null;
						Console.WriteLine( "  vol {0,3}: compiled {1,8} = {2,7}, source {3,7}  {4,7:+0;-0;0}  last touched by {5}", v, w.Volumes[v].Key, w.Volumes[v].Key == 0 ? 0 : w.Volumes[v].Key - nB, anKey[v], w.Volumes[v].Key == 0 ? (long)anKey[v] : anKey[v] - (w.Volumes[v].Key - nB),
							t == null ? "none" : string.Format( "kind {0} {1} {2} triangle {3}{4}", t.Kind, t.M.Layers[0].Texnames[0], t.Sg.Name, t.At, t.Back ? " (back)" : "" ) );
					}
				}
			}
			Console.WriteLine( "volume keys right: {0} of {1}", nRight, nAll );
			return 0;
		}

		// _IntersectNodeAndPoint (fworld_coll.cpp 1255): the cell that holds a point, -1 none...
		static float _Point( XbWorld w, int nNode, Vec3 p, out int nCell ) {
			XbVisNode n = w.Nodes[nNode];
			nCell = -1;
			if( p.X <= n.Lo.X || p.X >= n.Hi.X || p.Y <= n.Lo.Y || p.Y >= n.Hi.Y || p.Z <= n.Lo.Z || p.Z >= n.Hi.Z ) return -1e30f;
			if( n.Child1 < w.Nodes.Count ) {
				int c1, c2 = -1; float f1 = _Point( w, n.Child1, p, out c1 ), f2 = 0;
				if( n.Child2 < w.Nodes.Count ) f2 = _Point( w, n.Child2, p, out c2 );
				if( c1 >= 0 && c2 >= 0 ) {
					bool b1 = f1 < f2 || (f1 == f2 && w.Cells[c1].Sphere.Radius < w.Cells[c2].Sphere.Radius);
					nCell = b1 ? c1 : c2; return b1 ? f1 : f2;
				}
				if( c1 >= 0 ) { nCell = c1; return f1; }
				if( c2 >= 0 ) { nCell = c2; return f2; }
			}
			if( n.Cell >= w.Cells.Count ) return -1e30f;
			float f = _InCell( w.Cells[n.Cell], p );
			if( f < 0 ) return -1e30f;
			nCell = n.Cell;
			return f;
		}
		static float _Side( XbPlane q, Vec3 p ) { return (float)((double)(float)(p.X - q.Point.X) * q.Normal.X + (double)(float)(p.Y - q.Point.Y) * q.Normal.Y + (double)(float)(p.Z - q.Point.Z) * q.Normal.Z); }
		static float _InCell( XbVisCell c, Vec3 p ) {
			float fMin = 1e30f;
			if( _Mag2( p, c.Sphere.Pos ) > c.Sphere.Radius * c.Sphere.Radius ) return -1e30f;
			foreach( XbPlane q in c.Planes ) { float f = _Side( q, p ); if( f < 0 ) return -1e30f; if( f < fMin ) fMin = f; }
			return fMin;
		}
		static IEnumerable<XbVisCell> _CellsOf( XbWorld w, int v ) { return Enumerable.Range( w.Volumes[v].CellFirst, w.Volumes[v].CellCount ).Select( c => w.Cells[c] ); }

		class Poly { public List<Vec3> P; public bool Inside, Given; }

		// AddClippedVert: a cut corner goes to one already made within 0.0001 of it...
		static Vec3 _Pool( List<Vec3> Pool, Vec3 p ) {
			foreach( Vec3 q in Pool ) if( PasmVis.Dist2( q, p ) <= 0.00000001f ) return q;
			Pool.Add( p );
			return p;
		}
		static bool _Same( Vec3 a, Vec3 b ) { return a.X == b.X && a.Y == b.Y && a.Z == b.Z; }
		static void _Ring( List<Vec3> P ) { for( int i = P.Count - 1; i >= 0 && P.Count > 1; i-- ) if( _Same( P[i], P[(i + P.Count - 1) % P.Count] ) ) P.RemoveAt( i ); }

		// The volumes a source triangle's pieces go to (KongTriClipper.cpp ClipTri 650, ClipAgainstClipVolumes 1042: the way there, up to where
		// each piece has its cell): one volume = the triangle whole, more = it is cut...
		static List<int> _Volumes( XbWorld w, int nRoot, Tri t, List<int> Hit, List<Vec3> Pool ) {
			Vec3[] P = Enumerable.Range( 0, 3 ).Select( k => t.Sg.Verts[(int)t.Sg.Indices[(int)t.M.FirstIndex + t.At * 3 + k]].Pos ).ToArray();
			if( Hit.Count == 0 ) return new List<int> { 0 };
			int[] anCell = P.Select( p => { int c; _Point( w, nRoot, p, out c ); return c >= 0 && w.Cells[c].Volume != 0 ? c : -1; } ).ToArray();
			if( Hit.Count == 1 && anCell.Any( c => c >= 0 ) ) return Hit;
			bool bContain = false;
			if( anCell[0] >= 0 && anCell[0] == anCell[1] && anCell[0] == anCell[2] ) {
				foreach( int v in Hit ) foreach( XbVisCell c in _CellsOf( w, v ) ) if( c != w.Cells[anCell[0]] && c.Planes.Any( q => _InCell( w.Cells[anCell[0]], q.Point ) > 0.01f ) ) bContain = true;
				if( !bContain ) return new List<int> { w.Cells[anCell[0]].Volume };
			}
			var Sorted = Hit.Select( ( v, i ) => Tuple.Create( v, i ) ).OrderBy( x => w.Volumes[x.Item1].Sphere.Radius ).ThenBy( x => x.Item2 ).Select( x => x.Item1 ).ToList();
			var In = new HashSet<int>();
			foreach( int o in Sorted ) foreach( int i in Sorted ) {
				if( i == o || bContain ) continue;
				if( _CellsOf( w, o ).Any( c => c.Planes.All( q => { float f = _CellsOf( w, i ).Select( x => _InCell( x, q.Point ) ).Where( x => x >= 0 ).DefaultIfEmpty( -1 ).Min(); return f >= 0.001f; } ) ) ) { In.Add( o ); bContain = true; }
			}
			var Order = Sorted.Where( v => In.Contains( v ) ).Concat( Sorted.Where( v => !In.Contains( v ) ) ).ToList();
			var Polys = new List<Poly> { new Poly { P = P.ToList() } };
			Pool.Clear(); Pool.AddRange( P );
			var Out = new List<int>();
			foreach( int v in Order ) {
				bool bGot = false;
				foreach( XbVisCell c in _CellsOf( w, v ) ) {
					double fR = (double)t.S.Radius + c.Sphere.Radius;
					if( PasmVis.Dist2( t.S.Pos, c.Sphere.Pos ) > fR * fR || c.Planes.Any( q => P.All( p => _Side( q, p ) <= -0.001f ) ) ) continue;
					foreach( Poly p in Polys ) p.Inside = true;
					foreach( XbPlane q in c.Planes ) {
						var Next = new List<Poly>();
						foreach( Poly p in Polys ) {
							float[] af = p.P.Select( x => _Side( q, x ) ).ToArray();
							if( p.P.Count < 3 ) { p.Inside = false; Next.Insert( 0, p ); continue; }
							if( !af.Any( f => f < -0.001f ) ) { Next.Insert( 0, p ); continue; }
							if( !af.Any( f => f > 0.001f ) ) { p.Inside = false; Next.Insert( 0, p ); continue; }
							List<Vec3> Pos = new List<Vec3>(), Neg = new List<Vec3>();
							for( int i = 0, h = af.Length - 1; i < af.Length; h = i++ ) {
								if( (af[i] >= 0) != (af[h] >= 0) ) {
									int a = af[i] >= 0 ? i : h, b = af[i] >= 0 ? h : i; float f = af[a] / (float)(af[a] - af[b]), g = (float)(1 - f);
									Vec3 A = p.P[a], B = p.P[b];
									Vec3 x = _Pool( Pool, new Vec3( (float)((float)(A.X * g) + (float)(B.X * f)), (float)((float)(A.Y * g) + (float)(B.Y * f)), (float)((float)(A.Z * g) + (float)(B.Z * f)) ) );
									Pos.Add( x ); Neg.Add( x );
								}
								(af[i] >= 0 ? Pos : Neg).Add( _Pool( Pool, p.P[i] ) );
							}
							_Ring( Pos ); _Ring( Neg );
							Next.Insert( 0, new Poly { P = Pos, Inside = p.Inside, Given = p.Given } );
							Next.Insert( 0, new Poly { P = Neg, Inside = false, Given = p.Given } );
						}
						Polys = Next;
					}
					Polys.RemoveAll( p => p.P.Count < 3 );
					foreach( Poly p in Polys ) if( p.Inside && !p.Given ) { p.Given = true; bGot = true; }
				}
				if( bGot ) Out.Add( v );
			}
			return Out.Count == 0 ? new List<int> { 0 } : Out;
		}

		// volfile <mst> <folder of .wld sources> [-v] [<world>[=<entry>]...]: which volume pasm's clipper files each source triangle in, by the
		// compiled world's cells, against the volume of the segment it was written in: elsewhere, or cut again...
		public static int VolFile( string[] asArgs ) {
			bool bV = asArgs.Contains( "-v" );
			var Only = asArgs.Skip( 3 ).Where( x => x != "-v" ).Select( x => x.ToLowerInvariant().Split( '=' ) ).ToDictionary( x => x[0], x => x[x.Length - 1] );
			using( Mst M = new Mst( asArgs[1] ) ) {
				foreach( string sFile in Directory.GetFiles( asArgs[2], "*.wld" ).OrderBy( x => x, StringComparer.OrdinalIgnoreCase ) ) {
					string sName = Path.GetFileNameWithoutExtension( sFile ).ToLowerInvariant(), sEntry = sName;
					if( Only.Count > 0 && !Only.TryGetValue( sName, out sEntry ) ) continue;
					MstEntry e = M.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, sEntry, StringComparison.OrdinalIgnoreCase ) );
					if( e == null ) continue;
					XbWorld w = XbWorld.Read( M, e );
					int nFlat; List<Tri> L = _Order( ApeFile.Read( File.ReadAllBytes( sFile ) ), out nFlat );
					int nRoot = Math.Max( 0, w.Nodes.FindIndex( n => n.Parent >= w.Nodes.Count ) );
					int[] anKey = new int[w.Volumes.Count]; var Pool = new List<Vec3>();
					int nElse = 0, nCut = 0, nNoSeg = 0; var By = new SortedDictionary<string, int>();
					for( int i = 0; i < L.Count; i++ ) {
						Tri t = L[i];
						if( t.Back ) continue;
						_Walk( w, nRoot, t.S, i + 1, anKey );
						// (the volumes in the order the walk met them: the tree's)
						var Hit = new List<int>(); _Met( w, nRoot, i + 1, anKey, Hit );
						var m = System.Text.RegularExpressions.Regex.Match( t.Sg.Name, @"^vol(\d+)" );
						if( !m.Success ) { nNoSeg++; continue; }
						int nOwn = int.Parse( m.Groups[1].Value );
						var V = _Volumes( w, nRoot, t, Hit, Pool );
						if( V.Count == 1 && V[0] == nOwn ) continue;
						if( V.Count == 1 ) nElse++; else nCut++;
						string k = nOwn + (V.Count == 1 ? ">" : "|") + string.Join( "+", V ); int n; By[k] = (By.TryGetValue( k, out n ) ? n : 0) + 1;
						if( bV ) Console.WriteLine( "  {0} material {1} triangle {2} ({3}): volume {4} -> {5}; {6}", t.Sg.Name, t.Sg.Materials.IndexOf( t.M ), t.At, t.M.Layers[0].Texnames[0], nOwn, string.Join( " + ", V ),
							string.Join( " ", Enumerable.Range( 0, 3 ).Select( c => { Vec3 p = t.Sg.Verts[(int)t.Sg.Indices[(int)t.M.FirstIndex + t.At * 3 + c]].Pos; return string.Format( System.Globalization.CultureInfo.InvariantCulture, "({0:R}, {1:R}, {2:R})", p.X, p.Y, p.Z ); } ) ) );
					}
					Console.WriteLine( "{0,-14} {1} source triangles: {2} filed in another volume, {3} cut again{4}  {5}", sName, L.Count( t => !t.Back ), nElse, nCut, nNoSeg > 0 ? ", " + nNoSeg + " of no volume's segment" : "", string.Join( " ", By.Take( 14 ).Select( x => x.Key + ":" + x.Value ) ) );
				}
			}
			return 0;
		}

		// (the volumes a walk flagged, in the order it did: the children before the node's own cell)
		static void _Met( XbWorld w, int nNode, int nKey, int[] anKey, List<int> Hit ) {
			XbVisNode n = w.Nodes[nNode];
			if( n.Child1 < w.Nodes.Count ) _Met( w, n.Child1, nKey, anKey, Hit );
			if( n.Child2 < w.Nodes.Count ) _Met( w, n.Child2, nKey, anKey, Hit );
			if( n.Cell < w.Cells.Count && anKey[w.Cells[n.Cell].Volume] == nKey && !Hit.Contains( w.Cells[n.Cell].Volume ) ) Hit.Add( w.Cells[n.Cell].Volume );
		}
	}
}
