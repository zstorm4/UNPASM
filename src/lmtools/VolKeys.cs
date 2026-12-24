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
// and a volume no sphere touches keeps 0.  The count is never reset: retail's 58 worlds follow each other in one run
// (Victory's highest key is 1272701, Zombiebot's before it 1268602: 4,099 apart, Victory's 4,099 compiled triangles).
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
	}
}
