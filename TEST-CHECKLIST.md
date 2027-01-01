# 0.3.2 Alpha 測試

1. 確認 0.3.2 載入、索引 ready，日誌出現 stash: verified List<MongoID>.Add(void) and Contains(bool) 及 template-list extension installed。
2. 倉庫找一個確實擁有的物品；先用簡體原名作基準，再用繁體、英文完整名稱搜尋，例如 显示卡 / 顯示卡 / Graphics card（必須確實持有）。測兩字與清空欄位，留意原生鎖定、巢狀等篩選。
3. 藏身處工作台先選一個現在確實可見的配方；以簡體名稱確認原生能搜尋，再輸入同一物品的繁體、英文完整名稱；若失敗請回報這三個實際文字與畫面。最後清空搜尋。
4. 跳蚤市場手冊回歸測試。GPU 無關子字串既有行為保留。
5. PowerShell：
```powershell
Select-String -Path "C:\SPT5\BepInEx\LogOutput.log" -Pattern "Universal Search stash:|Universal Search hideout:|Loading \[SPT Universal Search"
```
- stash: input postfix reached / multilingual template IDs merged / native query state differs / native template list unavailable
- hideout: non-Han adapted; recipe scope N IDs; catalog matches N （繁體另有 two-Han/other-Han）
- hideout: unchanged：可能原輸入本身可搜尋、沒有對應名稱或無單詞映射。
- recipe scope unavailable (catalog fallback)：讀取範圍未成功，仍以原全目錄方案嘗試。
日誌一次每種狀態或形狀；需重現單一測試時可重啟後只搜該詞。
