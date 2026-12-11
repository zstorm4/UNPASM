/*
    Small console library (amxcons.c). Only these five are registered by the engine.
*/

#if defined _console_included
	#endinput
#endif
#define _console_included

enum
    {
    black,      /* colours as per the ANSI Escape sequences, ISO 6429 */
    red,
    green,
    yellow,
    blue,
    magenta,
    cyan,
    white,
    }

native getchar(bEcho = true);
native getstring(sString[], nMaxLength = sizeof sString, bPack = false);
native getvalue(nBase = 10, nEnd = 0x0d, ...);    /* 0x0d == '\r' */
native print(sString[], nForeground = -1, nBackground = -1);
native printf(sFormat[], ...);

//═══════════════════════════════════════════════════════════════ Obsolete
// Not registered by the engine, a script that calls one crashes the game there

//native clrscr();
//native clreol();
//native gotoxy(x=1, y=1);
//native setattr(foreground=-1, background=-1, highlight=-1);
