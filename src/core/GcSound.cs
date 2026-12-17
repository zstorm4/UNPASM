//////////////////////////////////////////////////////////////////////////////////////
// GcSound.cs - a GameCube master's sound banks (.rdg) as the .wav files they were made of.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// The GameCube's game plays its effects through MusyX, so pasm's .wvb banks are three kinds of
// .rdg file there (Lib/Fang2/fdata.h's note on .wvb files; Lib/Fang2/gc/fgcaudio.cpp):
//
//   <bank>.rdg     the Xbox's bank header (32 bytes) and waves (40 bytes each: name, seconds,
//                  channels, rate), then the MusyX group's number and a MusyX sound's for each wave
//   snd_init.rdg   three sizes and offsets: the MusyX project (each group's sounds, and the
//                  macro each plays), its pool (the macros: the sample each starts) and its
//                  sample directory (where each sample is, its rate, length and coefficients)
//   snd_smpls.rdg  the samples, the GameCube DSP's ADPCM: frames of 8 bytes, a scale and predictor
//                  and 14 samples of 4 bits
//
// So each wave's sound is found through its macro and decoded to the 16-bit PCM the Xbox's bank
// takes, at the GameCube's own rate.  ADPCM loses a little, as the Xbox's own does.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 unpasm      Created: GameCube masters.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	class GcSound {
		public const string INIT = "snd_init.rdg", SAMPLES = "snd_smpls.rdg";
		static readonly string[] _NOT_BANKS = { INIT, SAMPLES, "ma_bannerp.rdg", "ma_iconp.rdg" };		// (the last two: the memory card's pictures, gameloop.cpp)
		const int _BANK_HEADER = 32, _WAVE = 40, _SAMPLE = 32, _START_SAMPLE = 0x10;

		class Sample {
			public int Offset, Rate, Count, Coefs;
		}

		public readonly List<string> Missing = new List<string>();		// waves written as silence

		readonly byte[] _Init, _Samples;
		readonly int _nDirAt;
		readonly Dictionary<int, Dictionary<int, int>> _Groups = new Dictionary<int, Dictionary<int, int>>();		// a group's sounds: the macro each plays
		readonly Dictionary<int, int> _Macros = new Dictionary<int, int>();		// a macro's sample
		readonly Dictionary<int, Sample> _Dir = new Dictionary<int, Sample>();

		static int _U16( byte[] a, int n ) { return (a[n] << 8) | a[n + 1]; }
		static int _S32( byte[] a, int n ) { return (a[n] << 24) | (a[n + 1] << 16) | (a[n + 2] << 8) | a[n + 3]; }
		static float _F32( byte[] a, int n ) { return BitConverter.ToSingle( new[] { a[n + 3], a[n + 2], a[n + 1], a[n] }, 0 ); }

		public GcSound( Mst Master ) {
			MstEntry Init = Master.Find( INIT ), Samples = Master.Find( SAMPLES );
			if( Init == null || Samples == null ) {
				throw new FileNotFoundException( "the master has no " + INIT + " and " + SAMPLES );
			}
			byte[] a = _Init = Master.ReadRaw( Init );
			_Samples = Master.ReadRaw( Samples );

			// The project: group after group, each with where the next one is...
			int nProject = _S32( a, 4 ), nProjectEnd = nProject + _S32( a, 0 );
			for( int n = nProject; n + 32 <= nProjectEnd && _S32( a, n ) != -1; ) {
				Dictionary<int, int> Sounds = new Dictionary<int, int>();
				if( _U16( a, n + 6 ) == 1 ) {		// (sound effects, not a song)
					int s = nProject + _S32( a, n + 28 ), nSounds = _U16( a, s );
					for( int i = 0; i < nSounds; i++ ) Sounds[_U16( a, s + 4 + i * 10 )] = _U16( a, s + 4 + i * 10 + 2 );
				}
				_Groups[_U16( a, n + 4 )] = Sounds;
				int nNext = nProject + _S32( a, n );
				if( nNext <= n ) break;
				n = nNext;
			}

			// The pool's macros: their size, their number, then commands of 8 bytes...
			int nPool = _S32( a, 12 );
			for( int n = nPool + _S32( a, nPool ); _S32( a, n ) != -1 && _S32( a, n ) >= 8; n += _S32( a, n ) ) {
				for( int c = n + 8; c + 8 <= n + _S32( a, n ); c += 8 ) {
					if( a[c + 3] == _START_SAMPLE ) {
						_Macros[_U16( a, n + 4 )] = _U16( a, c + 1 );
						break;
					}
				}
			}

			_nDirAt = _S32( a, 20 );
			for( int n = _nDirAt; n + _SAMPLE <= a.Length && _U16( a, n ) != 0xffff; n += _SAMPLE ) {
				if( a[n + 16] != 0 ) {
					throw new InvalidDataException( "a MusyX sample that is not ADPCM (kind " + a[n + 16] + ")" );
				}
				_Dir[_U16( a, n )] = new Sample { Offset = _S32( a, n + 4 ), Rate = _S32( a, n + 12 ) & 0xffffff, Count = _S32( a, n + 16 ) & 0xffffff, Coefs = _nDirAt + _S32( a, n + 28 ) };
			}
		}

		// Is this .rdg a level's load order?  (The game's log of the files the level loaded, a date and then the CRCs of their names:
		// it has the world's name with an L for its first letter, le01multi01 for we01multi01 (game.cpp).  A GameCube master's
		// other .rdg files are its MusyX sound banks...)
		public static bool IsLoadOrder( Mst Master, MstEntry Entry ) {
			return Entry.Ext == "rdg" && Entry.Base.StartsWith( "l", StringComparison.OrdinalIgnoreCase ) && Master.Find( "w" + Entry.Base.Substring( 1 ) + ".wld" ) != null;
		}

		// Is this .rdg a bank?  (Not one of the four others by name, not a level's load order: pasm makes one of each .wvb, by its name)...
		public static bool IsBank( Mst Master, MstEntry Entry ) {
			return Entry.Ext == "rdg" && !_NOT_BANKS.Contains( Entry.Name, StringComparer.OrdinalIgnoreCase ) && !IsLoadOrder( Master, Entry );
		}

		// A bank's waves...
		public void Bank( byte[] a, List<string> Names, List<float> Secs, List<int> Channels, List<int> Rates, List<byte[]> Wavs ) {
			int nWaves = _S32( a, 12 ), nIDs = _BANK_HEADER + nWaves * _WAVE;
			if( nWaves < 0 || nIDs + 4 + nWaves * 4 > a.Length ) {
				throw new InvalidDataException( "not a sound bank" );
			}
			Dictionary<int, int> Sounds;
			if( !_Groups.TryGetValue( _S32( a, nIDs ), out Sounds ) ) {
				throw new InvalidDataException( "its MusyX group " + _S32( a, nIDs ) + " is not in " + INIT );
			}
			for( int w = 0; w < nWaves; w++ ) {
				int n = _BANK_HEADER + w * _WAVE, nMacro, nSample, nSound = _S32( a, nIDs + 4 + _S32( a, n + 24 ) * 4 );
				string sName = "";
				for( int i = 0; i < 12 && a[n + i] != 0; i++ ) sName += (char)a[n + i];
				Sample S;
				if( !Sounds.TryGetValue( nSound, out nMacro ) && !_Groups.Values.Any( g => g.TryGetValue( nSound, out nMacro ) ) || !_Macros.TryGetValue( nMacro, out nSample ) ) {
					throw new InvalidDataException( sName + ": its MusyX sound " + nSound + " is not in " + INIT );
				}
				float fSecs = _F32( a, n + 28 );
				if( !_Dir.TryGetValue( nSample, out S ) ) {
					// (the American master's level_12d and level_15d have one whose sample is not in the directory: the game plays nothing)
					int nRate = (int)_F32( a, n + 36 );
					Missing.Add( sName );
					Names.Add( sName );
					Secs.Add( fSecs );
					Channels.Add( 1 );
					Rates.Add( nRate );
					Wavs.Add( Wav.Write( new[] { new short[(int)Math.Round( fSecs * nRate )] }, (int)Math.Round( fSecs * nRate ), nRate ) );
					continue;
				}
				int nWanted = (int)Math.Round( fSecs * S.Rate );
				Names.Add( sName );
				Secs.Add( fSecs );
				Channels.Add( 1 );
				Rates.Add( S.Rate );
				Wavs.Add( Wav.Write( new[] { _Decode( S ) }, nWanted > 0 && nWanted < S.Count ? nWanted : S.Count, S.Rate ) );
			}
		}

		short[] _Decode( Sample S ) {
			short[] aPcm = new short[S.Count];
			int nHist1 = (short)_U16( _Init, S.Coefs + 6 ), nHist2 = (short)_U16( _Init, S.Coefs + 4 );
			for( int i = 0, f = S.Offset; i < S.Count; f += 8 ) {
				int nScale = 1 << (_Samples[f] & 15), nPair = S.Coefs + 8 + ((_Samples[f] >> 4) & 7) * 4;
				int nCoef1 = (short)_U16( _Init, nPair ), nCoef2 = (short)_U16( _Init, nPair + 2 );
				for( int k = 0; k < 14 && i < S.Count; k++, i++ ) {
					int nNibble = (k & 1) == 0 ? _Samples[f + 1 + k / 2] >> 4 : _Samples[f + 1 + k / 2] & 15;
					if( nNibble > 7 ) nNibble -= 16;
					int v = ((nNibble * nScale << 11) + 1024 + nCoef1 * nHist1 + nCoef2 * nHist2) >> 11;
					v = Math.Max( -32768, Math.Min( 32767, v ) );
					nHist2 = nHist1;
					nHist1 = v;
					aPcm[i] = (short)v;
				}
			}
			return aPcm;
		}
	}
}
