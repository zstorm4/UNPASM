//////////////////////////////////////////////////////////////////////////////////////
// KindOrder.cs - a decompiled world's materials and triangles put in the order pasm had them in (opt-in; lmtools wldkinds).
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/23/26 Claude      Created.
// 12/25/26 Claude      PacketsOf: a face standing in a packet twice (a doubled object's) takes its collision triangles in their order.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {
	static class KindOrder {
		public static bool s_bSay = false;		// (the kinds parted, told)
		// A source material: its segment (volume), the compiled material most of its triangles are in (-1: undrawn)...
		public class Mat { public int Seg, Idx, Vol, Compiled; public ApeMaterial M; public string Kind; public string Tex, Name; public int Id, No; public ApeSegment Sg; public bool Later; public List<Mat> After = new List<Mat>(), Before = new List<Mat>(); }

		// Every source material with its compiled one.  The kind is pasm's (LmData._KindKey), with the automatic layer IDs
		// the compiled material has: two materials with other IDs were never one kind...
		public static List<Mat> Materials( ApeFile f, XbWorld w ) {
			var At = new Dictionary<string, List<int>>();
			for( int v = 0; v < w.Meshes.Count; v++ ) for( int m = 0; m < w.Meshes[v].Materials.Count; m++ )
				foreach( XbCluster c in w.Meshes[v].Materials[m].Clusters ) foreach( int[] t in w.Meshes[v].Triangles( c ) ) {
					string k = v + "/" + LmData.TriKey( w.Meshes[v].GetVertex( c.VB, t[0] ).Pos, w.Meshes[v].GetVertex( c.VB, t[1] ).Pos, w.Meshes[v].GetVertex( c.VB, t[2] ).Pos );
					List<int> L; if( !At.TryGetValue( k, out L ) ) At[k] = L = new List<int>();
					if( !L.Contains( m ) ) L.Add( m );
				}
			var Out = new List<Mat>();
			for( int s = 0; s < f.Segments.Count; s++ ) {
				ApeSegment sg = f.Segments[s];
				int nVolume;
				if( sg.Name == "kinds" ) continue;
				int nVol = sg.Name.StartsWith( "vol" ) && int.TryParse( sg.Name.Substring( 3 ).Split( '_' )[0], out nVolume ) ? w.Volumes[nVolume].WorldGeo : int.Parse( sg.Name.Substring( 4 ).Split( '_' )[0] );
				for( int i = 0; i < sg.Materials.Count; i++ ) {
					ApeMaterial m = sg.Materials[i];
					string sTex = (m.Layers.Count > 0 ? m.Layers[0].Texnames[0] ?? "" : "").ToLowerInvariant();
					var Votes = new Dictionary<int, int>();
					for( uint n = m.FirstIndex; n + 2 < m.FirstIndex + m.NumIndices; n += 3 ) {
						List<int> L;
						if( !At.TryGetValue( nVol + "/" + LmData.TriKey( sg.Verts[(int)sg.Indices[(int)n]].Pos, sg.Verts[(int)sg.Indices[(int)n + 1]].Pos, sg.Verts[(int)sg.Indices[(int)n + 2]].Pos ), out L ) ) continue;
						foreach( int x in L ) { int h; Votes.TryGetValue( x, out h ); Votes[x] = h + 1; }
					}
					Mat a = new Mat { Sg = sg, Seg = s, Idx = i, Vol = nVol, M = m, Tex = sTex, Compiled = -1, Id = -1 };
					if( Votes.Count > 0 && ((m.Flags | m.Commands.Flags) & 1u) == 0 )
						a.Compiled = Votes.OrderByDescending( x => x.Value ).ThenByDescending( x => w.Meshes[nVol].Materials[x.Key].Layers[0] != null && w.Meshes[nVol].Materials[x.Key].Layers[0].Name.ToLowerInvariant() == sTex ).ThenBy( x => x.Key ).First().Key;
					if( a.Compiled >= 0 ) foreach( XbTexRef t in w.Meshes[nVol].Materials[a.Compiled].Layers ) if( t != null && t.LayerID > 127 && t.LayerID < 255 && a.Id < 0 ) a.Id = t.LayerID;
					a.Kind = LmData._KindKey( m ) + "@" + a.Id;
					Out.Add( a );
				}
			}
			return Out;
		}

		// A volume's undrawn materials have no compiled material, but their collision triangles have vertices of their own: pasm
		// fills the vertex buffers container after container and starts a buffer at the first container that needs it.  So the
		// place of one among the volume's materials: after the last material whose vertices start before its own in its buffer,
		// and, where it starts the buffer, after the start of the buffer before and before the start of the next...
		// (bPackets, "#! listcorners": the collision leaves as well.  pasm fills them container after container, so a leaf's packets stand in the
		// order of their first triangles' materials and each packet's triangles in their materials' order: in retail's five worlds looked at
		// 14,067 neighbours one way and none the other.  An undrawn material then has only what it must come after and before,
		// After and Before, and the world's one order is free to put it anywhere between: put between two neighbours in every volume it was
		// asked for more than the volumes say, and stood wrong where they left it open: Coliseum 3 volume 17)
		static Dictionary<Mat, List<XbCollTri>> _UndrawnTris( List<Mat> Vol, XbMesh Mesh, Dictionary<XbCollTri, int> DrawnOf ) {
			var Drawn = new Dictionary<string, Queue<int>>();
			for( int m = 0; m < Mesh.Materials.Count; m++ ) foreach( XbCluster c in Mesh.Materials[m].Clusters ) foreach( int[] t in Mesh.Triangles( c ) ) { string k = c.VB + "/" + Decompile._RotKey( t[0], t[1], t[2] ); Queue<int> h; if( !Drawn.TryGetValue( k, out h ) ) Drawn[k] = h = new Queue<int>(); h.Enqueue( m ); }
			var By = new Dictionary<string, Queue<XbCollTri>>();
			foreach( XbCollTri t in Mesh.CollTris ) {
				Queue<int> d; Queue<XbCollTri> h;
				if( Drawn.TryGetValue( t.VB + "/" + Decompile._RotKey( t.Idx[0], t.Idx[2], t.Idx[1] ), out d ) && d.Count > 0 ) { DrawnOf[t] = d.Dequeue(); continue; }
				string k = _Wound( Mesh.GetVertex( t.VB, t.Idx[0] ).Pos, Mesh.GetVertex( t.VB, t.Idx[2] ).Pos, Mesh.GetVertex( t.VB, t.Idx[1] ).Pos );
				if( !By.TryGetValue( k, out h ) ) By[k] = h = new Queue<XbCollTri>(); h.Enqueue( t );
			}
			var Out = new Dictionary<Mat, List<XbCollTri>>();
			foreach( Mat a in Vol.Where( x => x.Compiled < 0 ) ) {
				var U = new List<XbCollTri>();
				for( int n = (int)a.M.FirstIndex; n + 2 < a.M.FirstIndex + a.M.NumIndices; n += 3 ) {
					Queue<XbCollTri> h;
					if( By.TryGetValue( _Wound( a.Sg.Verts[(int)a.Sg.Indices[n]].Pos, a.Sg.Verts[(int)a.Sg.Indices[n + 1]].Pos, a.Sg.Verts[(int)a.Sg.Indices[n + 2]].Pos ), out h ) && h.Count > 0 ) U.Add( h.Dequeue() );
				}
				if( U.Count > 0 ) Out[a] = U;
			}
			return Out;
		}
		static List<Mat> _Bounded( List<Mat> Vol, XbMesh Mesh ) {
			var Seq = Vol.Where( a => a.Compiled >= 0 ).OrderBy( a => a.Compiled ).ThenBy( a => a.Idx ).ToList();
			for( int i = 1; i < Seq.Count; i++ ) Seq[i].Later = Seq[i].Compiled == Seq[i - 1].Compiled;
			var DrawnOf = new Dictionary<XbCollTri, int>(); var U = _UndrawnTris( Vol, Mesh, DrawnOf );
			if( U.Count == 0 ) return Seq;
			var One = new Dictionary<int, Mat>(); foreach( Mat a in Seq ) if( !a.Later ) One[a.Compiled] = a;
			var Of = new Dictionary<XbCollTri, Mat>(); foreach( var kv in U ) foreach( XbCollTri t in kv.Value ) Of[t] = kv.Key;
			foreach( var kv in DrawnOf ) { Mat a; if( One.TryGetValue( kv.Value, out a ) ) Of[kv.Key] = a; }
			Action<Mat, Mat> Pair = ( a, b ) => { if( a == b || (a.Compiled >= 0 && b.Compiled >= 0) ) return; if( !b.After.Contains( a ) ) b.After.Add( a ); if( !a.Before.Contains( b ) ) a.Before.Add( b ); };
			foreach( var Leaf in Mesh.CollTris.GroupBy( t => ((long)t.Tree << 32) | (uint)t.Node ) ) {
				Mat Prev = null;
				foreach( var P in Leaf.GroupBy( t => t.Packet ).OrderBy( p => p.Key ) ) {
					Mat[] S = P.OrderBy( t => t.Order ).Select( t => { Mat a; return Of.TryGetValue( t, out a ) ? a : null; } ).ToArray();
					for( int i = 1; i < S.Length; i++ ) if( S[i] != null && S[i - 1] != null ) Pair( S[i - 1], S[i] );
					if( Prev != null && S[0] != null ) Pair( Prev, S[0] );
					Prev = S[0];
				}
			}
			// (the vertices: each material by the lowest of its own in each buffer, one that no other material uses)
			var Users = new Dictionary<long, Mat>();
			Action<Mat, int, int> Use = ( a, vb, i ) => { long k = ((long)vb << 32) | (uint)i; Mat h; if( !Users.TryGetValue( k, out h ) ) Users[k] = a; else if( h != a ) Users[k] = null; };
			foreach( var kv in One ) foreach( XbCluster c in Mesh.Materials[kv.Key].Clusters ) foreach( int[] t in Mesh.Triangles( c ) ) foreach( int i in t ) Use( kv.Value, c.VB, i );
			foreach( var kv in U ) foreach( XbCollTri t in kv.Value ) foreach( int i in t.Idx ) Use( kv.Key, t.VB, i );
			var Low = new Dictionary<int, Dictionary<Mat, int>>();
			foreach( var kv in Users.Where( x => x.Value != null ) ) { int vb = (int)(kv.Key >> 32), i = (int)(kv.Key & 0xffffffff), h; Dictionary<Mat, int> d; if( !Low.TryGetValue( vb, out d ) ) Low[vb] = d = new Dictionary<Mat, int>(); if( !d.TryGetValue( kv.Value, out h ) || i < h ) d[kv.Value] = i; }
			foreach( var d in Low.Values ) { var S = d.OrderBy( x => x.Value ).Select( x => x.Key ).ToList(); for( int i = 1; i < S.Count; i++ ) Pair( S[i - 1], S[i] ); }
			// (and a buffer starts at the first material that needs it: the first of each buffer in the buffers' order)
			var Heads = Low.OrderBy( x => x.Key ).Select( x => x.Value.OrderBy( y => y.Value ).First().Key ).ToList();
			for( int i = 1; i < Heads.Count; i++ ) Pair( Heads[i - 1], Heads[i] );
			// (put into the sequence where all that holds, as late as it may)
			foreach( Mat a in U.Keys.OrderBy( x => x.Idx ) ) {
				int nHi = Seq.Count; for( int i = 0; i < Seq.Count; i++ ) if( a.Before.Contains( Seq[i] ) ) { nHi = i; break; }
				Seq.Insert( nHi, a );
			}
			return Seq;
		}
		static List<Mat> _Sequence( List<Mat> Vol, XbMesh Mesh, bool bPackets = false ) {
			if( bPackets ) return _Bounded( Vol, Mesh );
			var Seq = Vol.Where( a => a.Compiled >= 0 ).OrderBy( a => a.Compiled ).ThenBy( a => a.Idx ).ToList();
			// (several kinds can compile to one material, one that differs in its collision setting or lightmap flags alone: it stands where
			// the first of them was made, and says of the others only that they came later: Journey 1 volume 46, tile05 with another between)
			for( int i = 1; i < Seq.Count; i++ ) Seq[i].Later = Seq[i].Compiled == Seq[i - 1].Compiled;
			var Undrawn = Vol.Where( a => a.Compiled < 0 ).ToList();
			if( Undrawn.Count == 0 || Seq.Count == 0 ) return Seq;
			var Drawn = new HashSet<long>();
			var Start = new Dictionary<Mat, long>();		// (buffer << 32 | the first vertex of its own)
			foreach( Mat a in Seq ) foreach( XbCluster c in Mesh.Materials[a.Compiled].Clusters ) foreach( int[] t in Mesh.Triangles( c ) ) foreach( int i in t ) {
				long n = ((long)c.VB << 32) | (uint)i;
				if( Drawn.Add( n ) ) { long h; if( !Start.TryGetValue( a, out h ) || n < h ) Start[a] = n; }
			}
			var Coll = new Dictionary<string, long>();
			foreach( XbCollTri t in Mesh.CollTris ) {
				if( t.Idx.Any( i => Drawn.Contains( ((long)t.VB << 32) | (uint)i ) ) ) continue;
				string k = LmData.TriKey( Mesh.GetVertex( t.VB, t.Idx[0] ).Pos, Mesh.GetVertex( t.VB, t.Idx[1] ).Pos, Mesh.GetVertex( t.VB, t.Idx[2] ).Pos );
				long n = ((long)t.VB << 32) | (uint)t.Idx.Min(), h;
				if( !Coll.TryGetValue( k, out h ) || n < h ) Coll[k] = n;
			}
			foreach( Mat a in Undrawn ) {
				long nAt = long.MaxValue;
				for( uint n = a.M.FirstIndex; n + 2 < a.M.FirstIndex + a.M.NumIndices; n += 3 ) {
					long h;
					if( Coll.TryGetValue( LmData.TriKey( a.Sg.Verts[(int)a.Sg.Indices[(int)n]].Pos, a.Sg.Verts[(int)a.Sg.Indices[(int)n + 1]].Pos, a.Sg.Verts[(int)a.Sg.Indices[(int)n + 2]].Pos ), out h ) ) nAt = Math.Min( nAt, h );
				}
				if( nAt < long.MaxValue ) Start[a] = nAt;
			}
			foreach( Mat a in Undrawn.Where( x => Start.ContainsKey( x ) ).OrderBy( x => Start[x] ) ) {
				long n = Start[a], nVB = n >> 32;
				int nAfter = -1;
				for( int i = 0; i < Seq.Count; i++ ) { long h; if( Start.TryGetValue( Seq[i], out h ) && (h >> 32) == nVB && h < n ) nAfter = i; }
				if( nAfter < 0 ) for( int i = 0; i < Seq.Count; i++ ) { long h; if( Start.TryGetValue( Seq[i], out h ) && (h >> 32) < nVB && Seq.Take( i ).All( x => !Start.ContainsKey( x ) || (Start[x] >> 32) != (h >> 32) ) ) nAfter = i; }
				Seq.Insert( nAfter + 1, a );
			}
			return Seq;
		}

		// How many kinds lie on circles when each volume's sequence has to hold in one order; Stuck marks them...
		static int _Circles( List<int[]> Seqs, int nKinds, bool[] Stuck ) {
			var To = new List<int>[nKinds];
			foreach( int[] q in Seqs ) for( int i = 1; i < q.Length; i++ ) { if( To[q[i - 1]] == null ) To[q[i - 1]] = new List<int>(); To[q[i - 1]].Add( q[i] ); }
			// (Tarjan, without recursion)
			int[] anNum = new int[nKinds], anLow = new int[nKinds], anNext = new int[nKinds]; bool[] abOn = new bool[nKinds];
			var Path = new Stack<int>(); var Call = new Stack<int>();
			int nNum = 0, nStuck = 0;
			for( int r = 0; r < nKinds; r++ ) {
				if( anNum[r] != 0 ) continue;
				Call.Push( r );
				while( Call.Count > 0 ) {
					int k = Call.Peek();
					if( anNum[k] == 0 ) { anNum[k] = anLow[k] = ++nNum; Path.Push( k ); abOn[k] = true; }
					bool bDown = false;
					for( ; To[k] != null && anNext[k] < To[k].Count; anNext[k]++ ) {
						int t = To[k][anNext[k]];
						if( anNum[t] == 0 ) { Call.Push( t ); bDown = true; break; }
						if( abOn[t] ) anLow[k] = Math.Min( anLow[k], anLow[t] );
					}
					if( bDown ) continue;
					Call.Pop();
					if( anLow[k] != anNum[k] ) continue;
					int nSize = 0, x;
					var Group = new List<int>();
					do { x = Path.Pop(); abOn[x] = false; Group.Add( x ); nSize++; } while( x != k );
					if( nSize < 2 ) continue;
					nStuck += nSize;
					if( Stuck != null ) foreach( int g in Group ) Stuck[g] = true;
				}
			}
			return nStuck;
		}

		// The one order the sequences leave, first come first where they leave it open...
		static List<int> _Order( List<int[]> Seqs, int nKinds ) {
			var To = new HashSet<int>[nKinds]; int[] anIn = new int[nKinds], anRank = new int[nKinds]; var At = new List<int>();
			for( int i = 0; i < nKinds; i++ ) { To[i] = new HashSet<int>(); anRank[i] = -1; }
			foreach( int[] q in Seqs ) for( int i = 0; i < q.Length; i++ ) {
				if( anRank[q[i]] < 0 ) { anRank[q[i]] = At.Count; At.Add( q[i] ); }
				if( i > 0 && To[q[i - 1]].Add( q[i] ) ) anIn[q[i]]++;
			}
			var Free = new SortedSet<int>( At.Where( k => anIn[k] == 0 ).Select( k => anRank[k] ) );
			var Out = new List<int>();
			while( Free.Count > 0 ) {
				int k = At[Free.Min]; Free.Remove( Free.Min ); Out.Add( k );
				foreach( int t in To[k] ) if( --anIn[t] == 0 ) Free.Add( anRank[t] );
			}
			return Out;
		}

		// Where the volumes agree on no order, one of the kinds is two that differ in something the master does not keep.  The kind
		// whose parting leaves the fewest others on circles is parted, each volume's put to the first copy that fits; Seqs is changed,
		// Base gets each new kind's own...
		static bool _Part( List<int[]> Seqs, List<int> Base, HashSet<int> Whole ) {
			for( int nRound = 0; nRound < 60; nRound++ ) {
				bool[] Stuck = new bool[Base.Count];
				int nStuck = _Circles( Seqs, Base.Count, Stuck );
				if( nStuck == 0 ) return true;
				int nBest = -1, nBestLeft = int.MaxValue, nBestCopies = 0; int[] Best = null;
				for( int k = 0; k < Base.Count; k++ ) {
					if( !Stuck[k] || Whole.Contains( k ) ) continue;		// (Whole: told apart already, by their IDs)
					var Now = Seqs.Select( q => q.Contains( k ) ? q.Where( x => x != k ).ToArray() : q ).ToList();
					int nLeft = _Circles( Now, Base.Count, null );
					if( nLeft > nBestLeft ) continue;
					int[] Copy = new int[Seqs.Count]; int nCopies = 1;
					for( int v = 0; v < Seqs.Count; v++ ) {
						int nAt = Array.IndexOf( Seqs[v], k );
						if( nAt < 0 ) continue;
						int c = 0;
						for( ; ; c++ ) {
							int[] q = Seqs[v].ToArray(); q[nAt] = c == 0 ? k : Base.Count + c - 1; Now[v] = q;
							if( c >= nCopies || _Circles( Now, Base.Count + nCopies, null ) <= nLeft ) break;
						}
						Copy[v] = c; nCopies = Math.Max( nCopies, c + 1 );
					}
					if( nCopies > 1 && (nLeft < nBestLeft || nCopies < nBestCopies) ) { nBest = k; Best = Copy; nBestLeft = nLeft; nBestCopies = nCopies; }
				}
				if( nBest < 0 ) return false;
				int nFirst = Base.Count;
				for( int c = 1; c < nBestCopies; c++ ) Base.Add( Base[nBest] );
				for( int v = 0; v < Seqs.Count; v++ ) if( Best[v] > 0 ) { int nAt = Array.IndexOf( Seqs[v], nBest ); if( nAt >= 0 ) { Seqs[v] = Seqs[v].ToArray(); Seqs[v][nAt] = nFirst + Best[v] - 1; } }
			}
			return false;
		}

		// The world's materials as pasm's one kong segment had them (see WorldKinds.cs): each kind one material for all the volumes, made
		// in the one order retail's volumes agree on.  The lightmap names that kept the volumes' lit materials apart (LIGHTMAP_SLOT) go to
		// a layer the material does not use, which pasm does not compare; a first segment "kinds" holds each kind with one flat triangle,
		// which pasm drops as it loads (IsZeroAreaTri) after its material is made.  Where the volumes agree on no order, one of the
		// kinds is two that differ in something the master does not keep: it gets a second name in the slot...
		public static string Apply( ApeFile f, XbWorld w, bool bPackets = false ) {
			List<Mat> L = Materials( f, w );
			var Seqs = L.GroupBy( a => a.Vol ).OrderBy( g => g.Key ).Select( g => _Sequence( g.ToList(), w.Meshes[g.Key], bPackets ) ).ToList();
			// (one of a kind a volume: an undrawn kind the decompiler wrote as two is one again, at its first place; a drawn one is another kind)
			foreach( Mat a in L ) a.Name = a.Kind;
			int nSplit = 0;
			for( int v = 0; v < Seqs.Count; v++ ) {
				var One = new List<Mat>();
				foreach( Mat a in Seqs[v] ) {
					if( bPackets && a.Compiled < 0 ) { One.Add( a ); continue; }		// (Regroup: two of a kind here stand at two places)
					int n = One.Count( x => x.Kind == a.Kind );
					if( n > 0 && a.Compiled < 0 ) continue;
					if( n > 0 ) { a.Name = a.Kind + "~" + n; nSplit++; }
					One.Add( a );
				}
				Seqs[v] = One;
			}
			var Num = new Dictionary<string, int>(); var Names = new List<string>();
			foreach( var q in Seqs ) foreach( Mat a in q ) if( !Num.ContainsKey( a.Name ) ) { Num[a.Name] = Names.Count; Names.Add( a.Name ); }
			// (the drawn ones first: their order is retail's own.  An undrawn one's place is read from the vertex buffers, which bound it;
			// it is put between its neighbours in each volume, and where that fits no order it is another kind there)
			var Drawn = Seqs.Select( q => q.Where( a => a.Compiled >= 0 && !a.Later ).ToList() ).ToList();
			var Nums = Drawn.Select( q => q.Select( a => Num[a.Name] ).ToArray() ).ToList();
			var Base = Enumerable.Range( 0, Names.Count ).ToList();
			// (the automatic IDs count the world's kinds as they are linked: in each group AddMatToSeg makes, a lower ID was made earlier)
			var Ids = new HashSet<int>();
			foreach( var g in Drawn.SelectMany( q => q ).Where( a => a.Id >= 0 ).GroupBy( a => (s_Translucent.Contains( a.M.Commands.ShaderNum ) ? 1000000L : 0L) + a.M.Commands.OrderNum ) ) {
				int[] C = g.GroupBy( a => a.Name ).OrderBy( x => x.First().Id ).Select( x => Num[x.Key] ).ToArray();
				foreach( int k in C ) Ids.Add( k );
				if( C.Length > 1 ) Nums.Add( C );
			}
			if( !_Part( Nums, Base, Ids ) ) return "kinds: no one order of the materials found; left as they were";
			for( int v = 0; v < Drawn.Count; v++ ) for( int i = 0; i < Drawn[v].Count; i++ ) Drawn[v][i].No = Nums[v][i];
			int nParted = Base.Count - Names.Count, nUndrawn = 0, nTorn = 0;
			var Copies = new Dictionary<int, List<int>>();
			foreach( var q in Seqs ) for( int i = 0; i < q.Count; i++ ) {
				if( q[i].Compiled >= 0 && !q[i].Later ) continue;
				int k = Num[q[i].Name]; List<int> C; if( !Copies.TryGetValue( k, out C ) ) Copies[k] = C = new List<int> { k };
				Mat Before = q.Take( i ).LastOrDefault( x => x.Compiled >= 0 && !x.Later ), After = q.Skip( i + 1 ).FirstOrDefault( x => x.Compiled >= 0 && !x.Later );
				if( q[i].Later ) {
					// (a later one: where the source's own order has it, if the world's order lets it, else anywhere after the first)
					Mat First1 = Before, Prev = q.Where( x => x.Compiled >= First1.Compiled && !x.Later && x.Idx < q[i].Idx ).OrderBy( x => x.Idx ).LastOrDefault(), Next = q.Where( x => x.Compiled > First1.Compiled && !x.Later && x.Idx > q[i].Idx ).OrderBy( x => x.Idx ).FirstOrDefault();
					if( Next != null && Prev != null && Next.Compiled > Prev.Compiled ) {
						Nums.Add( new[] { First1.No, k } ); if( Prev != First1 ) Nums.Add( new[] { Prev.No, k } ); Nums.Add( new[] { k, Next.No } );
						if( _Circles( Nums, Base.Count, null ) == 0 ) { q[i].No = k; continue; }
						Nums.RemoveRange( Nums.Count - (Prev != First1 ? 3 : 2), Prev != First1 ? 3 : 2 );
					}
					After = null;
				}
				for( int c = 0; ; c++ ) {
					bool bNew = c == C.Count;
					if( bNew ) { C.Add( Base.Count ); Base.Add( k ); nUndrawn++; }
					if( bPackets && !q[i].Later ) {
						// (only what the volume says of it; those not placed yet say it when their turn comes)
						if( !bNew && q.Take( i ).Any( x => x.Compiled < 0 && x.No == C[c] ) ) continue;
						int nWas = Nums.Count; var Set = new HashSet<Mat>( q.Take( i ).Where( x => x.Compiled < 0 ) );
						foreach( Mat x in q[i].After ) if( q.Contains( x ) && (x.Compiled >= 0 || Set.Contains( x )) ) Nums.Add( new[] { x.No, C[c] } );
						foreach( Mat x in q[i].Before ) if( q.Contains( x ) && (x.Compiled >= 0 || Set.Contains( x )) ) Nums.Add( new[] { C[c], x.No } );
						if( Nums.Count == nWas ) Nums.Add( new[] { C[c] } );
						if( bNew && s_bSay && C.Count > 1 ) Console.WriteLine( "  undrawn {0} material {1} ({2} triangles, {5}): a kind of its own{6}: after {3}, before {4}", q[i].Sg.Name, q[i].Idx, q[i].M.NumIndices / 3, string.Join( " ", q[i].After.Select( x => x.Compiled + "/" + x.Idx ) ), string.Join( " ", q[i].Before.Select( x => x.Compiled + "/" + x.Idx ) ), q[i].Tex, _Circles( Nums, Base.Count, null ) > 0 ? " and still on a circle" : "" );
						if( _Circles( Nums, Base.Count, null ) == 0 ) { q[i].No = C[c]; break; }
						if( bNew ) { Nums.RemoveRange( nWas, Nums.Count - nWas ); Nums.Add( new[] { C[c] } ); q[i].No = C[c]; nTorn++; break; }		// (its volume alone contradicts itself: anywhere)
						Nums.RemoveRange( nWas, Nums.Count - nWas );
						continue;
					}
					var Pair = new List<int>(); if( Before != null ) Pair.Add( Before.No ); Pair.Add( C[c] ); if( After != null ) Pair.Add( After.No );
					Nums.Add( Pair.ToArray() );
					if( bNew || _Circles( Nums, Base.Count, null ) == 0 ) { q[i].No = C[c]; break; }
					Nums.RemoveAt( Nums.Count - 1 );
				}
			}
			int nWhole = Names.Count;
			for( int k = nWhole; k < Base.Count; k++ ) {
				Names.Add( Names[Base[k]] + "~s" + k );
				if( s_bSay && k < nWhole + nParted ) { Mat a = L.First( x => x.Name == Names[Base[k]] ); Console.WriteLine( "  parted: {0}/{1}", a.Tex, a.M.Commands.ShaderNum ); }
			}
			foreach( var q in Seqs ) foreach( Mat a in q ) a.Name = Names[a.No];
			var Order = _Order( Nums, Names.Count ).Select( k => Names[k] ).ToList();
			// (undrawn materials with no place: last)
			foreach( Mat a in L ) if( !Order.Contains( a.Name ) ) Order.Add( a.Name );
			var First = new Dictionary<string, Mat>();
			var Tag = new Dictionary<string, string>();
			var UsedTag = new Dictionary<string, int>();
			foreach( string k in Order ) {
				Mat a = L.First( x => x.Name == k ); First[k] = a;
				string sK = LmData._KindKey( a.M ) + a.M.LODIndex; int n; UsedTag.TryGetValue( sK, out n ); UsedTag[sK] = n + 1;
				Tag[k] = n == 0 ? "" : "kind" + n;
			}
			foreach( Mat a in L ) {
				string sLm = a.M.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] ?? "";
				for( int i = 0; i < 4; i++ ) a.M.Layers[i].Texnames[Decompile.LIGHTMAP_SLOT] = "";
				if( sLm != "" && a.M.LayersUsed < 4 ) a.M.Layers[3].Texnames[Decompile.LIGHTMAP_SLOT] = sLm;
				a.M.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] = Tag[a.Name];
			}
			ApeSegment Seeds = new ApeSegment { Name = "kinds", Unused = f.Segments[0].Unused };
			BinWriter Wv = new BinWriter(); f.Segments[0].Verts[0].Write( Wv );
			Seeds.Verts.Add( ApeVert.Read( new ApeReader( Wv.ToArray() ) ) );
			foreach( string k in Order ) {
				BinWriter Wm = new BinWriter(); First[k].M.Write( Wm );
				ApeMaterial m = ApeMaterial.Read( new ApeReader( Wm.ToArray() ) );
				m.Layers[3].Texnames[Decompile.LIGHTMAP_SLOT] = m.LayersUsed < 4 ? "" : m.Layers[3].Texnames[Decompile.LIGHTMAP_SLOT];
				m.FirstIndex = (uint)Seeds.Indices.Count; m.NumIndices = 3;
				for( int i = 0; i < 3; i++ ) Seeds.Indices.Add( 0 );
				Seeds.Materials.Add( m );
			}
			f.Segments.Insert( 0, Seeds );
			return string.Format( "kinds: {0} materials of {1} volumes as {2} kinds in retail's order ({3} kept apart by name, {5} undrawn ones; {4} undrawn materials with no place{6})", L.Count, Seqs.Count, Order.Count, nSplit + nParted, L.Count - Seqs.Sum( q => q.Count ), nUndrawn, nTorn > 0 ? ", " + nTorn + " whose volume contradicts itself" : "" );
		}

		// The data file's "#! kinds" [direct]...
		public static List<string> Step( ApeFile f, XbWorld w, bool bKinds, bool bDirect, bool bCorners, List<string> ListOrder ) {
			var Out = new List<string>();
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_KINDSAY" ) != null ) s_bSay = true;
#endif
			if( bDirect ) Out.Add( Direct( f, w ) );
			if( bCorners ) { Out.Add( Corners( f, w ) ); Out.Add( Regroup( f, w ) ); Out.Add( Undrawn( f, w ) ); }
			if( ListOrder != null && ListOrder.Count > 0 ) Out.Add( PutLists( f, w, ListOrder ) );
			if( bKinds ) Out.Add( Apply( f, w, bCorners ) );
			return Out;
		}

		static readonly HashSet<int> s_Translucent = new HashSet<int> { 2, 5, 8, 16, 18, 20, 21, 22, 23, 29, 30, 31 };	// (KongDef.cpp _IsTranslucent)

		// KongMesh_t::AddMatToSeg: opaque before translucent, in each a higher order number first, equals as they come...
		static void _Link( List<ApeMaterial> Seq, ApeMaterial m ) {
			bool bT = s_Translucent.Contains( m.Commands.ShaderNum );
			int i = bT ? Seq.FindIndex( x => s_Translucent.Contains( x.Commands.ShaderNum ) && m.Commands.OrderNum > x.Commands.OrderNum )
				: Seq.FindIndex( x => s_Translucent.Contains( x.Commands.ShaderNum ) || m.Commands.OrderNum > x.Commands.OrderNum );
			if( i < 0 ) Seq.Add( m ); else Seq.Insert( i, m );
		}

		public static void Link( List<ApeMaterial> Seq, ApeMaterial m ) { _Link( Seq, m ); }
		public static string FullKey( ApeMaterial m ) { return _Full( m ); }
		public static List<ApeMaterial> Linked( IEnumerable<ApeMaterial> Made ) { var L = new List<ApeMaterial>(); foreach( ApeMaterial m in Made ) _Link( L, m ); return L; }
		static string _Full( ApeMaterial m ) { return LmData._KindKey( m ) + m.LODIndex + "|" + string.Join( "|", m.Layers.Take( (int)m.LayersUsed ).Select( l => (l.Texnames[Decompile.LIGHTMAP_SLOT] ?? "").ToLowerInvariant() ) ); }

		public static bool IsTranslucent( ApeMaterial m ) { return s_Translucent.Contains( m.Commands.ShaderNum ); }
		public static void LinkIn( List<ApeMaterial> Seq, ApeMaterial m ) { _Link( Seq, m ); }
		// Each segment's materials in the order pasm walks them in its volume (one segment a volume)...
		public static Dictionary<ApeSegment, List<ApeMaterial>> KongOrder( ApeFile f ) {
			var First = new Dictionary<string, int>(); var Out = new Dictionary<ApeSegment, List<ApeMaterial>>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) { string k = _Full( m ); if( !First.ContainsKey( k ) ) First[k] = First.Count; }
			foreach( ApeSegment sg in f.Segments ) { var Seq = new List<ApeMaterial>(); foreach( ApeMaterial m in sg.Materials.OrderBy( x => First[_Full( x )] ) ) _Link( Seq, m ); Out[sg] = Seq; }
			return Out;
		}

		// What pasm will make of a source's materials, against the compiled world: each volume's sequence and each automatic layer ID...
		public static string Forecast( ApeFile f, XbWorld w ) {
			Func<ApeMaterial, string> Full = _Full;
			var First = new Dictionary<string, ApeMaterial>(); var Made = new List<ApeMaterial>(); var KindOf = new Dictionary<ApeMaterial, ApeMaterial>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string k = Full( m ); ApeMaterial a;
				if( !First.TryGetValue( k, out a ) ) { First[k] = a = m; Made.Add( m ); }
				KindOf[m] = a;
			}
			var World = new List<ApeMaterial>();
			foreach( ApeMaterial m in Made ) _Link( World, m );
			var Id = new Dictionary<ApeMaterial, int>(); int nId = 128;
			foreach( ApeMaterial m in World ) for( int k = 0; k < m.LayersUsed; k++ ) if( m.Layers[k].Commands.ID != 255 && m.Layers[k].Commands.ID > 127 ) { if( !Id.ContainsKey( m ) ) Id[m] = nId; nId++; }
			// (the volumes' keys: the clipper counts each source triangle, kind after kind, and a volume keeps the count of the last one whose
			// sphere touched it, so of two volumes the one with the later last kind has the higher key)
			var LastKind = new List<Tuple<uint, int>>();
			int nVols = 0, nGood = 0, nIds = 0, nIdGood = 0;
			foreach( var g in Materials( f, w ).GroupBy( a => a.Vol ).OrderBy( g => g.Key ) ) {
				var In = g.GroupBy( a => KindOf[a.M] ).ToDictionary( x => x.Key, x => x.ToList() );
				var Seq = new List<ApeMaterial>();
				foreach( ApeMaterial m in Made ) if( In.ContainsKey( m ) ) _Link( Seq, m );
				var Got = Seq.SelectMany( m => In[m].Where( a => a.Compiled >= 0 ).Select( a => a.Compiled ) ).Distinct().ToList();
				XbVisVolume Vis = w.Volumes.FirstOrDefault( x => x.WorldGeo == g.Key );
				if( Vis != null && Seq.Count > 0 ) LastKind.Add( Tuple.Create( Vis.Key, World.IndexOf( Seq[Seq.Count - 1] ) ) );
				nVols++;
				bool bGood = true;
				for( int i = 1; i < Got.Count; i++ ) if( Got[i] < Got[i - 1] ) bGood = false;
				if( s_bSay ) Console.WriteLine( "  walk {0}: {1}", In.Values.First()[0].Sg.Name, string.Join( " ", Seq.Select( m => string.Join( "+", In[m].Select( a => a.Compiled + ((a.M.Flags & 0x84) != 0 ? "u" : "") ) ) + ":" + In[m][0].Tex ) ) );
				if( bGood ) nGood++;
				else if( s_bSay ) Console.WriteLine( "  vol {0}: {1}", g.Key, string.Join( " ", Got ) );
				foreach( Mat a in g ) if( a.Id >= 0 ) { nIds++; int n; if( Id.TryGetValue( KindOf[a.M], out n ) && n == a.Id ) nIdGood++; }
			}
			int nPairs = 0, nAgree = 0;
			for( int i = 0; i < LastKind.Count; i++ ) for( int j = 0; j < i; j++ ) {
				if( LastKind[i].Item1 == LastKind[j].Item1 || LastKind[i].Item2 == LastKind[j].Item2 ) continue;
				nPairs++;
				if( LastKind[i].Item1 > LastKind[j].Item1 == LastKind[i].Item2 > LastKind[j].Item2 ) nAgree++;
			}
			return string.Format( "{0} kinds; materials as retail's in {1} of {2} volumes; {3} of {4} automatic layer IDs; volume keys agree in {5} of {6} pairs", Made.Count, nGood, nVols, nIdGood, nIds, nAgree, nPairs );
		}

		public static string Check( ApeFile f, XbWorld w, bool bAll ) {
			List<Mat> L = Materials( f, w );
			int nKinds = L.Select( a => a.Kind ).Distinct().Count(), nDraw = L.Count( a => a.Compiled >= 0 ), nTwice = 0, nVolTwice = 0;
			// (one compiled sequence a volume; a kind met twice there is told apart by its count...)
			var After = new Dictionary<string, HashSet<string>>();
			foreach( var g in L.Where( a => a.Compiled >= 0 ).GroupBy( a => a.Vol ) ) {
				var Seq = g.OrderBy( a => a.Compiled ).ToList();
				int nBefore = nTwice;
				for( int i = 0; i < Seq.Count; i++ ) {
					int n = Seq.Take( i ).Count( x => x.Kind == Seq[i].Kind && x.Compiled != Seq[i].Compiled );
					if( n > 0 ) { nTwice++; if( bAll ) Console.WriteLine( "  vol {0}: compiled {1} and an earlier one are one kind ({2}, shader {3}, {4} triangles)", g.Key, Seq[i].Compiled, Seq[i].Tex, Seq[i].M.Commands.ShaderNum, Seq[i].M.NumIndices / 3 ); }
				}
				if( nTwice > nBefore ) nVolTwice++;
				for( int i = 1; i < Seq.Count; i++ ) for( int j = 0; j < i; j++ ) {
					if( Seq[j].Kind == Seq[i].Kind ) continue;
					HashSet<string> h; if( !After.TryGetValue( Seq[j].Kind, out h ) ) After[Seq[j].Kind] = h = new HashSet<string>();
					h.Add( Seq[i].Kind );
				}
			}
			// (pairs both ways round, and kinds left by a topological walk: those on or behind a circle)
			int nBoth = 0;
			var Name = L.GroupBy( a => a.Kind ).ToDictionary( g => g.Key, g => g.First().Tex + "/" + g.First().M.Commands.ShaderNum + (g.First().Id >= 0 ? "#" + g.First().Id : "") );
			foreach( var p in After ) foreach( string q in p.Value ) {
				HashSet<string> h;
				if( string.CompareOrdinal( p.Key, q ) < 0 && After.TryGetValue( q, out h ) && h.Contains( p.Key ) ) {
					nBoth++;
					if( bAll ) Console.WriteLine( "  both ways: {0} and {1}: {2}", Name[p.Key], Name[q], string.Join( " ", L.Where( a => a.Compiled >= 0 && (a.Kind == p.Key || a.Kind == q) ).GroupBy( a => a.Vol ).Where( g => g.Select( a => a.Kind ).Distinct().Count() > 1 ).Take( 12 ).Select( g => "v" + g.Key + ":" + string.Join( ",", g.OrderBy( a => a.Compiled ).Select( a => (a.Kind == p.Key ? "a" : "b") + a.Compiled ) ) ) ) );
				}
			}
			return string.Format( "{0} segments, {1} materials ({2} undrawn), {3} kinds; {4} compiled materials of a kind already in their volume ({5} volumes); {6} pairs of kinds both ways round", f.Segments.Count, L.Count, L.Count - nDraw, nKinds, nTwice, nVolTwice, nBoth );
		}

		// A compiled list and what the source gives pasm for it: the source's triangles in their order and corners, as the list's
		// own vertices (a two-sided material's backs after its fronts, corners v1, v0, v2)...
		public class ListIn { public Mat M; public XbMesh Mesh; public XbCluster C; public List<int[]> Want, In = new List<int[]>(); public List<int> From = new List<int>(); public List<Mat> FromM = new List<Mat>(); public List<bool> Back = new List<bool>(); }

		public static HashSet<ApeMaterial> Both = new HashSet<ApeMaterial>();		// (two-sided materials that hold their backs already: WalkLists)
		public static List<ListIn> Lists( ApeFile f, XbWorld w ) {
			var Out = new List<ListIn>();
			foreach( var g in Materials( f, w ).Where( a => a.Compiled >= 0 ).GroupBy( a => Tuple.Create( a.Vol, a.Compiled ) ) ) {
				XbMesh Mesh = w.Meshes[g.Key.Item1];
				var Of = new Dictionary<string, List<Tuple<ListIn, int[]>>>();
				foreach( XbCluster c in Mesh.Materials[g.Key.Item2].Clusters ) {
					var L = new ListIn { M = g.First(), Mesh = Mesh, C = c, Want = Mesh.Triangles( c ) };
					Out.Add( L );
					foreach( int[] t in L.Want ) {
						string k = _Wound( Mesh.GetVertex( c.VB, t[0] ).Pos, Mesh.GetVertex( c.VB, t[1] ).Pos, Mesh.GetVertex( c.VB, t[2] ).Pos );
						List<Tuple<ListIn, int[]>> h; if( !Of.TryGetValue( k, out h ) ) Of[k] = h = new List<Tuple<ListIn, int[]>>();
						h.Add( Tuple.Create( L, t ) );
					}
				}
				foreach( Mat a in g ) for( int nPass = 0; nPass < (a.M.Layers[0].TwoSided != 0 && !Both.Contains( a.M ) ? 2 : 1); nPass++ ) {
					for( uint n = 0; n + 2 < a.M.NumIndices; n += 3 ) {
						ApeVert[] v = Enumerable.Range( 0, 3 ).Select( k => a.Sg.Verts[(int)a.Sg.Indices[(int)(a.M.FirstIndex + n) + k]] ).ToArray();
						if( nPass == 1 ) v = new[] { v[1], v[0], v[2] };
						List<Tuple<ListIn, int[]>> h;
						if( !Of.TryGetValue( _Wound( v[0].Pos, v[1].Pos, v[2].Pos ), out h ) || h.Count == 0 ) continue;
						// (of several on these corners the one with the source's texture coordinates and exact place)
						int nAt = 0; float nSign = nPass == 1 ? -1 : 1;
						if( h.Count > 1 ) nAt = Enumerable.Range( 0, h.Count ).OrderBy( j => { var q = _Turned( h[j], v ); return Enumerable.Range( 0, 3 ).Sum( k => { var x = Mesh.GetVertex( h[j].Item1.C.VB, q[k] ); return (double)Math.Abs( x.U[0] - v[k].U[0] ) + Math.Abs( x.V[0] - v[k].V[0] ) + Math.Abs( x.Norm.X - v[k].Norm.X * nSign ) + Math.Abs( x.Norm.Y - v[k].Norm.Y * nSign ) + Math.Abs( x.Norm.Z - v[k].Norm.Z * nSign ) + _Off( x.Pos, v[k].Pos ); } ); } ).ThenBy( j => h[j].Item2.Max() ).First();		// (and its normals; twins alike in all of that differ by their charts alone, and pasm numbered the first one's vertices first: Hold volume 4, 25 and 68)
						h[nAt].Item1.In.Add( _Turned( h[nAt], v ) );
						h[nAt].Item1.From.Add( (int)(n / 3) ); h[nAt].Item1.FromM.Add( a ); h[nAt].Item1.Back.Add( nPass == 1 );
						h.RemoveAt( nAt );
					}
				}
				// (a two-sided triangle cut at a cell: its back is cut by itself and can fall into another fan.  The backs still without a compiled triangle take
				// those still without a source one, the nearest first)
				if( g.Any( a => a.M.Layers[0].TwoSided != 0 ) && Of.Values.Any( h => h.Count > 0 ) ) {
					var In = new HashSet<string>(); foreach( ListIn l in Out.Where( l => l.Mesh == Mesh && g.Contains( l.M ) ) ) for( int k = 0; k < l.In.Count; k++ ) if( l.Back[k] ) In.Add( l.FromM[k].Seg + "/" + l.FromM[k].Idx + "/" + l.From[k] );
					foreach( Mat a in g.Where( a => a.M.Layers[0].TwoSided != 0 ) ) for( int n = 0; n < a.M.NumIndices / 3; n++ ) {
						if( In.Contains( a.Seg + "/" + a.Idx + "/" + n ) ) continue; var Free = Of.Values.SelectMany( h => h ).ToList(); if( Free.Count == 0 ) break;
						Vec3[] v = Enumerable.Range( 0, 3 ).Select( k => a.Sg.Verts[(int)a.Sg.Indices[(int)a.M.FirstIndex + n * 3 + k]].Pos ).ToArray(); Func<Vec3, Vec3, double> D = ( p, q ) => Math.Abs( (double)p.X - q.X ) + Math.Abs( (double)p.Y - q.Y ) + Math.Abs( (double)p.Z - q.Z );
						var b = Free.OrderBy( q => q.Item2.Sum( i => v.Min( p => D( p, Mesh.GetVertex( q.Item1.C.VB, i ).Pos ) ) ) ).First(); if( b.Item2.Count( i => v.Any( p => D( p, Mesh.GetVertex( b.Item1.C.VB, i ).Pos ) < 0.01 ) ) < 2 ) continue;
						b.Item1.In.Add( (int[])b.Item2.Clone() ); b.Item1.From.Add( n ); b.Item1.FromM.Add( a ); b.Item1.Back.Add( true ); foreach( var h in Of.Values ) h.Remove( b );
					}
				}
			}
			return Out;
		}
		// (copies of a triangle stacked on it can differ in the last bits of a corner alone, and a chart turns on those: Corrosion volume 2
		// material 9, triangles 135 and 200)
		static double _Off( Vec3 a, Vec3 b ) { return 1000.0 * (Math.Abs( (double)a.X - b.X ) + Math.Abs( (double)a.Y - b.Y ) + Math.Abs( (double)a.Z - b.Z )); }
		static string _P( Vec3 p ) { return Math.Round( p.X * 1000.0 ) + "," + Math.Round( p.Y * 1000.0 ) + "," + Math.Round( p.Z * 1000.0 ); }
		static string _Wound( Vec3 a, Vec3 b, Vec3 c ) {
			string[] s = { _P( a ), _P( b ), _P( c ) }; int k = 0;
			for( int i = 1; i < 3; i++ ) if( string.CompareOrdinal( s[i], s[k] ) < 0 ) k = i;
			return s[k] + "|" + s[(k + 1) % 3] + "|" + s[(k + 2) % 3];
		}
		// Which of q's corners each of p's is, for the turn (or the turn of q reversed) that brings them nearest...
		static int[] _Turn( Vec3[] p, Vec3[] q, bool bReversed ) {
			int[] Best = null; double fBest = double.MaxValue;
			for( int r = 0; r < 3; r++ ) {
				int[] an = Enumerable.Range( 0, 3 ).Select( c => bReversed ? (r + 3 - c) % 3 : (r + c) % 3 ).ToArray();
				double f = Enumerable.Range( 0, 3 ).Sum( c => _Off( p[c], q[an[c]] ) );
				if( f < fBest ) { fBest = f; Best = an; }
			}
			return Best;
		}
		static int[] _Turned( Tuple<ListIn, int[]> h, ApeVert[] v ) {
			int[] t = h.Item2, an = _Turn( v.Select( x => x.Pos ).ToArray(), t.Select( i => h.Item1.Mesh.GetVertex( h.Item1.C.VB, i ).Pos ).ToArray(), false );
			return new[] { t[an[0]], t[an[1]], t[an[2]] };
		}

		// Whether the stripper gives the compiled list for the source's order, and whether the list's new vertices are numbered as the
		// source first uses them (one count of vertices a buffer, list after list): every volume, by list...
		public static string Strips( ApeFile f, XbWorld w, System.IO.TextWriter Tsv, string sWorld ) {
			int nAll = 0, nDraw = 0, nBoth = 0, nShort = 0;
			foreach( ListIn L in Lists( f, w ) ) {
				nAll++;
				bool bWhole = L.In.Count == L.Want.Count;
				// (fewer than 12 triangles, and two-sided materials, are never stripped: the list as it comes)
				bool bSame = bWhole && L.C.StripCount == 0 && L.In.Zip( L.Want, ( a, b ) => a[0] == b[0] && a[1] == b[1] && a[2] == b[2] ).All( x => x );
				bool bDraw = bWhole && (L.Want.Count < 12 || L.M.M.Layers[0].TwoSided != 0 ? bSame : StripOrder.DrawsAs( L.In, L.Want.Take( L.C.ListTriCount ).ToList(), L.Want.Skip( L.C.ListTriCount ).ToList() ));
				if( s_bSay && !bDraw && bWhole && L.C.StripCount == 0 ) Console.WriteLine( "  {0} {1}.{2} {3} two-sided {4}: source order of the compiled list {5}", sWorld, L.M.Vol, L.M.Compiled, L.M.Tex, L.M.M.Layers[0].TwoSided, string.Join( " ", L.Want.Select( t => { int k = L.In.FindIndex( x => x.OrderBy( i => i ).SequenceEqual( t.OrderBy( i => i ) ) ); return k + (k >= 0 && L.In[k][0] == t[0] ? "" : "r"); } ) ) );
				int nLo = 0;
				foreach( XbMaterial m in L.Mesh.Materials ) foreach( XbCluster c in m.Clusters ) {
					if( c == L.C || c.VB != L.C.VB ) continue;
					int nTop = L.Mesh.Triangles( c ).Max( t => t.Max() ), nOwn = L.Want.Max( t => t.Max() );
					if( nTop < nOwn && nTop + 1 > nLo ) nLo = nTop + 1;
				}
				int nLast = -1; bool bFirst = bWhole; var Seen = new HashSet<int>();
				foreach( int[] t in L.In ) foreach( int i in t ) if( i >= nLo && Seen.Add( i ) ) { if( i < nLast ) bFirst = false; nLast = i; }
				if( !bWhole ) nShort++;
				if( bDraw ) nDraw++;
				if( bDraw && bFirst ) nBoth++;
				if( Tsv != null ) Tsv.WriteLine( "{0}\t{1}\t{2}.{3}\t{4}\t{5}\t{6}\t{7}\t{8}\t{9}\t{10}\t{11}\t{12}", sWorld, L.M.Vol, L.M.Compiled, L.Mesh.Materials[L.M.Compiled].Clusters.IndexOf( L.C ), L.M.Tex, L.Want.Count, L.In.Count, bDraw ? 1 : 0, bFirst ? 1 : 0, L.M.M.Layers[0].TwoSided != 0 ? 1 : 0, L.C.StripCount, bWhole && Decompile._SegCollOrderOk( L.Mesh, L.C, L.In ) ? 1 : 0, bWhole && Right( L, L.In ) ? 1 : 0 );
			}
			return string.Format( "{0} lists: {1} drawn as retail's, {2} of them with the vertices in retail's order; {3} with other triangles", nAll, nDraw, nBoth, nShort );
		}

		// The orders the compiled lists show by themselves.  A list of fewer than 12 triangles, and any list of a two-sided material,
		// is not stripped: it is the source's order and corners as they are.  A two-sided one holds the fronts and then the backs that
		// pasm made of them (corners v1, v0, v2), and pasm parts a volume's list in two by which way a face lies to the sun, so each
		// list is its own fronts and then the backs of the other's (and, in the away list, of its own fronts edge-on to the sun, whose
		// backs are away too): the one place to cut them where both agree tells the fronts.  A material the source writes one-sided
		// ("#! nofold") whose lists have no strips and part so was two-sided: it is folded again, or pasm strips it.  Where the two
		// lists' fronts lay among each other shows only by the edge-on ones; the others keep the places they have here...
		class _Cut { public List<int[]> Fronts = new List<int[]>(), Rest = new List<int[]>(); }		// (items: list, index; Fronts in the order of the backs that show it, Rest the away list's fronts in order; an edge-on one is in both)
		// (more than one cut can fit: all of one list fronts and all of the other their backs reads the same either way.  Then the one with the
		// most fronts where the source has them now, IsFront: its charts were laid from those)
		public static bool LooseCut = true;
		static _Cut _CutLists( string[][] Face, string[][] Turn, int nFronts, Func<int, int, bool> IsFront ) {
			_Cut Best = null; int nBest = -1;
			var C = new _Cut();
			if( Face.Length == 1 ) {
				for( int k = 0; k < nFronts; k++ ) { if( Face[0][nFronts + k] != Turn[0][k] ) return null; C.Fronts.Add( new[] { 0, k } ); }
				return C;
			}
			for( int nA = 0; nA < 2; nA++ ) {
				string[] A = Face[nA], At = Turn[nA], B = Face[1 - nA], Bt = Turn[1 - nA];
				for( int s = Math.Max( 0, nFronts - B.Length ); s <= Math.Min( nFronts, A.Length ); s++ ) {
					int t = nFronts - s;
					C = new _Cut();
					var Edge = new List<int>();
					int i = s;
					for( int k = 0; k < t; k++ ) { C.Rest.Add( new[] { 1 - nA, k } ); if( i < A.Length && A[i] == Bt[k] ) i++; else Edge.Add( k ); }
					if( i != A.Length || B.Length - t != s + Edge.Count ) continue;
					int a = 0, e = 0; bool bOk = true;
					for( int k = t; k < B.Length && bOk; k++ ) {
						if( a < s && B[k] == At[a] ) C.Fronts.Add( new[] { nA, a++ } );
						else if( e < Edge.Count && B[k] == Bt[Edge[e]] ) C.Fronts.Add( new[] { 1 - nA, Edge[e++] } );
						else bOk = false;
					}
					if( !bOk ) continue;
					int nNow = Enumerable.Range( 0, s ).Count( k => IsFront( nA, k ) ) + Enumerable.Range( 0, t ).Count( k => IsFront( 1 - nA, k ) );
					if( nNow > nBest ) { nBest = nNow; Best = C; }
				}
			}
			return Best;
		}

		public static string Direct( ApeFile f, XbWorld w ) {
			int nLists = 0, nRight = 0, nPut = 0, nTurned = 0, nLeft = 0, nFolded = 0, nLoose = 0;
			var Touched = new HashSet<ApeSegment>();
			foreach( var g in Lists( f, w ).GroupBy( l => l.M ) ) {
				ListIn[] L = g.ToArray(); ApeMaterial m = g.Key.M; ApeSegment sg = g.Key.Sg;
				int nTris = (int)m.NumIndices / 3;
				bool bTwo = m.Layers[0].TwoSided != 0, bWhole = L.Length <= 2 && L.All( l => l.In.Count == l.Want.Count );
				Func<ListIn, int[], bool, string> At = ( l, t, bBack ) => { string[] q = t.Select( v => _P( l.Mesh.GetVertex( l.C.VB, v ).Pos ) ).ToArray(); return bBack ? q[1] + "|" + q[0] + "|" + q[2] : q[0] + "|" + q[1] + "|" + q[2]; };
				string[][] Face = null, Turn = null; _Cut Cut = null; bool bFold = false;
				if( bWhole && L.All( l => l.C.StripCount == 0 ) && (bTwo || nTris % 2 == 0) && L.Sum( l => l.Want.Count ) == (bTwo ? 2 : 1) * nTris ) {
					Face = L.Select( l => l.Want.Select( t => At( l, t, false ) ).ToArray() ).ToArray(); Turn = L.Select( l => l.Want.Select( t => At( l, t, true ) ).ToArray() ).ToArray();
					var Now = new HashSet<string>();
					for( int n = 0; n < (bTwo ? nTris : nTris / 2); n++ ) Now.Add( _Wound( sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 1]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 2]].Pos ) );
					Func<int, int, bool> IsFront = ( j, k ) => { int[] t = L[j].Want[k]; return Now.Contains( _Wound( L[j].Mesh.GetVertex( L[j].C.VB, t[0] ).Pos, L[j].Mesh.GetVertex( L[j].C.VB, t[1] ).Pos, L[j].Mesh.GetVertex( L[j].C.VB, t[2] ).Pos ) ); };
					Cut = _CutLists( Face, Turn, bTwo ? nTris : nTris / 2, IsFront );
					// (triangles cut at a cell plane: pasm cut the back on its own, so its pieces can begin with another corner than the fronts' turned over; the
					// order is the lists' all the same, and only those pieces' first corners stay wrong until the source has the uncut triangle)
					if( Cut == null && LooseCut ) { Func<string, string> Any = q => { string[] c = q.Split( '|' ); int n = 0; for( int z = 1; z < 3; z++ ) if( string.CompareOrdinal( c[z], c[n] ) < 0 ) n = z; return c[n] + "|" + c[(n + 1) % 3] + "|" + c[(n + 2) % 3]; }; Cut = _CutLists( Face.Select( q => q.Select( Any ).ToArray() ).ToArray(), Turn.Select( q => q.Select( Any ).ToArray() ).ToArray(), bTwo ? nTris : nTris / 2, IsFront ); if( Cut != null ) nLoose += L.Length; }
					bFold = !bTwo && Cut != null;
				}
				if( !bTwo && !bFold && L.All( l => l.Want.Count >= 12 ) ) continue;
				nLists += L.Length;
				if( !bWhole || (bTwo && Cut == null) || L.Sum( l => l.Want.Count ) != (bTwo ? 2 : 1) * nTris ) { nLeft += L.Length; if( s_bSay ) Console.WriteLine( "  direct: left: {0}.{1} {2}, {3}, lists {4}", g.Key.Vol, g.Key.Compiled, g.Key.Tex, bTwo ? "two-sided" : "one-sided", string.Join( " ", L.Select( l => l.In.Count + "/" + l.Want.Count + (l.C.StripCount > 0 ? " stripped" : "") ) ) ); continue; }
				if( !bFold && L.All( l => l.Want.Count >= 12 && !bTwo || l.In.Zip( l.Want, ( a, b ) => a.SequenceEqual( b ) ).All( x => x ) ) ) { nRight += L.Length; continue; }
				// (the source's triangles by their corners in turn, each with where it lies)
				var Src = new Dictionary<string, List<int>>();
				for( int n = 0; n < nTris; n++ ) {
					string k = _Wound( sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 1]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 2]].Pos );
					List<int> h; if( !Src.TryGetValue( k, out h ) ) Src[k] = h = new List<int>(); h.Add( n );
				}
				bool bOk = true;
				Func<int, int, Tuple<int, uint[]>> Take = ( j, k ) => {
					// (a list of 12 or more of a one-sided material stays in the order it has)
					int[] t = Cut == null && L[j].Want.Count >= 12 ? L[j].In[k] : L[j].Want[k];
					Vec3[] p = t.Select( v => L[j].Mesh.GetVertex( L[j].C.VB, v ).Pos ).ToArray();
					List<int> h; bool bTurn = false;
					if( !Src.TryGetValue( _Wound( p[0], p[1], p[2] ), out h ) || h.Count == 0 ) { bTurn = true; if( !bTwo || !Src.TryGetValue( _Wound( p[1], p[0], p[2] ), out h ) || h.Count == 0 ) { bOk = false; return null; } }
					int n = h[0];
					if( h.Count > 1 ) n = h.OrderBy( x => Enumerable.Range( 0, 3 ).Sum( c => { XbMesh.Vertex a = L[j].Mesh.GetVertex( L[j].C.VB, t[c] ); return Enumerable.Range( 0, 3 ).Select( e => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + x * 3 + e]] ).Where( e => _P( e.Pos ) == _P( p[c] ) ).Select( e => (double)Math.Abs( a.U[0] - e.U[0] ) + Math.Abs( a.V[0] - e.V[0] ) + _Off( a.Pos, e.Pos ) ).DefaultIfEmpty( 1e9 ).Min(); } ) ).First();
					h.Remove( n );
					uint[] i = new uint[3];
					// (the source's corners as one turn of the triangle, the other way round for a back: a sliver has two corners within a rounding
					// of each other, and matched one by one both took the same vertex: Corrosion volume 2 material 9, triangle 200)
					int[] anTo = _Turn( p, Enumerable.Range( 0, 3 ).Select( x => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + x]].Pos ).ToArray(), bTurn );
					for( int c = 0; c < 3; c++ ) {
						int e = anTo[c];
						i[c] = sg.Indices[(int)m.FirstIndex + n * 3 + e];
						if( bTurn ) {
							// (pasm's back was the art's front: its normals the other way)
							BinWriter W = new BinWriter(); sg.Verts[(int)i[c]].Write( W ); ApeVert v = ApeVert.Read( new ApeReader( W.ToArray() ) );
							v.Norm = new Vec3( -v.Norm.X, -v.Norm.Y, -v.Norm.Z ); sg.Verts.Add( v ); i[c] = (uint)(sg.Verts.Count - 1);
						}
					}
					if( bTurn ) nTurned++;
					return Tuple.Create( n, i );
				};
				// (two sequences to merge: the lists, or the two the cut gives; what is in both holds them together)
				var S = new List<int[]>[2];
				if( Cut != null ) { S[0] = Cut.Fronts; S[1] = Cut.Rest; }
				else { S[0] = Enumerable.Range( 0, L[0].Want.Count ).Select( k => new[] { 0, k } ).ToList(); S[1] = L.Length < 2 ? new List<int[]>() : Enumerable.Range( 0, L[1].Want.Count ).Select( k => new[] { 1, k } ).ToList(); }
				var Item = new Dictionary<long, Tuple<int, uint[]>>();
				Func<int[], long> Id = x => ((long)x[0] << 32) | (uint)x[1];
				foreach( var q in S ) foreach( int[] x in q ) if( bOk && !Item.ContainsKey( Id( x ) ) ) Item[Id( x )] = Take( x[0], x[1] );
				if( !bOk || Item.Count != (bFold ? nTris / 2 : nTris) ) { nLeft += L.Length; continue; }
				var In0 = new HashSet<long>( S[0].Select( Id ) ); var In1 = new HashSet<long>( S[1].Select( Id ) );
				var All = new List<uint>(); int n0 = 0, n1 = 0;
				while( n0 < S[0].Count || n1 < S[1].Count ) {
					bool b0 = n0 < S[0].Count, b1 = n1 < S[1].Count;
					long k0 = b0 ? Id( S[0][n0] ) : -1, k1 = b1 ? Id( S[1][n1] ) : -1;
					if( b0 && b1 && k0 == k1 ) { All.AddRange( Item[k0].Item2 ); n0++; n1++; continue; }
					if( b0 && b1 && In1.Contains( k0 ) ) b0 = false;		// (one of both waits for the other sequence to come to it)
					else if( b0 && b1 && In0.Contains( k1 ) ) b1 = false;
					if( b0 && (!b1 || Item[k0].Item1 < Item[k1].Item1) ) { All.AddRange( Item[k0].Item2 ); n0++; } else { All.AddRange( Item[k1].Item2 ); n1++; }
				}
				for( int k = 0; k < All.Count; k++ ) sg.Indices[(int)m.FirstIndex + k] = All[k];
				if( bFold ) { m.NumIndices = (uint)All.Count; for( int k = 0; k < m.LayersUsed; k++ ) m.Layers[k].TwoSided = 1; Touched.Add( sg ); nFolded++; }
				nPut += L.Length;
			}
			// (the folded materials' second halves out of the index list)
			foreach( ApeSegment sg in Touched ) {
				var Idx = new List<uint>();
				foreach( ApeMaterial m in sg.Materials ) { uint nFirst = (uint)Idx.Count; Idx.AddRange( sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ) ); m.FirstIndex = nFirst; }
				sg.Indices = Idx;
			}
			return string.Format( "lists pasm does not strip: {0}, {1} in retail's order already, {2} put in it ({3} triangles were their backs; {4} materials two-sided again; {6} lists with cut pieces from another corner), {5} left", nLists, nRight, nPut, nTurned, nFolded, nLeft, nLoose );
		}

		// A compiled list's order in the source, as a data file keeps it: "#! listorder <volume>.<compiled material>.<cluster> <refs>", the
		// compiled list's triangles (its list and then its strips, as XbMesh.Triangles has them) in the source's order: n, a-b a run of them up or down,
		// n.r from its corner r.  Several lines of one list follow on each other.  No value of the master is in it...
		static int _VolOf( ApeSegment sg ) { int n; return sg.Name.StartsWith( "vol" ) && int.TryParse( sg.Name.Substring( 3 ).Split( '_' )[0], out n ) ? n : -1; }
		public static string KeyOf( ListIn L ) { return _ListKey( L ); }
		public static Action<string, List<int[]>> Found;		// (each list Search solves: its key and order)
		static string _ListKey( ListIn L ) { return _VolOf( L.M.Sg ) + "." + L.M.Compiled + "." + L.Mesh.Materials[L.M.Compiled].Clusters.IndexOf( L.C ); }
		public static List<string> OrderLine( ListIn L, List<int[]> P ) {
			var By = new Dictionary<string, Queue<int>>();
			for( int k = 0; k < L.Want.Count; k++ ) { string q = Decompile._RotKey( L.Want[k][0], L.Want[k][1], L.Want[k][2] ); Queue<int> h; if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
			var Refs = P.Select( t => { int k = By[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue(); return new[] { k, Array.IndexOf( L.Want[k], t[0] ) }; } ).ToList();
			var Out = new List<string>(); var sb = new System.Text.StringBuilder();
			for( int i = 0; i < Refs.Count; ) {
				int j = i, nStep = 0; string s;
				if( Refs[i][1] == 0 && i + 1 < Refs.Count ) {
					nStep = Refs[i + 1][0] - Refs[i][0];
					if( nStep == 1 || nStep == -1 ) while( j + 1 < Refs.Count && Refs[j + 1][1] == 0 && Refs[j + 1][0] == Refs[j][0] + nStep ) j++;
				}
				if( j > i ) s = Refs[i][0] + "-" + Refs[j][0]; else s = Refs[i][0] + (Refs[i][1] > 0 ? "." + Refs[i][1] : "");
				if( sb.Length + s.Length > 4000 ) { Out.Add( "#! listorder " + _ListKey( L ) + sb ); sb.Clear(); }
				sb.Append( ' ' ).Append( s );
				i = j + 1;
			}
			Out.Add( "#! listorder " + _ListKey( L ) + sb );
			return Out;
		}
		// The list's faces in the order P (its own vertices, any first corner) put in the places its triangles have in the source.  False:
		// not the list's faces, or they lie in two of the source's materials...
		static bool _PutList( ListIn L, List<int[]> P ) {
			if( P.Count != L.In.Count || L.In.Count != L.Want.Count || L.FromM.Any( a => a != L.FromM[0] ) ) return false;
			ApeMaterial m = L.FromM[0].M; ApeSegment sg = L.FromM[0].Sg;
			var By = new Dictionary<string, Queue<int>>();
			for( int k = 0; k < L.In.Count; k++ ) { string q = Decompile._RotKey( L.In[k][0], L.In[k][1], L.In[k][2] ); Queue<int> h; if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
			int[] Slots = L.From.OrderBy( x => x ).ToArray(); var Put = new List<Tuple<int, uint[]>>(); var In = new List<int[]>();
			for( int k = 0; k < P.Count; k++ ) {
				Queue<int> h;
				if( !By.TryGetValue( Decompile._RotKey( P[k][0], P[k][1], P[k][2] ), out h ) || h.Count == 0 ) return false;
				int nIn = h.Dequeue(), nSrc = L.From[nIn]; uint[] i = new uint[3];
				for( int c = 0; c < 3; c++ ) i[c] = sg.Indices[(int)m.FirstIndex + nSrc * 3 + Array.IndexOf( L.In[nIn], P[k][c] )];		// (vertex numbers: exact)
				Put.Add( Tuple.Create( Slots[k], i ) ); In.Add( (int[])P[k].Clone() );
			}
			foreach( var x in Put ) for( int c = 0; c < 3; c++ ) sg.Indices[(int)m.FirstIndex + x.Item1 * 3 + c] = x.Item2[c];
			L.In = In; L.From = Slots.ToList();
			return true;
		}
		// Which list each of a source material's triangles is in (its front, where it is two-sided), in the source's order; the source materials
		// a compiled one is drawn from one after the other.  Triangles of no list: -1...
		public static List<int> MixOf( List<ListIn> Ls ) {
			var Out = new List<int>();
			foreach( Mat a in Ls.SelectMany( l => l.FromM ).Distinct().OrderBy( a => a.Seg ).ThenBy( a => a.Idx ).ToList() ) {
				int[] an = Enumerable.Repeat( -1, (int)a.M.NumIndices / 3 ).ToArray();
				for( int c = 0; c < Ls.Count; c++ ) for( int k = 0; k < Ls[c].In.Count; k++ ) if( Ls[c].FromM[k] == a && !Ls[c].Back[k] ) an[Ls[c].From[k]] = c;
				Out.AddRange( an );
			}
			return Out;
		}
		static bool _MixLists( List<ListIn> Ls, List<string> Refs ) {
			var Want = new List<int>();
			foreach( string s in Refs ) { int n = s.IndexOf( 'x' ); int c = int.Parse( n < 0 ? s : s.Substring( 0, n ) ), nOf = n < 0 ? 1 : int.Parse( s.Substring( n + 1 ) ); for( int i = 0; i < nOf; i++ ) Want.Add( c ); }
			List<int> Now = MixOf( Ls );
			if( Want.Count != Now.Count || !Want.OrderBy( c => c ).SequenceEqual( Now.OrderBy( c => c ) ) ) return false;
			int nAt = 0;
			foreach( Mat a in Ls.SelectMany( l => l.FromM ).Distinct().OrderBy( a => a.Seg ).ThenBy( a => a.Idx ).ToList() ) {
				int nTris = (int)a.M.NumIndices / 3; var Of = new Dictionary<int, Queue<int>>();
				for( int n = 0; n < nTris; n++ ) { Queue<int> q; if( !Of.TryGetValue( Now[nAt + n], out q ) ) Of[Now[nAt + n]] = q = new Queue<int>(); q.Enqueue( n ); }
				uint[] Was = a.Sg.Indices.GetRange( (int)a.M.FirstIndex, nTris * 3 ).ToArray(); int[] anTo = new int[nTris];
				for( int n = 0; n < nTris; n++ ) { Queue<int> q; if( !Of.TryGetValue( Want[nAt + n], out q ) || q.Count == 0 ) return false; anTo[n] = q.Dequeue(); }
				for( int n = 0; n < nTris; n++ ) for( int c = 0; c < 3; c++ ) a.Sg.Indices[(int)a.M.FirstIndex + n * 3 + c] = Was[anTo[n] * 3 + c];
				nAt += nTris;
			}
			return true;
		}
		// A two-sided material turned over: pasm's back of the new front is the old front (corners v1, v0, v2, the normals the other way)...
		public static bool Flip( ApeFile f, XbWorld w, string sKey ) {
			var Ms = Lists( f, w ).Where( l => _ListKey( l ).StartsWith( sKey + "." ) ).SelectMany( l => l.FromM ).Distinct().Where( a => a.M.Layers[0].TwoSided != 0 ).ToList();
			foreach( Mat a in Ms ) for( int n = 0; n + 2 < a.M.NumIndices; n += 3 ) {
				int nAt = (int)a.M.FirstIndex + n; uint[] v = { a.Sg.Indices[nAt + 1], a.Sg.Indices[nAt], a.Sg.Indices[nAt + 2] };
				for( int c = 0; c < 3; c++ ) { BinWriter W = new BinWriter(); a.Sg.Verts[(int)v[c]].Write( W ); ApeVert x = ApeVert.Read( new ApeReader( W.ToArray() ) ); x.Norm = new Vec3( -x.Norm.X, -x.Norm.Y, -x.Norm.Z ); a.Sg.Verts.Add( x ); a.Sg.Indices[nAt + c] = (uint)(a.Sg.Verts.Count - 1); }
			}
			return Ms.Count > 0;
		}
		static void _TurnOver( Mat a, int nTri ) {
			int nAt = (int)a.M.FirstIndex + nTri * 3; uint[] v = { a.Sg.Indices[nAt + 1], a.Sg.Indices[nAt], a.Sg.Indices[nAt + 2] };
			for( int c = 0; c < 3; c++ ) { BinWriter W = new BinWriter(); a.Sg.Verts[(int)v[c]].Write( W ); ApeVert x = ApeVert.Read( new ApeReader( W.ToArray() ) ); x.Norm = new Vec3( -x.Norm.X, -x.Norm.Y, -x.Norm.Z ); a.Sg.Verts.Add( x ); a.Sg.Indices[nAt + c] = (uint)(a.Sg.Verts.Count - 1); }
		}
		// Which face of a two-sided triangle the art has: pasm makes a kind's backs after all its fronts, so each list of a two-sided material holds its fronts
		// first and then the backs of the others: the first parts together hold every triangle once.  Where several cuts do, the one whose parts stand in the same
		// order in both lists.  (Read from the lists as compiled: a list with strips has them in another order and is left as it is)...
		public static string Fronts( ApeFile f, XbWorld w ) {
			int nAll = 0, nTurned = 0, nMats = 0; var No = new List<string>(); var Many = new List<string>();
			// (a two-sided material the decompile took for one of one side, because a cut triangle's back lies in another fan: nearly every triangle has its back)
			foreach( var g in Lists( f, w ).Where( q => q.M.M.Layers[0].TwoSided == 0 ).GroupBy( q => q.M.Vol + "." + q.M.Compiled ).ToList() ) {
				var Ls = g.ToList(); int n2 = Ls.Sum( l => l.Want.Count ); if( n2 % 2 != 0 || n2 < 20 || Ls.Count > 2 || Ls.Any( l => l.C.Strips.Count > 0 || l.In.Count != l.Want.Count ) || Ls.SelectMany( l => l.FromM ).Distinct().Count() != 1 ) continue;
				Func<ListIn, int[], bool, string> Key = ( l, t, b ) => { Vec3[] q = t.Select( i => l.Mesh.GetVertex( l.C.VB, i ).Pos ).ToArray(); return b ? _Wound( q[1], q[0], q[2] ) : _Wound( q[0], q[1], q[2] ); }; var Has = new HashSet<string>( Ls.SelectMany( l => l.Want.Select( t => Key( l, t, false ) ) ) );
				if( Ls.Sum( l => l.Want.Count( t => Has.Contains( Key( l, t, true ) ) ) ) < 0.9 * n2 ) continue; int nT = n2 / 2, nBest = -1, nLeast = int.MaxValue;
				for( int s0 = 0; s0 <= Math.Min( nT, Ls[0].Want.Count ); s0++ ) { int s1 = nT - s0; if( s1 > (Ls.Count > 1 ? Ls[1].Want.Count : 0) ) continue; var F = new HashSet<string>( Ls[0].Want.Take( s0 ).Select( t => Key( Ls[0], t, false ) ) ); if( Ls.Count > 1 ) F.UnionWith( Ls[1].Want.Take( s1 ).Select( t => Key( Ls[1], t, false ) ) ); int nTwice = Ls[0].Want.Take( s0 ).Count( t => F.Contains( Key( Ls[0], t, true ) ) ) + (Ls.Count > 1 ? Ls[1].Want.Take( s1 ).Count( t => F.Contains( Key( Ls[1], t, true ) ) ) : 0); if( nTwice < nLeast || (nTwice == nLeast && Math.Abs( s0 - nT / 2 ) < Math.Abs( nBest - nT / 2 )) ) { nLeast = nTwice; nBest = s0; } }
				if( nLeast > 0 ) { No.Add( g.Key + " two-sided unseen, no cut" ); continue; }
				Mat a = Ls[0].FromM[0]; var Keep = new HashSet<int>(); for( int l = 0; l < Ls.Count; l++ ) { var At = new Dictionary<string, Queue<int>>(); for( int k = 0; k < Ls[l].In.Count; k++ ) { string q = Decompile._RotKey( Ls[l].In[k][0], Ls[l].In[k][1], Ls[l].In[k][2] ); Queue<int> z; if( !At.TryGetValue( q, out z ) ) At[q] = z = new Queue<int>(); z.Enqueue( Ls[l].From[k] ); } foreach( int[] t in Ls[l].Want.Take( l == 0 ? nBest : nT - nBest ) ) Keep.Add( At[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue() ); }
				uint[] Was = a.Sg.Indices.GetRange( (int)a.M.FirstIndex, (int)a.M.NumIndices ).ToArray(); int nAt = 0; for( int n = 0; n < Was.Length / 3; n++ ) if( Keep.Contains( n ) ) { for( int c = 0; c < 3; c++ ) a.Sg.Indices[(int)a.M.FirstIndex + nAt * 3 + c] = Was[n * 3 + c]; nAt++; } a.M.NumIndices = (uint)(nAt * 3); for( int l = 0; l < a.M.Layers.Count; l++ ) if( l < Math.Max( 1, (int)a.M.LayersUsed ) ) a.M.Layers[l].TwoSided = 1;
				string sK = FullKey( a.M ); Many.Add( string.Format( "{0} {1}: two-sided, unseen before ({2}+{3} fronts){4}", g.Key, a.M.Layers[0].Texnames[0], nBest, nT - nBest, f.Segments.Any( q => q.Materials.Any( m => m != a.M && FullKey( m ) == sK ) ) ? "" : ", of a kind of its own" ) );
			}
			foreach( var g in Lists( f, w ).Where( q => q.M.M.Layers[0].TwoSided != 0 ).GroupBy( q => q.M.Vol + "." + q.M.Compiled ) ) {
				var Ls = g.ToList(); int nTris = Ls.Sum( l => l.In.Count ) / 2; nAll += nTris; nMats++; string sN = g.Key + " " + Ls[0].M.M.Layers[0].Texnames[0] + " (" + nTris + ")"; if( Ls.Count > 2 || Ls.Any( l => l.C.Strips.Count > 0 || l.In.Count != l.Want.Count ) ) { No.Add( sN + " strips" ); continue; }
				// (each list's triangles as compiled: which one, by its material and number, and which side the source has as its back)
				var Seq = new List<List<Tuple<string, bool>>>(); var MatOf = new Dictionary<string, Tuple<Mat, int>>();
				foreach( ListIn l in Ls ) { var At = new Dictionary<string, Queue<int>>(); for( int k = 0; k < l.In.Count; k++ ) { string q = Decompile._RotKey( l.In[k][0], l.In[k][1], l.In[k][2] ); Queue<int> z; if( !At.TryGetValue( q, out z ) ) At[q] = z = new Queue<int>(); z.Enqueue( k ); } Seq.Add( l.Want.Select( t => { int k = At[Decompile._RotKey( t[0], t[1], t[2] )].Dequeue(); string n = l.FromM[k].Seg + "/" + l.FromM[k].Idx + "/" + l.From[k]; MatOf[n] = Tuple.Create( l.FromM[k], l.From[k] ); return Tuple.Create( n, l.Back[k] ); } ).ToList() ); }
				if( Seq.Count == 1 ) Seq.Add( new List<Tuple<string, bool>>() ); int nBest = -1, nLeast = int.MaxValue, nFew = 0;
				for( int s0 = 0; s0 <= Math.Min( nTris, Seq[0].Count ); s0++ ) {
					int s1 = nTris - s0; if( s1 > Seq[1].Count ) continue; var In = new HashSet<string>(); if( !Seq[0].Take( s0 ).Concat( Seq[1].Take( s1 ) ).All( t => In.Add( t.Item1 ) ) ) continue;
					// (the pairs that stand the other way round among the backs)
					var F = new Dictionary<string, int>(); int n = 0; foreach( var t in Seq[0].Take( s0 ) ) F[t.Item1] = n++; n += 1000000; foreach( var t in Seq[1].Take( s1 ) ) F[t.Item1] = n++; int nInv = 0;
					for( int l = 0; l < 2; l++ ) { var B = Seq[l].Skip( l == 0 ? s0 : s1 ).Select( t => F[t.Item1] ).ToList(); for( int a = 0; a < B.Count; a++ ) for( int b = a + 1; b < B.Count; b++ ) if( B[b] < B[a] && (B[a] < 1000000) == (B[b] < 1000000) ) nInv++; }
					int nTurn = Seq[0].Take( s0 ).Concat( Seq[1].Take( s1 ) ).Count( t => t.Item2 );		// (of two as good the one that turns fewer)
					if( nInv < nLeast || (nInv == nLeast && nTurn < nFew) ) { nLeast = nInv; nBest = s0; nFew = nTurn; }
				}
				if( nBest < 0 ) { No.Add( sN + " no cut" ); continue; } if( nLeast > 0 ) Many.Add( sN + " " + nBest + "+" + (nTris - nBest) + ": " + nLeast + " pairs in another order" );
				foreach( var t in Seq[0].Take( nBest ).Concat( Seq[1].Take( nTris - nBest ) ) ) if( t.Item2 ) { _TurnOver( MatOf[t.Item1].Item1, MatOf[t.Item1].Item2 ); nTurned++; }
			}
			return string.Format( "{0} two-sided triangles in {1} materials, {2} turned over; not told: {3}; parts in another order: {4}", nAll, nMats, nTurned, No.Count == 0 ? "none" : string.Join( ", ", No ), Many.Count == 0 ? "none" : string.Join( ", ", Many ) );
		}
		public static string PutLists( ApeFile f, XbWorld w, List<string> Lines ) {
			var Want = new Dictionary<string, List<string>>(); var Mix = new Dictionary<string, List<string>>(); var Flips = new List<string>();
			foreach( string s in Lines ) {
				if( s.StartsWith( "flip " ) ) { Flips.Add( s.Substring( 5 ).Trim() ); continue; }
				if( s.StartsWith( "mix " ) ) { string[] b = s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ); List<string> g; if( !Mix.TryGetValue( b[1], out g ) ) Mix[b[1]] = g = new List<string>(); g.AddRange( b.Skip( 2 ) ); continue; }
				string[] a = s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ); List<string> h;
				if( a.Length < 2 ) continue;
				if( !Want.TryGetValue( a[0], out h ) ) Want[a[0]] = h = new List<string>();
				h.AddRange( a.Skip( 1 ) );
			}
			int nAsked = Want.Count, nPut = 0, nDraw = 0; var Bad = new List<string>();
			foreach( string s in Flips ) Flip( f, w, s );
			List<ListIn> All = Lists( f, w );
			foreach( ListIn L in All ) {
				string sKey = _ListKey( L ); List<string> h;
				if( !Want.TryGetValue( sKey, out h ) ) continue;
				Want.Remove( sKey );
				var P = new List<int[]>(); var Used = new HashSet<int>(); bool bOk = true;
				Action<int, int> Add = ( n, r ) => { if( n < 0 || n >= L.Want.Count || r < 0 || r > 2 || !Used.Add( n ) ) { bOk = false; return; } int[] t = L.Want[n]; P.Add( new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] } ); };
				foreach( string s in h ) {
					int nDash = s.IndexOf( '-' ), nDot = s.IndexOf( '.' );
					if( nDash > 0 ) { int a = int.Parse( s.Substring( 0, nDash ) ), b = int.Parse( s.Substring( nDash + 1 ) ); for( int n = a; bOk; n += a < b ? 1 : -1 ) { Add( n, 0 ); if( n == b ) break; } }
					else if( nDot > 0 ) Add( int.Parse( s.Substring( 0, nDot ) ), int.Parse( s.Substring( nDot + 1 ) ) );
					else Add( int.Parse( s ), 0 );
				}
				if( !bOk || !_PutList( L, P ) ) { Bad.Add( sKey ); continue; }
				nPut++;
				if( L.Want.Count >= 12 && StripOrder.DrawsAs( P, L.Want.Take( L.C.ListTriCount ).ToList(), L.Want.Skip( L.C.ListTriCount ).ToList() ) ) nDraw++;
			}
			Bad.AddRange( Want.Keys );
			// (the lists of a material laid among each other as the line says, each in its own order)
			int nMix = Mix.Count;
			foreach( var g in All.GroupBy( l => { string k = _ListKey( l ); return k.Substring( 0, k.LastIndexOf( '.' ) ); } ).ToList() ) { List<string> t; if( Mix.TryGetValue( g.Key, out t ) ) { Mix.Remove( g.Key ); if( !_MixLists( g.ToList(), t ) ) Bad.Add( "mix " + g.Key ); } }
			Bad.AddRange( Mix.Keys.Select( k => "mix " + k ) );
			return string.Format( "saved list orders: {0}, {1} put back ({2} the stripper draws as compiled), {4} materials' lists laid among each other{3}", nAsked, nPut, nDraw, Bad.Count > 0 ? ", NOT right for the source: " + string.Join( " ", Bad ) : "", nMix );
		}

		// The stripped lists the source's order does not give: an order that gives the compiled strips' indices, the vertices' numbers and
		// the collision data's order, by the object meshes' search (StripOrder / StripInvert), put in the places the list's triangles have
		// now.  nMax: no list over so many triangles...
		// The order P moved towards Q's (the source's, which the charts were found with): each face put behind the one before it in Q, and turned
		// to Q's first corner, wherever the strips stay retail's...
		static List<int[]> _Toward( List<int[]> P, List<int[]> Q, Func<List<int[]>, bool> Ok ) {
			if( !Ok( P ) ) return P;
			Func<int[], string> Key = t => Decompile._RotKey( t[0], t[1], t[2] );
			var Rank = new Dictionary<int[], int>(); var By = new Dictionary<string, Queue<int>>();
			for( int k = 0; k < Q.Count; k++ ) { Queue<int> h; string q = Key( Q[k] ); if( !By.TryGetValue( q, out h ) ) By[q] = h = new Queue<int>(); h.Enqueue( k ); }
			var Cur = P.Select( t => (int[])t.Clone() ).ToList();
			foreach( int[] t in Cur ) { Queue<int> h; if( !By.TryGetValue( Key( t ), out h ) || h.Count == 0 ) return P; Rank[t] = h.Dequeue(); }
			int[][] Of = new int[Q.Count][]; foreach( var kv in Rank ) Of[kv.Value] = kv.Key;
			for( int q = 0; q < Q.Count; q++ ) {		// (the turns first: they cost no place)
				int[] t = Of[q], Was = (int[])t.Clone();
				if( t[0] == Q[q][0] ) continue;
				Array.Copy( Q[q], t, 3 ); if( !Ok( Cur ) ) Array.Copy( Was, t, 3 );
			}
			for( int nPass = 0; nPass < 4; nPass++ ) {
				bool bAny = false;
				for( int q = 0; q < Q.Count; q++ ) {
					int[] t = Of[q]; int nAt = Cur.IndexOf( t ), nTo = nAt;
					while( nTo > 0 && Rank[Cur[nTo - 1]] > q ) nTo--;		// (ahead of the later ones right before it; then as far as the strips let it)
					for( ; nTo < nAt; nTo += Math.Max( 1, (nAt - nTo) / 2 ) ) {
						Cur.RemoveAt( nAt ); Cur.Insert( nTo, t );
						if( Ok( Cur ) ) { bAny = true; break; }
						Cur.RemoveAt( nTo ); Cur.Insert( nAt, t );
					}
				}
				if( !bAny ) break;
			}
			return Cur;
		}

		// Whether an order gives all the compiled list shows: the strips index for index and the list, the vertices' numbers as first
		// used, and the collision data's packets and first corners...
		public static int LoOf( ListIn L ) { return _LoOf( L ); }
		// The faces of P by their collision packets, each packet's in its order...
		public static List<List<int>> PacketsOf( ListIn L, List<int[]> P ) {
			Dictionary<string, List<XbCollTri>> ByFace = Decompile._CollByFace( L.Mesh, L.C.VB ); var Out = new Dictionary<long, List<int[]>>(); var Used = new Dictionary<string, int>();
			for( int i = 0; i < P.Count; i++ ) {
				List<XbCollTri> h; string sFace = Decompile._RotKey( P[i][0], P[i][1], P[i][2] ); if( !ByFace.TryGetValue( sFace, out h ) ) continue;
				// (a face that stands there twice, a doubled object's: its triangles take the collision ones in their order)
				if( h.Count > 1 && h.Any( z => z.Tree != h[0].Tree || z.Node != h[0].Node || z.Packet != h[0].Packet ) ) continue;		// (in two packets: which of ours is in which is not told)
				int nAt; Used.TryGetValue( sFace, out nAt ); Used[sFace] = nAt + 1; if( nAt >= h.Count ) continue; if( h.Count > 1 ) h = h.OrderBy( z => z.Order ).ToList();
				long k = ((long)h[nAt].Tree << 40) | ((long)h[nAt].Node << 16) | (uint)h[nAt].Packet; List<int[]> q; if( !Out.TryGetValue( k, out q ) ) Out[k] = q = new List<int[]>(); q.Add( new[] { h[nAt].Order, i } );
			}
			return Out.Values.Select( q => q.OrderBy( x => x[0] ).Select( x => x[1] ).ToList() ).ToList();
		}
		public static List<int[]> CornersOf( ListIn L, List<int[]> P ) { return _Corners( L, P ); }
		static int _LoOf( ListIn L ) {		// (the first vertex the list brought into its buffer)
			int nLo = 0, nOwn = L.Want.Max( t => t.Max() );
			bool bMine = true;		// (a list of its own material before it brought in all its vertices, where it has none past that one's: none is its own; W3)
			foreach( XbMaterial m in L.Mesh.Materials ) foreach( XbCluster c in m.Clusters ) {
				if( c == L.C ) bMine = false;
				if( c == L.C || c.VB != L.C.VB ) continue;
				if( !bMine && L.Mesh.Materials[L.M.Compiled] == m ) continue;		// (its own material's list after it: brings in nothing before it; W3)
				int nTop = L.Mesh.Triangles( c ).Max( t => t.Max() );
				if( (nTop < nOwn || (bMine && L.Mesh.Materials[L.M.Compiled] == m)) && nTop + 1 > nLo ) nLo = nTop + 1;
			}
			return nLo;
		}
		static bool _FirstUses( List<int[]> P, int nLo ) {
			int nLast = -1; var Seen = new HashSet<int>();
			foreach( int[] t in P ) foreach( int i in t ) if( i >= nLo && Seen.Add( i ) ) { if( i < nLast ) return false; nLast = i; }
			return true;
		}
		public static bool Right( ListIn L, List<int[]> P ) {
			if( P.Count != L.Want.Count || !_FirstUses( P, _LoOf( L ) ) ) return false;
			if( L.Want.Count >= 12 && L.M.M.Layers[0].TwoSided == 0 ) return Decompile._ListRight( L.Mesh, L.C, P, L.Want );
			return P.Zip( L.Want, ( a, b ) => a.SequenceEqual( b ) ).All( x => x ) && Decompile._SegCollOrderOk( L.Mesh, L.C, P );
		}

		// The order with each face from the corner its collision triangle starts at, which is the source's own...
		static List<int[]> _Corners( ListIn L, List<int[]> P ) {
			Dictionary<string, List<XbCollTri>> ByFace = Decompile._CollByFace( L.Mesh, L.C.VB ); var Next = new Dictionary<string, int>();
			return P.Select( t => {
				string k = Decompile._RotKey( t[0], t[1], t[2] ); List<XbCollTri> h; int n;
				if( !ByFace.TryGetValue( k, out h ) ) return (int[])t.Clone();
				Next.TryGetValue( k, out n ); Next[k] = n + 1;
				int r = Array.IndexOf( t, h[Math.Min( n, h.Count - 1 )].Idx[0] );
				return new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] };
			} ).ToList();
		}

		// "#! listcorners": every list of 12 triangles or more that the collision data's first corners alone put right (an order found by the charts
		// or the strips alone left them: they show in the vertices' numbers and the collision data)...
		public static string Corners( ApeFile f, XbWorld w ) {
			int nLists = 0, nRight = 0, nPut = 0;
			foreach( ListIn L in Lists( f, w ) ) {
				if( L.M.M.Layers[0].TwoSided != 0 || L.Want.Count < 12 || L.In.Count != L.Want.Count ) continue;
				nLists++;
				if( Right( L, L.In ) ) { nRight++; continue; }
				List<int[]> P = _Corners( L, L.In );
				if( Right( L, P ) && _PutList( L, P ) ) nPut++;
			}
			return string.Format( "lists for the stripper: {0}, {1} right already, {2} right with the collision data's first corners, {3} left", nLists, nRight, nPut, nLists - nRight - nPut );
		}
		// The undrawn materials of a volume made anew (with "#! listcorners"): those of one kind put together, then parted where their triangles stand at
		// several places among the drawn materials (the art had two undrawn materials that compile alike: Dry Town volumes 8 and 42).  Each
		// triangle's place by its leaf (as _Bounded) and by the vertices only its kind has: from after one drawn material to before another; the
		// fewest places that serve them all...
		public static string Regroup( ApeFile f, XbWorld w ) {
			int nWas = 0, nNow = 0, nParted = 0; var Vols = new List<string>();
			foreach( var g in Materials( f, w ).GroupBy( a => a.Vol ).Select( x => x.ToList() ).ToList() ) {
				XbMesh Mesh = w.Meshes[g[0].Vol]; ApeSegment sg = g[0].Sg;
				if( !g.Any( a => a.Compiled < 0 ) || g.Any( a => a.Sg != sg ) || Mesh.CollTris.Count == 0 ) continue;
				var DrawnOf = new Dictionary<XbCollTri, int>(); _UndrawnTris( new List<Mat>(), Mesh, DrawnOf );
				var By = new Dictionary<string, Queue<XbCollTri>>();
				foreach( XbCollTri t in Mesh.CollTris ) {
					if( DrawnOf.ContainsKey( t ) ) continue;
					string k = _Wound( Mesh.GetVertex( t.VB, t.Idx[0] ).Pos, Mesh.GetVertex( t.VB, t.Idx[2] ).Pos, Mesh.GetVertex( t.VB, t.Idx[1] ).Pos );
					Queue<XbCollTri> h; if( !By.TryGetValue( k, out h ) ) By[k] = h = new Queue<XbCollTri>(); h.Enqueue( t );
				}
				// (each undrawn collision triangle's place by its leaf: before drawn material p, nLo to nHi)
				int nDrawn = Mesh.Materials.Count; var Lo = new Dictionary<XbCollTri, int>(); var Hi = new Dictionary<XbCollTri, int>();
				foreach( var Leaf in Mesh.CollTris.GroupBy( t => ((long)t.Tree << 32) | (uint)t.Node ) ) {
					var P = Leaf.GroupBy( t => t.Packet ).OrderBy( p => p.Key ).Select( p => p.OrderBy( t => t.Order ).ToArray() ).ToArray(); int[] Heads = P.Select( p => { int d; return DrawnOf.TryGetValue( p[0], out d ) ? d : -1; } ).ToArray();
					for( int i = 0; i < P.Length; i++ ) for( int j = 0; j < P[i].Length; j++ ) {
						XbCollTri t = P[i][j]; if( DrawnOf.ContainsKey( t ) ) continue;
						int nLo = 0, nHi = nDrawn, d;
						for( int k = 0; k < P[i].Length; k++ ) if( DrawnOf.TryGetValue( P[i][k], out d ) ) { if( k < j ) nLo = Math.Max( nLo, d + 1 ); else nHi = Math.Min( nHi, d ); }
						for( int k = 0; k < Heads.Length; k++ ) if( Heads[k] >= 0 ) { if( k < i || (k == i && j > 0) ) nLo = Math.Max( nLo, Heads[k] + 1 ); else if( j == 0 && k > i ) nHi = Math.Min( nHi, Heads[k] ); }
						Lo[t] = nLo; Hi[t] = nHi;
					}
				}
				// (the drawn materials' lowest own vertices in each buffer; the vertices no drawn list has)
				var User = new Dictionary<long, int>();
				for( int m = 0; m < nDrawn; m++ ) foreach( XbCluster c in Mesh.Materials[m].Clusters ) foreach( int i in Mesh.Triangles( c ).SelectMany( t => t ) ) { long k = ((long)c.VB << 32) | (uint)i; if( !User.ContainsKey( k ) ) User[k] = m; }
				var UnUsed = new HashSet<long>( Lo.Keys.SelectMany( t => t.Idx.Select( i => ((long)t.VB << 32) | (uint)i ) ) );
				var Low = new Dictionary<int, int[]>();
				foreach( var kv in User ) { if( UnUsed.Contains( kv.Key ) ) continue; int vb = (int)(kv.Key >> 32), i = (int)(kv.Key & 0xffffffff); int[] a; if( !Low.TryGetValue( vb, out a ) ) Low[vb] = a = Enumerable.Repeat( int.MaxValue, nDrawn ).ToArray(); a[kv.Value] = Math.Min( a[kv.Value], i ); }
				var New = new Dictionary<ApeMaterial, List<uint[]>[]>(); var Gone = new HashSet<ApeMaterial>(); bool bChange = false;
				foreach( var G in g.Where( a => a.Compiled < 0 ).GroupBy( a => _Full( a.M ) ) ) {
					Mat[] A = G.ToArray(); nWas += A.Length;
					var Tris = new List<uint[]>(); foreach( Mat a in A ) for( int n = (int)a.M.FirstIndex; n + 2 < a.M.FirstIndex + a.M.NumIndices; n += 3 ) Tris.Add( new[] { sg.Indices[n], sg.Indices[n + 1], sg.Indices[n + 2] } );
					var Place = new List<int[]>();		// (lo, hi)
					var Coll = Tris.Select( t => { Queue<XbCollTri> h; return By.TryGetValue( _Wound( sg.Verts[(int)t[0]].Pos, sg.Verts[(int)t[1]].Pos, sg.Verts[(int)t[2]].Pos ), out h ) && h.Count > 0 ? h.Dequeue() : null; } ).ToList();
					foreach( XbCollTri t in Coll ) {
						if( t == null ) { Place.Add( null ); continue; }
						int nLo = Lo[t], nHi = Hi[t]; int[] a;
						if( Low.TryGetValue( t.VB, out a ) ) {
							int nVLo = nLo, nVHi = nHi;
							foreach( int i in t.Idx ) if( !User.ContainsKey( ((long)t.VB << 32) | (uint)i ) ) for( int m = 0; m < nDrawn; m++ ) if( a[m] != int.MaxValue ) { if( a[m] < i ) nVLo = Math.Max( nVLo, m + 1 ); else nVHi = Math.Min( nVHi, m ); }
							if( nVLo <= nHi ) nLo = nVLo;
							if( nVHi >= nLo ) nHi = nVHi;		// (else another part brought the vertex in)
						}
						if( nLo > nHi ) nHi = nLo;
						Place.Add( new[] { nLo, nHi } );
					}
					var Points = new List<int>(); int[] Part = new int[Tris.Count];
					foreach( int n in Enumerable.Range( 0, Tris.Count ).Where( x => Place[x] != null ).OrderBy( x => Place[x][1] ) ) {
						int k = Points.FindIndex( p => p >= Place[n][0] && p <= Place[n][1] );
						if( k < 0 ) { k = Points.Count; Points.Add( Place[n][1] ); }
						Part[n] = k;
					}
					int nParts = Math.Max( 1, Points.Count ); nNow += nParts; if( nParts > 1 ) { nParted++; Vols.Add( sg.Name + ":" + nParts ); }
					if( nParts != A.Length || A.Length > 1 ) bChange = true;
					New[A[0].M] = Enumerable.Range( 0, nParts ).Select( k => Enumerable.Range( 0, Tris.Count ).Where( n => Part[n] == k ).Select( n => Tris[n] ).ToList() ).ToArray();
					foreach( Mat a in A.Skip( 1 ) ) Gone.Add( a.M );
				}
				if( !bChange ) continue;
				var Idx = new List<uint>(); var Mats = new List<ApeMaterial>();
				foreach( ApeMaterial m in sg.Materials ) {
					List<uint[]>[] Parts;
					if( Gone.Contains( m ) ) continue;
					if( !New.TryGetValue( m, out Parts ) ) { uint nFirst = (uint)Idx.Count; Idx.AddRange( sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ) ); m.FirstIndex = nFirst; Mats.Add( m ); continue; }
					for( int k = 0; k < Parts.Length; k++ ) {
						ApeMaterial n = m;
						if( k > 0 ) { BinWriter W = new BinWriter(); m.Write( W ); n = ApeMaterial.Read( new ApeReader( W.ToArray() ) ); }
						n.FirstIndex = (uint)Idx.Count; n.NumIndices = (uint)Parts[k].Count * 3; foreach( uint[] t in Parts[k] ) Idx.AddRange( t );
						Mats.Add( n );
					}
				}
				sg.Materials.Clear(); sg.Materials.AddRange( Mats ); sg.Indices.Clear(); sg.Indices.AddRange( Idx );
			}
			return string.Format( "undrawn materials by kind and place: {0} -> {1}, {2} stand at several places{3}", nWas, nNow, nParted, Vols.Count > 0 ? " (" + string.Join( " ", Vols ) + ")" : "" );
		}

		// The undrawn materials' triangles in the source's order (with "#! listcorners"): no list shows it, but the vertices they bring in are numbered as first
		// used, each collision packet has its triangles in their order, and each collision triangle starts at the source's first corner (the
		// other two the other way round).  An undrawn material's own vertices are those no drawn list before it has; which come before it,
		// the lists' lowest own vertices in the buffer tell (as Decompile's CollOnlyFirst)...
		class _Un { public int N; public XbCollTri T; public uint[] I; public int[] V; public long Packet; }
		// The undrawn materials' triangles with what their volumes ask of their order, for a search that has more to ask: V, each one's collision corners in the
		// source's turn; Known, the vertices that were in before; Own, those it brings in, in their order...
		public class UnList { public Mat A; public List<int> N = new List<int>(); public List<int[]> V = new List<int[]>(); public List<long> Packet = new List<long>(); public List<int> Order = new List<int>(); public HashSet<int> Known; public int[] Own; }
		public static List<UnList> UndrawnLists( ApeFile f, XbWorld w ) {
			var Out = new List<UnList>();
			foreach( var g in Materials( f, w ).GroupBy( a => a.Vol ) ) {
				XbMesh Mesh = w.Meshes[g.Key];
				if( !g.Any( a => a.Compiled < 0 ) || Mesh.CollTris.Count == 0 ) continue;
				// (the collision triangles no drawn face takes, by their corners' places in the source's winding)
				var Drawn = new Dictionary<string, int>(); var InList = new Dictionary<long, List<XbCluster>>();
				foreach( XbMaterial m in Mesh.Materials ) foreach( XbCluster c in m.Clusters ) {
					foreach( int[] t in Mesh.Triangles( c ) ) { string k = c.VB + "/" + Decompile._RotKey( t[0], t[1], t[2] ); int n; Drawn.TryGetValue( k, out n ); Drawn[k] = n + 1; }
					foreach( int i in Mesh.Triangles( c ).SelectMany( t => t ).Distinct() ) { List<XbCluster> h; long k = ((long)c.VB << 32) | (uint)i; if( !InList.TryGetValue( k, out h ) ) InList[k] = h = new List<XbCluster>(); h.Add( c ); }
				}
				var By = new Dictionary<string, Queue<XbCollTri>>();
				foreach( XbCollTri t in Mesh.CollTris ) {
					string k = t.VB + "/" + Decompile._RotKey( t.Idx[0], t.Idx[2], t.Idx[1] ); int n;
					if( Drawn.TryGetValue( k, out n ) && n > 0 ) { Drawn[k] = n - 1; continue; }
					k = _Wound( Mesh.GetVertex( t.VB, t.Idx[0] ).Pos, Mesh.GetVertex( t.VB, t.Idx[2] ).Pos, Mesh.GetVertex( t.VB, t.Idx[1] ).Pos );
					Queue<XbCollTri> h; if( !By.TryGetValue( k, out h ) ) By[k] = h = new Queue<XbCollTri>(); h.Enqueue( t );
				}
				var Groups = new List<Tuple<Mat, List<_Un>>>(); var UnVerts = new HashSet<long>();
				foreach( Mat a in g.Where( x => x.Compiled < 0 ) ) {
					var U = new List<_Un>(); bool bAll = true;
					for( int n = 0; n < a.M.NumIndices / 3; n++ ) {
						uint[] i = Enumerable.Range( 0, 3 ).Select( c => a.Sg.Indices[(int)a.M.FirstIndex + n * 3 + c] ).ToArray(); Vec3[] p = i.Select( x => a.Sg.Verts[(int)x].Pos ).ToArray();
						Queue<XbCollTri> h;
						if( !By.TryGetValue( _Wound( p[0], p[1], p[2] ), out h ) || h.Count == 0 ) { bAll = false; continue; }
						XbCollTri t = h.Dequeue(); int[] v = { t.Idx[0], t.Idx[2], t.Idx[1] };
						int[] an = _Turn( v.Select( x => Mesh.GetVertex( t.VB, x ).Pos ).ToArray(), p, false );
						U.Add( new _Un { N = n, T = t, I = an.Select( x => i[x] ).ToArray(), V = v, Packet = ((long)t.Tree << 40) | ((long)t.Node << 16) | (uint)t.Packet } );
						foreach( int x in v ) UnVerts.Add( ((long)t.VB << 32) | (uint)x );
					}
					if( U.Count == 0 ) continue;
					
					if( !bAll || U.Any( x => x.T.VB != U[0].T.VB ) ) {  if( s_bSay ) Console.WriteLine( "  undrawn {0} material {1}: {2} of {3} triangles found, {4} buffers", a.Sg.Name, a.Idx, U.Count, a.M.NumIndices / 3, U.Select( x => x.T.VB ).Distinct().Count() ); continue; }
					Groups.Add( Tuple.Create( a, U ) );
				}
				var ListLow = new Dictionary<XbCluster, int>();
				foreach( XbCluster c in Mesh.Materials.SelectMany( m => m.Clusters ) ) {
					var All = Mesh.Triangles( c ).SelectMany( t => t ).Distinct().ToList(); var Own = All.Where( i => !UnVerts.Contains( ((long)c.VB << 32) | (uint)i ) && InList[((long)c.VB << 32) | (uint)i][0] == c ).ToList();
					ListLow[c] = Own.Count > 0 ? Own.Min() : All.Min();
				}
				// (the undrawn materials by their lowest own vertices too: one before another has brought in what they share)
				var Low = new Dictionary<Mat, int>();
				foreach( var G in Groups ) Low[G.Item1] = G.Item2.SelectMany( x => x.V ).Where( i => !InList.ContainsKey( ((long)G.Item2[0].T.VB << 32) | (uint)i ) ).DefaultIfEmpty( int.MaxValue ).Min();
				foreach( var G in Groups ) {
					Mat a = G.Item1; List<_Un> U = G.Item2; int nVB = U[0].T.VB, nOwnLow = Low[a];
					var Known = new HashSet<int>( U.SelectMany( x => x.V ).Distinct().Where( i => { List<XbCluster> h; return nOwnLow == int.MaxValue || (InList.TryGetValue( ((long)nVB << 32) | (uint)i, out h ) && h.Any( c => ListLow[c] < nOwnLow )); } ) );
					foreach( var H in Groups ) if( H.Item1 != a && H.Item2[0].T.VB == nVB && Low[H.Item1] < nOwnLow ) Known.UnionWith( H.Item2.SelectMany( x => x.V ) );
					int[] Own = U.SelectMany( x => x.V ).Distinct().Where( i => !Known.Contains( i ) ).OrderBy( i => i ).ToArray();
					var Before = U.ToDictionary( x => x, x => U.Where( y => y.Packet == x.Packet && y.T.Order < x.T.Order ).ToList() );
					Out.Add( new UnList { A = a, N = U.Select( x => x.N ).ToList(), V = U.Select( x => x.V ).ToList(), Packet = U.Select( x => x.Packet ).ToList(), Order = U.Select( x => x.T.Order ).ToList(), Known = Known, Own = Own } );
				}
			}
			return Out;
		}
		public static string Undrawn( ApeFile f, XbWorld w ) {
			int nGroups = 0, nRight = 0, nPut = 0, nLeft = 0, nUnfound = 0;
			foreach( var g in Materials( f, w ).GroupBy( a => a.Vol ) ) {
				XbMesh Mesh = w.Meshes[g.Key];
				if( !g.Any( a => a.Compiled < 0 ) || Mesh.CollTris.Count == 0 ) continue;
				// (the collision triangles no drawn face takes, by their corners' places in the source's winding)
				var Drawn = new Dictionary<string, int>(); var InList = new Dictionary<long, List<XbCluster>>();
				foreach( XbMaterial m in Mesh.Materials ) foreach( XbCluster c in m.Clusters ) {
					foreach( int[] t in Mesh.Triangles( c ) ) { string k = c.VB + "/" + Decompile._RotKey( t[0], t[1], t[2] ); int n; Drawn.TryGetValue( k, out n ); Drawn[k] = n + 1; }
					foreach( int i in Mesh.Triangles( c ).SelectMany( t => t ).Distinct() ) { List<XbCluster> h; long k = ((long)c.VB << 32) | (uint)i; if( !InList.TryGetValue( k, out h ) ) InList[k] = h = new List<XbCluster>(); h.Add( c ); }
				}
				var By = new Dictionary<string, Queue<XbCollTri>>();
				foreach( XbCollTri t in Mesh.CollTris ) {
					string k = t.VB + "/" + Decompile._RotKey( t.Idx[0], t.Idx[2], t.Idx[1] ); int n;
					if( Drawn.TryGetValue( k, out n ) && n > 0 ) { Drawn[k] = n - 1; continue; }
					k = _Wound( Mesh.GetVertex( t.VB, t.Idx[0] ).Pos, Mesh.GetVertex( t.VB, t.Idx[2] ).Pos, Mesh.GetVertex( t.VB, t.Idx[1] ).Pos );
					Queue<XbCollTri> h; if( !By.TryGetValue( k, out h ) ) By[k] = h = new Queue<XbCollTri>(); h.Enqueue( t );
				}
				var Groups = new List<Tuple<Mat, List<_Un>>>(); var UnVerts = new HashSet<long>();
				foreach( Mat a in g.Where( x => x.Compiled < 0 ) ) {
					var U = new List<_Un>(); bool bAll = true;
					for( int n = 0; n < a.M.NumIndices / 3; n++ ) {
						uint[] i = Enumerable.Range( 0, 3 ).Select( c => a.Sg.Indices[(int)a.M.FirstIndex + n * 3 + c] ).ToArray(); Vec3[] p = i.Select( x => a.Sg.Verts[(int)x].Pos ).ToArray();
						Queue<XbCollTri> h;
						if( !By.TryGetValue( _Wound( p[0], p[1], p[2] ), out h ) || h.Count == 0 ) { bAll = false; continue; }
						XbCollTri t = h.Dequeue(); int[] v = { t.Idx[0], t.Idx[2], t.Idx[1] };
						int[] an = _Turn( v.Select( x => Mesh.GetVertex( t.VB, x ).Pos ).ToArray(), p, false );
						U.Add( new _Un { N = n, T = t, I = an.Select( x => i[x] ).ToArray(), V = v, Packet = ((long)t.Tree << 40) | ((long)t.Node << 16) | (uint)t.Packet } );
						foreach( int x in v ) UnVerts.Add( ((long)t.VB << 32) | (uint)x );
					}
					if( U.Count == 0 ) continue;
					nGroups++;
					if( !bAll || U.Any( x => x.T.VB != U[0].T.VB ) ) { nUnfound++; if( s_bSay ) Console.WriteLine( "  undrawn {0} material {1}: {2} of {3} triangles found, {4} buffers", a.Sg.Name, a.Idx, U.Count, a.M.NumIndices / 3, U.Select( x => x.T.VB ).Distinct().Count() ); continue; }
					Groups.Add( Tuple.Create( a, U ) );
				}
				var ListLow = new Dictionary<XbCluster, int>();
				foreach( XbCluster c in Mesh.Materials.SelectMany( m => m.Clusters ) ) {
					var All = Mesh.Triangles( c ).SelectMany( t => t ).Distinct().ToList(); var Own = All.Where( i => !UnVerts.Contains( ((long)c.VB << 32) | (uint)i ) && InList[((long)c.VB << 32) | (uint)i][0] == c ).ToList();
					ListLow[c] = Own.Count > 0 ? Own.Min() : All.Min();
				}
				// (the undrawn materials by their lowest own vertices too: one before another has brought in what they share)
				var Low = new Dictionary<Mat, int>();
				foreach( var G in Groups ) Low[G.Item1] = G.Item2.SelectMany( x => x.V ).Where( i => !InList.ContainsKey( ((long)G.Item2[0].T.VB << 32) | (uint)i ) ).DefaultIfEmpty( int.MaxValue ).Min();
				foreach( var G in Groups ) {
					Mat a = G.Item1; List<_Un> U = G.Item2; int nVB = U[0].T.VB, nOwnLow = Low[a];
					var Known = new HashSet<int>( U.SelectMany( x => x.V ).Distinct().Where( i => { List<XbCluster> h; return nOwnLow == int.MaxValue || (InList.TryGetValue( ((long)nVB << 32) | (uint)i, out h ) && h.Any( c => ListLow[c] < nOwnLow )); } ) );
					foreach( var H in Groups ) if( H.Item1 != a && H.Item2[0].T.VB == nVB && Low[H.Item1] < nOwnLow ) Known.UnionWith( H.Item2.SelectMany( x => x.V ) );
					int[] Own = U.SelectMany( x => x.V ).Distinct().Where( i => !Known.Contains( i ) ).OrderBy( i => i ).ToArray();
					var Before = U.ToDictionary( x => x, x => U.Where( y => y.Packet == x.Packet && y.T.Order < x.T.Order ).ToList() );
					// (first the order there is, then a search: each time a triangle whose packet is ready for it and that brings in none or the next ones)
					var In = new HashSet<int>(); var Done = new HashSet<_Un>(); int nNext = 0;
					Func<_Un, int> Brings = x => { int n = nNext; for( int c = 0; c < 3; c++ ) { int i = x.V[c]; if( Known.Contains( i ) || In.Contains( i ) || Array.IndexOf( x.V, i ) < c ) continue; if( n >= Own.Length || Own[n] != i ) return -1; n++; } return n - nNext; };
					Func<_Un, bool> Can = x => Before[x].All( y => Done.Contains( y ) ) && Brings( x ) >= 0;
					Func<_Un, List<int>> Do = x => { var New = x.V.Where( i => !Known.Contains( i ) && In.Add( i ) ).ToList(); nNext += New.Count; Done.Add( x ); return New; };
					bool bRight = true;
					foreach( _Un x in U ) { if( !Can( x ) || Enumerable.Range( 0, 3 ).Any( c => x.I[c] != a.Sg.Indices[(int)a.M.FirstIndex + x.N * 3 + c] ) ) { bRight = false; break; } Do( x ); }
					if( bRight ) { nRight++; continue; }
					In.Clear(); Done.Clear(); nNext = 0;
					var Order = new List<_Un>(); int nSteps = 0, nMost = 0;
					Func<bool> Go = null;
					Go = () => {
						// (those that bring nothing in at once, as they come: they hold nothing back)
						var Free = new List<_Un>();
						for( bool bAny = true; bAny; ) { bAny = false; foreach( _Un x in U ) if( !Done.Contains( x ) && Can( x ) && Brings( x ) == 0 ) { Do( x ); Order.Add( x ); Free.Add( x ); bAny = true; break; } }
						nMost = Math.Max( nMost, Order.Count );
						if( Order.Count == U.Count ) return true;
						foreach( _Un x in U.Where( y => !Done.Contains( y ) && Can( y ) ).OrderByDescending( Brings ).ToList() ) {
							if( ++nSteps > 20000 ) break;
							List<int> New = Do( x ); Order.Add( x );
							if( Go() ) return true;
							Order.RemoveAt( Order.Count - 1 ); Done.Remove( x ); foreach( int i in New ) In.Remove( i ); nNext -= New.Count;
						}
						foreach( _Un x in Free ) { Done.Remove( x ); Order.RemoveAt( Order.Count - 1 ); }
						return false;
					};
					if( U.Count > 3000 || !Go() ) { nLeft++; if( s_bSay ) Console.WriteLine( "  undrawn {0} material {1}: {2} triangles, {3} of their own vertices: no order found (at most {4})", a.Sg.Name, a.Idx, U.Count, Own.Length, nMost ); continue; }
					for( int n = 0; n < Order.Count; n++ ) for( int c = 0; c < 3; c++ ) a.Sg.Indices[(int)a.M.FirstIndex + n * 3 + c] = Order[n].I[c];
					nPut++;
				}
			}
			return string.Format( "undrawn materials: {0}, {1} in retail's order already, {2} put in it, {3} with no order found, {4} with triangles not found", nGroups, nRight, nPut, nLeft, nUnfound );
		}
		// (a list with no strips whose faces are mostly there from behind too: a two-sided material's, cut at the cells, which pasm never stripped)
		public static bool AskBoth;		// (-both: those searched too)
		static bool _BothSides( ListIn L, HashSet<string> All ) {
			Func<int, string> P = i => _P( L.Mesh.GetVertex( L.C.VB, i ).Pos );
			Func<string, string, string, string> K = ( a, b, c ) => { string[] s = { a, b, c }; int k = 0; for( int i = 1; i < 3; i++ ) if( string.CompareOrdinal( s[i], s[k] ) < 0 ) k = i; return s[k] + "|" + s[(k + 1) % 3] + "|" + s[(k + 2) % 3]; };
			return L.C.Strips.Count == 0 && L.Want.Count( t => All.Contains( K( P( t[1] ), P( t[0] ), P( t[2] ) ) ) ) * 2 > L.Want.Count;
		}
		static HashSet<string> _FacesOf( ListIn L ) {
			return new HashSet<string>( L.Mesh.Materials[L.M.Compiled].Clusters.SelectMany( c => L.Mesh.Triangles( c ).Select( t => _Wound( L.Mesh.GetVertex( c.VB, t[0] ).Pos, L.Mesh.GetVertex( c.VB, t[1] ).Pos, L.Mesh.GetVertex( c.VB, t[2] ).Pos ) ) ) );
		}

		// (Lines: each list put right, as "#! listorder" lines; Only: these lists alone)
		public static string Search( ApeFile f, XbWorld w, int nMax, HashSet<int> NotVols, Func<int, int> Score = null, int nTries = 12, Action<List<string>> Lines = null, HashSet<string> Only = null ) {
			int nWrong = 0, nPut = 0, nTwo = 0, nBig = 0, nLeft = 0, nGain = 0;
			foreach( ListIn L in Lists( f, w ) ) {
				int nVolume = _VolOf( L.M.Sg );		// (the volume's number, as lmpack has it: a world mesh's own is another where a volume has none)
				if( nVolume < 0 || L.M.M.Layers[0].TwoSided != 0 || (NotVols != null && NotVols.Contains( nVolume )) || (Only != null && !Only.Contains( _ListKey( L ) )) ) continue;
				if( L.Want.Count < 12 || L.In.Count != L.Want.Count ) continue;
				XbMesh Mesh = L.Mesh; XbCluster C = L.C;
				if( Right( L, L.In ) ) continue;		// (never stripped in retail: a two-sided material whose cut pieces Direct could not fold)
				List<int[]> ListFaces = L.Want.Take( C.ListTriCount ).ToList(), StripFaces = L.Want.Skip( C.ListTriCount ).ToList();
				if( _BothSides( L, _FacesOf( L ) ) ) { nTwo++; if( !AskBoth ) continue; }
				nWrong++;
				if( L.FromM.Any( a => a != L.FromM[0] ) ) { nLeft++; if( s_bSay ) Console.WriteLine( "  {0} {1}: {2} triangles: of two of the source's materials", _ListKey( L ), L.M.Tex, L.Want.Count ); continue; }
				if( L.Want.Count > nMax ) { nBig++; continue; }
				ushort[] anIB = Mesh.IBs[C.IB];
				Func<Func<int[], int[]>> MakeChain = () => {
					Dictionary<string, List<XbCollTri>> ByFace = Decompile._CollByFace( Mesh, C.VB ); var Next = new Dictionary<string, int>();
					return t => {
						string k = Decompile._RotKey( t[0], t[1], t[2] ); List<XbCollTri> h; int n;
						if( !ByFace.TryGetValue( k, out h ) ) return null;
						Next.TryGetValue( k, out n );
						if( n >= h.Count ) return null;
						Next[k] = n + 1;
						return new[] { (h[n].Tree << 24) | (h[n].Node << 8) | h[n].Packet, h[n].Order, h[n].Idx[0] };
					};
				};
				Action Set = () => {
					StripOrder.TargetStrips = C.Strips.Select( st => Enumerable.Range( st.Start, st.TriCount + 2 ).Select( n => (int)anIB[n] ).ToArray() ).ToList();
					int nTop = L.Want.Max( t => t.Max() ), nLo = -1;
					foreach( XbMaterial m2 in Mesh.Materials ) foreach( XbCluster c2 in m2.Clusters ) {
						if( c2 == C || c2.VB != C.VB ) continue;
						int nTop2 = Mesh.Triangles( c2 ).Max( t => t.Max() );
						if( nTop2 < nTop && nTop2 + 1 > nLo && !Decompile._ComesAfter( Mesh, C, c2, nTop2 ) && (!Decompile.InvertLoCover || Decompile._NumberedBelow( Mesh, C, nTop2 )) ) nLo = nTop2 + 1;
					}
					StripOrder.LoOverride = Decompile.InvertLo ? nLo : -1;
					StripOrder.UseInvert = Decompile.Invert;
					StripOrder.FirstUseWanted = true; StripOrder.SiblingInfo = null; StripInvert.Sibs = null;
					StripInvert.QuickSum = null; StripInvert.QuickExtraAt = -1; StripInvert.Specs = null;
					StripInvert.PosOf = v => v >= 0 && v < Mesh.VBs[C.VB].VtxCount ? (Vec3?)Decompile._VPos( Mesh, C.VB, v ) : null;
					StripInvert.FirstUseStart = () => Decompile._FirstUseBest( Mesh, C );
				};
				int nBudget = Math.Max( 100, Math.Min( 1500, 40000 / L.Want.Count ) ), nSeed = L.Want.Count * 7919 + C.ListStart;
				bool bDrew = StripOrder.DrawsAs( L.In, ListFaces, StripFaces );
				if( s_bSay ) Console.WriteLine( "  {0} {1}: {2} triangles, {3} in the list, {4} strips: {5}", _ListKey( L ), L.M.Tex, L.Want.Count, C.ListTriCount, C.Strips.Count, !bDrew ? "drawn otherwise" : "drawn as retail's; " + (_FirstUses( L.In, _LoOf( L ) ) ? "first uses right" : "first uses wrong") + (Decompile._SegCollOrderOk( Mesh, C, L.In ) ? "" : ", collision order wrong") );
				// (several source orders strip alike, and the lightmap's charts follow the source's order: the answer is kept where no chart of the
				// volume moves from its place in retail, else the next one is asked for.  The source's own order mended comes first, then the
				// object meshes' searches, then the climb from the first uses)
				bool bDone = false; int nBase = Score == null ? 0 : Score( nVolume ), nAsk = Score == null ? 4 : nTries + 3;
				var Was = L.In.Select( t => (int[])t.Clone() ).ToList(); var Met = new HashSet<string>();
				for( int nTry = 0; nTry < nAsk && !bDone; nTry++ ) {
					Set();
					string sBy; List<int[]> P;
					if( nTry == 0 ) { sBy = "corners"; P = _Corners( L, Was ); }
					else if( nTry == 1 ) { sBy = "mended"; P = StripOrder.Solve( ListFaces, StripFaces, nBudget, nSeed, _Corners( L, Was ), Mesh.CollTris.Count > 0 ? MakeChain : null, null ); }
					else if( nTry == nAsk - 1 ) { sBy = "climbed"; P = FirstUseClimb.Solve( Mesh, C, 4000, 1, long.MaxValue ) ?? FirstUseClimb.Solve( Mesh, C, 150000, 1, long.MaxValue ); }
					else { sBy = "searched"; P = StripOrder.Solve( ListFaces, StripFaces, nBudget, nSeed + (nTry - 2) * 104729, null, Mesh.CollTris.Count > 0 ? MakeChain : null, null ); }
					bool bRight = P != null && Right( L, P ); if( s_bSay ) Console.Out.Flush();
					if( s_bSay ) Console.WriteLine( "      {0} {1}: {2}", nTry, sBy, P == null ? "left" : bRight ? "right" : StripOrder.DrawsAs( P, ListFaces, StripFaces ) ? "drawn as retail's, not right" : "not drawn as retail's" );
					if( !bRight ) { if( sBy == "searched" ) nTry = nAsk - 2; continue; }
					P = _Toward( P, Was, x => Right( L, x ) );
					if( !Met.Add( string.Join( " ", P.Select( t => t[0] + "," + t[1] + "," + t[2] ) ) ) ) continue;
					if( !_PutList( L, P ) ) break;
					int nNow = Score == null ? 0 : Score( nVolume );
					if( s_bSay && Score != null ) Console.WriteLine( "        {0} triangles at retail's texels, {1} before", nNow, nBase );
					if( nNow >= nBase ) { bDone = true; nGain += nNow - nBase; if( Found != null ) Found( _ListKey( L ), P ); if( Lines != null ) Lines( OrderLine( L, P ) ); break; }
					_PutList( L, Was );
				}
				StripOrder.TargetStrips = null; StripOrder.LoOverride = -1;
				if( !bDone ) { nLeft++; if( s_bSay ) Console.WriteLine( "      LEFT{0}", Met.Count > 0 ? " (" + Met.Count + " right orders move charts)" : "" ); continue; }
				nPut++;
			}
			return string.Format( "stripped lists: {0} not right; {1} solved, {2} left, {3} too big; {4} more triangles at retail's texels; {5} faces mostly from both sides", nWrong, nPut, nLeft, nBig, nGain, nTwo );
		}
	}
}
