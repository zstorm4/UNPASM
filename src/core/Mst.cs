//////////////////////////////////////////////////////////////////////////////////////
// Mst.cs - reads a Fang master file (.mst), as fdata.h lays it out.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// FDataPrjFile_Header_t (0x6C bytes), then nNumEntries + nNumFreeEntries entries of
// FDataPrjFile_Entry_t (36 bytes: a 16-byte name, then the flags, data offset, bytes,
// modified time and CRC), then the support entries, then each file's data on a 2 KB
// boundary.  Names are flat (no folders) and keep pasm's source extension (.tga, .ape,
// .wld, ...) though the data is compiled.
//
// A GameCube master is the same file big-endian, with 16-bit flags ahead of two unused bytes, and
// its assets are the GameCube's: Read() gives each in the Xbox's layout (GcMaster.cs), so nothing
// after this file needs to know which console it is from.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
// 12/17/26 unpasm      GameCube masters.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;

namespace Unpasm {

	class MstEntry {
		public string Name;		// As stored (e.g. "grmggrunt00.ape")
		public uint Offset, Bytes, Time, Crc, Flags;

		public string Ext { get { int n = Name.LastIndexOf( '.' ); return n < 0 ? "" : Name.Substring( n + 1 ).ToLowerInvariant(); } }
		public string Base { get { int n = Name.LastIndexOf( '.' ); return n < 0 ? Name : Name.Substring( 0, n ); } }
	}

	class Mst : IDisposable {
		const int _HEADER_BYTES = 0x6C;
		const int _ENTRY_BYTES = 36;
		const int _OLD_ENTRY_BYTES = 32;		// (before file version 1.8: no flags)...
		const uint _SIGNATURE = 0x474e4146;		// "FANG"
		const uint _SIGNATURE_GC = 0x46414e47;	// "GNAF": the same, written big-endian (a GameCube master)

		// The compiler version of each asset type pasm wrote the file with, in the header's order: tga ape mtx csv fnt sma gt wvb
		// fpr cam (fdata.h's FDATA_PRJFILE_XB_* enum, which keeps the earlier build's numbers in a comment)...
		static readonly uint[] _RETAIL_VERSIONS = { 0x10, 0x45, 0x15, 0x0C, 0x0B, 4, 0x0C, 4, 4, 1 };
		static readonly uint[] _E3_VERSIONS = { 0x10, 0x44, 0x14, 0x0B, 0x0A, 3, 0x0A, 3, 3, 0 };
		static readonly uint[] _REVIEW_VERSIONS = { 0x10, 0x42, 0x14, 0x0B, 0x0A, 3, 0x0A, 3, 3, 0 };
		// (the GameCube's, all four retail discs: .tga and .ape are numbered on their own there, the rest are retail Xbox's)
		static readonly uint[] _GC_VERSIONS = { 7, 0x39, 0x15, 0x0C, 0x0B, 4, 0x0C, 4, 4, 1 };

		// Where a format changed, by the header's versions: everything that differs between masters is chosen by these, never by
		// the look of the data...
		public const uint APE_VERSION_REVIEW = 0x42;	// .ape and .wld up to this: the older material and cluster records (XbMesh.cs)
														// and pasm's older animation threshold (Assets.cs; the .mtx version did not change)
		public const uint GT_VERSION_RETAIL = 0x0C;		// .gt from this: 128-byte vertices, 160 before (Assets.cs)
		public const uint FPR_VERSION_RETAIL = 4;		// .fpr from this: particle struct version 8, 7 before (Assets.cs)
		const uint _FILE_VERSION_FLAGS = 0x0800;		// The file's own version 1.8: its entries have flags

		FileStream _File;
		public uint Version;
		public uint[] CompilerVersions = new uint[10];
		// (the version's low bytes are its minor and sub numbers: 0x09010800 is 1.8.0)
		public bool HasEntryFlags { get { return (Version & 0xffff) >= _FILE_VERSION_FLAGS; } }
		// (a GameCube master's .ape and .wld come out of Read() in the layout of retail's Xbox build, whatever their own number)
		public uint ApeVersion { get { return IsGameCube ? _RETAIL_VERSIONS[1] : CompilerVersions[1]; } }
		public uint GtVersion { get { return CompilerVersions[6]; } }
		public uint FprVersion { get { return CompilerVersions[8]; } }
		// (pasm's build before retail's: the 2003 E3 master)
		public bool IsE3 { get { return _Same( CompilerVersions, _E3_VERSIONS ); } }
		// (the build of 5/2003 before that one: the E3 review master, file version 1.7)
		public bool IsReview { get { return _Same( CompilerVersions, _REVIEW_VERSIONS ); } }
		// (a GameCube master, by its signature; and whether it is of the one pasm build known for them)
		public bool IsGameCube;
		public bool IsGameCubeRetail { get { return IsGameCube && _Same( CompilerVersions, _GC_VERSIONS ); } }
		public bool IsRetail { get { return _Same( CompilerVersions, _RETAIL_VERSIONS ); } }
		public List<MstEntry> Entries = new List<MstEntry>();
		Dictionary<string, MstEntry> _ByName = new Dictionary<string, MstEntry>( StringComparer.OrdinalIgnoreCase );

