# CZN HUD

Plan routes and track achievements in Chaos Zero Nightmare on Windows x64. The interface and offline guides are in Korean.

## Choose one download

Open the [releases page](https://github.com/KkooYeYeh/CZN-HUD/releases) and download the ZIP for the features you want. Each edition runs on its own. If a release only updates one standalone edition, the other is available in its previous release.

| Edition | ZIP prefix | Features |
| --- | --- | --- |
| **CZN HUD** | `CZN-HUD_` | Route guidance and achievement tracking in one app |
| **CZN Navi** | `CZN-Navi_v` | Route guidance without OCR |
| **CZN Achv** | `CZN-Achv_v` | Achievement tracking and choice history |

Extract the ZIP into a writable folder. Run the matching `.exe`, start the game yourself, and click **실시간 켜기** to enable recognition. Text recognition in HUD and Achv requires Windows Korean OCR. If it is missing, use **한국어 OCR 설치**.

Navi and Achv have independent versions. HUD lists both under **사용 방법**. For example, `CZN-HUD_1000910010.zip` combines Navi 1.0.9 and Achv 1.0.10.

## In the game

- **Routes** — Set your priorities, press **M**, and pan slowly to the right. When **지도 연결 완료** appears, close the map and follow the green route. Sortie Mode prioritizes at least one Chaos Anchor per floor when possible.
- **Achievements** — In an unknown area, review previous attempts for each event. **제외** marks a choice saved as not applicable, **재시도** marks a failed dice roll, and **미시도** means no attempt is recorded. When **계속 진행** appears or you move on, review the results and click **결과 저장**. To review early, click **완료 확인**.
- **Overlay** — Use **LIVE** to toggle recognition. HUD also has **NAVI** and **ACHV** to toggle each feature. The gear opens the main window. The red **X** asks for confirmation before quitting.
- **System tray** — With **트레이로 실행** enabled, the app starts hidden and stays in the tray when you close the window. Use the gear or tray icon to reopen it.

## Updates and backups

Quit all running editions, including apps in the tray, and close the catalog updater. Extract the new ZIP into the existing folder. Keep **Data** to preserve progress and settings. When upgrading from Chaos Navigation, launch the newly named executable.

- HUD and Achv share achievement progress and choice history when installed in the same folder. Use the included **Achievements Update.exe** to apply a shared `.cnlist` catalog while both apps are closed.
- On first launch, older folders named `통합판 데이터` and `전용판 데이터` are copied into `Data` and moved to `backup`. If `Data` already exists, it is preserved and the original folders are backed up without merging.
- To move to another PC, quit the app and copy the entire folder, including `Data`.

## Build from source

Run these commands in PowerShell from the repository root on Windows x64 with the .NET Framework compiler and Windows metadata installed.

```powershell
.\src\Build.ps1 -edition full -dest .\out
.\src\Build.ps1 -edition route -dest .\out
.\src\Build.ps1 -edition achv -dest .\out
.\src\BuildUpdater.ps1 -dest .\out
```
