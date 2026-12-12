//////////////////////////////////////////////////////////////////////////////////////
// SmallAmx.cs - compiled Small scripts (the .sma entries of a master file).
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm compiles a .sma with the Small 1.8 compiler linked into it (ConvertSmaFiles.cpp:
// sc_compile( "<file>", "-S72" ) run in the script's own folder) and stores the .amx it
// writes as it is.  So an entry is an AMX file: version 5 / AMX version 4, compact
// encoding.  This is a port of the Metal Arms Script Editor's amx.js (the file, the
// opcode table, the disassembler) and of what its nativeDecls() takes from the include
// files: each native's name, the name the AMX calls it by, and its parameters.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/06/26 3DS port    Created.
// 12/11/26 unpasm      One source for unpasm and lmtools: IsAmx and DisassemblyText behind LMTOOLS.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Unpasm {

	static class AmxOp {
		// amx.c's OPCODE order...
		public static readonly string[] NAMES = (
			"none load.pri load.alt load.s.pri load.s.alt lref.pri lref.alt lref.s.pri lref.s.alt load.i lodb.i const.pri const.alt " +
			"addr.pri addr.alt stor.pri stor.alt stor.s.pri stor.s.alt sref.pri sref.alt sref.s.pri sref.s.alt stor.i strb.i lidx lidx.b idxaddr " +
			"idxaddr.b align.pri align.alt lctrl sctrl move.pri move.alt xchg push.pri push.alt push.r push.c push push.s pop.pri pop.alt stack heap " +
			"proc ret retn call call.pri jump jrel jzer jnz jeq jneq jless jleq jgrtr jgeq jsless jsleq jsgrtr jsgeq shl shr sshr shl.c.pri shl.c.alt " +
			"shr.c.pri shr.c.alt smul sdiv sdiv.alt umul udiv udiv.alt add sub sub.alt and or xor not neg invert add.c smul.c zero.pri zero.alt zero " +
			"zero.s sign.pri sign.alt eq neq less leq grtr geq sless sleq sgrtr sgeq eq.c.pri eq.c.alt inc.pri inc.alt inc inc.s inc.i dec.pri dec.alt " +
			"dec dec.s dec.i movs cmps fill halt bounds sysreq.pri sysreq.c file line symbol srange jump.pri switch casetbl swap.pri swap.alt pushaddr" ).Split( ' ' );

		public const int LOAD_PRI = 1, LOAD_ALT = 2, LOAD_S_PRI = 3, LOAD_S_ALT = 4, LREF_S_PRI = 7, LREF_S_ALT = 8, LOAD_I = 9,
			CONST_PRI = 11, CONST_ALT = 12, ADDR_PRI = 13, ADDR_ALT = 14, STOR_PRI = 15, STOR_ALT = 16, STOR_S_PRI = 17, STOR_S_ALT = 18,
			SREF_S_PRI = 21, SREF_S_ALT = 22, STOR_I = 23, LIDX = 25, IDXADDR = 27, LCTRL = 31, SCTRL = 32, MOVE_PRI = 33, MOVE_ALT = 34,
			XCHG = 35, PUSH_PRI = 36, PUSH_ALT = 37, PUSH_C = 39, PUSH = 40, PUSH_S = 41, POP_PRI = 42, POP_ALT = 43, STACK = 44, PROC = 46,
			RET = 47, RETN = 48, CALL = 49, CALL_PRI = 50, JUMP = 51, JREL = 52, JZER = 53, JNZ = 54, JEQ = 55, JNEQ = 56, JLESS = 57,
			JLEQ = 58, JGRTR = 59, JGEQ = 60, JSLESS = 61, JSLEQ = 62, JSGRTR = 63, JSGEQ = 64, SHL = 65, SHR = 66, SSHR = 67, SHL_C_PRI = 68,
			SHL_C_ALT = 69, SHR_C_PRI = 70, SHR_C_ALT = 71, SMUL = 72, SDIV = 73, SDIV_ALT = 74, ADD = 78, SUB = 79, SUB_ALT = 80, AND = 81,
			OR = 82, XOR = 83, NOT = 84, NEG = 85, INVERT = 86, ADD_C = 87, SMUL_C = 88, ZERO_PRI = 89, ZERO_ALT = 90, ZERO = 91, ZERO_S = 92,
			EQ = 95, NEQ = 96, SLESS = 101, SLEQ = 102, SGRTR = 103, SGEQ = 104, EQ_C_PRI = 105, EQ_C_ALT = 106, INC_PRI = 107, INC_ALT = 108,
			INC = 109, INC_S = 110, INC_I = 111, DEC_PRI = 112, DEC_ALT = 113, DEC = 114, DEC_S = 115, DEC_I = 116, MOVS = 117, FILL = 119,
			HALT = 120, BOUNDS = 121, SYSREQ_PRI = 122, SYSREQ_C = 123, FILE = 124, LINE = 125, SYMBOL = 126, SRANGE = 127, JUMP_PRI = 128,
			SWITCH = 129, CASETBL = 130, SWAP_PRI = 131, SWAP_ALT = 132, PUSHADDR = 133;

		// ...and the ones with one parameter...
		public static readonly HashSet<int> ONE = new HashSet<int>( (
			"load.pri load.alt load.s.pri load.s.alt lref.pri lref.alt lref.s.pri lref.s.alt lodb.i const.pri const.alt addr.pri addr.alt " +
			"stor.pri stor.alt stor.s.pri stor.s.alt sref.pri sref.alt sref.s.pri sref.s.alt strb.i lidx.b idxaddr.b align.pri align.alt lctrl sctrl " +
			"push.r push.c push push.s stack heap jrel shl.c.pri shl.c.alt shr.c.pri shr.c.alt add.c smul.c zero zero.s eq.c.pri eq.c.alt inc inc.s " +
			"dec dec.s movs cmps fill halt bounds sysreq.c pushaddr call jump jzer jnz jeq jneq jless jleq jgrtr jgeq jsless jsleq jsgrtr jsgeq switch" )
			.Split( ' ' ).Select( s => Array.IndexOf( NAMES, s ) ) );

		static AmxOp() {
			if( Array.IndexOf( NAMES, "push.pri" ) != PUSH_PRI || Array.IndexOf( NAMES, "proc" ) != PROC || Array.IndexOf( NAMES, "shl" ) != SHL
				|| Array.IndexOf( NAMES, "smul" ) != SMUL || Array.IndexOf( NAMES, "eq" ) != EQ || Array.IndexOf( NAMES, "inc.pri" ) != INC_PRI
				|| Array.IndexOf( NAMES, "movs" ) != MOVS || Array.IndexOf( NAMES, "symbol" ) != SYMBOL || Array.IndexOf( NAMES, "pushaddr" ) != PUSHADDR ) {
				throw new InvalidOperationException( "AMX opcode table is out of order" );
			}
		}
	}

	class AmxName {
		public int Index;
		public int Address;
		public string Name;
	}

	class AmxIns {
		public int A;			// Byte address
		public int Op;
		public string Name;
		public int[] P;			// Parameters (casetbl: count, default, value1, address1, ...)
	}

	class AmxImage {
		public int Size, Flags, Defsize, Cod, Dat, Hea, Stp, Cip;
		public int FileVersion, AmxVersion;
		public int[] Code, Data;
		public List<AmxName> Publics, Natives, Pubvars, Tags, Libraries;

		public const int MAGIC = 0xf1e0;
#if LMTOOLS

		public static bool IsAmx( byte[] a ) {
			return a.Length >= 64 && (a[4] | (a[5] << 8)) == MAGIC;
		}
#endif

		public static AmxImage Read( byte[] u8 ) {
			if( u8.Length < 64 ) {
				throw new InvalidDataException( "The file is too short to be a compiled script" );
			}
			if( (u8[4] | (u8[5] << 8)) != MAGIC ) {
				throw new InvalidDataException( "Not a little-endian compiled Small script (no AMX signature)" );
			}
			Func<int, int> I32 = o => BitConverter.ToInt32( u8, o );
			Func<int, int> I16 = o => BitConverter.ToInt16( u8, o );
			AmxImage H = new AmxImage {
				Size = I32( 0 ), FileVersion = u8[6], AmxVersion = u8[7], Flags = BitConverter.ToUInt16( u8, 8 ), Defsize = I16( 10 ),
				Cod = I32( 12 ), Dat = I32( 16 ), Hea = I32( 20 ), Stp = I32( 24 ), Cip = I32( 28 ),
			};
			if( H.FileVersion < 4 || H.FileVersion > 6 ) {
				throw new InvalidDataException( "Compiled with an unsupported Small file version (" + H.FileVersion + ")" );
			}
			if( H.Defsize != 24 ) {
				throw new InvalidDataException( "The script header is damaged (name records of " + H.Defsize + " bytes)" );
			}
			if( (H.Flags & 0x01) != 0 ) {
				throw new InvalidDataException( "16-bit character scripts are not supported" );
			}
			if( H.Cod < 64 || H.Dat < H.Cod || H.Hea < H.Dat || H.Stp < H.Hea || H.Size > u8.Length ) {
				throw new InvalidDataException( "The script header is damaged" );
			}
			Func<int, int, List<AmxName>> Table = ( nOff, n ) => {
				List<AmxName> Out = new List<AmxName>();
				for( int i = 0; i < n; i++ ) {
					int o = nOff + i * H.Defsize;
					StringBuilder sb = new StringBuilder();
					for( int j = 4; j < H.Defsize && u8[o + j] != 0; j++ ) {
						sb.Append( (char)u8[o + j] );
					}
					Out.Add( new AmxName { Index = i, Address = I32( o ), Name = sb.ToString() } );
				}
				return Out;
			};
			// Code and initial data, expanded from the compact encoding (7 bits a byte, the high bit = more follows,
			// 0x40 of the first byte = the sign)...
			int[] aCells = new int[(H.Hea - H.Cod) >> 2];
			if( (H.Flags & 0x04) != 0 ) {
				int o = H.Cod, k = 0;
				while( o < H.Size && k < aCells.Length ) {
					int c = (u8[o] & 0x40) != 0 ? -1 : 0;
					for( ;; ) {
						int b = u8[o++];
						c = (c << 7) | (b & 0x7f);
						if( (b & 0x80) == 0 || o >= H.Size ) {
							break;
						}
					}
					aCells[k++] = c;
				}
				if( k != aCells.Length ) {
					throw new InvalidDataException( "The compact code is damaged (" + k + " of " + aCells.Length + " cells)" );
				}
			} else {
				for( int k = 0; k < aCells.Length; k++ ) {
					aCells[k] = I32( H.Cod + k * 4 );
				}
			}
			int nCodeCells = (H.Dat - H.Cod) >> 2;
			H.Code = aCells.Take( nCodeCells ).ToArray();
			H.Data = aCells.Skip( nCodeCells ).ToArray();
			H.Publics = Table( I32( 34 ), I16( 32 ) );
			H.Natives = Table( I32( 40 ), I16( 38 ) );
			H.Libraries = Table( I32( 46 ), I16( 44 ) );
			H.Pubvars = Table( I32( 52 ), I16( 50 ) );
			H.Tags = H.FileVersion >= 5 ? Table( I32( 58 ), I16( 56 ) ) : new List<AmxName>();
			return H;
		}

		public List<AmxIns> Disassemble() {
			int[] c = Code;
			List<AmxIns> Out = new List<AmxIns>();
			for( int i = 0; i < c.Length; ) {
				int nOp = c[i], a = i * 4;
				i++;
				if( nOp <= 0 || nOp >= AmxOp.NAMES.Length ) {
					Out.Add( new AmxIns { A = a, Op = nOp, Name = "??", P = new int[0] } );
					continue;
				}
				int[] p = new int[0];
				if( AmxOp.ONE.Contains( nOp ) ) {
					p = new[] { c[i++] };
				} else if( nOp == AmxOp.CASETBL ) {
					int n = c[i];
					p = c.Skip( i ).Take( 2 + 2 * n ).ToArray();
					i += 2 + 2 * n;
				} else if( nOp == AmxOp.LINE || nOp == AmxOp.SRANGE ) {
					p = new[] { c[i], c[i + 1] };
					i += 2;
				} else if( nOp == AmxOp.FILE ) {
					int n = c[i];
					p = new[] { n };
					i += 1 + (n >> 2);
				} else if( nOp == AmxOp.SYMBOL ) {
					int n = c[i];
					p = new[] { n, c[i + 1], c[i + 2] };
					i += 1 + (n >> 2);
				}
				Out.Add( new AmxIns { A = a, Op = nOp, Name = AmxOp.NAMES[nOp], P = p } );
			}
			return Out;
		}

#if LMTOOLS
		public string DisassemblyText() {
			Dictionary<int, string> Pub = Publics.GroupBy( p => p.Address ).ToDictionary( g => g.Key, g => g.First().Name );
			StringBuilder sb = new StringBuilder();
			foreach( AmxIns x in Disassemble() ) {
				string s;
				if( Pub.TryGetValue( x.A, out s ) ) {
					sb.Append( "\n" + s + ":\n" );
				}
				sb.Append( x.A.ToString( "x6" ) + "  " + x.Name );
				if( x.P.Length > 0 ) {
					sb.Append( " " + string.Join( " ", x.P.Select( v => v < 0 ? "-" + (-(long)v).ToString( "x" ) : v.ToString( "x" ) ) ) );
				}
				if( x.Op == AmxOp.SYSREQ_C && x.P[0] >= 0 && x.P[0] < Natives.Count ) {
					sb.Append( "\t; " + Natives[x.P[0]].Name );
				}
				sb.Append( "\n" );
			}
			return sb.ToString();
		}
#endif
	}

	// One parameter of a native, as the include declares it...
	class SmallParam {
		public string Name;
		public bool Ref, Variadic;
		public int Array;			// Dimensions
	}

	class SmallNative {
		public string Name;			// As scripts call it
		public string Engine;		// As the AMX names it (native Name(...) = Engine;)
		public List<SmallParam> Params = new List<SmallParam>();
	}

	// The include library's natives by engine name, and every name it defines (so no made-up name takes one)...
	class SmallDecls {
		public Dictionary<string, SmallNative> ByEngine = new Dictionary<string, SmallNative>();
		public HashSet<string> Consts = new HashSet<string>();

		// The order the shipped scripts include the library in (the editor's gen.js INCLUDE_ORDER; FVec3PointPath1.inc
		// duplicates FV3PointPath1.inc, so it is never picked)...
		public static readonly string[] INCLUDE_ORDER = {
			"console.inc", "core.inc", "events.inc", "FangScriptTypes.inc", "MAScriptTypes.inc", "FVec3PointPath2.inc", "FV3PointPath1.inc",
			"FQuatTang1.inc", "FQuatTang2.inc", "FQuatTang3.inc", "FQuatComp.inc", "FQuatLookAt1.inc", "FQuatSLERP.inc",
		};

		public List<string> Files = new List<string>();		// The include files read, in INCLUDE_ORDER
		public List<string> IncludeLines = new List<string>();	// What a script includes: those, then any other .inc there, by name
		public string Folder;

		static readonly Regex _rxComments = new Regex( @"""(?:\^.|[^""^\n])*""|//[^\n]*|/\*[\s\S]*?\*/" );
		static readonly Regex _rxNative = new Regex( @"\bnative\s+(?:\w+\s*:\s*)?(\w+)\s*\(([^)]*)\)\s*(?:=\s*(\w+))?\s*;" );
		static readonly Regex _rxConst = new Regex( @"\bconst\s+(?:\w+\s*:\s*)?(\w+)\s*=" );
		static readonly Regex _rxDefine = new Regex( @"^\s*#define\s+(\w+)", RegexOptions.Multiline );
		static readonly Regex _rxEnum = new Regex( @"\benum\s*(?:\w+\s*)?(?:\([^)]*\)\s*)?\{([^}]*)\}" );

		public static SmallDecls Load( string sFolder ) {
			SmallDecls D = new SmallDecls { Folder = sFolder };
			if( !Directory.Exists( sFolder ) ) {
				throw new DirectoryNotFoundException( "No Small include library at " + sFolder );
			}
			List<string> Present = Directory.GetFiles( sFolder, "*.inc" ).Select( Path.GetFileName )
				.Where( p => !string.Equals( p, SmallPrinter.ALL_INCLUDE, StringComparison.OrdinalIgnoreCase ) ).ToList();	// unpasm's own, which includes the rest
			D.IncludeLines = INCLUDE_ORDER.Where( n => Present.Any( p => string.Equals( p, n, StringComparison.OrdinalIgnoreCase ) ) )
				.Concat( Present.Where( p => !INCLUDE_ORDER.Any( n => string.Equals( p, n, StringComparison.OrdinalIgnoreCase ) ) ).OrderBy( p => p, StringComparer.Ordinal ) ).ToList();
			foreach( string sFile in INCLUDE_ORDER ) {
				string sPath = Path.Combine( sFolder, sFile );
				if( !File.Exists( sPath ) ) {
					continue;
				}
				D.Files.Add( sFile );
				string s = _rxComments.Replace( File.ReadAllText( sPath, Encoding.GetEncoding( 28591 ) ).Replace( "\r", "" ), m => m.Value[0] == '"' ? m.Value : " " );
				foreach( Match m in _rxNative.Matches( s ) ) {
					SmallNative N = new SmallNative { Name = m.Groups[1].Value, Engine = m.Groups[3].Success ? m.Groups[3].Value : m.Groups[1].Value };
					foreach( string sParam in _SplitTop( m.Groups[2].Value ) ) {
						string t = sParam.Trim();
						if( t.Length == 0 ) {
							continue;
						}
						if( t == "..." ) {
							N.Params.Add( new SmallParam { Variadic = true } );
							continue;
						}
						int nEq = _TopEquals( t );
						if( nEq >= 0 ) {
							t = t.Substring( 0, nEq ).Trim();
						}
						SmallParam P = new SmallParam();
						if( t.StartsWith( "&" ) ) {
							P.Ref = true;
							t = t.Substring( 1 ).Trim();
						}
						if( t.StartsWith( "const " ) ) {
							t = t.Substring( 6 ).Trim();
						}
						Match mt = Regex.Match( t, @"^\w+\s*:\s*" );
						if( mt.Success ) {
							t = t.Substring( mt.Length );
						}
						Match mn = Regex.Match( t, @"^\w+" );
						P.Name = mn.Value;
						P.Array = t.Count( ch => ch == '[' );
						N.Params.Add( P );
					}
					// The first declaration of an engine name, unless a later one is the engine name itself (amx.js)...
					SmallNative Was;
					if( !D.ByEngine.TryGetValue( N.Engine, out Was ) || N.Name == N.Engine ) {
						D.ByEngine[N.Engine] = N;
					}
				}
				foreach( Match m in _rxConst.Matches( s ) ) {
					D.Consts.Add( m.Groups[1].Value );
				}
				foreach( Match m in _rxDefine.Matches( s ) ) {
					D.Consts.Add( m.Groups[1].Value );
				}
				foreach( Match m in _rxEnum.Matches( s ) ) {
					foreach( string sItem in m.Groups[1].Value.Split( ',' ) ) {
						Match mi = Regex.Match( sItem, @"^\s*(?:\w+\s*:\s*)?(\w+)" );
						if( mi.Success ) {
							D.Consts.Add( mi.Groups[1].Value );
						}
					}
				}
			}
			return D;
		}

		static List<string> _SplitTop( string s ) {
			List<string> Out = new List<string>();
			int nDepth = 0, nStart = 0;
			bool bQuote = false;
			for( int i = 0; i < s.Length; i++ ) {
				char c = s[i];
				if( c == '"' && (i == 0 || s[i - 1] != '^') ) {
					bQuote = !bQuote;
				}
				if( bQuote ) {
					continue;
				}
				if( c == '(' || c == '[' || c == '{' ) {
					nDepth++;
				} else if( c == ')' || c == ']' || c == '}' ) {
					nDepth--;
				} else if( c == ',' && nDepth == 0 ) {
					Out.Add( s.Substring( nStart, i - nStart ) );
					nStart = i + 1;
				}
			}
			Out.Add( s.Substring( nStart ) );
			return Out;
		}

		static int _TopEquals( string s ) {
			int nDepth = 0;
			for( int i = 0; i < s.Length; i++ ) {
				char c = s[i];
				if( c == '[' ) {
					nDepth++;
				} else if( c == ']' ) {
					nDepth--;
				} else if( c == '=' && nDepth == 0 ) {
					return i;
				}
			}
			return -1;
		}
	}
}