		public Mst( string sPath ) {
			_File = new FileStream( sPath, FileMode.Open, FileAccess.Read, FileShare.Read );
			byte[] aHeader = new byte[_HEADER_BYTES];
			_ReadAt( 0, aHeader );
			if( Bin.U32( aHeader, 0 ) == _SIGNATURE_GC ) {
				IsGameCube = true;
				new GcSwap( aHeader ).U32s( 0, _HEADER_BYTES / 4 );
			}
			if( Bin.U32( aHeader, 0 ) != _SIGNATURE ) {
				throw new InvalidDataException( sPath + " isn't a master file." );
			}
			Version = Bin.U32( aHeader, 4 );
			for( int i = 0; i < CompilerVersions.Length; i++ ) {
				CompilerVersions[i] = Bin.U32( aHeader, 32 + i * 4 );
			}
			uint nEntries = Bin.U32( aHeader, 12 );
			bool bFlags = HasEntryFlags;
			int nEntryBytes = bFlags ? _ENTRY_BYTES : _OLD_ENTRY_BYTES, nAfter = bFlags ? 20 : 16;
			byte[] aDir = new byte[nEntries * nEntryBytes];
			_ReadAt( _HEADER_BYTES, aDir );
			for( int i = 0; i < nEntries; i++ ) {
				int n = i * nEntryBytes;
				MstEntry Entry = new MstEntry();
				if( IsGameCube ) {
					// (16 bits of flags, the other two bytes unused)
					GcSwap S = new GcSwap( aDir, false );
					if( bFlags ) S.U16s( n + 16, 2 );
					S.U32s( n + nAfter, 4 );
					if( bFlags ) aDir[n + 18] = aDir[n + 19] = 0;
				}
				Entry.Name = Bin.Str( aDir, n, 16 );
				Entry.Flags = bFlags ? Bin.U32( aDir, n + 16 ) : 0;
				Entry.Offset = Bin.U32( aDir, n + nAfter );
				Entry.Bytes = Bin.U32( aDir, n + nAfter + 4 );
				Entry.Time = Bin.U32( aDir, n + nAfter + 8 );
				Entry.Crc = Bin.U32( aDir, n + nAfter + 12 );
				Entries.Add( Entry );
				_ByName[Entry.Name] = Entry;
			}
		}

		static bool _Same( uint[] a, uint[] b ) {
			for( int i = 0; i < a.Length; i++ ) {
				if( a[i] != b[i] ) return false;
			}
			return true;
		}

		public MstEntry Find( string sName ) {
			MstEntry Entry;
			return _ByName.TryGetValue( sName, out Entry ) ? Entry : null;
		}

		// Is the texture of this base name one of pasm's lightmaps?  pasm names them by number from 000 and the world's name
		// without its first three characters, so the rest must be a world of this master, or the master must hold the rest's
		// number 000 (a master keeps lightmaps of worlds it no longer has: ccity_04, e3_02).  The form of the name alone took
		// decal_jt and the GameCube's 10ft, 15ft and 20ft for lightmaps...
		public bool IsLightMap( string sBase ) {
			if( !XbTex.IsLightMapName( sBase ) ) {
				return false;
			}
			string sRest = sBase.Substring( 3 );
			if( _WorldRests == null ) {
				HashSet<string> Rests = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
				foreach( MstEntry Entry in Entries ) {
					if( Entry.Ext == "wld" && Entry.Base.Length > 3 ) {
						Rests.Add( Entry.Base.Substring( 3 ) );
					}
				}
				_WorldRests = Rests;
			}
			return _WorldRests.Contains( sRest ) || Find( "000" + sRest + ".tga" ) != null;
		}
		HashSet<string> _WorldRests;

		// An entry's file, a GameCube master's in the Xbox's layout...
		public byte[] Read( MstEntry Entry ) {
			byte[] aData = ReadRaw( Entry );
			return IsGameCube ? GcMaster.ToXbox( Entry, aData ) : aData;
		}

		// An entry's bytes as they lie in the master...
		public byte[] ReadRaw( MstEntry Entry ) {
			byte[] aData = new byte[Entry.Bytes];
			_ReadAt( Entry.Offset, aData );
			return aData;
		}

		// A GameCube texture's own format (Read() gives its texels in an Xbox one), null for an Xbox master's...
		public GcMaster.TexFmt? GcFormat( MstEntry Entry ) {
			if( !IsGameCube ) {
				return null;
			}
			byte[] aHead = new byte[24];
			_ReadAt( Entry.Offset, aHead );
			return (GcMaster.TexFmt)aHead[20];
		}

		void _ReadAt( long nOffset, byte[] aData ) {
			_File.Position = nOffset;
			int nDone = 0;
			while( nDone < aData.Length ) {
				int nRead = _File.Read( aData, nDone, aData.Length - nDone );
				if( nRead <= 0 ) {
					throw new EndOfStreamException( "The master file is short." );
				}
				nDone += nRead;
			}
		}

		public void Dispose() {
			if( _File != null ) {
				_File.Dispose();
				_File = null;
			}
		}
	}
}
