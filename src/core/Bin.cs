//////////////////////////////////////////////////////////////////////////////////////
// Bin.cs - little-endian reads and writes over byte arrays, for unpasm.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.IO;
using System.Text;

namespace Unpasm {

	static class Bin {
		public static uint U32( byte[] a, int n ) { return (uint)(a[n] | (a[n + 1] << 8) | (a[n + 2] << 16) | (a[n + 3] << 24)); }
		public static int S32( byte[] a, int n ) { return (int)U32( a, n ); }
		public static ushort U16( byte[] a, int n ) { return (ushort)(a[n] | (a[n + 1] << 8)); }
		public static short S16( byte[] a, int n ) { return (short)U16( a, n ); }
		public static float F32( byte[] a, int n ) { return BitConverter.ToSingle( a, n ); }

		// An ASCIIZ string in a fixed field...
		public static string Str( byte[] a, int n, int nMax ) {
			int nLen = 0;
			while( nLen < nMax && n + nLen < a.Length && a[n + nLen] != 0 ) {
				nLen++;
			}
			return Encoding.ASCII.GetString( a, n, nLen );
		}
	}

	// A growing little-endian buffer...
	class BinWriter {
		MemoryStream _Stream = new MemoryStream();

		public int Pos { get { return (int)_Stream.Position; } }
		public byte[] ToArray() { return _Stream.ToArray(); }

		public void U8( int n ) { _Stream.WriteByte( (byte)n ); }
		public void U16( int n ) { U8( n ); U8( n >> 8 ); }
		public void U32( uint n ) { U8( (int)n ); U8( (int)(n >> 8) ); U8( (int)(n >> 16) ); U8( (int)(n >> 24) ); }
		public void S32( int n ) { U32( (uint)n ); }
		public void F32( float f ) { byte[] a = BitConverter.GetBytes( f ); _Stream.Write( a, 0, 4 ); }
		public void Bytes( byte[] a ) { _Stream.Write( a, 0, a.Length ); }
		public void Zeros( int nCount ) { for( int i = 0; i < nCount; i++ ) { U8( 0 ); } }

		// An ASCIIZ string in a fixed field (cut to fit, always terminated)...
		public void Str( string s, int nField ) {
			byte[] a = Encoding.ASCII.GetBytes( s ?? "" );
			int nLen = Math.Min( a.Length, nField - 1 );
			_Stream.Write( a, 0, nLen );
			Zeros( nField - nLen );
		}

		public void PatchU32( int nPos, uint n ) {
			long nKeep = _Stream.Position;
			_Stream.Position = nPos;
			U32( n );
			_Stream.Position = nKeep;
		}
	}
}
