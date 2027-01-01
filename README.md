# SPT Universal Search — 0.2.2 Alpha

不改變遊戲顯示語言，同時支援簡體中文、繁體中文和英文物品搜尋。

目標 SPT 5.0.1 / Fika 3.0。使用者已確認 0.2.2 可進行兩個中文字的搜尋；0.2.0 三字以上搜尋可用，0.2.1 日誌也確認可連線到遠端 SPT 伺服器建立語系索引。仍為 Alpha，尚未全面測試其他介面及模組相容性。

## 安裝方式

### 玩家（免編譯）

1. 到 [0.2.2 Alpha Release](https://github.com/R1ddlEDz/SPT-UniversalSearch/releases/tag/v0.2.2-alpha) 下載 **SPT-UniversalSearch-0.2.2-Alpha-Client.zip**（不是 Source code.zip）。
2. 關閉 SPT，將 ZIP 解壓縮至有 EscapeFromTarkov.exe 的遊戲根目錄；若已安裝舊版，覆蓋 UniversalSearch 插件。
3. 啟動遊戲，直接搜尋簡體、繁體或英文。無須安裝 .NET SDK、手動提供語系 JSON 或修改伺服器。

卸載：關閉遊戲，移除 BepInEx/plugins/UniversalSearch 資料夾即可。

### 開發者（從原始碼編譯）

若要自行修改程式，下載 Source code (zip)，解壓縮後執行 Build-and-Install.cmd（需 .NET 10 SDK）。

## 開發者本機打包

需要 .NET 10 SDK 和已執行過一次的 SPT 5.0.1 遊戲目錄（BepInEx interop DLL）。
執行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Release.ps1 -GamePath "C:\SPT5"
```

通過獨立單元測試與編譯後，輸出 artifacts/SPT-UniversalSearch-0.2.2-Alpha-Client.zip。不會安裝到遊戲。
也可使用 Build-and-Install.cmd 直接在測試機編譯及安裝。

## 0.2.0 開發重點

- 透過已存在於 SPT 客戶端的 SPTushonka.Common.Http.RequestHandler.GetJsonAsync(string) 嘗試讀取 /client/locale/en 與 /client/locale/ch。
- 僅保留物品名稱索引需要的資料，無獨立 IP、帳密、資料寫入或傳送至第三方服務。無需原始語系檔案分發。
- 保留本機語系 fallback；如果無法建立完整索引，原始搜尋保持不變。
- 內嵌 OpenCC 1.1.9 的兩份 Apache-2.0 字典，採第一候選最長匹配（非完整 OpenCC 引擎）。
- 只打包自製 DLL、自訂 aliases、字典授權及安裝文件。遊戲 DLL 和 JSON 不會打包。

## 後續驗證項目

- 只有客戶端、不含本機 en.json/ch.json 的遠端 Fika 玩家。
- 已有使用者日誌證實 connected server index ready；仍需驗證完全沒有本機語系檔案的客戶端。
- 伺服器不在或回應失敗時，保留既有本機索引或原始搜尋。
- 與其他搜尋模組和 Fika 共存。

上游字典授權見 OPENCC-LICENSE.txt / THIRD-PARTY-NOTICES.txt；自製插件本身的正式開源授權尚待專案擁有者決定。

## 0.2.2 兩字元中文搜尋

- 在 BrowseCategoriesPanel.Filter 僅將恰好兩個中文字的內部參數附加零寬標記（U+200B）；不修改輸入框或全域門檻。
- SearchQuery.Create 解碼為原始兩字；既有別名 scorer 照常執行。若原生路徑繞過 Create 掛鉤，嘗試還原原生查詢；若 scorer 不接受短查詢，使用同一物品候選的字面子字串匹配。
- 英文、混合字串、單一字元及三字以上的查詢不轉換。不修改防連續觸發機制。
- 日誌：two-Han-character Filter and Create hooks installed；two-Han query forwarded through browse Filter；short query restored at SearchQuery.Create；two-Han query reached MatchScore；two-Han substring fallback matched。
- 使用者已確認兩字搜尋可用；若在其他畫面或模組組合失敗，請回傳 LogOutput.log 中 Universal Search 的訊息。
- 可設定 AllowTwoCharacterSearch = false 並重啟遊戲。
