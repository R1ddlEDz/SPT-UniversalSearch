# SPT Universal Search — Alpha 0.1.2 (source / local build)

狀態：原始碼開發版。目標 SPT 5.0.1（IL2CPP）、Fika 3.0.0。本機已從上傳的 interop 組件確認 CommonExtensions.dll 提供 SearchQuery.MatchScore(string) -> int；尚未在遊戲中測試，交付環境沒有 .NET SDK，故 ZIP **不包含已編譯 DLL**。只有 Windows 遊戲端需要安裝，不修改 Ubuntu、角色存檔或語系顯示。

## 0.1.2 修正

修正 0.1.1 的 FAIL Windows NLS：移除 Windows 系統字形轉換 API，改用內嵌字典。安裝前強制執行新轉換測試；若失敗仍停止安裝。

## 安裝與測試

1. 安裝 Microsoft .NET 10 SDK：https://dotnet.microsoft.com/download/dotnet/10.0
2. 完整解壓縮本專案。**不用放入或複製任何 JSON。** 安裝工具會在現有 SPT 安裝目錄下檢查英文與簡體語系，遊戲啟動時模組直接讀取原始檔案。
3. 結束遊戲。可以雙擊 `Build-and-Install.cmd`，輸入遊戲安裝路徑（預設 C:\SPT5），或在解壓縮資料夾開 PowerShell，執行：

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-and-Install.ps1 -GamePath "C:\SPT5"
   ```

   只編譯不安裝可加 `-BuildOnly`。指令的 ExecutionPolicy 僅作用於該 PowerShell 程序，不改全系統設定。
4. 啟動遊戲，維持簡體中文。查看 BepInEx/LogOutput.log 中 Universal Search 的 index / MatchScore patch installed 訊息。實際使用搜尋框後應出現 native search scorer observed 訊息。搜尋：
   - GPU / Graphics card / 顯示卡 / 顯卡 / 显卡
   - Gas analyzer / 氣體分析儀 / 气体分析仪
   - 彈匣 / 弹匣 / magazine
   遊戲顯示應保持原本語言。
5. 若沒有搜尋結果，請傳回 BepInEx/LogOutput.log 的 Universal Search 資訊與錯誤，並說明是哪個頁面、搜尋文字和原始簡體搜尋是否正常。已有 Better Flea 等會修改 UI 搜尋的模組，需實測是否相容。

## 原理及限制

- 物品名稱、簡稱依照物品 ID 對應，保留原始遊戲搜尋分數，額外候選文字使用遊戲本身的 scorer，僅嘗試改善非正分的結果。
- 內建 OpenCC 1.1.9 的 STCharacters / STPhrases 字典，以純 C# 最長前綴比對並取第一個候選，產生繁體字形。這不是完整 OpenCC 引擎，不做整段翻譯或完整台灣詞彙轉換。無須 Windows NLS、額外安裝 OpenCC 或網路連線。自訂台灣常用詞在 aliases.json，可按物品 ID 增加。不是完整台灣用語字庫。
- 只有配對到的名稱才能補齊英文；模組新物品若未在本地語系檔案內，只有繁體字形 fallback，不會臆造英文名稱。
- Alpha 使用共用 SearchQuery.MatchScore 掛鉤，因此其他使用相同 scorer 的畫面也可能受益，但只有跳蚤市場是首輪預定測試目標。按鍵、顯示、物品 ID 及網路資料均不修改。
- 由於 native IL2CPP 呼叫路徑可能繞開掛鉤，必須進行遊戲實測；未驗證與 Fika、Better Flea 共存。
- 這份 ZIP 不含遊戲 DLL 或原始語系檔案。只讀取現有 SPT 安裝目錄內的原始 en.json / ch.json，不從網路或遠端伺服器取得，也不複製到插件目錄。
- 若 Windows 只裝有客戶端而未包含完整的本地語系檔案，安裝工具會在編譯前停止，執行中的插件則不掛鉤且保留原本搜尋。這不代表檔案有問題，而是此版本的本機讀取方案需要這些原始資料。
- 若原始語系檔案更新，重新啟動遊戲即可重新建立索引。從 Alpha 0.1.0 升級時，既有插件目錄的 `locales` 不再使用，程式不會替你刪除舊檔。
- 若要移除，先正常退出遊戲，刪除 BepInEx/plugins/UniversalSearch 整個資料夾即可。也可在 BepInEx/config/com.riddle.spt.universalsearch.cfg 將 Enabled 設為 false。
