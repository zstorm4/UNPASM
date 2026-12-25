# dbgrun: a program started with Windows' debug heap

Author: Claude. Gathered 12/25/2026; see `..\README.md`.

`dbgrun.cs` starts a program as a debugged process, so new memory blocks are filled with 0xBAADF00D: it shows which bytes pasm writes from memory it never
set. `dbgrun2.cs` takes a whole command line instead of a program's path, `heaptest.cs` shows that the heap does this. Build each alone with `csc`.
