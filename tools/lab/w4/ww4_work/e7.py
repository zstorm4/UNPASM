exec(open('../../work/e1.py').read().split("ed('core")[0])
ed('core/NvStrip.cs',[("		public static bool Whole( List<int[]> R ) {","		public static long ScoreNow( List<int[]> R ) { return _LastScore( R ); }		// (triangles drawn in place from the first on, times 100,000, and those in place)\n		public static bool Whole( List<int[]> R ) {")])
ed('lmtools/JointOrder.cs',[("		// The stripped lists the source does not give, solved for",open('../../work/bare_part.cs',encoding='utf-8').read()+"		// The stripped lists the source does not give, solved for"),
("				List<int[]> P = null;\n				try { P = StripOrder","				List<int[]> P = null; long nRuns = 0; int nPre = 0;\n				if( a.L.C.Strips.Count == 0 ) { P = _SolveBare( a, s_nBare, a.L.Want.Count * 7919 + a.L.C.ListStart + nTry * 104729, out nRuns, out nPre ); s_Open = null; }\n				else try { P = StripOrder"),
('{6:0.0} s", sWorld, a.Key','{6:0.0} s{7}", sWorld, a.Key'),
("W.Elapsed.TotalSeconds );","W.Elapsed.TotalSeconds, nRuns > 0 ? \" (no strips: \" + nRuns + \" runs, \" + nPre + \" in place)\" : \"\" );"),
("		static LJ s_Open;","		static long s_nBare = 300000;\n		static LJ s_Open;"),
('				if( Opt( "-solve" ) > 0 ) {\n','				if( Opt( "-bare" ) > 0 ) s_nBare = long.Parse( asArgs[Opt( "-bare" ) + 1] );\n				if( Opt( "-solve" ) > 0 ) {\n')])
