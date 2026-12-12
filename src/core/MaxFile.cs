//////////////////////////////////////////////////////////////////////////////////////
// MaxFile.cs - 3ds Max scene files (.max) read far enough to find meshes.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// A .max is an OLE compound file (Microsoft's Compound File Binary format: a 512-byte
// header, a FAT of sector chains, a directory of 128-byte entries, small streams in a
// mini stream).  Its streams ("Scene", "ClassDirectory3", "DllDirectory", ...) are trees
// of chunks: a u16 ID and a u32 size that counts the 6-byte header; the size's top bit
// marks a chunk of chunks; a size of 0 means a u64 size follows (header 14 bytes).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
// 12/11/26 unpasm      One source for unpasm and lmtools: MaxChunks.Dump behind LMTOOLS.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Unpasm {

	class MaxChunk {
		public int ID;
		public bool IsContainer;
		public byte[] Data;			// A leaf's bytes (no header)
		public List<MaxChunk> Children = new List<MaxChunk>();
	}

	class OleFile {
		byte[] _A;
		int _nSectorSize, _nMiniSectorSize = 64;
		uint _nMiniCutoff;
		List<uint> _Fat = new List<uint>(), _MiniFat = new List<uint>();
		byte[] _MiniStream;
		public Dictionary<string, byte[]> Streams = new Dictionary<string, byte[]>( StringComparer.OrdinalIgnoreCase );

		const uint ENDOFCHAIN = 0xfffffffe, FREESECT = 0xffffffff;

		int _SectorOffset( uint n ) { return (int)((n + 1) * _nSectorSize); }

		byte[] _Chain( uint nStart, long nSize ) {
			MemoryStream m = new MemoryStream();
			uint n = nStart;
			int nGuard = 0;
			while( n != ENDOFCHAIN && n != FREESECT && n < _Fat.Count && nGuard++ < 10000000 ) {
				int nOff = _SectorOffset( n );
				m.Write( _A, nOff, Math.Min( _nSectorSize, _A.Length - nOff ) );
				n = _Fat[(int)n];
			}
			byte[] a = m.ToArray();
			if( nSize >= 0 && a.Length > nSize ) {
				Array.Resize( ref a, (int)nSize );
			}
			return a;
		}

		byte[] _MiniChain( uint nStart, long nSize ) {
			MemoryStream m = new MemoryStream();
			uint n = nStart;
			while( n != ENDOFCHAIN && n != FREESECT && n < _MiniFat.Count ) {
				m.Write( _MiniStream, (int)n * _nMiniSectorSize, _nMiniSectorSize );
				n = _MiniFat[(int)n];
			}
			byte[] a = m.ToArray();
			Array.Resize( ref a, (int)Math.Min( a.Length, nSize ) );
			return a;
		}

		public OleFile( string sPath ) {
			_A = File.ReadAllBytes( sPath );
			if( Bin.U32( _A, 0 ) != 0xe011cfd0 ) {
				throw new FormatException( sPath + " isn't an OLE compound file" );
			}
			_nSectorSize = 1 << Bin.U16( _A, 30 );
			_nMiniSectorSize = 1 << Bin.U16( _A, 32 );
			uint nFatSectors = Bin.U32( _A, 44 ), nDirStart = Bin.U32( _A, 48 );
			_nMiniCutoff = Bin.U32( _A, 56 );
			uint nMiniFatStart = Bin.U32( _A, 60 ), nMiniFatCount = Bin.U32( _A, 64 ), nDifatStart = Bin.U32( _A, 68 ), nDifatCount = Bin.U32( _A, 72 );

			// The FAT's sectors: 109 in the header, then the DIFAT chain...
			List<uint> FatSectors = new List<uint>();
			for( int i = 0; i < 109 && FatSectors.Count < nFatSectors; i++ ) {
				FatSectors.Add( Bin.U32( _A, 76 + i * 4 ) );
			}
			uint nDifat = nDifatStart;
			for( int d = 0; d < nDifatCount && nDifat != ENDOFCHAIN; d++ ) {
				int nOff = _SectorOffset( nDifat );
				int nPer = _nSectorSize / 4 - 1;
				for( int i = 0; i < nPer && FatSectors.Count < nFatSectors; i++ ) {
					FatSectors.Add( Bin.U32( _A, nOff + i * 4 ) );
				}
				nDifat = Bin.U32( _A, nOff + nPer * 4 );
			}
			foreach( uint s in FatSectors ) {
				int nOff = _SectorOffset( s );
				for( int i = 0; i < _nSectorSize / 4; i++ ) {
					_Fat.Add( Bin.U32( _A, nOff + i * 4 ) );
				}
			}

			byte[] aDir = _Chain( nDirStart, -1 );
			// Root entry first: its stream is the mini stream...
			uint nRootStart = Bin.U32( aDir, 0x74 );
			long nRootSize = (long)Bin.U32( aDir, 0x78 );
			_MiniStream = _Chain( nRootStart, nRootSize );
			if( nMiniFatCount > 0 ) {
				byte[] aMiniFat = _Chain( nMiniFatStart, -1 );
				for( int i = 0; i + 4 <= aMiniFat.Length; i += 4 ) {
					_MiniFat.Add( Bin.U32( aMiniFat, i ) );
				}
			}
			for( int e = 0; e + 128 <= aDir.Length; e += 128 ) {
				int nNameLen = Bin.U16( aDir, e + 64 );
				int nType = aDir[e + 66];
				if( nType != 2 || nNameLen < 2 ) {
					continue;		// Not a stream
				}
				string sName = Encoding.Unicode.GetString( aDir, e, nNameLen - 2 );
				uint nStart = Bin.U32( aDir, e + 0x74 );
				long nSize = (long)Bin.U32( aDir, e + 0x78 );
				Streams[sName] = nSize < _nMiniCutoff ? _MiniChain( nStart, nSize ) : _Chain( nStart, nSize );
			}
		}
	}

	// The original vertex colors in a .max scene, found by texture coordinates.  Each Editable Mesh's [08fe] chunk:
	// 0914 vertices, 0912 faces (20 bytes each), then each map channel as 0959 (its number: 1+ texture coordinates,
	// 0 vertex color, -2 vertex alpha), 2394 (map vertices, float3) and 2396 (map faces, 3 u32 each).  Every face
	// corner's channel-1 coordinate (what the exporter wrote as the vertex's UV0, V flipped) is keyed to that
	// corner's color, so a compiled vertex's UV0 finds its art color.
	//
	// The color is the mesh's channel 0, unless a modifier painted it: a derived object (chunk ID 0x2032) lists in
	// its 2034 references its modifiers (top of the stack first) and then the object they modify, and a "Vertex
	// Colors" modifier keeps one 0120 chunk a face (3 corners' RGB as floats) for the mesh below it.  The levels'
	// Edit Mesh modifiers keep only selections (their per-node data, the derived object's [2500] / [2512], is a few
	// hundred bytes at most), so the mesh's own coordinates are the exported ones.
	class MaxColors {
		public string Path;
		public int Meshes, MeshesWithColor, MeshesPainted;
		Dictionary<long, List<uint>> _ByUV = new Dictionary<long, List<uint>>();
		// Each face by its three corners' coordinates (sorted): its corners' colors in that order, each distinct set.
		// A coordinate corners share with different colors (paint varying across a shared UV) still places a vertex
		// when its whole triangle matches faces that agree...
		Dictionary<Tuple<long, long, long>, List<uint[]>> _ByTri = new Dictionary<Tuple<long, long, long>, List<uint[]>>();

		// A texture coordinate as a key (to 1/65536)...
		static long _Key( double u, double v ) {
			return ((long)Math.Round( u * 65536.0 ) << 32) ^ (long)(uint)(int)Math.Round( v * 65536.0 );
		}

		public MaxColors( string sPath ) {
			Path = sPath;
			OleFile Ole = new OleFile( sPath );
			byte[] aClasses = Ole.Streams["ClassDirectory3"];
			List<string> Classes = MaxChunks.Parse( aClasses, 0, aClasses.Length ).Select( c => {
				MaxChunk n = c.Children.FirstOrDefault( x => x.ID == 0x2042 );
				return n != null ? Encoding.Unicode.GetString( n.Data ).TrimEnd( '\0' ) : "?";
			} ).ToList();
			int nPaintClass = Classes.FindIndex( s => s == "Vertex Colors" );
			byte[] aScene = Ole.Streams["Scene"];
			List<MaxChunk> Scene = MaxChunks.Parse( aScene, 0, aScene.Length );
			List<MaxChunk> Objects = Scene[0].Children;

			// Meshes painted by a Vertex Colors modifier: the topmost one on each derived object, when it colors as
			// many faces as the mesh has...
			Dictionary<int, List<MaxChunk>> Painted = new Dictionary<int, List<MaxChunk>>();
			foreach( MaxChunk Derived in Objects.Where( o => o.ID == 0x2032 && o.IsContainer ) ) {
				MaxChunk Refs = Derived.Children.FirstOrDefault( c => c.ID == 0x2034 );
				if( Refs == null ) {
					continue;
				}
				int[] anRefs = Enumerable.Range( 0, Refs.Data.Length / 4 ).Select( k => Bin.S32( Refs.Data, k * 4 ) ).Where( n => n >= 0 && n < Objects.Count ).ToArray();
				int nPaint = Array.FindIndex( anRefs, n => Objects[n].ID == nPaintClass );
				int nMesh = Array.FindLastIndex( anRefs, n => Objects[n].IsContainer && Objects[n].Children.Any( c => c.ID == 0x08fe ) );
				if( nPaint < 0 || nMesh < nPaint ) {
					continue;
				}
				MaxChunk Paint = Objects[anRefs[nPaint]];
				MaxChunk Faces = Objects[anRefs[nMesh]].Children.First( c => c.ID == 0x08fe ).Children.FirstOrDefault( c => c.ID == 0x0912 );
				List<MaxChunk> FaceColors = Paint.Children.Where( c => c.ID == 0x0120 && c.Data.Length >= 36 ).ToList();
				if( Faces == null || FaceColors.Count == 0 || FaceColors.Count != (int)Bin.U32( Faces.Data, 0 ) ) {
					continue;
				}
				List<MaxChunk> List;
				if( !Painted.TryGetValue( anRefs[nMesh], out List ) ) {
					Painted[anRefs[nMesh]] = List = new List<MaxChunk>();
				}
				List.Add( Paint );
			}

			for( int nObj = 0; nObj < Objects.Count; nObj++ ) {
				MaxChunk Obj = Objects[nObj];
				MaxChunk Mesh = Obj.Children.FirstOrDefault( c => c.ID == 0x08fe );
				if( Mesh == null ) {
					continue;
				}
				Meshes++;
				List<List<MaxChunk>> Paints = null;
				List<MaxChunk> PaintObjs;
				if( Painted.TryGetValue( nObj, out PaintObjs ) ) {
					// Each painting's face colors (an instanced mesh can be painted differently on each node)...
					Paints = PaintObjs.Select( p => p.Children.Where( c => c.ID == 0x0120 && c.Data.Length >= 36 ).ToList() ).ToList();
					MeshesPainted++;
				}
				// The channels...
				Dictionary<int, byte[]> MapVerts = new Dictionary<int, byte[]>(), MapFaces = new Dictionary<int, byte[]>();
				int nChannel = int.MinValue;
				foreach( MaxChunk c in Mesh.Children ) {
					if( c.ID == 0x0959 ) nChannel = Bin.S32( c.Data, 0 );
					else if( c.ID == 0x2394 && nChannel != int.MinValue ) MapVerts[nChannel] = c.Data;
					else if( c.ID == 0x2396 && nChannel != int.MinValue ) MapFaces[nChannel] = c.Data;
				}
				if( !MapVerts.ContainsKey( 1 ) || !MapFaces.ContainsKey( 1 ) ) {
					continue;
				}
				bool bColor = MapVerts.ContainsKey( 0 ) && MapFaces.ContainsKey( 0 );
				byte[] aUV = MapVerts[1], aUVFaces = MapFaces[1];
				int nFaces = (int)Bin.U32( aUVFaces, 0 );
				if( bColor && (int)Bin.U32( MapFaces[0], 0 ) != nFaces ) {
					bColor = false;
				}
				if( bColor || Paints != null ) {
					MeshesWithColor++;
				}
				int nSources = Paints != null ? Paints.Count : 1;
				long[] anKeys = new long[3];
				uint[,] anColors = new uint[nSources, 3];
				for( int f = 0; f < nFaces; f++ ) {
					bool bWhole = true;
					for( int k = 0; k < 3; k++ ) {
						int nUV = (int)Bin.U32( aUVFaces, 4 + f * 12 + k * 4 );
						if( 4 + nUV * 12 + 8 > aUV.Length ) {
							bWhole = false;
							continue;
						}
						float u = Bin.F32( aUV, 4 + nUV * 12 ), v = Bin.F32( aUV, 8 + nUV * 12 );
						long nKey = _Key( u, v );
						anKeys[k] = nKey;
						List<uint> List;
						if( !_ByUV.TryGetValue( nKey, out List ) ) {
							_ByUV[nKey] = List = new List<uint>();
						}
						if( Paints != null ) {
							for( int s = 0; s < nSources; s++ ) {
								anColors[s, k] = _RGB( Paints[s][f].Data, k * 12 );
								_AddColor( List, anColors[s, k] );
							}
							continue;
						}
						uint nRGB = 0;
						if( bColor ) {
							int nCol = (int)Bin.U32( MapFaces[0], 4 + f * 12 + k * 4 );
							byte[] aCol = MapVerts[0];
							if( 4 + nCol * 12 + 12 <= aCol.Length ) {
								nRGB = _RGB( aCol, 4 + nCol * 12 );
							}
						}
						anColors[0, k] = nRGB;
						_AddColor( List, nRGB );
					}
					if( !bWhole || anKeys[0] == anKeys[1] || anKeys[1] == anKeys[2] || anKeys[0] == anKeys[2] ) {
						continue;		// (A face with repeated coordinates can't say which corner is which)
					}
					// The face by its sorted coordinates, its colors in that order...
					int[] anOrder = _SortedOrder( anKeys );
					Tuple<long, long, long> TriKey = Tuple.Create( anKeys[anOrder[0]], anKeys[anOrder[1]], anKeys[anOrder[2]] );
					List<uint[]> Sets;
					if( !_ByTri.TryGetValue( TriKey, out Sets ) ) {
						_ByTri[TriKey] = Sets = new List<uint[]>();
					}
					for( int s = 0; s < nSources; s++ ) {
						uint[] anSet = { anColors[s, anOrder[0]], anColors[s, anOrder[1]], anColors[s, anOrder[2]] };
						if( !Sets.Any( x => x[0] == anSet[0] && x[1] == anSet[1] && x[2] == anSet[2] ) ) {
							Sets.Add( anSet );
						}
					}
				}
			}
		}

		static uint _Byte( float f ) { return (uint)Math.Max( 0, Math.Min( 255, (int)Math.Round( f * 255.0f ) ) ); }
		static uint _RGB( byte[] a, int n ) { return (_Byte( Bin.F32( a, n ) ) << 16) | (_Byte( Bin.F32( a, n + 4 ) ) << 8) | _Byte( Bin.F32( a, n + 8 ) ); }
		static void _AddColor( List<uint> List, uint nRGB ) {
			if( !List.Contains( nRGB ) ) {
				List.Add( nRGB );
			}
		}

		// The art's RGB for a vertex by its UV0 (V flipped or not, as the exporter wrote it): the one color every Max
		// corner with that coordinate has, else -1 (none, or corners that disagree)...
		public long Find( float u, float v, bool bFlipV ) {
			List<uint> List;
			if( _ByUV.TryGetValue( _Key( u, bFlipV ? 1.0 - v : v ), out List ) && List.Count == 1 ) {
				return List[0];
			}
			return -1;
		}
		public bool Known( float u, float v, bool bFlipV ) { return _ByUV.ContainsKey( _Key( u, bFlipV ? 1.0 - v : v ) ); }
		// Every color the scene's corners with that coordinate have (empty if none)...
		public List<uint> Colors( float u, float v, bool bFlipV ) {
			List<uint> List;
			return _ByUV.TryGetValue( _Key( u, bFlipV ? 1.0 - v : v ), out List ) ? List : new List<uint>();
		}

		// Indices of three keys in ascending order...
		static int[] _SortedOrder( long[] anKeys ) {
			int[] an = { 0, 1, 2 };
			Array.Sort( an, ( a, b ) => anKeys[a].CompareTo( anKeys[b] ) );
			return an;
		}

		// A triangle's corner colors (in the order given) when every face with its three coordinates colors each corner
		// the same way; for a corner the faces disagree on, -1.  Null when no face has those coordinates...
		public long[] FindTriangle( float[] afU, float[] afV, bool bFlipV ) {
			long[] anKeys = new long[3];
			for( int k = 0; k < 3; k++ ) {
				anKeys[k] = _Key( afU[k], bFlipV ? 1.0 - afV[k] : afV[k] );
			}
			if( anKeys[0] == anKeys[1] || anKeys[1] == anKeys[2] || anKeys[0] == anKeys[2] ) {
				return null;
			}
			int[] anOrder = _SortedOrder( anKeys );
			List<uint[]> Sets;
			if( !_ByTri.TryGetValue( Tuple.Create( anKeys[anOrder[0]], anKeys[anOrder[1]], anKeys[anOrder[2]] ), out Sets ) ) {
				return null;
			}
			long[] anRGB = new long[3];
			for( int i = 0; i < 3; i++ ) {
				uint nFirst = Sets[0][i];
				anRGB[anOrder[i]] = Sets.All( x => x[i] == nFirst ) ? (long)nFirst : -1L;
			}
			return anRGB;
		}
	}

	static class MaxChunks {
		public static List<MaxChunk> Parse( byte[] a, int nStart, int nEnd ) {
			List<MaxChunk> List = new List<MaxChunk>();
			int n = nStart;
			while( n + 6 <= nEnd ) {
				MaxChunk c = new MaxChunk();
				c.ID = Bin.U16( a, n );
				long nSize = Bin.U32( a, n + 2 );
				int nHeader = 6;
				if( nSize == 0 ) {
					if( n + 14 > nEnd ) break;
					ulong nBig = (ulong)Bin.U32( a, n + 6 ) | ((ulong)Bin.U32( a, n + 10 ) << 32);
					c.IsContainer = (nBig & 0x8000000000000000UL) != 0;
					nSize = (long)(nBig & 0x7fffffffffffffffUL);
					nHeader = 14;
				} else {
					c.IsContainer = (nSize & 0x80000000L) != 0;
					nSize &= 0x7fffffffL;
				}
				if( nSize < nHeader || n + nSize > nEnd ) {
					break;		// Not chunks after all
				}
				if( c.IsContainer ) {
					c.Children = Parse( a, n + nHeader, (int)(n + nSize) );
				} else {
					c.Data = new byte[nSize - nHeader];
					Array.Copy( a, n + nHeader, c.Data, 0, c.Data.Length );
				}
				List.Add( c );
				n += (int)nSize;
			}
			return List;
		}

#if LMTOOLS
		public static void Dump( List<MaxChunk> List, int nDepth, int nMaxDepth, int nMaxChildren, TextWriter W ) {
			int nShown = 0;
			foreach( MaxChunk c in List ) {
				if( nShown++ >= nMaxChildren ) {
					W.WriteLine( "{0}... {1} more", new string( ' ', nDepth * 2 ), List.Count - nMaxChildren );
					break;
				}
				if( c.IsContainer ) {
					W.WriteLine( "{0}[{1:x4}] {2} children", new string( ' ', nDepth * 2 ), c.ID, c.Children.Count );
					if( nDepth < nMaxDepth ) {
						Dump( c.Children, nDepth + 1, nMaxDepth, nMaxChildren, W );
					}
				} else {
					string sText = _Printable( c.Data );
					// Short ones as words too (references, counts)...
					string sWords = "";
					if( c.Data.Length > 0 && c.Data.Length <= 64 && c.Data.Length % 4 == 0 ) {
						sWords = " [" + string.Join( " ", Enumerable.Range( 0, c.Data.Length / 4 ).Select( i => Bin.S32( c.Data, i * 4 ).ToString() ) ) + "]";
					}
					W.WriteLine( "{0}{1:x4}: {2} bytes{3}{4}", new string( ' ', nDepth * 2 ), c.ID, c.Data.Length, sText != null ? " \"" + sText + "\"" : "", sWords );
				}
			}
		}

		// A chunk that is a string (UTF-16 or ASCII), for the dump...
		static string _Printable( byte[] a ) {
			if( a.Length >= 4 && a.Length <= 200 && a.Length % 2 == 0 ) {
				string s = Encoding.Unicode.GetString( a ).TrimEnd( '\0' );
				if( s.Length > 0 && s.Length * 2 + 2 >= a.Length && s.Length * 2 <= a.Length && System.Linq.Enumerable.All( s, ch => ch >= 32 && ch < 127 ) ) {
					return s;
				}
			}
			if( a.Length >= 3 && a.Length <= 200 ) {
				string s = Encoding.ASCII.GetString( a ).TrimEnd( '\0' );
				if( s.Length >= 2 && System.Linq.Enumerable.All( s, ch => ch >= 32 && ch < 127 ) ) {
					return s;
				}
			}
			return null;
		}
#endif
	}
}
