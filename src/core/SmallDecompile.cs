//////////////////////////////////////////////////////////////////////////////////////
// SmallDecompile.cs - a compiled Small script (AMX) back to .sma source pasm compiles.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// A port of the Metal Arms Script Editor's decompile.js (the editor's
// src/decompile.js, 10/20/26), kept as close to it as C# allows so the two can be
// compared.  It reverses the code shapes the Small 1.8 compiler emits: statements per
// "line" marker, expressions by running the two registers and the stack symbolically,
// if/else, while, for, do, switch, && / || / ?: from their jump patterns.  Names of
// variables and helper functions are not in the compiled file, so they are made up from
// how they are used.
//
// Beyond decompile.js: each statement is printed on the line it began on in the original
// script (its "line" marker), so the compiler writes the same markers back, and a
// statement that does nothing ("x == 1;") is kept, as the compiler kept its code.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/06/26 3DS port    Created.
// 11/06/26 3DS port    Statements on their original lines; do-nothing statements kept.
// 12/11/26 unpasm      One source for unpasm and lmtools: _IsNum( SNode ) and SStmt.HasInit behind LMTOOLS.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Unpasm {

	class SmallDecompileError : Exception {
		public SmallDecompileError( string sMsg, int? nAddr = null ) : base( sMsg + (nAddr.HasValue ? " (code address " + nAddr.Value.ToString( "x" ) + ")" : "") ) {
		}
	}

	// An expression node (decompile.js's { t: ... } objects; the field names say which kinds use them)...
	class SNode {
		public string T;
		public int V;					// num
		public int A;					// g, gaddr: data address
		public int? EBase;			// g: an array element the code reached from this base address with a constant index
		public int? Lea;			// num: an address worked out as this base + an offset
		public SLocal L;				// l
		public int K; public SFunc Fn;	// p, pref (Fn also: call)
		public SBase Base; public SNode I;	// idx
		public SNode Arr, J;			// idx2
		public SNode X;					// row, addrof, aref, un, inc
		public string Kind;				// aref, gaddr
		public string Op;				// un, bin, inc
		public SNode Left, Right;		// bin
		public List<SNode> Xs;			// && ||
		public SNode C, CA, CB;			// cond
		public SNat Nat;				// nat
		public List<SNode> Args;		// nat, call
		public SNode Lhs, Rhs; public int Copy;	// set
		public bool Post, Pre;			// inc
		public bool Imp;
		public int Seq;

		public SNode Clone() { return (SNode)MemberwiseClone(); }

		// The children, in the order decompile.js's objects hold them (for its walks)...
		public IEnumerable<SNode> Kids() {
			switch( T ) {
			case "idx": if( I != null ) yield return I; break;
			case "idx2": if( Arr != null ) yield return Arr; if( J != null ) yield return J; break;
			case "row": case "addrof": case "aref": case "un": case "inc": if( X != null ) yield return X; break;
			case "bin": if( Left != null ) yield return Left; if( Right != null ) yield return Right; break;
			case "&&": case "||": foreach( SNode n in Xs ) yield return n; break;
			case "cond": if( C != null ) yield return C; if( CA != null ) yield return CA; if( CB != null ) yield return CB; break;
			case "nat": case "call": foreach( SNode n in Args ) if( n != null ) yield return n; break;
			case "set": if( Lhs != null ) yield return Lhs; if( Rhs != null ) yield return Rhs; break;
			}
		}
	}

	class SBase {
		public string Kind;				// g, l, p
		public int A;
		public SLocal V;
		public int K; public SFunc Fn;
	}

	class SLocal {
		public int Off, Size;
		public bool? IsArray;
		public int Bounds;
		public SFunc Fn;
		public string Name;
		public bool Arr { get { return IsArray == true || Size > 1; } }
	}

	class SParam {
		public int K;
		public string Kind = "value";	// value, ref, array
		public bool Written;
		public string Name;
	}

	class SFunc {
		public int Addr, I0, I1;
		public bool IsPublic;
		public string Name;
		public List<SParam> Params = new List<SParam>();
		public bool ResultUsed, Returns;
		public int Calls;
		public List<SLocal> Locals = new List<SLocal>();
		public List<SStmt> Body;
		public SmallDecompileError Error;
	}

	class SNat {
		public int Index;
		public string Engine, Name;
		public SmallNative Decl;
		public int MaxArgs;
	}

	class SRole {
		public int Addr;
		public bool Scalar, Base, Rows, Arg, Written, Ref;
		public int Bounds, Bounds2, Init;
	}

	class SCase {
		public List<int> Values;
		public bool IsDefault;
		public List<SStmt> Body;
	}

	class SStmt {
		public string T;
		public SNode X;					// expr, return, exit, switch
		public int? Addr;
		public int? LineAddr, Addr2;	// A loop's own line marker (a do's comes before its body); a do's "while" marker
		public SLocal V;				// decl
		public SNode InitExpr, InitFill;	// decl: = x, or filled with x
		public int InitCopy = -1, InitBytes;	// decl: copied from initial data
		public bool HasFill;
		public List<SStmt> Body, Then, Else;
		public SNode C;
		public bool Forever, Last;
		public List<SStmt> ForInit;
		public List<SNode> Incr;
		public List<SCase> Cases;
#if LMTOOLS
		public bool HasInit { get { return InitExpr != null || HasFill || InitCopy >= 0; } }
#endif
	}

	class SFrame {
		public int Fsp;
		public List<SLocal> Locals = new List<SLocal>();
	}

	class SCtx {
		public SFunc Fn;
		public SFrame Frame;
		public int? Brk, Cont;
		public bool Body;
		public int FnEnd;

		public SCtx Sub() {
			SCtx c = (SCtx)MemberwiseClone();
			c.Frame = new SFrame { Fsp = Frame.Fsp, Locals = new List<SLocal>( Frame.Locals ) };
			return c;
		}
	}

	class SMachine {
		public SNode Pri, Alt;
		public List<SNode> Stk = new List<SNode>(), Pending = new List<SNode>();
		public int? Cleanup, Bounds;
		public SStmt DeclPending;
		public SFrame Frame;
		public SFunc Fn;
		public SNode LastN;				// M.last.n
		public bool HasLast;
		public SNode LastIncN; public int LastIncAt; public bool HasLastInc;
		public int Addr;
		public int? StmtAddr;
		public int OutMark = -1;		// Out.Count and PRI when the statement's line marker was passed (-1: not at one)
		public SNode PriMark, PriPrev;	// PriPrev: PRI before the last instruction run
		public bool KeepConst;
		public int ShortCall;
	}

	class SRun {
		public int I;
		public string Kind;				// ctl, branch, end
		public SNode Cond;
	}

	class SObj {
		public int Addr, Size;
		public string Kind;				// scalar, array, array2, literal, initdata
		public string Str, Name;
		public int D0, D1;
		public bool Ragged, Written;
		public List<int> Starts, Sizes;
		public List<string> Strs;
	}

	class SmallDecompileResult {
		public string Source;
		public List<string> Errors = new List<string>(), Warnings = new List<string>();
		public int Functions, Failed, Natives, Globals, ShortCalls;
		public int Lines, LinesPlaced;		// Source lines with statements on them, and how many the rebuilt source has them on
		public List<int> LinesMissed = new List<int>();
		public bool OneInclude;				// Too little room above the first statement: the library comes in by ALL_INCLUDE
	}

	class SmallDecompiler {
		static readonly HashSet<int> _COND = new HashSet<int> { AmxOp.JZER, AmxOp.JNZ, AmxOp.JEQ, AmxOp.JNEQ, AmxOp.JSLESS, AmxOp.JSLEQ, AmxOp.JSGRTR,
			AmxOp.JSGEQ, AmxOp.JLESS, AmxOp.JLEQ, AmxOp.JGRTR, AmxOp.JGEQ };
		static readonly HashSet<int> _CONTROL = new HashSet<int> { AmxOp.JUMP, AmxOp.SWITCH, AmxOp.RETN, AmxOp.RET, AmxOp.HALT, AmxOp.CASETBL, AmxOp.PROC,
			AmxOp.JUMP_PRI, AmxOp.CALL_PRI, AmxOp.SYSREQ_PRI, AmxOp.JREL, AmxOp.LINE };
		// Instructions that use the value in PRI (so a value computed before them is consumed)...
		static readonly HashSet<string> _READS_PRI = new HashSet<string>( ("push.pri stor.pri stor.s.pri sref.pri sref.s.pri stor.i strb.i move.alt xchg swap.pri " +
			"jzer jnz jeq jneq jless jleq jgrtr jgeq jsless jsleq jsgrtr jsgeq shl shr sshr shl.c.pri shr.c.pri smul sdiv sdiv.alt umul udiv udiv.alt " +
			"add sub sub.alt and or xor not neg invert add.c smul.c eq neq less leq grtr geq sless sleq sgrtr sgeq eq.c.pri inc.pri dec.pri load.i " +
			"lodb.i lidx lidx.b idxaddr idxaddr.b bounds switch retn ret halt align.pri sysreq.pri call.pri jump.pri push.r fill movs cmps inc.i dec.i " +
			"sctrl sign.pri").Split( ' ' ) );
		internal static readonly Dictionary<string, string> MIRROR = new Dictionary<string, string> {
			{ "<", ">" }, { "<=", ">=" }, { ">", "<" }, { ">=", "<=" }, { "==", "==" }, { "!=", "!=" }, { "+", "+" }, { "*", "*" }, { "&", "&" }, { "|", "|" }, { "^", "^" } };
		static readonly Dictionary<string, string> _NEG = new Dictionary<string, string> {
			{ "==", "!=" }, { "!=", "==" }, { "<", ">=" }, { "<=", ">" }, { ">", "<=" }, { ">=", "<" } };
		// Small's precedence (sc3.c hier12 .. hier3), not C's: & ^ | bind tighter than the comparisons, and the
		// relational operators tighter than == and !=...
		internal static readonly Dictionary<string, int> PREC = new Dictionary<string, int> {
			{ "||", 3 }, { "&&", 4 }, { "==", 5 }, { "!=", 5 }, { "<", 6 }, { "<=", 6 }, { ">", 6 }, { ">=", 6 }, { "|", 7 }, { "^", 8 }, { "&", 9 },
			{ "<<", 10 }, { ">>", 10 }, { ">>>", 10 }, { "+", 11 }, { "-", 11 }, { "*", 12 }, { "/", 12 }, { "%", 12 } };
		// Small's reserved words and the constants it predefines (importer.js KEYWORDS + true, false, this)...
		internal static readonly HashSet<string> KEYWORDS = new HashSet<string>( ("if else switch case default for while do return break continue goto new " +
			"static const enum public stock forward native sizeof defined sleep exit assert operator char tagof true false this").Split( ' ' ) );
		// The game's callbacks' parameters (gen.js CALLBACKS)...
		internal static readonly Dictionary<string, string[]> CALLBACKS = new Dictionary<string, string[]> {
			{ "OnInit", new[] { "this" } }, { "Work", new[] { "this" } }, { "OnEnd", new[] { "this" } },
			{ "OnEvent", new[] { "this", "nWhichEvent", "nEventData1", "nEventData2", "nEventData3" } } };
		// The natives that find a handle by name (importer.js FINDERS)...
		internal static readonly HashSet<string> FINDERS = new HashSet<string>( ("E_Find Bot_Find Door_Find Particle_Find ME_Find E_AlarmNetFind E_SpawnNetFind " +
			"CamAnim_GetHandle FX_Explosion_Find Audio_GetSFXHandle Movie_GetHandle MeshRes_Load E_FindInWorld E_FindOutWorld Vehicle_Find AnimRes_Load " +
			"Tack_Find BTI_AcquireBTI").Split( ' ' ) );

		internal AmxImage Img;
		internal SmallDecls Decls;
		internal string Name;
		internal List<AmxIns> Ins;
		Dictionary<int, int> _At = new Dictionary<int, int>();
		internal int CodeEnd;
		internal int[] Data;
		int _nSeq;
		internal List<string> Warnings = new List<string>();
		int _nShortCalls;
		internal Dictionary<int, SRole> Roles = new Dictionary<int, SRole>();
		Dictionary<int, List<int>> _Back = new Dictionary<int, List<int>>();
		internal List<SNat> Nats;
		internal List<SFunc> Fns = new List<SFunc>();
		Dictionary<int, SFunc> _FnAt = new Dictionary<int, SFunc>();
		internal List<SObj> Objs;

		static SNode _Num( int v ) { return new SNode { T = "num", V = v }; }
#if LMTOOLS
		static bool _IsNum( SNode n ) { return n != null && n.T == "num"; }
#endif
		static bool _IsNum( SNode n, int v ) { return n != null && n.T == "num" && n.V == v; }

		public static SmallDecompileResult Decompile( byte[] a, SmallDecls Decls, string sName ) {
			return new SmallDecompiler( AmxImage.Read( a ), Decls, sName ).Run();
		}

		SmallDecompiler( AmxImage I, SmallDecls D, string sName ) {
			Img = I;
			Decls = D;
			Name = sName;
			Ins = I.Disassemble();
			for( int i = 0; i < Ins.Count; i++ ) {
				_At[Ins[i].A] = i;
			}
			CodeEnd = I.Code.Length * 4;
			Data = I.Data;
			// Backward (or self) jumps by target, for loop heads...
			for( int i = 0; i < Ins.Count; i++ ) {
				AmxIns x = Ins[i];
				if( x.Op == AmxOp.JUMP && x.P[0] <= x.A ) {
					List<int> l;
					if( !_Back.TryGetValue( x.P[0], out l ) ) {
						_Back[x.P[0]] = l = new List<int>();
					}
					l.Add( i );
				}
			}
			Nats = I.Natives.Select( (n, k) => {
				SmallNative d;
				D.ByEngine.TryGetValue( n.Name, out d );
				return new SNat { Index = k, Engine = n.Name, Name = d != null ? d.Name : n.Name, Decl = d };
			} ).ToList();
			Dictionary<int, string> Pubs = new Dictionary<int, string>();
			foreach( AmxName p in I.Publics ) {
				if( !Pubs.ContainsKey( p.Address ) ) {
					Pubs[p.Address] = p.Name;
				} else {
					Pubs[p.Address] = p.Name;		// (a Map keeps the last)
				}
			}
			for( int i = 0; i < Ins.Count; i++ ) {
				if( Ins[i].Op == AmxOp.PROC ) {
					string s;
					bool bPub = Pubs.TryGetValue( Ins[i].A, out s );
					Fns.Add( new SFunc { Addr = Ins[i].A, I0 = i, IsPublic = bPub, Name = bPub ? s : null } );
				}
			}
			for( int k = 0; k < Fns.Count; k++ ) {
				Fns[k].I1 = k + 1 < Fns.Count ? Fns[k + 1].I0 : Ins.Count;
			}
			foreach( SFunc f in Fns ) {
				_FnAt[f.Addr] = f;
			}
			foreach( AmxName p in I.Publics ) {
				if( !_FnAt.ContainsKey( p.Address ) ) {
					throw new SmallDecompileError( "Public function " + p.Name + " does not start with proc", p.Address );
				}
			}
		}

		AmxIns _Ins( int i ) { return i >= 0 && i < Ins.Count ? Ins[i] : null; }

		// The source line of the "line" marker at an address (the compiler puts one before each statement, with the line
		// its first word was on), or 0 when there is none there...
		internal int LineAt( int? nAddr ) {
			int i;
			if( nAddr == null || !_At.TryGetValue( nAddr.Value, out i ) || Ins[i].Op != AmxOp.LINE || Ins[i].P[1] != 0 ) {
				return 0;
			}
			return Ins[i].P[0];
		}

		// The lines the script's statements started on: every "line" marker's...
		internal HashSet<int> MarkedLines() {
			return new HashSet<int>( Ins.Where( x => x.Op == AmxOp.LINE && x.P[1] == 0 ).Select( x => x.P[0] ) );
		}

		int _Idx( int nAddr ) {
			if( nAddr == CodeEnd ) {
				return Ins.Count;
			}
			int i;
			if( !_At.TryGetValue( nAddr, out i ) ) {
				throw new SmallDecompileError( "Jump into the middle of an instruction", nAddr );
			}
			return i;
		}

		int? _AtOrNull( int nAddr ) {
			int i;
			return _At.TryGetValue( nAddr, out i ) ? i : (int?)null;
		}

		SRole _Role( int a ) {
			SRole r;
			if( !Roles.TryGetValue( a, out r ) ) {
				Roles[a] = r = new SRole { Addr = a };
			}
			return r;
		}

		internal void Warn( string s ) {
			if( Warnings.Count < 50 ) {
				Warnings.Add( s );
			}
		}

		// ── nodes
		SNode _Mk( SMachine M, SNode n, params SNode[] aKids ) {
			n.Seq = ++_nSeq;
			if( !n.Imp ) {
				n.Imp = aKids.Any( k => k != null && k.Imp );
			}
			foreach( SNode k in aKids ) {
				if( k == null ) {
					continue;
				}
				int p = M.Pending.IndexOf( k );
				if( p >= 0 ) {
					M.Pending.RemoveAt( p );
				}
				if( k.T == "call" ) {
					k.Fn.ResultUsed = true;
				}
			}
			if( n.Imp ) {
				M.Pending.Add( n );
			}
			return n;
		}

		SParam _Param( SFunc fn, int k ) {
			while( fn.Params.Count <= k ) {
				fn.Params.Add( new SParam { K = fn.Params.Count } );
			}
			return fn.Params[k];
		}

		SNode _GCell( int a ) {
			_Role( a ).Scalar = true;
			return new SNode { T = "g", A = a };
		}

		SNode _FVar( int nOff, SMachine M ) {
			if( nOff >= 12 ) {
				int k = (nOff - 12) >> 2;
				_Param( M.Fn, k );
				return new SNode { T = "p", K = k, Fn = M.Fn };
			}
			if( nOff >= 0 ) {
				throw new SmallDecompileError( "Reads the function frame directly (offset " + nOff + ")", M.Addr );
			}
			SLocal L = _Local( nOff, M );
			if( L.IsArray == true || L.Size > 1 ) {
				return new SNode { T = "idx", Base = new SBase { Kind = "l", V = L }, I = _Num( (nOff - L.Off) >> 2 ) };
			}
			return new SNode { T = "l", L = L };
		}

		SLocal _Local( int nOff, SMachine M ) {
			List<SLocal> ls = M.Frame.Locals;
			for( int j = ls.Count - 1; j >= 0; j-- ) {
				SLocal L = ls[j];
				if( nOff >= L.Off && nOff < L.Off + L.Size * 4 ) {
					return L;
				}
			}
			throw new SmallDecompileError( "Uses a local variable that was never declared (frame offset " + nOff + ")", M.Addr );
		}

		static SNode _AddrOf( SNode x ) { return new SNode { T = "addrof", X = x }; }

		SNode _Deref( SNode n, SMachine M ) {
			if( n == null ) {
				throw new SmallDecompileError( "Reads memory through an unknown address", M.Addr );
			}
			if( n.T == "addrof" ) {
				return n.X;
			}
			if( n.T == "num" ) {
				// A global array's element with a constant index ("const.pri a [; add.c 4k]" then load.i or stor.i): the
				// compiler reads and writes a plain variable directly...
				int nBase = n.Lea ?? n.V;
				if( nBase > n.V || ((n.V - nBase) & 3) != 0 ) {
					nBase = n.V;
				}
				_Role( nBase ).Base = true;
				return new SNode { T = "g", A = n.V, EBase = nBase };
			}
			if( n.T == "p" ) {
				SParam P = _Param( n.Fn, n.K );
				if( P.Kind == "value" ) {
					P.Kind = "ref";
				}
				return new SNode { T = "pref", K = n.K, Fn = n.Fn };
			}
			if( n.T == "row" ) {
				return new SNode { T = "idx2", Arr = n.X, J = _Num( 0 ) };
			}
			throw new SmallDecompileError( "Reads memory through a computed address", M.Addr );
		}

		SNode _Index( SNode bse, SNode i, SMachine M ) {
			int? b = M.Bounds;
			M.Bounds = null;
			if( bse == null ) {
				throw new SmallDecompileError( "Indexes an unknown array", M.Addr );
			}
			if( bse.T == "num" ) {
				SRole r = _Role( bse.V );
				r.Base = true;
				if( b != null ) {
					r.Bounds = Math.Max( r.Bounds, b.Value );
				}
				return new SNode { T = "idx", Base = new SBase { Kind = "g", A = bse.V }, I = i };
			}
			if( bse.T == "addrof" && bse.X.T == "l" ) {
				SLocal L = bse.X.L;
				L.IsArray = true;
				if( b != null ) {
					L.Bounds = Math.Max( L.Bounds, b.Value );
				}
				return new SNode { T = "idx", Base = new SBase { Kind = "l", V = L }, I = i };
			}
			if( bse.T == "addrof" && bse.X.T == "idx" && bse.X.Base.Kind == "l" && _IsNum( bse.X.I, 0 ) ) {
				SLocal L = bse.X.Base.V;
				L.IsArray = true;
				if( b != null ) {
					L.Bounds = Math.Max( L.Bounds, b.Value );
				}
				return new SNode { T = "idx", Base = new SBase { Kind = "l", V = L }, I = i };
			}
			if( bse.T == "p" ) {
				_Param( bse.Fn, bse.K ).Kind = "array";
				return new SNode { T = "idx", Base = new SBase { Kind = "p", K = bse.K, Fn = bse.Fn }, I = i };
			}
			if( bse.T == "row" ) {
				if( b != null && bse.X.Base.Kind == "g" ) {
					SRole r = _Role( bse.X.Base.A );
					r.Bounds2 = Math.Max( r.Bounds2, b.Value );
				}
				return new SNode { T = "idx2", Arr = bse.X, J = i };
			}
			throw new SmallDecompileError( "Indexes a computed address", M.Addr );
		}

		// The condition under which a conditional jump is taken...
		SNode _BranchCond( AmxIns x, SMachine M ) {
			SNode pri = M.Pri, alt = M.Alt;
			Func<SNode, SNode> Need = n => {
				if( n == null ) {
					throw new SmallDecompileError( "Tests a value that was never computed", x.A );
				}
				return n;
			};
			SNode n2;
			switch( x.Op ) {
			case AmxOp.JZER:
				n2 = new SNode { T = "un", Op = "!", X = Need( pri ) };
				return _Mk( M, n2, pri );
			case AmxOp.JNZ:
				return Need( pri );
			case AmxOp.JEQ: n2 = new SNode { T = "bin", Op = "==", Left = Need( alt ), Right = Need( pri ) }; break;
			case AmxOp.JNEQ: n2 = new SNode { T = "bin", Op = "!=", Left = Need( alt ), Right = Need( pri ) }; break;
			case AmxOp.JSLESS: n2 = new SNode { T = "bin", Op = "<", Left = Need( pri ), Right = Need( alt ) }; break;
			case AmxOp.JSLEQ: n2 = new SNode { T = "bin", Op = "<=", Left = Need( pri ), Right = Need( alt ) }; break;
			case AmxOp.JSGRTR: n2 = new SNode { T = "bin", Op = ">", Left = Need( pri ), Right = Need( alt ) }; break;
			case AmxOp.JSGEQ: n2 = new SNode { T = "bin", Op = ">=", Left = Need( pri ), Right = Need( alt ) }; break;
			default:
				throw new SmallDecompileError( "Unsigned comparison (" + x.Name + ") has no Small source form", x.A );
			}
			return _Mk( M, n2, n2.Left, n2.Right );
		}

		SNode _Negate( SNode c, SMachine M ) {
			if( c.T == "un" && c.Op == "!" ) {
				int p = M.Pending.IndexOf( c );
				if( p >= 0 ) {
					M.Pending.RemoveAt( p );
					if( c.X.Imp ) {
						M.Pending.Add( c.X );
					}
				}
				return c.X;
			}
			if( c.T == "bin" && _NEG.ContainsKey( c.Op ) ) {
				c.Op = _NEG[c.Op];
				return c;
			}
			return _Mk( M, new SNode { T = "un", Op = "!", X = c }, c );
		}

		// ── one data instruction on the symbolic machine
		void _Step( AmxIns x, SMachine M ) {
			int p = x.P.Length > 0 ? x.P[0] : 0;
			M.Addr = x.A;
			Func<string, SNode, SNode, SNode> Bin = ( op, l, r ) => {
				if( l == null || r == null ) {
					throw new SmallDecompileError( "Arithmetic on a value that was never computed", x.A );
				}
				if( l.T == "num" && r.T == "num" && !M.KeepConst ) {
					int a = l.V, b = r.V;
					switch( op ) {
					case "+": return new SNode { T = "num", V = unchecked(a + b), Lea = l.Lea ?? a };
					case "-": return _Num( unchecked(a - b) );
					case "*": return _Num( unchecked(a * b) );
					case "&": return _Num( a & b );
					case "|": return _Num( a | b );
					case "^": return _Num( a ^ b );
					case "<<": return _Num( a << b );
					}
				}
				if( op == "+" && l.T == "addrof" && r.T == "num" && l.X.T == "idx" && l.X.I.T == "num" && (r.V & 3) == 0 ) {
					SNode c = l.X.Clone();
					c.I = _Num( l.X.I.V + (r.V >> 2) );
					return _AddrOf( c );
				}
				if( op == "+" && l.T == "row" && r.T == "num" && (r.V & 3) == 0 ) {
					return _AddrOf( new SNode { T = "idx2", Arr = l.X, J = _Num( r.V >> 2 ) } );
				}
				return _Mk( M, new SNode { T = "bin", Op = op, Left = l, Right = r }, l, r );
			};
			Func<string, SNode, SNode> Un = ( op, a ) => {
				if( a == null ) {
					throw new SmallDecompileError( "Operator on a value that was never computed", x.A );
				}
				if( op == "-" && a.T == "num" ) {
					return _Num( unchecked(-a.V) );
				}
				return _Mk( M, new SNode { T = "un", Op = op, X = a }, a );
			};
			Action<SNode> Push = n => {
				if( n == null ) {
					throw new SmallDecompileError( "Pushes a value that was never computed", x.A );
				}
				M.Stk.Add( n );
			};
			Func<SNode> Pop = () => {
				if( M.Stk.Count == 0 ) {
					throw new SmallDecompileError( "Pops more than was pushed", x.A );
				}
				SNode n = M.Stk[M.Stk.Count - 1];
				M.Stk.RemoveAt( M.Stk.Count - 1 );
				return n;
			};
			switch( x.Op ) {
			case AmxOp.LOAD_PRI: M.Pri = _GCell( p ); M.LastN = M.Pri; M.HasLast = true; break;
			case AmxOp.LOAD_ALT: M.Alt = _GCell( p ); break;
			case AmxOp.LOAD_S_PRI: M.Pri = _FVar( p, M ); M.LastN = M.Pri; M.HasLast = true; break;
			case AmxOp.LOAD_S_ALT: M.Alt = _FVar( p, M ); break;
			case AmxOp.LREF_S_PRI: M.Pri = _Deref( _FVar( p, M ), M ); break;
			case AmxOp.LREF_S_ALT: M.Alt = _Deref( _FVar( p, M ), M ); break;
			case AmxOp.LOAD_I: M.Pri = _Deref( M.Pri, M ); M.LastN = M.Pri; M.HasLast = true; break;
			case AmxOp.CONST_PRI: M.Pri = _Num( p ); break;
			case AmxOp.CONST_ALT: M.Alt = _Num( p ); break;
			case AmxOp.ADDR_PRI: M.Pri = _AddrOf( _FVar( p, M ) ); break;
			case AmxOp.ADDR_ALT: M.Alt = _AddrOf( _FVar( p, M ) ); break;
			case AmxOp.ZERO_PRI: M.Pri = _Num( 0 ); break;
			case AmxOp.ZERO_ALT: M.Alt = _Num( 0 ); break;
			case AmxOp.STOR_PRI: M.Pri = _Store( _GCell( p ), M.Pri, M ); break;
			case AmxOp.STOR_ALT: _Store( _GCell( p ), M.Alt, M ); break;
			case AmxOp.STOR_S_PRI: M.Pri = _StoreFrame( p, M.Pri, M ); break;
			case AmxOp.STOR_S_ALT: _StoreFrame( p, M.Alt, M ); break;
			case AmxOp.SREF_S_PRI: M.Pri = _Store( _Deref( _FVar( p, M ), M ), M.Pri, M ); break;
			case AmxOp.SREF_S_ALT: _Store( _Deref( _FVar( p, M ), M ), M.Alt, M ); break;
			case AmxOp.STOR_I: M.Pri = _Store( _Deref( M.Alt, M ), M.Pri, M ); break;
			case AmxOp.ZERO: _Store( _GCell( p ), _Num( 0 ), M ); break;
			case AmxOp.ZERO_S: _StoreFrame( p, _Num( 0 ), M ); break;
			case AmxOp.LIDX: M.Pri = _Index( M.Alt, M.Pri, M ); M.LastN = M.Pri; M.HasLast = true; break;
			case AmxOp.IDXADDR: M.Pri = _AddrOf( _Index( M.Alt, M.Pri, M ) ); break;
			case AmxOp.BOUNDS: M.Bounds = p; break;		// this compiler checks index <= length, so the operand is the array length
			case AmxOp.MOVE_PRI: M.Pri = M.Alt; break;
			case AmxOp.MOVE_ALT: M.Alt = M.Pri; break;
			case AmxOp.XCHG: { SNode t = M.Pri; M.Pri = M.Alt; M.Alt = t; break; }
			case AmxOp.PUSH_PRI: Push( M.Pri ); break;
			case AmxOp.PUSH_ALT: Push( M.Alt ); break;
			case AmxOp.PUSH_C: Push( _Num( p ) ); break;
			case AmxOp.PUSH: Push( _GCell( p ) ); break;
			case AmxOp.PUSH_S: Push( _FVar( p, M ) ); break;
			case AmxOp.PUSHADDR: Push( _AddrOf( _FVar( p, M ) ) ); break;
			case AmxOp.POP_PRI: M.Pri = Pop(); break;
			case AmxOp.POP_ALT: M.Alt = Pop(); break;
			case AmxOp.SWAP_PRI: { SNode t = Pop(); Push( M.Pri ); M.Pri = t; break; }
			case AmxOp.SWAP_ALT: { SNode t = Pop(); Push( M.Alt ); M.Alt = t; break; }
			case AmxOp.STACK:
				if( M.Cleanup == p ) {
					M.Cleanup = null;
					break;
				}
				throw new SmallDecompileError( "Unexpected stack adjustment", x.A );
			case AmxOp.SYSREQ_C: _CallNative( p, M, x ); break;
			case AmxOp.CALL: _CallUser( p, M, x ); break;
			case AmxOp.ADD:
				if( M.Alt != null && M.Alt.T == "addrof" && M.Alt.X.T == "idx" && M.Pri == M.Alt.X ) {
					// a[i]: a row of a two-dimensional array...
					SNode X = M.Alt.X;
					if( X.Base.Kind == "g" ) {
						_Role( X.Base.A ).Rows = true;
					} else {
						throw new SmallDecompileError( "Two-dimensional local arrays are not supported", x.A );
					}
					M.Pri = new SNode { T = "row", X = X, Imp = X.Imp };
					break;
				}
				if( M.Alt != null && M.Alt.T == "num" && M.Pri != null && M.Pri.T == "g" && M.Pri.A == M.Alt.V ) {
					_Role( M.Alt.V ).Rows = true;
					M.Pri = new SNode { T = "row", X = M.Pri };
					break;
				}	// a[k] row, constant k
				M.Pri = Bin( "+", M.Alt, M.Pri );
				break;
			case AmxOp.SUB: M.Pri = Bin( "-", M.Pri, M.Alt ); break;
			case AmxOp.SUB_ALT: M.Pri = Bin( "-", M.Alt, M.Pri ); break;
			case AmxOp.SMUL: M.Pri = Bin( "*", M.Alt, M.Pri ); break;
			case AmxOp.SDIV: {
				SNode a = M.Pri, b = M.Alt;
				M.KeepConst = true;
				M.Pri = Bin( "/", a, b );
				M.Alt = Bin( "%", a, b );
				M.KeepConst = false;
				_DropPending( M, M.Alt );
				break;
			}
			case AmxOp.SDIV_ALT: {
				SNode a = M.Alt, b = M.Pri;
				M.KeepConst = true;
				M.Pri = Bin( "/", a, b );
				M.Alt = Bin( "%", a, b );
				M.KeepConst = false;
				_DropPending( M, M.Alt );
				break;
			}
			case AmxOp.AND: M.Pri = Bin( "&", M.Alt, M.Pri ); break;
			case AmxOp.OR: M.Pri = Bin( "|", M.Alt, M.Pri ); break;
			case AmxOp.XOR: M.Pri = Bin( "^", M.Alt, M.Pri ); break;
			case AmxOp.SHL: M.Pri = Bin( "<<", M.Pri, M.Alt ); break;
			case AmxOp.SHR: M.Pri = Bin( ">>>", M.Pri, M.Alt ); break;
			case AmxOp.SSHR: M.Pri = Bin( ">>", M.Pri, M.Alt ); break;
			case AmxOp.SHL_C_PRI: M.Pri = Bin( "<<", M.Pri, _Num( p ) ); break;
			case AmxOp.SHL_C_ALT: M.Alt = Bin( "<<", M.Alt, _Num( p ) ); break;
			case AmxOp.SHR_C_PRI: M.Pri = Bin( ">>>", M.Pri, _Num( p ) ); break;
			case AmxOp.SHR_C_ALT: M.Alt = Bin( ">>>", M.Alt, _Num( p ) ); break;
			case AmxOp.NOT: M.Pri = Un( "!", M.Pri ); break;
			case AmxOp.NEG: M.Pri = Un( "-", M.Pri ); break;
			case AmxOp.INVERT: M.Pri = Un( "~", M.Pri ); break;
			case AmxOp.ADD_C: M.Pri = Bin( "+", M.Pri, _Num( p ) ); break;
			case AmxOp.SMUL_C: M.Pri = Bin( "*", M.Pri, _Num( p ) ); break;
			case AmxOp.INC_PRI: M.Pri = Bin( "+", M.Pri, _Num( 1 ) ); break;
			case AmxOp.DEC_PRI: M.Pri = Bin( "-", M.Pri, _Num( 1 ) ); break;
			case AmxOp.INC_ALT: M.Alt = Bin( "+", M.Alt, _Num( 1 ) ); break;
			case AmxOp.DEC_ALT: M.Alt = Bin( "-", M.Alt, _Num( 1 ) ); break;
			case AmxOp.EQ: M.Pri = Bin( "==", M.Alt, M.Pri ); break;
			case AmxOp.NEQ: M.Pri = Bin( "!=", M.Alt, M.Pri ); break;
			case AmxOp.SLESS: M.Pri = Bin( "<", M.Pri, M.Alt ); break;
			case AmxOp.SLEQ: M.Pri = Bin( "<=", M.Pri, M.Alt ); break;
			case AmxOp.SGRTR: M.Pri = Bin( ">", M.Pri, M.Alt ); break;
			case AmxOp.SGEQ: M.Pri = Bin( ">=", M.Pri, M.Alt ); break;
			case AmxOp.EQ_C_PRI: M.Pri = Bin( "==", M.Pri, _Num( p ) ); break;
			case AmxOp.EQ_C_ALT: M.Pri = Bin( "==", M.Alt, _Num( p ) ); break;
			case AmxOp.INC: _IncDec( _GCell( p ), "++", M, x ); break;
			case AmxOp.DEC: _IncDec( _GCell( p ), "--", M, x ); break;
			case AmxOp.INC_S: _IncDec( _FVar( p, M ), "++", M, x ); break;
			case AmxOp.DEC_S: _IncDec( _FVar( p, M ), "--", M, x ); break;
			case AmxOp.INC_I: _IncDec( _Deref( M.Pri, M ), "++", M, x ); break;
			case AmxOp.DEC_I: _IncDec( _Deref( M.Pri, M ), "--", M, x ); break;
			case AmxOp.FILL: {
				SStmt d = M.DeclPending;
				if( d != null && M.Alt != null && M.Alt.T == "addrof" && _SameVar( M.Alt.X, d.V ) ) {
					d.V.IsArray = true;
					d.InitFill = M.Pri;
					d.HasFill = true;
					d.InitExpr = null;
					M.DeclPending = null;
					break;
				}
				throw new SmallDecompileError( "Fills memory outside a declaration", x.A );
			}
			case AmxOp.MOVS: {
				SStmt d = M.DeclPending;
				if( d != null && M.Alt != null && M.Alt.T == "addrof" && _SameVar( M.Alt.X, d.V ) && M.Pri != null && M.Pri.T == "num" ) {
					d.V.IsArray = true;
					d.InitCopy = M.Pri.V;
					d.InitBytes = p;
					d.InitExpr = null;
					SRole r = _Role( M.Pri.V );
					r.Init = Math.Max( r.Init, p );
					M.DeclPending = null;
					break;
				}
				if( M.Alt != null && M.Pri != null ) {
					SNode dst = _ArrayRef( M.Alt, M ), src = _ArrayRef( M.Pri, M );
					M.Pri = _Mk( M, new SNode { T = "set", Lhs = dst, Rhs = src, Imp = true, Copy = p }, dst, src );
					break;
				}
				throw new SmallDecompileError( "Copies memory between unknown addresses", x.A );
			}
			default:
				throw new SmallDecompileError( "Instruction " + x.Name + " is not supported", x.A );
			}
		}

		bool _SameVar( SNode n, SLocal L ) {
			return n != null && ((n.T == "l" && n.L == L) || (n.T == "idx" && n.Base.Kind == "l" && n.Base.V == L && _IsNum( n.I, 0 )));
		}

		void _DropPending( SMachine M, SNode n ) {
			int k = M.Pending.IndexOf( n );
			if( k >= 0 ) {
				M.Pending.RemoveAt( k );
			}
		}

		SNode _ArrayRef( SNode n, SMachine M ) {
			if( n.T == "num" ) {
				SRole r = _Role( n.V );
				r.Arg = true;
				r.Written = true;
				return new SNode { T = "gaddr", A = n.V };
			}
			if( n.T == "addrof" ) {
				return n.X.T == "idx" && _IsNum( n.X.I, 0 ) && n.X.Base.Kind == "l" ? new SNode { T = "l", L = n.X.Base.V } : n.X;
			}
			if( n.T == "p" ) {
				_Param( n.Fn, n.K ).Kind = "array";
				return n;
			}
			throw new SmallDecompileError( "Copies an array from a computed address", M.Addr );
		}

		SNode _Store( SNode lhs, SNode rhs, SMachine M ) {
			if( rhs == null ) {
				throw new SmallDecompileError( "Stores a value that was never computed", M.Addr );
			}
			if( lhs.T == "g" ) {
				_Role( lhs.EBase ?? lhs.A ).Written = true;
			}
			if( lhs.T == "pref" || (lhs.T == "idx" && lhs.Base.Kind == "p") ) {
				_Param( M.Fn, lhs.T == "pref" ? lhs.K : lhs.Base.K ).Written = true;
			}
			return _Mk( M, new SNode { T = "set", Lhs = lhs, Rhs = rhs, Imp = true }, lhs, rhs );
		}

		SNode _StoreFrame( int nOff, SNode rhs, SMachine M ) {
			SStmt d = M.DeclPending;
			if( d != null && d.V.Off == nOff && d.V.Size == 1 && M.Stk.Count == 0 ) {
				if( rhs == null ) {
					throw new SmallDecompileError( "Initialises a variable with a value that was never computed", M.Addr );
				}
				if( rhs.T == "call" ) {
					rhs.Fn.ResultUsed = true;
				}
				_DropPending( M, rhs );
				d.InitExpr = _IsNum( rhs, 0 ) ? null : rhs;
				d.V.IsArray = false;
				M.DeclPending = null;
				return rhs;
			}
			return _Store( _FVar( nOff, M ), rhs, M );
		}

		void _IncDec( SNode target, string op, SMachine M, AmxIns x ) {
			// x++ whose old value is used: "load x; inc x"...
			if( M.HasLast && M.Pri == M.LastN && _SameNode( M.Pri, target ) && !M.Pri.Imp ) {
				M.Pri = _Mk( M, new SNode { T = "inc", X = target, Op = op, Post = true, Imp = true }, M.Pri );
				return;
			}
			SNode n = _Mk( M, new SNode { T = "inc", X = target, Op = op, Post = false, Imp = true }, target );
			M.LastIncN = n;
			M.LastIncAt = x.A;
			M.HasLastInc = true;
		}

		internal bool _SameNode( SNode a, SNode b ) {
			if( a == b ) {
				return true;
			}
			if( a == null || b == null || a.T != b.T ) {
				return false;
			}
			switch( a.T ) {
			case "g": return a.A == b.A;
			case "l": return a.L == b.L;
			case "p": case "pref": return a.K == b.K && a.Fn == b.Fn;
			case "num": return a.V == b.V;
			case "idx":
				return a.Base.Kind == b.Base.Kind && a.Base.A == b.Base.A && a.Base.V == b.Base.V && a.Base.K == b.Base.K
					&& _SameNode( a.I, b.I ) && !a.I.Imp;
			}
			return false;
		}

		// declared: how many arguments the include gives a native.  Some scripts in the GameCube master file were built
		// by a compiler that counted an argument it did not push; the call then has the arguments the include declares,
		// and the stack clean-up after it still matches the count...
		List<SNode> _ArgList( SMachine M, AmxIns x, int? nDeclared, string sName ) {
			SNode cnt = null;
			if( M.Stk.Count > 0 ) {
				cnt = M.Stk[M.Stk.Count - 1];
				M.Stk.RemoveAt( M.Stk.Count - 1 );
			}
			if( cnt == null || cnt.T != "num" || (cnt.V & 3) != 0 ) {
				throw new SmallDecompileError( "Calls without an argument count", x.A );
			}
			int n = cnt.V >> 2;
			if( M.Stk.Count < n ) {
				if( nDeclared == null ) {
					throw new SmallDecompileError( "Calls with fewer pushed arguments than it says", x.A );
				}
				_nShortCalls++;
				M.ShortCall = n;
				n = Math.Min( nDeclared.Value, M.Stk.Count );
				List<SNode> Got = _Splice( M.Stk, n );
				while( Got.Count < nDeclared.Value ) {
					Got.Add( _Num( 0 ) );
				}
				return Got;
			}
			return _Splice( M.Stk, n );
		}

		// The last n off the stack, first argument first...
		static List<SNode> _Splice( List<SNode> Stk, int n ) {
			if( n < 0 ) {
				n = 0;
			}
			List<SNode> Got = Stk.GetRange( Stk.Count - n, n );
			Stk.RemoveRange( Stk.Count - n, n );
			Got.Reverse();
			return Got;
		}

		void _CallNative( int k, SMachine M, AmxIns x ) {
			if( k < 0 || k >= Nats.Count ) {
				throw new SmallDecompileError( "Calls native number " + k + ", which the file does not list", x.A );
			}
			SNat nat = Nats[k];
			int? nDecl = nat.Decl != null && !nat.Decl.Params.Any( q => q.Variadic ) ? nat.Decl.Params.Count : (int?)null;
			M.ShortCall = 0;
			List<SNode> args = _ArgList( M, x, nDecl, nat.Name );
			nat.MaxArgs = Math.Max( nat.MaxArgs, args.Count );
			List<SmallParam> ps = nat.Decl != null ? nat.Decl.Params : new List<SmallParam>();
			List<SNode> Out = new List<SNode>();
			for( int i = 0; i < args.Count; i++ ) {
				SNode a = args[i];
				SmallParam P = i < ps.Count ? ps[i] : null;
				if( P != null && (P.Array > 0 || P.Ref || P.Variadic) ) {
					Out.Add( _AddressArg( a, P.Array > 0 ? "array" : "ref", M, x ) );
					continue;
				}
				if( a.T == "addrof" ) {
					throw new SmallDecompileError( nat.Name + " gets an address where its include declares a value (argument " + (i + 1) + ")", x.A );
				}
				Out.Add( a );
			}
			M.Pri = _Mk( M, new SNode { T = "nat", Nat = nat, Args = Out, Imp = true }, args.ToArray() );
			M.Cleanup = (M.ShortCall != 0 ? M.ShortCall : args.Count) * 4 + 4;
		}

		void _CallUser( int nAddr, SMachine M, AmxIns x ) {
			SFunc fn;
			if( !_FnAt.TryGetValue( nAddr, out fn ) ) {
				throw new SmallDecompileError( "Calls code that is not a function", x.A );
			}
			List<SNode> args = _ArgList( M, x, null, null );
			fn.Calls++;
			for( int i = 0; i < args.Count; i++ ) {
				_Param( fn, i );
			}
			M.Pri = _Mk( M, new SNode { T = "call", Fn = fn, Args = args, Imp = true }, args.ToArray() );
		}

		// An argument passed by address: an array, a variable by reference, or an element of an array...
		SNode _AddressArg( SNode a, string sKind, SMachine M, AmxIns x ) {
			if( a.T == "num" ) {
				SRole r = _Role( a.V );
				if( sKind == "array" ) {
					r.Arg = true;
				} else {
					r.Ref = true;
				}
				return new SNode { T = "gaddr", A = a.V, Kind = sKind };
			}
			if( a.T == "addrof" ) {
				return new SNode { T = "aref", X = a.X, Kind = sKind };
			}
			if( a.T == "p" ) {
				SParam P = _Param( a.Fn, a.K );
				if( P.Kind == "value" ) {
					P.Kind = sKind;
				}
				return new SNode { T = "aref", X = a, Kind = sKind };
			}
			if( a.T == "row" ) {
				return new SNode { T = "aref", X = a, Kind = sKind };
			}
			throw new SmallDecompileError( "Passes a computed address as an array or reference", x.A );
		}

		// ── short-circuit && and ||, and ?: (the compiler always makes their 0/1 or value explicitly)
		int? _ShortCircuit( int k, int end, SMachine M ) {
			AmxIns x = Ins[k];
			int F = x.P[0];
			int? fiN = _AtOrNull( F );
			if( fiN == null || fiN.Value <= k + 1 || fiN.Value > end ) {
				return null;
			}
			int fi = fiN.Value;
			AmxIns a = _Ins( fi - 2 ), b = _Ins( fi - 1 ), c = _Ins( fi ), d = _Ins( fi + 1 );
			Func<AmxIns, bool> One = y => y != null && y.Op == AmxOp.CONST_PRI && y.P[0] == 1;
			Func<AmxIns, bool> Zero = y => y != null && (y.Op == AmxOp.ZERO_PRI || (y.Op == AmxOp.CONST_PRI && y.P[0] == 0));
			string sKind = null;
			if( One( a ) && b != null && b.Op == AmxOp.JUMP && Zero( c ) && d != null && b.P[0] == d.A ) {
				sKind = "&&";
			} else if( Zero( a ) && b != null && b.Op == AmxOp.JUMP && One( c ) && d != null && b.P[0] == d.A ) {
				sKind = "||";
			}
			if( sKind != null ) {
				SNode first = _BranchCond( x, M );
				List<SNode> ops = new List<SNode> { sKind == "&&" ? _Negate( first, M ) : first };
				int j = k + 1;
				while( j < fi - 2 ) {
					SRun r = _ExprRun( j, fi - 2, M, F, true );
					if( r.Kind != "branch" ) {
						throw new SmallDecompileError( "Could not read an operand of " + sKind, Ins[j].A );
					}
					ops.Add( sKind == "&&" ? _Negate( r.Cond, M ) : r.Cond );
					j = r.I + 1;
				}
				M.Pri = _Mk( M, new SNode { T = sKind, Xs = ops }, ops.ToArray() );
				M.Alt = null;
				return fi + 1;
			}
			// c ? a : b...
			if( b != null && b.Op == AmxOp.JUMP && b.P[0] > F ) {
				int? liN = _AtOrNull( b.P[0] );
				if( liN == null || liN.Value > end ) {
					return null;
				}
				int li = liN.Value, q = li;
				while( q < Ins.Count && Ins[q].Op == AmxOp.STACK ) {
					q++;
				}
				if( q >= Ins.Count || !_READS_PRI.Contains( Ins[q].Name ) ) {
					return null;
				}
				SNode cond = _Negate( _BranchCond( x, M ), M );
				int nDepth = M.Stk.Count;
				M.Pri = null;
				SRun r = _ExprRun( k + 1, fi - 1, M, null, true );
				if( r.Kind != "end" || M.Stk.Count != nDepth || M.Pri == null ) {
					throw new SmallDecompileError( "Could not read the first value of ?:", Ins[k].A );
				}
				SNode e1 = M.Pri;
				M.Pri = null;
				r = _ExprRun( fi, li, M, null, true );
				if( r.Kind != "end" || M.Stk.Count != nDepth || M.Pri == null ) {
					throw new SmallDecompileError( "Could not read the second value of ?:", Ins[fi].A );
				}
				SNode e2 = M.Pri;
				M.Pri = _Mk( M, new SNode { T = "cond", C = cond, CA = e1, CB = e2 }, cond, e1, e2 );
				M.Alt = null;
				return li;
			}
			return null;
		}

		// Run data instructions; stop at control flow the caller handles.  nBranchTo: stop at a conditional jump to that
		// address...
		SRun _ExprRun( int i, int end, SMachine M, int? nBranchTo, bool bInExpr ) {
			while( i < end ) {
				AmxIns x = Ins[i];
				if( x.Op == AmxOp.LINE ) {
					if( bInExpr || M.Stk.Count > 0 ) {
						i++;
						continue;
					}
					return new SRun { I = i, Kind = "ctl" };
				}
				if( _COND.Contains( x.Op ) ) {
					if( nBranchTo != null && x.P[0] == nBranchTo.Value ) {
						return new SRun { I = i, Kind = "branch", Cond = _BranchCond( x, M ) };
					}
					int? j = _ShortCircuit( i, end, M );
					if( j != null ) {
						i = j.Value;
						continue;
					}
					return new SRun { I = i, Kind = "ctl" };
				}
				if( _CONTROL.Contains( x.Op ) ) {
					return new SRun { I = i, Kind = "ctl" };
				}
				if( x.Op == AmxOp.STACK && M.Cleanup != x.P[0] ) {
					return new SRun { I = i, Kind = "ctl" };
				}
				if( M.HasLastInc && (x.Op == AmxOp.LOAD_PRI || x.Op == AmxOp.LOAD_S_PRI) ) {
					// ++x whose new value is used...
					SNode liN = M.LastIncN;
					int liAt = M.LastIncAt;
					M.HasLastInc = false;
					M.LastIncN = null;
					SNode t = x.Op == AmxOp.LOAD_PRI ? _GCell( x.P[0] ) : _FVar( x.P[0], M );
					if( M.Pending.Count > 0 && M.Pending[M.Pending.Count - 1] == liN && _SameNode( liN.X, t ) && Ins[i - 1].A == liAt ) {
						liN.Pre = true;
						M.Pri = liN;
						M.HasLast = false;
						M.LastN = null;
						i++;
						continue;
					}
				}
				M.HasLastInc = false;
				M.LastIncN = null;
				M.PriPrev = M.Pri;
				_Step( x, M );
				i++;
			}
			return new SRun { I = i, Kind = "end" };
		}

		// ── statements
		// A value worked out after a statement's line marker that nothing used: the statement was only that ("x == 1;",
		// doing nothing, which the compiler still compiled)...
		void _Unused( SMachine M, SNode v, List<SStmt> Out ) {
			if( v != null && v != M.PriMark && M.Stk.Count == 0 && M.Pending.Count == 0 && M.DeclPending == null && M.OutMark == Out.Count && LineAt( M.StmtAddr ) != 0 ) {
				M.Pending.Add( v );
			}
		}

		SMachine _Machine( SCtx ctx ) {
			return new SMachine { Frame = ctx.Frame, Fn = ctx.Fn };
		}

		List<SStmt> _Region( int i, int end, SCtx ctx ) {
			int i0 = i;
			List<SStmt> Out = new List<SStmt>();
			SMachine M = _Machine( ctx );
			Action Flush = () => {
				foreach( SNode n in M.Pending ) {
					Out.Add( new SStmt { T = "expr", X = n, Addr = M.StmtAddr } );
				}
				M.Pending = new List<SNode>();
				M.DeclPending = null;
			};
			while( i < end ) {
				AmxIns x0 = Ins[i];
				if( M.Stk.Count == 0 ) {
					if( x0.Op == AmxOp.LINE && M.Pending.Count == 0 ) {
						M.StmtAddr = x0.A;
						M.OutMark = Out.Count;
						M.PriMark = M.Pri;
						i++;
						continue;
					}
					// "lctrl 5, add.c n, sctrl 4" puts the stack back at the frame, as an older compiler did at a label;
					// with nothing pushed it changes nothing the source shows...
					AmxIns x1 = _Ins( i + 1 ), x2 = _Ins( i + 2 );
					if( x0.Op == AmxOp.LCTRL && x0.P[0] == 5 && x1 != null && x1.Op == AmxOp.ADD_C && x2 != null && x2.Op == AmxOp.SCTRL && x2.P[0] == 4 && i + 2 < end ) {
						i += 3;
						continue;
					}
					int? J = _LoopEnd( i, end );
					if( J != null ) {
						Flush();
						SStmt sLoop;
						int nNext = _Loop( i, J.Value, ctx, out sLoop );
						// The statement's own line marker comes just before the loop's label...
						AmxIns xl = _Ins( i - 1 );
						if( i > i0 && xl.Op == AmxOp.LINE ) {
							sLoop.LineAddr = xl.A;
						}
						Out.Add( sLoop );
						i = nNext;
						M.StmtAddr = null;
						M.Pri = M.Alt = null;
						continue;
					}
				}
				if( M.StmtAddr == null ) {
					M.StmtAddr = x0.A;
				}
				SRun r = _ExprRun( i, end, M, null, false );
				i = r.I;
				if( r.Kind == "end" ) {
					_Unused( M, M.Pri, Out );
					break;
				}
				AmxIns x = Ins[i];
				M.Addr = x.A;
				if( x.Op == AmxOp.LINE ) {
					_Unused( M, M.Pri, Out );
					Flush();
					M.StmtAddr = x.A;
					M.OutMark = Out.Count;
					M.PriMark = M.Pri;
					i++;
					continue;
				}
				if( _COND.Contains( x.Op ) ) {
					if( M.Stk.Count > 0 ) {
						throw new SmallDecompileError( "A test with values left on the stack", x.A );
					}
					SNode cond = _Negate( _BranchCond( x, M ), M );
					_DropPending( M, cond );
					Flush();
					int F = x.P[0], fi = _Idx( F );
					if( fi <= i || fi > end ) {
						throw new SmallDecompileError( "A conditional jump out of its block", x.A );
					}
					int? ge = null;
					AmxIns b = Ins[fi - 1];
					if( fi - 1 > i && b.Op == AmxOp.JUMP && b.P[0] >= F && b.P[0] != ctx.Brk && b.P[0] != ctx.Cont ) {
						int gi = _Idx( b.P[0] );
						if( gi <= end ) {
							ge = gi;
						}
					}
					SCtx cThen = ctx.Sub(); cThen.Body = true;
					List<SStmt> thenS = _Region( i + 1, ge != null ? fi - 1 : fi, cThen );
					List<SStmt> elseS = null;
					if( ge != null ) {
						SCtx cElse = ctx.Sub(); cElse.Body = true;
						elseS = _Region( fi, ge.Value, cElse );
					}
					Out.Add( new SStmt { T = "if", C = cond, Then = thenS, Else = elseS, Addr = M.StmtAddr } );
					M.StmtAddr = null;
					M.Pri = M.Alt = null;
					i = ge != null ? ge.Value : fi;
					continue;
				}
				if( x.Op == AmxOp.JUMP ) {
					if( M.Stk.Count > 0 ) {
						throw new SmallDecompileError( "A jump with values left on the stack", x.A );
					}
					int t = x.P[0];
					int? fl = _ForLoop( i, end, ctx, M, Out, Flush );
					if( fl != null ) {
						i = fl.Value;
						continue;
					}
					Flush();
					if( t == ctx.Brk ) {
						Out.Add( new SStmt { T = "break", Addr = M.StmtAddr } );
						i++;
						continue;
					}
					if( t == ctx.Cont ) {
						Out.Add( new SStmt { T = "continue", Addr = M.StmtAddr } );
						i++;
						continue;
					}
					throw new SmallDecompileError( "A jump that is not part of a loop, if or switch (goto?)", x.A );
				}
				if( x.Op == AmxOp.SWITCH ) {
					SNode sel = M.Pri;
					if( sel == null ) {
						throw new SmallDecompileError( "switch on a value that was never computed", x.A );
					}
					_DropPending( M, sel );
					Flush();
					SStmt sSwitch;
					int nNext = _SwitchAt( i, end, ctx, sel, out sSwitch );
					sSwitch.Addr = M.StmtAddr;
					Out.Add( sSwitch );
					i = nNext;
					M.Pri = M.Alt = null;
					M.StmtAddr = null;
					continue;
				}
				if( x.Op == AmxOp.RETN ) {
					SNode v = M.Pri;
					if( v == null ) {
						throw new SmallDecompileError( "return with a value that was never computed", x.A );
					}
					if( i == ctx.FnEnd - 1 && _Ins( i - 1 ).Op == AmxOp.ZERO_PRI ) {
						_Unused( M, M.PriPrev, Out );		// "x == 1;" just before the function's own return...
					}
					_DropPending( M, v );
					// The return a function ends with has the line marker before it only when it is its own statement ("return;"
					// written there): the compiler's own has none and would take the last statement's...
					bool bLast = i == ctx.FnEnd - 1, bOwnLine = !bLast || (M.OutMark == Out.Count && M.Pending.Count == 0);
					Flush();
					Out.Add( new SStmt { T = "return", X = v, Addr = bOwnLine ? M.StmtAddr : null, Last = bLast } );
					M.Pri = M.Alt = null;
					M.StmtAddr = null;
					i++;
					continue;
				}
				if( x.Op == AmxOp.HALT ) {
					if( x.P[0] != 1 ) {
						throw new SmallDecompileError( "halt " + x.P[0] + " (sleep or assert) is not supported", x.A );
					}
					SNode v = M.Pri ?? _Num( 0 );
					_DropPending( M, v );
					Flush();
					Out.Add( new SStmt { T = "exit", X = v, Addr = M.StmtAddr } );
					M.StmtAddr = null;
					i++;
					continue;
				}
				if( x.Op == AmxOp.STACK ) {
					int n = x.P[0];
					if( M.Stk.Count > 0 ) {
						throw new SmallDecompileError( "Stack adjustment in the middle of an expression", x.A );
					}
					if( n < 0 ) {
						Flush();
						SLocal L = new SLocal { Off = ctx.Frame.Fsp + n, Size = -n >> 2, IsArray = -n > 4 ? true : (bool?)null, Fn = ctx.Fn };
						ctx.Frame.Fsp += n;
						ctx.Frame.Locals.Add( L );
						ctx.Fn.Locals.Add( L );
						SStmt d = new SStmt { T = "decl", V = L, Addr = M.StmtAddr };
						Out.Add( d );
						M.DeclPending = d;
						i++;
						continue;
					}
					AmxIns nx = _Ins( i + 1 );
					if( nx != null && (nx.Op == AmxOp.RETN || (nx.Op == AmxOp.JUMP && (nx.P[0] == ctx.Brk || nx.P[0] == ctx.Cont))) ) {
						i++;
						continue;
					}	// part of return / break / continue
					Flush();
					_Release( n, Out, ctx );
					i++;
					continue;
				}
				throw new SmallDecompileError( "Instruction " + x.Name + " is not supported here", x.A );
			}
			Flush();
			return Out;
		}

		void _Release( int n, List<SStmt> Out, SCtx ctx ) {
			SFrame fr = ctx.Frame;
			fr.Fsp += n;
			List<SLocal> Gone = fr.Locals.Where( L => L.Off < fr.Fsp ).ToList();
			fr.Locals = fr.Locals.Where( L => L.Off >= fr.Fsp ).ToList();
			int nFirst = -1;
			for( int k = 0; k < Out.Count; k++ ) {
				if( Out[k].T == "decl" && Gone.Contains( Out[k].V ) ) {
					nFirst = k;
					break;
				}
			}
			if( nFirst > 0 ) {
				List<SStmt> Body = Out.GetRange( nFirst, Out.Count - nFirst );
				Out.RemoveRange( nFirst, Out.Count - nFirst );
				Out.Add( new SStmt { T = "block", Body = Body, Addr = Body[0].Addr } );
			}
		}

		int? _LoopEnd( int i, int end ) {
			List<int> l;
			if( !_Back.TryGetValue( Ins[i].A, out l ) ) {
				return null;
			}
			int? J = null;
			foreach( int j in l ) {
				if( j >= i && j < end && (J == null || j > J.Value) ) {
					J = j;
				}
			}
			return J;
		}

		int _Loop( int i, int J, SCtx ctx, out SStmt sOut ) {
			int E = J + 1, Ea = E < Ins.Count ? Ins[E].A : CodeEnd;
			int nHead = Ins[i].A;
			SCtx lctx = ctx.Sub(); lctx.Brk = Ea; lctx.Cont = nHead; lctx.Body = true;
			// while (test)...
			int s = i;
			while( s < J && Ins[s].Op == AmxOp.LINE ) {
				s++;
			}
			SMachine M = _Machine( lctx );
			M.StmtAddr = nHead;
			SRun r = null;
			try {
				r = _ExprRun( s, J, M, Ea, false );
			} catch( Exception ) {
				r = null;
			}
			if( r != null && r.Kind == "branch" && M.Stk.Count == 0 ) {
				SNode cond = _Negate( r.Cond, M );
				_DropPending( M, cond );
				if( M.Pending.Count > 0 ) {
					throw new SmallDecompileError( "A loop test with side effects before it", nHead );
				}
				sOut = new SStmt { T = "while", C = cond, Body = _Region( r.I + 1, J, lctx ), Addr = nHead };
				return E;
			}
			// do { } while (test)...
			AmxIns pj = _Ins( J - 1 );
			if( J - 1 > i && pj != null && _COND.Contains( pj.Op ) && pj.P[0] == Ea ) {
				for( int t = J - 2; t > i; t-- ) {
					if( Ins[t].Op != AmxOp.LINE ) {
						continue;
					}
					SMachine M2 = _Machine( lctx );
					SRun r2 = null;
					try {
						r2 = _ExprRun( t + 1, J, M2, Ea, true );
					} catch( Exception ) {
						r2 = null;
					}
					if( r2 != null && r2.Kind == "branch" && r2.I == J - 1 && M2.Stk.Count == 0 ) {
						SNode cond = _Negate( r2.Cond, M2 );
						_DropPending( M2, cond );
						SCtx dctx = ctx.Sub(); dctx.Brk = Ea; dctx.Cont = Ins[t].A; dctx.Body = true;
						sOut = new SStmt { T = "do", C = cond, Body = _Region( i, t, dctx ), Addr = nHead, Addr2 = Ins[t].A };
						return E;
					}
				}
			}
			sOut = new SStmt { T = "while", C = _Num( 1 ), Forever = true, Body = _Region( i, J, lctx ), Addr = nHead };
			return E;
		}

		// init; jump S; L: incr; S: test; body; jump L; E:...
		int? _ForLoop( int i, int end, SCtx ctx, SMachine M, List<SStmt> Out, Action Flush ) {
			AmxIns x = Ins[i];
			int S = x.P[0];
			if( S <= x.A ) {
				return null;
			}
			int L = i + 1;
			if( L >= end ) {
				return null;
			}
			int? JN = _LoopEnd( L, end );
			if( JN == null ) {
				return null;
			}
			int J = JN.Value;
			int si = _Idx( S );
			if( si < L || si > J ) {
				return null;
			}
			int E = J + 1, Ea = E < Ins.Count ? Ins[E].A : CodeEnd;
			List<SNode> Init = new List<SNode>( M.Pending );
			M.Pending = new List<SNode>();
			Flush();
			// A "for (new i = ...)" variable is released right after the loop...
			SStmt declInit = null;
			int nNext = E;
			SStmt lastDecl = Out.Count > 0 && Out[Out.Count - 1].T == "decl" && Init.Count == 0 ? Out[Out.Count - 1] : null;
			AmxIns xe = _Ins( E );
			if( lastDecl != null && xe != null && xe.Op == AmxOp.STACK && xe.P[0] == lastDecl.V.Size * 4
				&& ctx.Frame.Locals.Count > 0 && ctx.Frame.Locals[ctx.Frame.Locals.Count - 1] == lastDecl.V ) {
				declInit = lastDecl;
				Out.RemoveAt( Out.Count - 1 );
				nNext = E + 1;
			}
			SCtx lctx = ctx.Sub(); lctx.Brk = Ea; lctx.Cont = Ins[L].A; lctx.Body = true;
			SCtx ictx = lctx.Sub(); ictx.Body = false;
			List<SStmt> Incr = _Region( L, si, ictx );
			if( Incr.Any( s => s.T != "expr" ) ) {
				throw new SmallDecompileError( "A for loop whose step is not an expression", Ins[L].A );
			}
			SMachine M2 = _Machine( lctx );
			SRun r = null;
			try {
				r = _ExprRun( si, J, M2, Ea, true );
			} catch( Exception ) {
				r = null;
			}
			SNode cond = null;
			int nBodyStart = si;
			if( r != null && r.Kind == "branch" && M2.Stk.Count == 0 ) {
				cond = _Negate( r.Cond, M2 );
				_DropPending( M2, cond );
				if( M2.Pending.Count > 0 ) {
					throw new SmallDecompileError( "A for loop test with side effects before it", S );
				}
				nBodyStart = r.I + 1;
			}
			List<SStmt> Body = _Region( nBodyStart, J, lctx );
			if( declInit != null ) {
				SFrame fr = ctx.Frame;
				fr.Fsp += declInit.V.Size * 4;
				fr.Locals = fr.Locals.Where( l => l != declInit.V ).ToList();
			}
			Out.Add( new SStmt {
				T = "for",
				ForInit = declInit != null ? new List<SStmt> { declInit } : Init.Select( n => new SStmt { T = "expr", X = n } ).ToList(),
				C = cond,
				Incr = Incr.Select( s => s.X ).ToList(),
				Body = Body,
				Addr = M.StmtAddr ?? (declInit != null ? declInit.Addr : null),
			} );
			M.StmtAddr = null;
			return nNext;
		}

		int _SwitchAt( int i, int end, SCtx ctx, SNode sel, out SStmt sOut ) {
			AmxIns x = Ins[i];
			int ti = _Idx( x.P[0] );
			AmxIns tb = _Ins( ti );
			if( tb == null || tb.Op != AmxOp.CASETBL ) {
				throw new SmallDecompileError( "switch without a case table", x.A );
			}
			int n = tb.P[0], def = tb.P[1];
			int nExitIdx = ti + 1, nExitA = nExitIdx < Ins.Count ? Ins[nExitIdx].A : CodeEnd;
			if( nExitIdx > end ) {
				throw new SmallDecompileError( "switch runs past its block", x.A );
			}
			Dictionary<int, List<int>> ByAddr = new Dictionary<int, List<int>>();
			List<int> Order = new List<int>();
			for( int k = 0; k < n; k++ ) {
				int v = tb.P[2 + 2 * k], a = tb.P[3 + 2 * k];
				if( !ByAddr.ContainsKey( a ) ) {
					ByAddr[a] = new List<int>();
					Order.Add( a );
				}
				ByAddr[a].Add( v );
			}
			List<int> Targets = Order.ToList();
			if( def != nExitA && !Targets.Contains( def ) ) {
				Targets.Add( def );
			}
			Targets.Sort();
			List<SCase> Cases = new List<SCase>();
			for( int k = 0; k < Targets.Count; k++ ) {
				int s = _Idx( Targets[k] );
				int e = k + 1 < Targets.Count ? _Idx( Targets[k + 1] ) : ti;
				if( s <= i || e > ti ) {
					throw new SmallDecompileError( "A case outside its switch", Targets[k] );
				}
				if( e - 1 >= s && Ins[e - 1].Op == AmxOp.JUMP && Ins[e - 1].P[0] == nExitA ) {
					e--;
				}
				List<int> Vals;
				Vals = ByAddr.TryGetValue( Targets[k], out Vals ) ? Vals.OrderBy( v => v ).ToList() : new List<int>();
				SCtx cctx = ctx.Sub(); cctx.Body = true;
				Cases.Add( new SCase { Values = Vals, IsDefault = Targets[k] == def && def != nExitA, Body = _Region( s, e, cctx ) } );
			}
			sOut = new SStmt { T = "switch", X = sel, Cases = Cases };
			return nExitIdx;
		}

		List<SStmt> _FnBody( SFunc fn ) {
			fn.Locals = new List<SLocal>();
			SCtx ctx = new SCtx { Fn = fn, Frame = new SFrame(), Body = true, FnEnd = fn.I1 };
			return _Region( fn.I0 + 1, fn.I1, ctx );
		}

		// Every node and statement of a body, depth first, as decompile.js's walks go (a node before its children)...
		internal static void Walk( List<SStmt> L, Action<SNode> OnNode, HashSet<object> Seen ) {
			if( L == null ) {
				return;
			}
			foreach( SStmt s in L ) {
				WalkStmt( s, OnNode, Seen );
			}
		}

		internal static void WalkStmt( SStmt s, Action<SNode> OnNode, HashSet<object> Seen ) {
			if( s == null || !Seen.Add( s ) ) {
				return;
			}
			switch( s.T ) {
			case "expr": case "return": case "exit": WalkNode( s.X, OnNode, Seen ); break;
			case "decl": WalkNode( s.InitExpr, OnNode, Seen ); WalkNode( s.InitFill, OnNode, Seen ); break;
			case "block": Walk( s.Body, OnNode, Seen ); break;
			case "if": WalkNode( s.C, OnNode, Seen ); Walk( s.Then, OnNode, Seen ); Walk( s.Else, OnNode, Seen ); break;
			case "while": case "do": WalkNode( s.C, OnNode, Seen ); Walk( s.Body, OnNode, Seen ); break;
			case "for":
				Walk( s.ForInit, OnNode, Seen );
				WalkNode( s.C, OnNode, Seen );
				foreach( SNode n in s.Incr ) {
					WalkNode( n, OnNode, Seen );
				}
				Walk( s.Body, OnNode, Seen );
				break;
			case "switch":
				WalkNode( s.X, OnNode, Seen );
				foreach( SCase c in s.Cases ) {
					Walk( c.Body, OnNode, Seen );
				}
				break;
			}
		}

		internal static void WalkNode( SNode n, Action<SNode> OnNode, HashSet<object> Seen ) {
			if( n == null || !Seen.Add( n ) ) {
				return;
			}
			OnNode( n );
			foreach( SNode k in n.Kids().ToList() ) {
				WalkNode( k, OnNode, Seen );
			}
		}

		// ── run
		SmallDecompileResult Run() {
			SmallDecompileResult R = new SmallDecompileResult();
			foreach( SFunc fn in Fns ) {
				try {
					fn.Body = _FnBody( fn );
				} catch( SmallDecompileError e ) {
					fn.Error = e;
					R.Errors.Add( (fn.Name ?? "function at " + fn.Addr.ToString( "x" )) + ": " + e.Message );
				}
			}
			// User-function arguments passed by address...
			Action<SNode> Fix = n => {
				if( n.T != "call" ) {
					return;
				}
				for( int i = 0; i < n.Args.Count; i++ ) {
					SNode a = n.Args[i];
					SParam P = i < n.Fn.Params.Count ? n.Fn.Params[i] : null;
					if( P == null || (P.Kind != "array" && P.Kind != "ref") ) {
						continue;
					}
					if( a.T == "num" ) {
						SRole r = _Role( a.V );
						if( P.Kind == "array" ) {
							r.Arg = true;
							if( P.Written ) {
								r.Written = true;
							}
						} else {
							r.Ref = true;
						}
						n.Args[i] = new SNode { T = "gaddr", A = a.V, Kind = P.Kind };
					} else if( a.T == "addrof" ) {
						n.Args[i] = new SNode { T = "aref", X = a.X, Kind = P.Kind };
					} else if( a.T == "p" || a.T == "row" ) {
						n.Args[i] = new SNode { T = "aref", X = a, Kind = P.Kind };
					}
				}
			};
			for( int nPass = 0; nPass < 2; nPass++ ) {
				HashSet<object> Seen = new HashSet<object>();
				foreach( SFunc fn in Fns ) {
					Walk( fn.Body, Fix, Seen );
				}
			}
			Objs = _BuildLayout();
			SmallPrinter P2 = new SmallPrinter( this );
			R.Source = P2.Program();
			R.Lines = P2.Lines;
			R.LinesPlaced = P2.LinesPlaced;
			R.LinesMissed = P2.LinesMissed;
			R.OneInclude = P2.OneInclude;
			R.Warnings = Warnings;
			R.Functions = Fns.Count;
			R.Failed = R.Errors.Count;
			R.Natives = Nats.Count;
			R.Globals = Objs.Count( o => o.Kind != "literal" && o.Kind != "initdata" );
			R.ShortCalls = _nShortCalls;
			return R;
		}

		internal string StrAt( int a, int nMaxCells = 4096 ) {
			int i0 = a >> 2;
			if( (a & 3) != 0 || i0 < 0 || i0 >= Data.Length ) {
				return null;
			}
			StringBuilder sb = new StringBuilder();
			for( int i = i0; i < Data.Length && i - i0 < nMaxCells; i++ ) {
				int c = Data[i];
				if( c == 0 ) {
					return sb.ToString();
				}
				if( c < 1 || c > 255 ) {
					return null;
				}
				if( c < 32 && c != 9 && c != 10 && c != 13 ) {
					return null;
				}
				sb.Append( (char)c );
			}
			return null;
		}

		List<SObj> _BuildLayout() {
			int nTotal = Data.Length * 4;
			List<int> Addrs = Roles.Keys.Where( a => a >= 0 && a < nTotal ).OrderBy( a => a ).ToList();
			List<SObj> Objs2 = new List<SObj>();
			Func<int, int> NextRole = a => {
				foreach( int b in Addrs ) {
					if( b > a ) {
						return b;
					}
				}
				return nTotal;
			};
			SObj cur = null;
			foreach( int a in Addrs ) {
				SRole r = Roles[a];
				// Inside an array: an element...
				if( cur != null && a < cur.Addr + cur.Size * 4 && cur.Kind != "literal" ) {
					continue;
				}
				if( r.Init != 0 && !r.Scalar && !r.Base && !r.Written ) {
					Objs2.Add( new SObj { Addr = a, Size = r.Init >> 2, Kind = "initdata" } );
					continue;
				}
				string str = r.Arg && !r.Base && !r.Written && !r.Scalar && !r.Ref ? StrAt( a ) : null;
				if( str != null ) {
					Objs2.Add( new SObj { Addr = a, Size = str.Length + 1, Kind = "literal", Str = str } );
					continue;
				}
				if( r.Rows ) {
					int i0 = a >> 2;
					int d0 = r.Bounds != 0 ? r.Bounds : (i0 < Data.Length ? Data[i0] >> 2 : 0);
					if( d0 == 0 ) {
						d0 = 1;
					}
					Func<int, int> Start = k => a + 4 * k + (i0 + k < Data.Length ? Data[i0 + k] : 0);
					if( Start( 0 ) != a + 4 * d0 ) {
						throw new SmallDecompileError( "A two-dimensional array whose row table is not where it should be (data address " + a.ToString( "x" ) + ")" );
					}
					List<int> Starts = new List<int>(), Sizes = new List<int>();
					for( int k = 0; k < d0; k++ ) {
						Starts.Add( Start( k ) );
					}
					for( int k = 0; k + 1 < d0; k++ ) {
						Sizes.Add( (Starts[k + 1] - Starts[k]) >> 2 );
					}
					string sLast = StrAt( Starts[d0 - 1] );
					bool bEven = Sizes.All( z => z == Sizes[0] );
					int ls = Starts[d0 - 1], nRoom = (NextRole( ls ) - ls) >> 2;
					int nLastSize;
					if( d0 > 1 && bEven && (r.Bounds2 != 0 || sLast == null || nRoom >= Sizes[0]) ) {
						nLastSize = Sizes[0];
					} else {
						nLastSize = r.Bounds2 != 0 ? r.Bounds2 : (sLast != null ? sLast.Length + 1 : Math.Max( 1, nRoom ));
					}
					Sizes.Add( nLastSize );
					if( Sizes.Any( z => z < 1 ) ) {
						throw new SmallDecompileError( "A two-dimensional array with a damaged row table (data address " + a.ToString( "x" ) + ")" );
					}
					bool bRagged = !Sizes.All( z => z == Sizes[0] );
					List<string> Strs = Starts.Select( (st, k) => {
						string t = StrAt( st, Sizes[k] );
						return t != null && t.Length + 1 == Sizes[k] ? t : null;
					} ).ToList();
					if( bRagged && Strs.Any( t => t == null ) ) {
						throw new SmallDecompileError( "A two-dimensional array with uneven rows that are not strings (data address " + a.ToString( "x" ) + ")" );
					}
					cur = new SObj { Addr = a, Size = d0 + Sizes.Sum(), Kind = "array2", D0 = d0, D1 = Sizes.Max(), Ragged = bRagged, Starts = Starts,
						Sizes = Sizes, Strs = Strs, Written = r.Written };
					Objs2.Add( cur );
					continue;
				}
				if( r.Base || r.Arg ) {
					int nSize = r.Bounds != 0 ? r.Bounds : Math.Max( 1, (NextRole( a ) - a) >> 2 );
					cur = new SObj { Addr = a, Size = nSize, Kind = "array", Written = r.Written };
					Objs2.Add( cur );
					continue;
				}
				cur = new SObj { Addr = a, Size = 1, Kind = "scalar" };
				Objs2.Add( cur );
			}
			return Objs2;
		}

		internal SObj Find( int a ) {
			int lo = 0, hi = Objs.Count - 1;
			SObj best = null;
			while( lo <= hi ) {
				int m = (lo + hi) >> 1;
				if( Objs[m].Addr <= a ) {
					best = Objs[m];
					lo = m + 1;
				} else {
					hi = m - 1;
				}
			}
			return best != null && a < best.Addr + best.Size * 4 ? best : null;
		}
	}

	// ─────────────────────────────────────────────────────────── printing
	class SmallPrinter {
		const int _LINE_MAX = 400;		// The Small compiler reads at most 511 characters a line and cuts the rest off

		SmallDecompiler D;
		HashSet<string> _Used = new HashSet<string>();

		public SmallPrinter( SmallDecompiler d ) {
			D = d;
			foreach( string k in SmallDecompiler.KEYWORDS ) {
				_Used.Add( k );
			}
			foreach( SmallNative n in D.Decls.ByEngine.Values ) {
				_Used.Add( n.Name );
				foreach( SmallParam p in n.Params ) {
					if( !string.IsNullOrEmpty( p.Name ) ) {
						_Used.Add( p.Name );
					}
				}
			}
			foreach( string k in D.Decls.Consts ) {
				_Used.Add( k );
			}
			foreach( SFunc f in D.Fns ) {
				if( f.Name != null ) {
					_Used.Add( f.Name );
				}
			}
			_NameAll();
		}

		// A long condition (a script testing an event against twenty bots) is wrapped after || , && or a comma, outside
		// strings, and carries on indented one more step...
		static List<string> _WrapLong( string sText, int nInd ) {
			if( sText.Length <= _LINE_MAX ) {
				return new List<string> { sText };
			}
			List<string> Out = new List<string>();
			string sPad = new string( '\t', nInd + 1 ), sRest = sText;
			while( sRest.Length > _LINE_MAX ) {
				int nCut = -1;
				bool bQ = false;
				for( int i = 0; i < Math.Min( sRest.Length, _LINE_MAX ); i++ ) {
					char c = sRest[i];
					if( c == '"' && (i == 0 || sRest[i - 1] != '^') ) {
						bQ = !bQ;
					}
					if( bQ ) {
						continue;
					}
					if( string.CompareOrdinal( sRest, i, " || ", 0, 4 ) == 0 || string.CompareOrdinal( sRest, i, " && ", 0, 4 ) == 0 ) {
						nCut = i + 4;
					} else if( c == ',' && i + 1 < sRest.Length && sRest[i + 1] == ' ' ) {
						nCut = i + 2;
					}
				}
				if( nCut < 40 ) {
					break;		// nowhere safe to break: leave it whole
				}
				Out.Add( sRest.Substring( 0, nCut ).TrimEnd() );
				sRest = sPad + sRest.Substring( nCut );
			}
			Out.Add( sRest );
			return Out;
		}

		string _Unique( string sBase ) {
			sBase = Regex.Replace( sBase, "[^A-Za-z0-9_]", "" );
			if( sBase.Length > 28 ) {
				sBase = sBase.Substring( 0, 28 );
			}
			if( sBase.Length == 0 ) {
				sBase = "v";
			}
			if( char.IsDigit( sBase[0] ) ) {
				sBase = "_" + sBase;
			}
			string sSep = char.IsDigit( sBase[sBase.Length - 1] ) ? "_" : "";
			string n = sBase;
			int k = 2;
			while( _Used.Contains( n ) ) {
				n = sBase + sSep + k++;
			}
			_Used.Add( n );
			return n;
		}

		static string _Pascal( string s ) {
			return string.Concat( Regex.Split( s, "[^A-Za-z0-9]+" ).Where( w => w.Length > 0 ).Select( w => char.ToUpperInvariant( w[0] ) + w.Substring( 1 ) ) );
		}

		static readonly Regex _rxAcquire = new Regex( "_Acquire|_GetFromPool|AcquireETimer" );
		static readonly Regex _rxAcquireEnd = new Regex( "_?(Acquire|GetFromPool|AcquireETimer)$" );

		void _NameAll() {
			// Names for globals from what is stored in them...
			Dictionary<int, string> Hint = new Dictionary<int, string>();
			HashSet<object> Seen = new HashSet<object>();
			Action<SNode> Visit = n => {
				if( n.T == "set" && n.Lhs.T == "g" && n.Rhs != null && n.Rhs.T == "nat" && !Hint.ContainsKey( n.Lhs.A ) ) {
					string sNat = n.Rhs.Nat.Name;
					SNode a0 = n.Rhs.Args.Count > 0 ? n.Rhs.Args[0] : null;
					string s = a0 != null && a0.T == "gaddr" ? _Literal( a0.A ) : null;
					if( SmallDecompiler.FINDERS.Contains( sNat ) && !string.IsNullOrEmpty( s ) ) {
						Hint[n.Lhs.A] = "h" + _Pascal( s );
					} else if( sNat == "event_TranslateName" && !string.IsNullOrEmpty( s ) ) {
						Hint[n.Lhs.A] = "n" + _Pascal( s ) + "Event";
					} else if( sNat == "Bot_GetPlayer" ) {
						Hint[n.Lhs.A] = "hPlayer";
					} else if( _rxAcquire.IsMatch( sNat ) ) {
						Hint[n.Lhs.A] = "h" + Regex.Replace( _rxAcquireEnd.Replace( sNat, "" ), "^Timer_?$", "Timer" );
					}
				}
			};
			foreach( SFunc f in D.Fns ) {
				SmallDecompiler.Walk( f.Body, Visit, Seen );
			}
			int g = 0, a = 0;
			foreach( SObj o in D.Objs ) {
				if( o.Kind == "literal" || o.Kind == "initdata" ) {
					continue;
				}
				string h;
				Hint.TryGetValue( o.Addr, out h );
				if( o.Kind == "array" || o.Kind == "array2" ) {
					o.Name = _Unique( h != null ? "a" + h : "aGlobal" + ++a );
				} else {
					o.Name = _Unique( h ?? "nGlobal" + ++g );
				}
			}
			int nF = 0;
			foreach( SFunc fn in D.Fns ) {
				if( fn.Name == null ) {
					fn.Name = _Unique( "Function" + ++nF );
				}
				string[] cb = null;
				if( fn.IsPublic ) {
					SmallDecompiler.CALLBACKS.TryGetValue( fn.Name, out cb );
				}
				for( int k = 0; k < fn.Params.Count; k++ ) {
					fn.Params[k].Name = cb != null && k < cb.Length ? cb[k] : "arg" + (k + 1);
				}
				int l = 0;
				foreach( SLocal L in fn.Locals ) {
					L.Name = "local" + ++l;
				}
				if( fn.IsPublic && cb != null ) {
					while( fn.Params.Count < cb.Length ) {
						fn.Params.Add( new SParam { K = fn.Params.Count, Name = cb[fn.Params.Count] } );
					}
				}
			}
			// Return values...
			foreach( SFunc fn in D.Fns ) {
				if( fn.Body == null ) {
					continue;
				}
				bool bVal = fn.ResultUsed;
				Action<List<SStmt>> Scan = null;
				Scan = ss => {
					foreach( SStmt s in ss ) {
						if( s.T == "return" && !(s.X != null && s.X.T == "num" && s.X.V == 0) ) {
							bVal = true;
						}
						if( s.Then != null ) Scan( s.Then );
						if( s.Else != null ) Scan( s.Else );
						if( s.Body != null ) Scan( s.Body );
						if( s.T == "switch" ) {
							foreach( SCase c in s.Cases ) {
								Scan( c.Body );
							}
						}
					}
				};
				Scan( fn.Body );
				fn.Returns = bVal;
			}
		}

		string _Literal( int a ) {
			SObj o = D.Find( a );
			return o != null && o.Kind == "literal" && o.Addr == a ? o.Str : null;
		}

		static string _Q( string s ) {
			StringBuilder r = new StringBuilder( "\"" );
			foreach( char ch in s ) {
				switch( ch ) {
				case '"': r.Append( "^\"" ); break;
				case '^': r.Append( "^^" ); break;
				case '\n': r.Append( "^n" ); break;
				case '\t': r.Append( "^t" ); break;
				case '\r': r.Append( "^r" ); break;
				default: r.Append( ch ); break;
				}
			}
			return r.Append( '"' ).ToString();
		}

		// ── globals
		string _GName( int a, string sNeed = null ) {
			SObj o = D.Find( a );
			if( o == null ) {
				D.Warn( "No global covers data address " + a.ToString( "x" ) );
				return "nGlobal_" + a.ToString( "x" );
			}
			if( o.Kind == "literal" ) {
				if( a == o.Addr ) {
					return _Q( o.Str );
				}
				D.Warn( "Points into a string literal" );
				int nSkip = (a - o.Addr) >> 2;
				return _Q( nSkip < o.Str.Length ? o.Str.Substring( nSkip ) : "" );
			}
			if( o.Kind == "scalar" ) {
				return o.Name;
			}
			int k = (a - o.Addr) >> 2;
			if( o.Kind == "array2" ) {
				if( sNeed == "whole" && k == 0 ) {
					return o.Name;
				}
				if( k < o.D0 ) {
					return o.Name + "[" + k + "]";
				}
				for( int r = o.D0 - 1; r >= 0; r-- ) {
					if( a >= o.Starts[r] ) {
						int col = (a - o.Starts[r]) >> 2;
						return col == 0 && sNeed == "whole" ? o.Name + "[" + r + "]" : o.Name + "[" + r + "][" + col + "]";
					}
				}
			}
			if( sNeed == "whole" && k == 0 ) {
				return o.Name;
			}
			return o.Name + "[" + k + "]";
		}

		// ── expressions
		string _E( SNode n, int nPrec = 0 ) {
			switch( n.T ) {
			case "num": return n.V < 0 && nPrec > 13 ? "(" + n.V + ")" : n.V.ToString();
			case "g": return _GName( n.A );
			case "gaddr": return _GName( n.A, "whole" );
			case "l": return n.L.Name;
			case "p": case "pref": return n.Fn.Params[n.K].Name;
			case "idx": return _BaseName( n.Base ) + "[" + _E( n.I ) + "]";
			case "idx2": return _E( n.Arr, 14 ) + "[" + _E( n.J ) + "]";
			case "row": return _E( n.X, 14 );
			case "addrof": return _E( n.X, nPrec );
			case "aref":
				return n.X.T == "idx" && n.X.Base.Kind == "l" && n.X.I.T == "num" && n.X.I.V == 0 && n.Kind == "array" ? n.X.Base.V.Name : _E( n.X, nPrec );
			case "un": return _Wrap( n.Op + _E( n.X, 13 ), 13, nPrec );
			case "bin": {
				int P = SmallDecompiler.PREC[n.Op];
				SNode l = n.Left, r = n.Right;
				string op = n.Op;
				if( l.Imp && r.Imp && r.Seq < l.Seq ) {
					// Keep the order the script evaluated them in...
					if( SmallDecompiler.MIRROR.ContainsKey( op ) ) {
						SNode t = l; l = r; r = t;
						op = SmallDecompiler.MIRROR[op];
					} else if( op == "-" ) {
						return _Wrap( "-" + _E( r, 13 ) + " + " + _E( l, P + 1 ), P, nPrec );
					} else {
						D.Warn( "Operands of " + op + " with side effects may run in a different order" );
					}
				}
				// A comparison reads with the constant last: "n == 0", not "0 == n"...
				if( l.T == "num" && r.T != "num" && (op == "==" || op == "!=" || op == "<" || op == "<=" || op == ">" || op == ">=") ) {
					SNode t = l; l = r; r = t;
					op = SmallDecompiler.MIRROR[op];
				}
				return _Wrap( _E( l, P == 6 ? P + 1 : P ) + " " + op + " " + _E( r, P + 1 ), P, nPrec );
			}
			case "&&": case "||": {
				int P = SmallDecompiler.PREC[n.T];
				return _Wrap( string.Join( " " + n.T + " ", n.Xs.Select( x => _E( x, P + 1 ) ) ), P, nPrec );
			}
			case "cond": return _Wrap( _E( n.C, 3 ) + " ? " + _E( n.CA, 3 ) + " : " + _E( n.CB, 2 ), 2, nPrec );
			case "nat": return n.Nat.Name + "(" + string.Join( ", ", n.Args.Select( a => _E( a ) ) ) + ")";
			case "call": return n.Fn.Name + "(" + string.Join( ", ", n.Args.Select( a => _E( a ) ) ) + ")";
			case "set": {
				SNode r = n.Rhs;
				if( n.Copy == 0 && r.T == "bin" && SmallDecompiler.PREC[r.Op] >= 10 && r.Op != ">>>" && (r.Left == n.Lhs || (D._SameNode( r.Left, n.Lhs ) && !n.Lhs.Imp)) ) {
					return _Wrap( _E( n.Lhs, 14 ) + " " + r.Op + "= " + _E( r.Right, 1 ), 1, nPrec );
				}
				return _Wrap( _E( n.Lhs, 14 ) + " = " + _E( r, 1 ), 1, nPrec );
			}
			case "inc":
				return n.Post || !n.Pre ? _Wrap( _E( n.X, 14 ) + n.Op, 14, nPrec ) : _Wrap( n.Op + _E( n.X, 14 ), 13, nPrec );
			}
			throw new SmallDecompileError( "Cannot print " + n.T );
		}

		static string _Wrap( string s, int p, int nPrec ) {
			return p < nPrec ? "(" + s + ")" : s;
		}

		string _BaseName( SBase b ) {
			if( b.Kind == "g" ) {
				return _GName( b.A, "whole" );
			}
			if( b.Kind == "l" ) {
				return b.V.Name;
			}
			return b.Fn.Params[b.K].Name;
		}

		// ── statements
		// A line the program prints: its text, and the source line its statement began on in the original script (the
		// statement's "line" marker), which the layout puts it back on, so the compiler writes the same markers...
		class SRow {
			public string Text;
			public int Target;		// 0: no line of its own
			public bool Next;		// goes just before the next statement placed (a function's head, an opening brace), else just after the last
			public bool Gap;		// a blank line before it, where there is room
		}

		List<SRow> _Rows = new List<SRow>();

		void _Line( string s, int nInd, int nTarget = 0, bool bNext = false, bool bGap = false ) {
			List<string> Parts = _WrapLong( new string( '\t', nInd ) + s, nInd );
			for( int k = 0; k < Parts.Count; k++ ) {
				_Rows.Add( k == 0 ? new SRow { Text = Parts[k], Target = nTarget, Next = bNext, Gap = bGap } : new SRow { Text = Parts[k] } );
			}
		}

		int _T( SStmt s ) {
			return D.LineAt( s.LineAddr ?? s.Addr );
		}

		void _Stmts( List<SStmt> L, int nInd, SFunc fn ) {
			for( int i = 0; i < L.Count; i++ ) {
				SStmt s = L[i];
				// "new a, b;" is one statement (one line marker) declaring both...
				if( s.T == "decl" && _T( s ) != 0 ) {
					List<string> Parts = new List<string> { _Decl( s ) };
					while( i + 1 < L.Count && L[i + 1].T == "decl" && L[i + 1].Addr == s.Addr ) {
						Parts.Add( _Decl( L[++i] ) );
					}
					_Line( "new " + string.Join( ", ", Parts ) + ";", nInd, _T( s ) );
					continue;
				}
				_Stmt( s, nInd, fn );
			}
		}

		// A local's declaration but the "new"...
		string _Decl( SStmt s ) {
			SLocal L = s.V;
			string sDecl = L.Name + (L.Arr ? "[" + L.Size + "]" : "");
			if( s.HasFill ) {
				if( s.InitFill != null && !(s.InitFill.T == "num" && s.InitFill.V == 0) ) {
					string sv = _E( s.InitFill );
					sDecl += " = {" + string.Join( ", ", Enumerable.Repeat( sv, L.Size ) ) + "}";
				}
			} else if( s.InitCopy >= 0 ) {
				int[] aCells = D.Data.Skip( s.InitCopy >> 2 ).Take( (s.InitCopy + s.InitBytes >> 2) - (s.InitCopy >> 2) ).ToArray();
				string str = D.StrAt( s.InitCopy, aCells.Length );
				sDecl += " = " + (str != null && str.Length + 1 <= aCells.Length && aCells.Skip( str.Length ).All( c => c == 0 )
					? _Q( str ) : "{" + string.Join( ", ", aCells ) + "}");
			} else if( s.InitExpr != null ) {
				sDecl += " = " + _E( s.InitExpr, 1 );
			}
			return sDecl;
		}

		void _Stmt( SStmt s, int nInd, SFunc fn ) {
			int t = _T( s );
			switch( s.T ) {
			case "expr":
				_Line( _E( s.X ) + ";", nInd, t );
				break;
			case "decl":
				_Line( "new " + _Decl( s ) + ";", nInd, t );
				break;
			case "block":
				_Line( "{", nInd, 0, true );		// a brace has no marker of its own
				_Stmts( s.Body, nInd + 1, fn );
				_Line( "}", nInd );
				break;
			case "if": {
				_Line( "if (" + _E( s.C ) + ") {", nInd, t );
				_Stmts( s.Then, nInd + 1, fn );
				List<SStmt> e = s.Else;
				while( e != null && e.Count == 1 && e[0].T == "if" ) {
					_Line( "} else if (" + _E( e[0].C ) + ") {", nInd, _T( e[0] ) );
					_Stmts( e[0].Then, nInd + 1, fn );
					e = e[0].Else;
				}
				if( e != null ) {		// an empty else too: the compiler still jumps over it
					_Line( "} else {", nInd, 0, true );
					_Stmts( e, nInd + 1, fn );
				}
				_Line( "}", nInd );
				break;
			}
			case "while":
				_Line( "while (" + (s.Forever ? "true" : _E( s.C )) + ") {", nInd, t );
				_Stmts( s.Body, nInd + 1, fn );
				_Line( "}", nInd );
				break;
			case "do":
				_Line( "do {", nInd, t );
				_Stmts( s.Body, nInd + 1, fn );
				_Line( "} while (" + _E( s.C ) + ");", nInd, D.LineAt( s.Addr2 ) );
				break;
			case "for": {
				string sInit = string.Join( ", ", s.ForInit.Select( x => x.T == "decl"
					? "new " + x.V.Name + (x.InitExpr != null ? " = " + _E( x.InitExpr, 1 ) : " = 0") : _E( x.X ) ) );
				_Line( "for (" + sInit + "; " + (s.C != null ? _E( s.C ) : "") + "; " + string.Join( ", ", s.Incr.Select( x => _E( x ) ) ) + ") {", nInd, t );
				_Stmts( s.Body, nInd + 1, fn );
				_Line( "}", nInd );
				break;
			}
			case "switch":
				_Line( "switch (" + _E( s.X ) + ") {", nInd, t );
				foreach( SCase c in s.Cases ) {
					string sHead = c.IsDefault && c.Values.Count == 0 ? "default" : "case " + string.Join( ", ", c.Values );
					if( c.IsDefault && c.Values.Count > 0 ) {
						D.Warn( "A case shares its code with default" );
					}
					_Line( sHead + ": {", nInd + 1, 0, true );
					_Stmts( c.Body, nInd + 2, fn );
					_Line( "}", nInd + 1 );
				}
				_Line( "}", nInd );
				break;
			case "return": {
				bool bZero = s.X != null && s.X.T == "num" && s.X.V == 0;
				_Line( fn.Returns ? "return " + _E( s.X ) + ";" : bZero ? "return;" : "return " + _E( s.X ) + ";", nInd, t );
				break;
			}
			case "break": _Line( "break;", nInd, t ); break;
			case "continue": _Line( "continue;", nInd, t ); break;
			case "exit": _Line( "exit " + _E( s.X ) + ";", nInd, t ); break;
			default:
				throw new SmallDecompileError( "Cannot print statement " + s.T );
			}
		}

		void _Row( string s, bool bGap = false ) {
			_Rows.Add( new SRow { Text = s, Gap = bGap } );
		}

		void _WrapList( string sHead, List<string> Items, string sTail, bool bGap ) {
			// The compiler reads lines of up to 511 characters...
			string sOne = sHead + string.Join( ", ", Items ) + sTail;
			if( sOne.Length < 200 ) {
				_Row( sOne, bGap );
				return;
			}
			_Row( sHead.TrimEnd(), bGap );
			string sLine = "\t";
			for( int k = 0; k < Items.Count; k++ ) {
				string sPiece = Items[k] + (k + 1 < Items.Count ? "," : "");
				if( sLine.Length + sPiece.Length > 150 && sLine.Trim().Length > 0 ) {
					_Row( sLine.TrimEnd() );
					sLine = "\t";
				}
				sLine += sPiece + " ";
			}
			_Row( sLine.TrimEnd() );
			_Row( sTail.TrimStart() );
		}

		public string Program() {
			bool bFirst = true;
			foreach( SNat nat in D.Nats ) {
				if( nat.Decl == null ) {
					_Row( "native " + nat.Name + "(" + string.Join( ", ", Enumerable.Range( 1, nat.MaxArgs ).Select( k => "arg" + k ) ) + ");", bFirst );
					bFirst = false;
				}
			}
			foreach( SObj ob in D.Objs ) {
				if( ob.Kind == "scalar" ) {
					int v = (ob.Addr >> 2) < D.Data.Length ? D.Data[ob.Addr >> 2] : 0;
					_Row( "new " + ob.Name + (v != 0 ? " = " + v : "") + ";", bFirst );
				} else if( ob.Kind == "array" ) {
					int[] aCells = _Cells( ob.Addr >> 2, ob.Size );
					int nLast = aCells.Length;
					while( nLast > 0 && aCells[nLast - 1] == 0 ) {
						nLast--;
					}
					string str = nLast > 0 ? D.StrAt( ob.Addr, ob.Size ) : null;
					if( nLast > 0 && str != null && str.Length == nLast ) {
						_Row( "new " + ob.Name + "[" + ob.Size + "] = " + _Q( str ) + ";", bFirst );
					} else if( nLast > 0 ) {
						_WrapList( "new " + ob.Name + "[" + ob.Size + "] = {", aCells.Take( nLast ).Select( c => c.ToString() ).ToList(), "};", bFirst );
					} else {
						_Row( "new " + ob.Name + "[" + ob.Size + "];", bFirst );
					}
				} else if( ob.Kind == "array2" ) {
					List<string> Rows = new List<string>();
					for( int k = 0; k < ob.D0; k++ ) {
						int at = ob.Starts[k], n = ob.Sizes[k];
						int[] aCells = _Cells( at >> 2, n );
						int nLast = aCells.Length;
						while( nLast > 0 && aCells[nLast - 1] == 0 ) {
							nLast--;
						}
						string str = nLast > 0 ? D.StrAt( at, n ) : null;
						Rows.Add( ob.Ragged ? _Q( ob.Strs[k] )
							: nLast > 0 && str != null && str.Length == nLast ? _Q( str )
							: "{" + (nLast > 0 ? string.Join( ", ", aCells.Take( nLast ) ) : "0") + "}" );
					}
					bool bAny = Rows.Any( r => r != "{0}" );
					string sHead = "new " + ob.Name + "[" + ob.D0 + "][" + (ob.Ragged ? "" : ob.D1.ToString()) + "]";
					if( bAny || ob.Ragged ) {
						_WrapList( sHead + " = {", Rows, "};", bFirst );
					} else {
						_Row( sHead + ";", bFirst );
					}
				} else {
					continue;
				}
				bFirst = false;
			}
			foreach( SFunc fn in D.Fns ) {
				string ps = string.Join( ", ", fn.Params.Select( p => (p.Kind == "ref" ? "&" : "") + p.Name + (p.Kind == "array" ? "[]" : "") ) );
				if( fn.Error != null ) {
					_Line( "// " + fn.Name + " could not be rebuilt: " + fn.Error.Message, 0, 0, true, true );
					_Line( (fn.IsPublic ? "public " : "") + fn.Name + "(" + ps + ")", 0, 0, true );
					_Line( "{", 0, 0, true );
					_Row( "\t// Disassembly:" );
					for( int i = fn.I0; i < fn.I1; i++ ) {
						AmxIns x = D.Ins[i];
						_Row( "\t//   " + x.A.ToString( "x5" ) + "  " + x.Name + (x.P.Length > 0 ? " " + string.Join( " ", x.P ) : "") );
					}
					_Row( fn.Returns ? "\treturn 0;" : "\treturn;" );
					_Row( "}" );
					continue;
				}
				_Line( (fn.IsPublic ? "public " : "") + fn.Name + "(" + ps + ")", 0, 0, true, true );
				_Line( "{", 0, 0, true );
				List<SStmt> Body = fn.Body;
				SStmt Last = Body.Count > 0 ? Body[Body.Count - 1] : null;
				// The compiler's own return at a function's end (no line marker); a "return;" the script wrote there stays...
				if( Last != null && Last.T == "return" && Last.Last && Last.X != null && Last.X.T == "num" && Last.X.V == 0 && _T( Last ) == 0 ) {
					Body = Body.Take( Body.Count - 1 ).ToList();
				}
				if( fn.Returns && (Body.Count == 0 || Body[Body.Count - 1].T != "return") ) {
					Body = Body.Concat( new[] { new SStmt { T = "return", X = new SNode { T = "num", V = 0 } } } ).ToList();
				}
				_Stmts( Body, 1, fn );
				_Row( "}" );
			}
			return _Layout( "// Rebuilt from the compiled " + (D.Name ?? "script") + " by unpasm (the Metal Arms Script Editor's decompiler). Variable and helper function names are made up, as compiled scripts do not keep them." );
		}

		// ── the layout: every statement on the line it began on in the original script
		public const string ALL_INCLUDE = "all_includes.inc";	// The whole library, one #include, for a script whose first statement comes too early for the rest
		const int _JOIN_MAX = 500;		// The compiler reads at most 511 characters a line (sLINEMAX)

		public int Lines, LinesPlaced;
		public bool OneInclude;
		public List<int> LinesMissed;
		List<string> _Lines;
		bool _bOpen;				// The last line can take more on it
		string _sPrefix;			// What goes in front of the next statement, on its line
		Dictionary<int, bool> _Placed = new Dictionary<int, bool>();	// Line → every statement marked for it is on it

		// Two rows on one line; a // comment (only a function that could not be rebuilt prints any) becomes a /* */ one...
		static string _Join( string a, string b ) {
			Func<string, string> Inline = s => {
				string t = s.TrimStart();
				return t.StartsWith( "//" ) ? s.Substring( 0, s.Length - t.Length ) + "/*" + t.Substring( 2 ).Replace( "*/", "* /" ) + " */" : s;
			};
			return Inline( a ) + " " + Inline( b ).TrimStart();
		}

		static bool _Fits( string a, string b ) {
			return a.Length + 1 + b.TrimStart().Length + 6 <= _JOIN_MAX;
		}

		string _Layout( string sComment ) {
			_Lines = new List<string>();
			List<string> Inc = D.Decls.IncludeLines.Select( n => "#include \"small_include\\" + n + "\"" ).ToList();
			SRow First = _Rows.FirstOrDefault( r => r.Target > 0 );
			int F = First != null ? First.Target : 0;
			// Above the first statement: the comment, the includes, then what's declared, which can share lines...
			if( F > 0 && F - 1 < Inc.Count ) {
				Inc = new List<string> { "#include \"small_include\\" + ALL_INCLUDE + "\"" };
				OneInclude = true;
			}
			bool bTopComment = F == 0 || F - 1 >= Inc.Count + 2;
			if( bTopComment ) {
				_Lines.Add( sComment );
				_Lines.Add( "" );
			}
			_Lines.AddRange( Inc );
			_bOpen = false;
			int r0 = 0;
			while( r0 < _Rows.Count ) {
				int q = r0;
				while( q < _Rows.Count && _Rows[q].Target == 0 ) {
					q++;
				}
				_Between( _Rows.GetRange( r0, q - r0 ), q < _Rows.Count ? _Rows[q].Target : 0 );
				if( q < _Rows.Count ) {
					_Put( _Rows[q] );
				}
				r0 = q + 1;
			}
			if( !bTopComment ) {
				_Lines.Add( "" );
				_Lines.Add( sComment );
			}
			HashSet<int> Marked = D.MarkedLines();
			Lines = Marked.Count;
			LinesPlaced = Marked.Count( n => _Placed.ContainsKey( n ) && _Placed[n] );
			LinesMissed = Marked.Where( n => !_Placed.ContainsKey( n ) || !_Placed[n] ).OrderBy( n => n ).ToList();
			return string.Join( "\n", _Lines ) + "\n";
		}

		// A statement on its line, or the line after the last when that has gone by...
		void _Put( SRow R ) {
			string s = R.Text;
			if( _sPrefix != null ) {
				s = _Join( _sPrefix, s );
				_sPrefix = null;
			}
			int n = _Lines.Count;
			if( R.Target > n ) {
				while( _Lines.Count < R.Target - 1 ) {
					_Lines.Add( "" );
				}
				_Lines.Add( s );
			} else if( R.Target == n && _bOpen && _Fits( _Lines[n - 1], s ) ) {
				_Lines[n - 1] = _Join( _Lines[n - 1], s );
			} else {
				_Lines.Add( s );
			}
			bool bOn = _Lines.Count == R.Target;
			_Placed[R.Target] = (!_Placed.ContainsKey( R.Target ) || _Placed[R.Target]) && bOn;
			_bOpen = true;
		}

		// The rows with no line of their own between the last statement placed and the next (on line b; 0: none left):
		// closing braces just after the last, a function's head and opening braces just before the next, blank lines
		// between; with too little room, rows share lines...
		void _Between( List<SRow> G, int b ) {
			if( G.Count == 0 ) {
				return;
			}
			int nPre = 0;
			while( nPre < G.Count && !G[nPre].Next ) {
				nPre++;
			}
			List<SRow> Pre = G.Take( nPre ).ToList(), Post = G.Skip( nPre ).ToList();
			int cur = _Lines.Count, k = b - cur - 1;
			bool bOpen = _bOpen;
			_bOpen = true;
			if( b == 0 || G.Count <= k ) {
				// Blank lines before the rows that want one (the padding before the next statement's rows gives the first
				// of those its own); with too little room, the first ones go...
				bool[] abGap = G.Select( ( r, j ) => r.Gap && (b == 0 || j != nPre) ).ToArray();
				int nLines = G.Count + abGap.Count( g => g );
				for( int j = 0; b > 0 && nLines > k && j < abGap.Length; j++ ) {
					if( abGap[j] ) {
						abGap[j] = false;
						nLines--;
					}
				}
				for( int j = 0; j < nPre; j++ ) {
					if( abGap[j] ) {
						_Lines.Add( "" );
					}
					_Lines.Add( Pre[j].Text );
				}
				List<string> PostLines = new List<string>();
				for( int j = nPre; j < G.Count; j++ ) {
					if( abGap[j] ) {
						PostLines.Add( "" );
					}
					PostLines.Add( G[j].Text );
				}
				while( b > 0 && _Lines.Count + PostLines.Count < b - 1 ) {
					_Lines.Add( "" );
				}
				_Lines.AddRange( PostLines );
				return;
			}
			if( k <= 0 ) {
				// No line between: the closing ones onto the last line, the rest in front of the next statement...
				string sPre = Pre.Count > 0 ? Pre.Select( r => r.Text ).Aggregate( _Join ) : null;
				string sPost = Post.Count > 0 ? Post.Select( r => r.Text ).Aggregate( _Join ) : null;
				if( sPre != null ) {
					if( bOpen && _Fits( _Lines[cur - 1], sPre ) ) {
						_Lines[cur - 1] = _Join( _Lines[cur - 1], sPre );
					} else {
						sPost = sPost == null ? sPre : _Join( sPre, sPost );
					}
				}
				_sPrefix = sPost;
				_bOpen = bOpen;
				return;
			}
			// k lines for more rows than that: join the opening ones first, then the closing ones, then across...
			List<string> U = G.Select( r => r.Text ).ToList();
			List<bool> P = G.Select( ( r, j ) => j >= nPre ).ToList();
			while( U.Count > k ) {
				int at = -1;
				for( int pass = 0; pass < 3 && at < 0; pass++ ) {
					for( int j = 0; j + 1 < U.Count; j++ ) {
						bool bPair = pass == 0 ? P[j] && P[j + 1] : pass == 1 ? !P[j] && !P[j + 1] : true;
						if( bPair && _Fits( U[j], U[j + 1] ) ) {
							at = j;
							break;
						}
					}
				}
				if( at < 0 ) {
					break;		// nothing more fits on a line: the next statement goes down
				}
				U[at] = _Join( U[at], U[at + 1] );
				U.RemoveAt( at + 1 );
				P.RemoveAt( at + 1 );
			}
			_Lines.AddRange( U );
		}

		int[] _Cells( int i0, int n ) {
			int[] a = new int[Math.Max( 0, n )];
			for( int k = 0; k < a.Length; k++ ) {
				a[k] = i0 + k >= 0 && i0 + k < D.Data.Length ? D.Data[i0 + k] : 0;
			}
			return a;
		}
	}
}
