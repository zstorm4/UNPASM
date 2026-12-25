exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		static void _MergeAll(",open('../../work/globe_part.cs',encoding='utf-8').read()+"		static void _MergeAll("),
("long nMax, int nSeed, out string sSay ) {\n			s_Open = null; Rule Ru","long nMax, int nSeed, out string sSay, Func<int, int> RankOf = null ) {\n			s_Open = null; Rule Ru"),
("int[] Base = U.Select( u => u.K[0].Min( k => At[k] ) * 16 ).ToArray();","int[] Base = U.Select( u => u.K[0].Min( k => RankOf != null ? RankOf( k ) : At[k] ) * 16 ).ToArray();"),
("Rank = nStart % 2 == 0 ? (int[])","Rank = nStart % 2 == 0 || RankOf != null ? (int[])"),
("				_Tie( x, AllMs, All, Lk, s_sParents, s_nTie, sWorld, bSay );","				if( s_nTie > 200 ) _Tie( x, AllMs, All, Lk, s_sParents, s_nTie, sWorld, bSay ); else _Globe( x, AllMs, All, Lk, s_sParents, (int)s_nTie, sWorld, bSay );"),
])
