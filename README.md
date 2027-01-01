# SPT Universal Search — 0.2.0 Alpha (development)

不改變遊戲顯示語言，同時支援簡體中文、繁體中文和英文物品搜尋。

本分支是開發中的 0.2.0，目標 SPT 5.0.1 / Fika 3.0。0.1.2 已由使用者確認搜尋可用；0.2.0 尚未編譯、連線實測或確認相容性。

## 玩家安裝方式（完成測試後的發佈格式）

下載預編譯 Client ZIP，解壓縮進 SPT 遊戲根目錄，啟動遊戲即可。不須 .NET SDK。
開發期間尚未發布已編譯的 Client ZIP；請勿將 GitHub Source ZIP 當作已編譯插件。

## 開發者本機打包

需要 .NET 10 SDK 和已執行過一次的 SPT 5.0.1 遊戲目錄（BepInEx interop DLL）。
執行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Release.ps1 -GamePath "C:\SPT5"
```

通過獨立單元測試與編譯後，輸出 artifacts/SPT-UniversalSearch-0.2.0-Alpha-Client.zip。不會安裝到遊戲。
也可使用 Build-and-Install.cmd 直接在測試機編譯及安裝。

## 0.2.0 開發重點

- 透過已存在於 SPT 客戶端的 SPTushonka.Common.Http.RequestHandler.GetJsonAsync(string) 嘗試讀取 /client/locale/en 與 /client/locale/ch。
- 僅保留物品名稱索引需要的資料，無獨立 IP、帳密、資料寫入或傳送至第三方服務。無需原始語系檔案分發。
- 保留本機語系 fallback；如果無法建立完整索引，原始搜尋保持不變。
- 內嵌 OpenCC 1.1.9 的兩份 Apache-2.0 字典，採第一候選最長匹配（非完整 OpenCC 引擎）。
- 只打包自製 DLL、自訂 aliases、字典授權及安裝文件。遊戲 DLL 和 JSON 不會打包。

## 實測項目

- 只有客戶端、不含本機 en.json/ch.json 的遠端 Fika 玩家。
- 日誌出現 connected server index ready，並驗證三語搜尋。
- 伺服器不在或回應失敗時，保留既有本機索引或原始搜尋。
- 與其他搜尋模組和 Fika 共存。
- 源碼可從 main 取得使用者已測試的 0.1.2。

上游字典授權見 OPENCC-LICENSE.txt / THIRD-PARTY-NOTICES.txt；自製插件本身的正式開源授權尚待專案擁有者決定。
