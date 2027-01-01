# Universal Search — 0.2.0 Alpha client package

**Development build — not yet validated in-game.**

1. Close SPT.
2. Extract the ZIP into the SPT game root (where EscapeFromTarkov.exe is).
3. Launch SPT and leave the game language unchanged.
4. Check BepInEx/LogOutput.log for "connected server index ready" or a local fallback message.
5. Test GPU, 显示卡, 顯示卡 and 氣體分析儀 in the flea market.

Players do not need the .NET SDK, raw game locale JSON or a server-side installation.
The prototype requests two locale maps from the SPT server already configured by the game.
If the requests fail, the plugin uses local data when available; otherwise original search is preserved.
To disable server retrieval, set UseConnectedServer=false in BepInEx/config/com.riddle.spt.universalsearch.cfg and restart.
To uninstall, close the game and remove only BepInEx/plugins/UniversalSearch.

This package does not include game DLLs or original locale data.
