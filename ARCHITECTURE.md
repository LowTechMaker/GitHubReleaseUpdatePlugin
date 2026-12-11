# GitHub Release Updates 架構契約

## 責任與依賴

```text
SDK caller → GitHubReleaseUpdatePlugin → GitHubReleaseClient → HttpClient
                                      → GitHubReleasePolicy → wire models
```

入口擁有 client，在 `InitializeAsync` 註冊自己為唯一的 `IUpdateSource`，將例外／回應轉為 SDK 結果與 `IPluginLog` 訊息；呼叫端取消與宿主關閉（`context.Stopping`）都以 OperationCanceledException 向外傳播。Client 擁有並釋放 HttpClient，只負責 request headers、10 秒 HTTP timeout、JSON decoding；Policy 不操作網路、檔案或 host。此插件只查 latest release，宿主負責判斷是否更新與後續操作。

| 需求 | 修改位置 | 必要測試 |
| --- | --- | --- |
| HTTP headers、transport／JSON | [GitHubReleaseClient](GitHubReleaseClient.cs) | ReleaseBehaviorTests.NormalizesRequestAndPreservesHeaders、HttpFailureReturnsNullAndLogs |
| GitHub URL、tag、asset、changelog | [GitHubReleasePolicy](GitHubReleasePolicy.cs) | ReleaseBehaviorTests 的 URL、asset、changelog cases |
| SDK 註冊、host logging、plugin.json 欄位 | [入口](GitHubReleaseUpdatePlugin.cs)、[csproj](SceneGallery.Plugin.GitHubReleaseUpdates.csproj) | GitHubReleaseUpdatePluginTests、ArchitectureTests |
| 發布／依賴驗證 | [驗證入口](eng/Verify-Plugin.ps1) | build/release workflows 都執行相同 gate |

## 必須保留的行為

- 公開型別只有 `SceneGallery.Plugin.GitHubReleaseUpdates.GitHubReleaseUpdatePlugin`，保留無參數 constructor，實作 `IPlugin`、`IUpdateSource`、`IAsyncDisposable`。插件 id 為 `github-release-updates`（資料夾與設定的鍵，不可改）；名稱、描述、更新網址只在 plugin.json，沒有 Core 依賴（`requires.core` 為 null）。
- GitHub repository/API URL 正規化成 HTTPS latest API；tag 只移除單一 v/V。
- plugin name 移除非字母數字後形成 assembly suffix；無版本 DLL 優先，其次精確版本 DLL；大小寫不敏感。維持任意非空 asset URL 的既有行為。
- Changelog trim 後最多 2000 字再加 `...`。不比較 request.CurrentVersion，不下載或安裝。
- Caller cancellation 與 HTTP timeout 的 OperationCanceledException 向外傳播；其他失敗記錄後回傳 null。畸形 JSON／null asset 的既有無更新行為保留。
- SDK 套件精確版 `2.0.0`、runtime assembly identity `2.0.0.0`、compile-only、PrivateAssets=all；宿主是唯一 runtime SDK 來源。正式產物帶 `plugin.json`，不帶 SDK、Core 或測試依賴。

## 決策：2026-09-22

沿用一個 shipping DLL，抽 internal client/policy/models，沒有引入插件基底或共用 cache。NetArchTest.Rules 1.3.2 僅存在測試專案；ArchitectureTests 固定公開能力、完整 top-level 型別 inventory（含子命名空間）及依賴方向，並以 ordinary/static/async 禁止案例驗證規則有效。新增型別須指定責任與相應依賴限制；變更上述契約時，同時修改本決策、相容性證據和測試，不能只更改 allowlist。

2026-09-26 依使用者選擇對齊宿主的 SDK `1.3.0` 套件基線；此版維持 assembly identity `1.0.0.0`。只調整 compile-only/test PackageReference 與對應驗證，公開能力、入口方法和 release policy 不變。

架構規則與回歸測試：[ArchitectureTests](SceneGallery.Plugin.GitHubReleaseUpdates.Tests/ArchitectureTests.cs)、[ReleaseBehaviorTests](SceneGallery.Plugin.GitHubReleaseUpdates.Tests/ReleaseBehaviorTests.cs)。

## 決策：2026-11-25（ADR-005，SDK 2.0）

依主程式 ADR-005 遷到 SDK 2.0，不保留 1.x 轉接：`IPluginUpdateProvider` 與 `IPluginHost` 改為 `IUpdateSource` 與 `IPluginContext`（日誌用 `context.Log`）；`Name`／`Version`／`PluginUpdateUrl`／`PluginDescription` 從程式移除，改由 csproj 屬性產生 plugin.json；`Dispose` 改為 `DisposeAsync`。HTTP client、policy 與 wire models 沒有改動，release 選擇規則、changelog 上限與取消行為與前版一致，並由同一批行為測試證明。此插件沒有設定與資料儲存，因此沒有舊資料遷移（`legacyStorageNames` 為空）。部署目標只複製到 `Plugins\github-release-updates\`，不再在 Plugins 根目錄留散裝 DLL。
