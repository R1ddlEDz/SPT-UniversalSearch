# SPT Universal Search — 0.3.2 Alpha

目標 SPT 5.0.1 / Fika 3.0。保留簡體中文顯示語言，加入三語物品搜尋。使用者已在 SPT 5.0.1 / Fika 3.0 實機確認跳蚤市場、手冊、倉庫及藏身處三語搜尋正常；GPU 子字串相符的既有行為保留，不處理商人及彈匣預設。

## 安裝方式

### 玩家（免編譯）

1. 到 [0.3.2 Alpha Release](https://github.com/R1ddlEDz/SPT-UniversalSearch/releases/tag/v0.3.2-alpha) 下載 **SPT-UniversalSearch-0.3.2-Alpha-Client.zip**（不是 Source code）。
2. 關閉 SPT，解壓縮到有 EscapeFromTarkov.exe 的遊戲根目錄；舊版可覆蓋。
3. 啟動遊戲即可搜尋，無須 .NET SDK、手動提供語系 JSON 或伺服器端安裝。

卸載：關閉遊戲，移除 BepInEx/plugins/UniversalSearch 即可。

### 舊版下載
- **0.2.2 Alpha（免編譯）**：[下載既有 Client ZIP](https://github.com/R1ddlEDz/SPT-UniversalSearch/releases/tag/v0.2.2-alpha)，解壓縮到 SPT 遊戲根目錄即可使用跳蚤市場及手冊搜尋。

### 0.3.2 從原始碼安裝

1. 關閉遊戲，備份 BepInEx/plugins/UniversalSearch 及 BepInEx/config/com.riddle.spt.universalsearch.cfg。
2. 解壓縮，執行 Build-and-Install.cmd，輸入 C:\SPT5（需 .NET 10 SDK）。
3. 腳本先執行單元測試再編譯；全部成功才覆蓋插件。
4. 啟動遊戲，確認 0.3.2。依 TEST-CHECKLIST.md 測試。
5. 無須改伺服器、手動提供語系資料；原有設定檔及 aliases.json 保留。

## 0.3.2 修改

- 0.3.1 的倉庫掛鉤註冊失敗。重新分析使用者提供的 interop DLL，確認 _textSearchTemplates 是 Il2CppSystem.Collections.Generic.List<MongoID>。Add 返回 void，不是 bool；現在用 Contains 去重，再 Add，標記原生搜尋篩選更新。保留原有庫存篩選，未改物品或容器。
- 藏身處：從目前 production panel 的 _schemes 只讀取得已指派的配方產物、物品／資源需求 ID；用 TryCast 讀取衍生類型。優先在該範圍建立明確單一原生搜尋詞，減少全目錄歧義；無法讀取範圍時回退原全目錄匹配。仍不是任意多項跨語言模糊搜尋；同一個片段無法涵蓋結果時不改原查詢。
- 新增依查詢類型分開的藏身處狀態日誌；不記錄查詢內容、物品 ID 或存檔。沒有改動跳蚤市場、手冊 scorer 或簡繁轉換字典。
- 獨立適配器失敗不影響原有搜尋；可個別關閉。

## 設定

BepInEx/config/com.riddle.spt.universalsearch.cfg：
- StashSearch = true：倉庫搜尋。
- HideoutSearch = true：藏身處搜尋。
- HideoutNativeLocale = ch：遊戲為簡體中文；英文介面改 en。

其他既有設定保持。若異常，關閉新增功能後重啟或用 0.2.2 已驗證的客戶端包覆蓋插件並恢復設定備份。

## 開發者打包

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Release.ps1 -GamePath "C:\SPT5"
```

產出 artifacts/SPT-UniversalSearch-0.3.2-Alpha-Client.zip。只包含自製 DLL、別名、授權文件與安裝說明，不包含遊戲 DLL 或原語系資料。OpenCC 字典採 Apache-2.0；插件本身正式開源授權待專案擁有者決定。

本版已由使用者確認實機搜尋測試通過。尚未全面驗證不同模組、語言及 Fika 多人組合，仍為 Alpha。
