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
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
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
		const uint _SIGNATURE = 0x474e4146;		// "FANG"
		const uint _SIGNATURE_GC = 0x46414e47;	// "GNAF": the same, written big-endian (a GameCube master)

		// The compiler version of each asset type pasm wrote the file with, in the header's order: tga ape mtx csv fnt sma gt wvb
		// fpr cam (fdata.h's FDATA_PRJFILE_XB_* enum, which keeps the earlier build's numbers in a comment)...
		static readonly uint[] _RETAIL_VERSIONS = { 0x10, 0x45, 0x15, 0x0C, 0x0B, 4, 0x0C, 4, 4, 1 };
		static readonly uint[] _E3_VERSIONS = { 0x10, 0x44, 0x14, 0x0B, 0x0A, 3, 0x0A, 3, 3, 0 };

		FileStream _File;
		public uint Version;
		public uint[] CompilerVersions = new uint[10];
		// (pasm's build before retail's: the 2003 E3 master)
		public bool IsE3 { get { return _Same( CompilerVersions, _E3_VERSIONS ); } }
		public bool IsRetail { get { return _Same( CompilerVersions, _RETAIL_VERSIONS ); } }
		public List<MstEntry> Entries = new List<MstEntry>();
		Dictionary<string, MstEntry> _ByName = new Dictionary<string, MstEntry>( StringComparer.OrdinalIgnoreCase );

		public Mst( string sPath ) {
			_File = new FileStream( sPath, FileMode.Open, FileAccess.Read, FileShare.Read );
			byte[] aHeader = new byte[_HEADER_BYTES];
			_ReadAt( 0, aHeader );
			if( Bin.U32( aHeader, 0 ) == _SIGNATURE_GC ) {
				throw new InvalidDataException( sPath + " is a GameCube master file: only Xbox masters can be read." );
			}
			if( Bin.U32( aHeader, 0 ) != _SIGNATURE ) {
				throw new InvalidDataException( sPath + " isn't a master file." );
			}
			Version = Bin.U32( aHeader, 4 );
			for( int i = 0; i < CompilerVersions.Length; i++ ) {
				CompilerVersions[i] = Bin.U32( aHeader, 32 + i * 4 );
			}
			uint nEntries = Bin.U32( aHeader, 12 );
			byte[] aDir = new byte[nEntries * _ENTRY_BYTES];
			_ReadAt( _HEADER_BYTES, aDir );
			for( int i = 0; i < nEntries; i++ ) {
				int n = i * _ENTRY_BYTES;
				MstEntry Entry = new MstEntry();
				Entry.Name = Bin.Str( aDir, n, 16 );
				Entry.Flags = Bin.U32( aDir, n + 16 );
				Entry.Offset = Bin.U32( aDir, n + 20 );
				Entry.Bytes = Bin.U32( aDir, n + 24 );
				Entry.Time = Bin.U32( aDir, n + 28 );
				Entry.Crc = Bin.U32( aDir, n + 32 );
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

		public byte[] Read( MstEntry Entry ) {
			byte[] aData = new byte[Entry.Bytes];
			_ReadAt( Entry.Offset, aData );
			return aData;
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
