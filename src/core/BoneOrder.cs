//////////////////////////////////////////////////////////////////////////////////////
// BoneOrder.cs - the order the exporter wrote a mesh's bones in, worked back from the compiled mesh.
//
// Author: unpasm
//////////////////////////////////////////////////////////////////////////////////////
// pasm (KongToMLMesh.cpp, the bone array) gives each bone its place in the skeleton index array in the .ape's bone
// order (a running sum of the child counts), and only then moves the bones no segment uses ("void" bones) to the end
// of the array: going up the array, each void bone changes places with the last bone that is not void.  So the
// compiled bones are in another order than the .ape's wherever a void bone came before a used one (the scene root
// always does), and their nChildArrayStartIndex still shows the order they were written in.  Written in the compiled
// order, pasm lays the skeleton index array out in that order instead, and the bones' start indices and the array
// come out different from the master's.
//
// Solve() finds the written order: the places below the used count that held a void bone, each paired with the
// place past it that held a used bone (first with last), such that the start indices run up in the written order.
// Apply() puts an ApeFile's bones in that order and renumbers what names a bone by its index (parents, child lists,
// the vertices' weights).  Layout only: no bone, matrix, vertex or triangle changes.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 unpasm      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;

namespace Unpasm {

	static class BoneOrder {

		const int _MAX_STEPS = 200000;

		// anWritten[p] = the compiled index of the bone the .ape had at place p; null when the compiled order is already
		// the written one, or when no order explains the start indices (the bones are then left as they are)...
		public static int[] Solve( XbMesh Mesh ) {
			int nCount = Mesh.Bones.Count;
			if( nCount < 2 || Mesh.GameCube ) {
				return null;
			}
			// The used bones come first in a compiled mesh...
			int nUsed = 0;
			while( nUsed < nCount && (Mesh.Bones[nUsed].Flags & 0x01) == 0 ) {
				nUsed++;
			}
			for( int i = nUsed; i < nCount; i++ ) {
				if( (Mesh.Bones[i].Flags & 0x01) == 0 ) {
					return null;
				}
			}
			int[] anWritten = new int[nCount];
			bool[] abTaken = new bool[nCount];
			int nSteps = 0;
			if( !_Place( Mesh, 0, 0, nCount, nUsed, anWritten, abTaken, new List<int>(), ref nSteps ) ) {
				return null;
			}
			for( int i = 0; i < nCount; i++ ) {
				if( anWritten[i] != i ) {
					return anWritten;
				}
			}
			return null;
		}

		// Place p of the written order, the start index it must have being nStart.  Pairs: the low places taken by a void
		// bone so far, in order; the void bone at high place Pairs[k]'s partner came from ever lower high places...
		static bool _Place( XbMesh Mesh, int p, int nStart, int nCount, int nUsed, int[] anWritten, bool[] abTaken, List<int> Pairs, ref int nSteps ) {
			if( ++nSteps > _MAX_STEPS ) {
				return false;
			}
			if( p == nCount ) {
				return true;
			}
			if( p >= nUsed ) {
				// Past the used count: the used bone that changed places with this one, or the void bone still here...
				int c = abTaken[p] ? _PartnerOf( p, anWritten, nUsed ) : p;
				if( c < 0 || Mesh.Bones[c].ChildStart != nStart ) {
					return false;
				}
				anWritten[p] = c;
				return _Place( Mesh, p + 1, nStart + Mesh.Bones[c].ChildCount, nCount, nUsed, anWritten, abTaken, Pairs, ref nSteps );
			}
			// Below it: the used bone still here...
			if( Mesh.Bones[p].ChildStart == nStart ) {
				anWritten[p] = p;
				if( _Place( Mesh, p + 1, nStart + Mesh.Bones[p].ChildCount, nCount, nUsed, anWritten, abTaken, Pairs, ref nSteps ) ) {
					return true;
				}
			}
			// ...or a void bone, now at a high place under the last one taken (pasm's search for a partner comes down from the end)...
			int nLimit = Pairs.Count > 0 ? Pairs[Pairs.Count - 1] : nCount;
			for( int j = nLimit - 1; j >= nUsed; j-- ) {
				if( Mesh.Bones[j].ChildStart != nStart ) {
					continue;
				}
				anWritten[p] = j;
				abTaken[j] = true;
				Pairs.Add( j );
				if( _Place( Mesh, p + 1, nStart + Mesh.Bones[j].ChildCount, nCount, nUsed, anWritten, abTaken, Pairs, ref nSteps ) ) {
					return true;
				}
				Pairs.RemoveAt( Pairs.Count - 1 );
				abTaken[j] = false;
			}
			return false;
		}

		// The low place whose void bone is now at high place j (so the used bone compiled at that low place was written at j)...
		static int _PartnerOf( int j, int[] anWritten, int nUsed ) {
			for( int p = 0; p < nUsed; p++ ) {
				if( anWritten[p] == j ) {
					return p;
				}
			}
			return -1;
		}

		public static void Apply( ApeFile f, int[] anWritten ) {
			int nCount = anWritten.Length;
			int[] anPlaceOf = new int[nCount];
			for( int p = 0; p < nCount; p++ ) {
				anPlaceOf[anWritten[p]] = p;
			}
			List<ApeBone> Old = new List<ApeBone>( f.Bones );
			for( int p = 0; p < nCount; p++ ) {
				ApeBone b = Old[anWritten[p]];
				b.Index = (uint)p;
				if( b.Parent >= 0 && b.Parent < nCount ) {
					b.Parent = anPlaceOf[b.Parent];
				}
				for( int i = 0; i < b.Children.Count; i++ ) {
					if( b.Children[i] < nCount ) {
						b.Children[i] = anPlaceOf[b.Children[i]];
					}
				}
				f.Bones[p] = b;
			}
			foreach( ApeSegment Seg in f.Segments ) {
				foreach( ApeVert v in Seg.Verts ) {
					for( int w = 0; w < (int)v.NumWeights && w < 4; w++ ) {
						int n = (int)v.BoneIndex[w];
						if( n >= 0 && n < nCount ) {
							v.BoneIndex[w] = anPlaceOf[n];
						}
					}
				}
			}
		}
	}
}
