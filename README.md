# SSMS Ext PoC

SQL Server Management Studio（SSMS）19 的擴充套件概念驗證（PoC）。以自製的補完清單取代 SSMS 原生 IntelliSense，並加入 JOIN 條件建議、`*` 展開欄位、關鍵字自動轉大寫、自訂程式碼片段等功能，操作方式類似 Redgate SQL Prompt。

> 這是個人實驗專案，使用 SSMS 未公開的內部 API，沒有 Microsoft 官方支援。請先在非正式環境試用。

## 功能

| 功能 | 說明 |
|---|---|
| 補完清單 | 輸入時列出資料表、檢視、欄位、程序、函數、變數；可忽略 `_` 比對（`sysd` 找到 `SYS_DEPTS`）；跟隨 `USE` 與資料庫下拉選單切換 |
| 說明框 | 清單右側顯示物件定義與 `MS_Description` 描述 |
| 自動別名 | 在 `FROM`／`JOIN` 選擇資料表時自動加上別名（`Order_Details` → `od`） |
| JOIN 條件建議 | 打完 `ON ` 依外鍵、`資料表名稱_ID` 命名規則、同名關聯欄位建議條件 |
| `*` 展開 | 游標在 `*` 後按 `Tab`，展開成欄位清單 |
| 參數提示 | 輸入函數或預存程序參數時顯示簽章，目前參數以粗體標示 |
| 快速說明 | `Ctrl+K, I` 顯示游標所在物件的說明（含 `MS_Description`） |
| 關鍵字轉大寫 | 打完 `select`、`from` 等保留字自動轉成大寫，內建函數可選擇是否一併轉換 |
| 程式碼片段 | JSON 檔自訂片段，支援游標位置與包住選取文字（`Ctrl+K, Ctrl+S`） |
| 格式化 SQL | `Ctrl+Alt+F` 格式化整份或選取的 SQL |
| 設定頁 | 工具 > 選項 > SSMS Ext PoC，可個別開關各功能 |

## 系統需求

- Windows 10／11
- **SSMS 19.x**（32 位元，VS2017 Isolated Shell）。SSMS 18、20、21 未測試，SSMS 21 確定不相容。
- 安裝需要系統管理員權限

## 快速安裝

儲存庫已附上建置好的 DLL（`src/SsmsExtPoc/bin/Release`），不需要 Visual Studio 也能安裝。

1. 下載或 clone 本儲存庫。若是下載 ZIP，先解除封鎖：在 PowerShell 執行 `Get-ChildItem -Recurse | Unblock-File`。
2. 關閉所有 SSMS 視窗。
3. 以**系統管理員身分**開啟 PowerShell，切換到儲存庫根目錄後執行：

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\deploy\Install.ps1
   ```

4. 啟動 SSMS 19，選單「工具 > SSMS Ext PoC」出現即安裝成功。

詳細操作、設定與疑難排解請看 **[使用手冊](docs/使用手冊.md)**。

### 解除安裝

關閉 SSMS 後，以系統管理員身分執行：

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy\Uninstall.ps1
```

## 從原始碼建置

需要 Visual Studio 2022（含「Visual Studio 擴充功能開發」工作負載）與 SSMS 19（編譯時參考 SSMS 安裝目錄中的組件）。

```powershell
.\build.ps1                 # Release 建置，輸出到 src\SsmsExtPoc\bin\Release
.\deploy\Install.ps1        # 以系統管理員身分執行，部署建置結果
```

SSMS 不在預設路徑時，Install.ps1 可指定 `-SsmsIdeDir "<SSMS>\Common7\IDE"`。

另有實驗中的 Inno Setup 安裝程式（`installer\build-installer.ps1`），尚未正式驗證，安裝檔也沒有程式碼簽章，目前建議使用上面的 PowerShell 安裝。

## 專案結構

```
build.ps1                       建置（VS2022 MSBuild）
deploy/Install.ps1              部署（需系統管理員）
deploy/Uninstall.ps1            移除
installer/                      Inno Setup 安裝程式（實驗中）
docs/使用手冊.md                 操作手冊
src/SsmsExtPoc/
  SsmsExtPocPackage.cs          AsyncPackage 入口
  SsmsExtPoc.vsct               選單與快捷鍵
  Commands/                     選單命令
  Completion/                   補完引擎、清單、說明框、JOIN 建議、* 展開、片段、轉大寫
  Editor/                       編輯器命令攔截（Tab、Enter、Ctrl+K, I 等）
  Settings/                     設定存放與「工具 > 選項」設定頁
  ObjectExplorer/               物件總管右鍵選單
  Formatting/                   ScriptDom 格式化
  Diagnostics/                  UI 停頓偵測
```

## 技術說明

- 部署方式：DLL 放在 `C:\Program Files (x86)\SsmsExtPoc`，`SSMS 19\Common7\IDE\Extensions\SsmsExtPoc\SsmsExtPoc.pkgdef` 以 `CodeBase` 指向它。SSMS 18 以後不支援用 VSIXInstaller 安裝擴充，所以不提供 .vsix。
- 補完使用 SSMS 內建的 `Microsoft.SqlServer.Management.SqlParser`（剖析、繫結、取得候選）；格式化使用 ScriptDom。
- 編譯參考 NuGet `Microsoft.VisualStudio.SDK 15.9.3`（ExcludeAssets=runtime），執行時使用 SSMS 內建組件。
- `SqlWorkbench.Interfaces`、`SqlTools.VSIntegration` 等是 SSMS 內部 API，SSMS 升級後可能失效。
- 移植到 SSMS 21 需改用 VS2022 Shell（17.x）、64 位元，並調整 vsixmanifest 的 `InstallationTarget`。

## 除錯

- 執行記錄：SSMS「檢視 > 輸出」，下拉選單選「SSMS Ext PoC」。
- 套件沒有載入：查看 `%AppData%\Microsoft\SQL Server Management Studio\19.0_IsoShell\ActivityLog.xml`（以 `Ssms.exe /log` 啟動時產生）。
- VS2022 中選擇啟動設定檔「SSMS 19」按 F5，或附加到 `Ssms.exe`。F5 前要先執行 Install.ps1。

## 已知限制

- 只在 Windows／SQL Server 驗證下測試過，Azure AD（Entra ID）驗證未測試。
- 個別資料表的欄位在第一次使用時才載入，大型資料庫第一次可能稍慢。
- ScriptDom 格式化會遺失註解，遇到含註解的 SQL 會先詢問。

## 授權

[MIT License](LICENSE)
